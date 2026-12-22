using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using GheGame.Contracts.Assets;
using GheGame.Contracts.Localization;
using GheGame.Game.Localization;
using UnityEngine;
using UnityEngine.Networking;

namespace GheGame.Game.Audio
{
  /// <summary>
  /// Logic &amp; persistence layer for the GTA-style background music Radio Wheel (decoupled from UI):
  /// - Fixed 8-slot wheel: 4 built-in tracks, 3 custom user tracks, 1 (+) add-track button.
  /// - Copies &amp; stores user tracks into persistentDataPath/CustomRadio + radio_manifest.json.
  /// - Validates file format (.mp3/.ogg/.wav), size limit (15 MB), and audio decodability via UnityWebRequestMultimedia.
  /// - Auto-switches track if the active track is removed and cleans up orphan audio files on disk.
  /// </summary>
  public static class RadioService
  {
    public const int WheelSlotCount = 8;
    public const int DefaultTrackCount = 4;
    public const int MaxCustomSlots = 3;
    public const int AddSlotIndex = 7;
    public const long MaxFileSizeBytes = 15L * 1024L * 1024L;
    public const float CrossfadeDuration = 0.75f;

    private const string PrefKeyActiveTrackId = "FloatMarket_RadioTrackId";
    private const string ManifestFileName = "radio_manifest.json";
    private const string CustomFolderName = "CustomRadio";

    public sealed class RadioSlotView
    {
      public int SlotIndex;
      public bool IsAddButton;
      public bool IsDefault;
      public bool IsEmpty;
      public bool IsHidden;
      public string TrackId;
      public string TitleLocKey;
      public string CustomTitle;
      public string Artist;
      public AudioClip Clip;
      public string StoredFileName;
    }

    [Serializable]
    private sealed class CustomSlotRecord
    {
      public int slotIndex;
      public string id;
      public string title;
      public string fileName;
    }

    [Serializable]
    private sealed class RadioManifest
    {
      public List<CustomSlotRecord> customSlots = new List<CustomSlotRecord>();
      public List<string> hiddenDefaultIds = new List<string>();
    }

    private static readonly (string id, string titleLocKey, string artist, string fallbackResource)[] BuiltInFallbackDefs =
    {
      ("default_01", LocKey.RadioTrack1, "Kevin MacLeod", "bgm_mekong_morning"),
      ("default_02", LocKey.RadioTrack2, "Kevin MacLeod", "bgm_river_breeze"),
      ("default_03", LocKey.RadioTrack3, "Kevin MacLeod", "bgm_sunny_market"),
      ("default_04", LocKey.RadioTrack4, "Kevin MacLeod", "bgm_sunset_chill")
    };

    private static readonly RadioSlotView[] _slots = new RadioSlotView[WheelSlotCount];
    private static readonly List<AudioClip> _ownedRuntimeClips = new List<AudioClip>();

    private static MonoBehaviour _host;
    private static RadioManifest _manifest;
    private static ILocalizationService _loc;
    private static IAudioAssetProvider _assetProvider;
    private static string _activeTrackId = "default_01";
    private static bool _initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      _host = null;
      _manifest = null;
      _loc = null;
      _assetProvider = null;
      _activeTrackId = "default_01";
      _initialized = false;
      OnPlaylistChanged = null;
      OnActiveTrackChanged = null;
      OnStatusMessage = null;
      _ownedRuntimeClips.Clear();
      for (int i = 0; i < _slots.Length; i++) _slots[i] = null;
    }

    public static void BindServices(ILocalizationService localization, IAudioAssetProvider assetProvider)
    {
      _loc = localization;
      _assetProvider = assetProvider;
    }

    private static string LocGet(string key) => _loc != null ? _loc.Get(key) : key;
    private static string LocFormat(string key, params object[] args) => _loc != null ? _loc.Format(key, args) : key;

    public static IReadOnlyList<RadioSlotView> Slots
    {
      get
      {
        EnsureSlotArray();
        return _slots;
      }
    }

    public static string ActiveTrackId => _activeTrackId;

    public static RadioSlotView ActiveSlot
    {
      get
      {
        EnsureSlotArray();
        for (int i = 0; i < AddSlotIndex; i++)
        {
          if (!_slots[i].IsEmpty && _slots[i].TrackId == _activeTrackId)
            return _slots[i];
        }
        return _slots[0];
      }
    }

    public static string CustomStorageDirectory => Path.Combine(Application.persistentDataPath, CustomFolderName);

    public static int FreeCustomSlotIndex
    {
      get
      {
        EnsureSlotArray();
        for (int i = DefaultTrackCount; i < DefaultTrackCount + MaxCustomSlots; i++)
        {
          if (_slots[i].IsEmpty) return i;
        }
        return -1;
      }
    }

    public static event Action OnPlaylistChanged;
    public static event Action OnActiveTrackChanged;
    public static event Action<string, bool> OnStatusMessage;

    public static void Initialize(MonoBehaviour audioHost, AudioLibrary library)
    {
      _host = audioHost;
      EnsureSlotArray();
      Directory.CreateDirectory(CustomStorageDirectory);
      LoadManifest();

      // 1. Load 4 built-in tracks from AudioLibrary (fallback to Resources/Audio/)
      for (int i = 0; i < DefaultTrackCount; i++)
      {
        AudioClip clip = null;
        string id = BuiltInFallbackDefs[i].id;
        string locKey = BuiltInFallbackDefs[i].titleLocKey;
        string artist = BuiltInFallbackDefs[i].artist;

        if (library != null && library.DefaultTracks != null && i < library.DefaultTracks.Count)
        {
          var entry = library.DefaultTracks[i];
          if (!string.IsNullOrEmpty(entry.id)) id = entry.id;
          if (!string.IsNullOrEmpty(entry.titleLocKey)) locKey = entry.titleLocKey;
          if (!string.IsNullOrEmpty(entry.artist)) artist = entry.artist;
          clip = entry.clip;
        }

        if (clip == null)
        {
          _assetProvider ??= new ResourcesAudioAssetProvider();
          clip = _assetProvider.LoadFallbackAudioClip(BuiltInFallbackDefs[i].fallbackResource);
        }

        _slots[i] = new RadioSlotView
        {
          SlotIndex = i,
          IsAddButton = false,
          IsDefault = true,
          IsEmpty = false,
          IsHidden = _manifest.hiddenDefaultIds.Contains(id),
          TrackId = id,
          TitleLocKey = locKey,
          Artist = artist,
          Clip = clip
        };
      }

      // 2. Initialize 3 custom track slots & (+) add button
      for (int i = DefaultTrackCount; i < DefaultTrackCount + MaxCustomSlots; i++)
      {
        _slots[i] = CreateEmptyCustomSlot(i);
      }

      _slots[AddSlotIndex] = new RadioSlotView
      {
        SlotIndex = AddSlotIndex,
        IsAddButton = true,
        IsDefault = false,
        IsEmpty = false,
        TrackId = string.Empty,
        TitleLocKey = LocKey.RadioAddSlot
      };

      // 3. Restore previously imported custom tracks from disk
      string savedActiveId = PlayerPrefs.GetString(PrefKeyActiveTrackId, "default_01");
      _activeTrackId = savedActiveId;
      _initialized = true;

      if (_host != null)
      {
        _host.StartCoroutine(RestoreCustomTracksAndStartMusicRoutine(savedActiveId));
      }
      else
      {
        StartInitialPlayback(savedActiveId);
      }
    }

    private static IEnumerator RestoreCustomTracksAndStartMusicRoutine(string savedActiveId)
    {
      for (int r = _manifest.customSlots.Count - 1; r >= 0; r--)
      {
        CustomSlotRecord rec = _manifest.customSlots[r];
        if (rec.slotIndex < DefaultTrackCount || rec.slotIndex >= DefaultTrackCount + MaxCustomSlots)
        {
          _manifest.customSlots.RemoveAt(r);
          continue;
        }

        string fullPath = Path.Combine(CustomStorageDirectory, rec.fileName);
        if (!File.Exists(fullPath))
        {
          _manifest.customSlots.RemoveAt(r);
          continue;
        }

        AudioType audioType = GetAudioTypeFromPath(fullPath);
        if (audioType == AudioType.UNKNOWN)
        {
          _manifest.customSlots.RemoveAt(r);
          continue;
        }

        AudioClip loadedClip = null;
        yield return LoadClipCoroutine(fullPath, audioType, c => loadedClip = c);

        if (loadedClip == null)
        {
          SafeDeleteFile(fullPath);
          _manifest.customSlots.RemoveAt(r);
          continue;
        }

        _ownedRuntimeClips.Add(loadedClip);
        _slots[rec.slotIndex] = new RadioSlotView
        {
          SlotIndex = rec.slotIndex,
          IsAddButton = false,
          IsDefault = false,
          IsEmpty = false,
          IsHidden = false,
          TrackId = rec.id,
          CustomTitle = rec.title,
          StoredFileName = rec.fileName,
          Clip = loadedClip
        };
      }

      CleanupOrphanCustomFiles();
      SaveManifest();
      StartInitialPlayback(savedActiveId);
      OnPlaylistChanged?.Invoke();
    }

    private static void StartInitialPlayback(string savedActiveId)
    {
      RadioSlotView chosen = FindSlotById(savedActiveId);
      if (chosen == null || chosen.IsEmpty || chosen.IsHidden || (chosen.Clip == null && FindFirstPlayableSlot() != null))
      {
        chosen = FindFirstPlayableSlot() ?? FindFirstVisibleSlot(excludeSlotIndex: -1) ?? _slots[0];
      }

      if (chosen != null && !chosen.IsEmpty)
      {
        _activeTrackId = chosen.TrackId;
        PlayerPrefs.SetString(PrefKeyActiveTrackId, _activeTrackId);
        PlayerPrefs.Save();
        AudioManager.PlayMusicImmediate(chosen.Clip);
      }

      OnActiveTrackChanged?.Invoke();
    }

    public static string GetTrackDisplayTitle(RadioSlotView slot)
    {
      if (slot == null) return string.Empty;
      if (slot.IsAddButton) return LocGet(LocKey.RadioAddSlot);
      if (slot.IsEmpty) return LocGet(LocKey.RadioEmptySlot);
      if (slot.IsDefault && !string.IsNullOrEmpty(slot.TitleLocKey)) return LocGet(slot.TitleLocKey);
      return string.IsNullOrEmpty(slot.CustomTitle) ? slot.TrackId : slot.CustomTitle;
    }

    public static bool SelectSlot(int slotIndex)
    {
      if (!_initialized || slotIndex < 0 || slotIndex >= AddSlotIndex) return false;
      RadioSlotView slot = _slots[slotIndex];
      if (slot.IsEmpty) return false;

      if (slot.IsHidden && slot.IsDefault)
      {
        SetDefaultHidden(slotIndex, false);
      }

      if (slot.Clip == null)
      {
        OnStatusMessage?.Invoke(LocGet(LocKey.RadioNoAudioFile), true);
        return false;
      }

      _activeTrackId = slot.TrackId;
      PlayerPrefs.SetString(PrefKeyActiveTrackId, _activeTrackId);
      PlayerPrefs.Save();

      AudioManager.CrossfadeMusic(slot.Clip, CrossfadeDuration);
      OnActiveTrackChanged?.Invoke();
      return true;
    }

    public static void ImportAudioFile(
      string sourcePath,
      int targetCustomSlotIndex,
      string customDisplayName,
      bool sourceIsStagingFile,
      Action<bool, string> onComplete)
    {
      if (_host == null)
      {
        onComplete?.Invoke(false, LocGet(LocKey.RadioErrInvalidAudio));
        return;
      }

      _host.StartCoroutine(ImportAudioRoutine(sourcePath, targetCustomSlotIndex, customDisplayName, sourceIsStagingFile, onComplete));
    }

    private static IEnumerator ImportAudioRoutine(
      string sourcePath,
      int targetCustomSlotIndex,
      string customDisplayName,
      bool sourceIsStagingFile,
      Action<bool, string> onComplete)
    {
      if (targetCustomSlotIndex < DefaultTrackCount || targetCustomSlotIndex >= DefaultTrackCount + MaxCustomSlots)
      {
        if (sourceIsStagingFile) SafeDeleteFile(sourcePath);
        string msg = LocGet(LocKey.RadioErrInvalidAudio);
        OnStatusMessage?.Invoke(msg, true);
        onComplete?.Invoke(false, msg);
        yield break;
      }

      if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
      {
        string msg = LocGet(LocKey.RadioErrInvalidAudio);
        OnStatusMessage?.Invoke(msg, true);
        onComplete?.Invoke(false, msg);
        yield break;
      }

      AudioType audioType = GetAudioTypeFromPath(sourcePath);
      if (audioType == AudioType.UNKNOWN)
      {
        if (sourceIsStagingFile) SafeDeleteFile(sourcePath);
        string msg = LocGet(LocKey.RadioErrUnsupportedFormat);
        OnStatusMessage?.Invoke(msg, true);
        onComplete?.Invoke(false, msg);
        yield break;
      }

      var fileInfo = new FileInfo(sourcePath);
      if (fileInfo.Length <= 0 || fileInfo.Length > MaxFileSizeBytes)
      {
        if (sourceIsStagingFile) SafeDeleteFile(sourcePath);
        int maxMb = Mathf.RoundToInt(MaxFileSizeBytes / (1024f * 1024f));
        string msg = LocFormat(LocKey.RadioErrTooLarge, maxMb);
        OnStatusMessage?.Invoke(msg, true);
        onComplete?.Invoke(false, msg);
        yield break;
      }

      Directory.CreateDirectory(CustomStorageDirectory);
      string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
      string trackId = $"custom_{targetCustomSlotIndex}_{DateTime.UtcNow.Ticks}";
      string destFileName = $"{trackId}{ext}";
      string destPath = Path.Combine(CustomStorageDirectory, destFileName);

      try
      {
        if (sourceIsStagingFile) File.Move(sourcePath, destPath);
        else File.Copy(sourcePath, destPath, overwrite: true);
      }
      catch (Exception)
      {
        if (sourceIsStagingFile) SafeDeleteFile(sourcePath);
        string msg = LocGet(LocKey.RadioErrInvalidAudio);
        OnStatusMessage?.Invoke(msg, true);
        onComplete?.Invoke(false, msg);
        yield break;
      }

      // Verify Unity decodes a valid AudioClip before accepting the file into the playlist
      AudioClip newClip = null;
      yield return LoadClipCoroutine(destPath, audioType, c => newClip = c);

      if (newClip == null || newClip.length <= 0.05f)
      {
        if (newClip != null) UnityEngine.Object.Destroy(newClip);
        SafeDeleteFile(destPath);
        string msg = LocGet(LocKey.RadioErrInvalidAudio);
        OnStatusMessage?.Invoke(msg, true);
        onComplete?.Invoke(false, msg);
        yield break;
      }

      _ownedRuntimeClips.Add(newClip);

      RadioSlotView oldSlot = _slots[targetCustomSlotIndex];
      bool wasReplacing = !oldSlot.IsEmpty;
      string oldStoredFile = oldSlot.StoredFileName;
      AudioClip oldClipToDispose = oldSlot.Clip;

      string cleanTitle = string.IsNullOrWhiteSpace(customDisplayName)
        ? Path.GetFileNameWithoutExtension(sourcePath)
        : customDisplayName.Trim();
      if (cleanTitle.Length > 36) cleanTitle = cleanTitle.Substring(0, 36).Trim();

      newClip.name = cleanTitle;

      _slots[targetCustomSlotIndex] = new RadioSlotView
      {
        SlotIndex = targetCustomSlotIndex,
        IsAddButton = false,
        IsDefault = false,
        IsEmpty = false,
        IsHidden = false,
        TrackId = trackId,
        CustomTitle = cleanTitle,
        StoredFileName = destFileName,
        Clip = newClip
      };

      UpsertCustomRecord(new CustomSlotRecord
      {
        slotIndex = targetCustomSlotIndex,
        id = trackId,
        title = cleanTitle,
        fileName = destFileName
      });
      SaveManifest();

      // Delete old stored file if overwriting an existing custom slot
      if (!string.IsNullOrEmpty(oldStoredFile) && oldStoredFile != destFileName)
      {
        SafeDeleteFile(Path.Combine(CustomStorageDirectory, oldStoredFile));
      }

      // Auto-select & crossfade immediately into the newly imported track
      _activeTrackId = trackId;
      PlayerPrefs.SetString(PrefKeyActiveTrackId, _activeTrackId);
      PlayerPrefs.Save();

      AudioManager.CrossfadeMusic(newClip, CrossfadeDuration, () =>
      {
        if (oldClipToDispose != null && AudioManager.CurrentMusicClip != oldClipToDispose)
        {
          _ownedRuntimeClips.Remove(oldClipToDispose);
          UnityEngine.Object.Destroy(oldClipToDispose);
        }
      });

      string okMsg = LocFormat(wasReplacing ? LocKey.RadioMsgReplaced : LocKey.RadioMsgAdded, cleanTitle);
      OnPlaylistChanged?.Invoke();
      OnActiveTrackChanged?.Invoke();
      OnStatusMessage?.Invoke(okMsg, false);
      onComplete?.Invoke(true, okMsg);
    }

    public static bool RenameCustomTrack(int slotIndex, string newName)
    {
      if (slotIndex < DefaultTrackCount || slotIndex >= DefaultTrackCount + MaxCustomSlots) return false;
      RadioSlotView slot = _slots[slotIndex];
      if (slot.IsEmpty || string.IsNullOrWhiteSpace(newName)) return false;

      string trimmed = newName.Trim();
      if (trimmed.Length > 36) trimmed = trimmed.Substring(0, 36).Trim();
      slot.CustomTitle = trimmed;

      for (int i = 0; i < _manifest.customSlots.Count; i++)
      {
        if (_manifest.customSlots[i].slotIndex == slotIndex)
        {
          _manifest.customSlots[i].title = trimmed;
          break;
        }
      }
      SaveManifest();

      OnPlaylistChanged?.Invoke();
      if (slot.TrackId == _activeTrackId) OnActiveTrackChanged?.Invoke();
      OnStatusMessage?.Invoke(LocFormat(LocKey.RadioMsgRenamed, trimmed), false);
      return true;
    }

    public static bool DeleteCustomTrack(int slotIndex)
    {
      if (slotIndex < DefaultTrackCount || slotIndex >= DefaultTrackCount + MaxCustomSlots) return false;
      RadioSlotView slot = _slots[slotIndex];
      if (slot.IsEmpty) return false;

      string removedTitle = GetTrackDisplayTitle(slot);
      bool wasActive = slot.TrackId == _activeTrackId;
      string storedFile = slot.StoredFileName;
      AudioClip oldClip = slot.Clip;

      _slots[slotIndex] = CreateEmptyCustomSlot(slotIndex);

      for (int i = _manifest.customSlots.Count - 1; i >= 0; i--)
      {
        if (_manifest.customSlots[i].slotIndex == slotIndex)
        {
          _manifest.customSlots.RemoveAt(i);
        }
      }
      SaveManifest();

      if (!string.IsNullOrEmpty(storedFile))
      {
        SafeDeleteFile(Path.Combine(CustomStorageDirectory, storedFile));
      }

      if (wasActive)
      {
        RadioSlotView next = FindNextAvailableSlot(slotIndex);
        if (next != null)
        {
          _activeTrackId = next.TrackId;
          PlayerPrefs.SetString(PrefKeyActiveTrackId, _activeTrackId);
          PlayerPrefs.Save();

          AudioManager.CrossfadeMusic(next.Clip, CrossfadeDuration, () => DisposeRuntimeClip(oldClip));
        }
        else
        {
          AudioManager.StopMusic();
          DisposeRuntimeClip(oldClip);
        }
        OnActiveTrackChanged?.Invoke();
      }
      else
      {
        DisposeRuntimeClip(oldClip);
      }

      OnPlaylistChanged?.Invoke();
      OnStatusMessage?.Invoke(LocFormat(LocKey.RadioMsgDeleted, removedTitle), false);
      return true;
    }

    public static bool ToggleDefaultHidden(int slotIndex)
    {
      if (slotIndex < 0 || slotIndex >= DefaultTrackCount) return false;
      return SetDefaultHidden(slotIndex, !_slots[slotIndex].IsHidden);
    }

    private static bool SetDefaultHidden(int slotIndex, bool hide)
    {
      RadioSlotView slot = _slots[slotIndex];
      if (!slot.IsDefault || slot.IsHidden == hide) return false;

      if (hide && CountVisibleSlots() <= 1)
      {
        OnStatusMessage?.Invoke(LocGet(LocKey.RadioCannotHideLast), true);
        return false;
      }

      slot.IsHidden = hide;
      if (hide)
      {
        if (!_manifest.hiddenDefaultIds.Contains(slot.TrackId))
          _manifest.hiddenDefaultIds.Add(slot.TrackId);
      }
      else
      {
        _manifest.hiddenDefaultIds.Remove(slot.TrackId);
      }
      SaveManifest();

      if (hide && slot.TrackId == _activeTrackId)
      {
        RadioSlotView next = FindNextAvailableSlot(slotIndex);
        if (next != null)
        {
          _activeTrackId = next.TrackId;
          PlayerPrefs.SetString(PrefKeyActiveTrackId, _activeTrackId);
          PlayerPrefs.Save();
          AudioManager.CrossfadeMusic(next.Clip, CrossfadeDuration);
          OnActiveTrackChanged?.Invoke();
        }
      }

      OnPlaylistChanged?.Invoke();
      return true;
    }

    public static string SanitizeDefaultTitle(string rawPathOrName)
    {
      string stem = Path.GetFileNameWithoutExtension(rawPathOrName ?? string.Empty).Replace('_', ' ').Trim();
      if (stem.Length > 36) stem = stem.Substring(0, 36).Trim();
      return string.IsNullOrEmpty(stem) ? "Custom Track" : stem;
    }

    public static AudioType GetAudioTypeFromPath(string path)
    {
      string ext = Path.GetExtension(path ?? string.Empty).ToLowerInvariant();
      switch (ext)
      {
        case ".mp3": return AudioType.MPEG;
        case ".ogg": return AudioType.OGGVORBIS;
        case ".wav": return AudioType.WAV;
        default: return AudioType.UNKNOWN;
      }
    }

    private static IEnumerator LoadClipCoroutine(string filePath, AudioType audioType, Action<AudioClip> onLoaded)
    {
      string uri = new Uri(filePath).AbsoluteUri;
      using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(uri, audioType))
      {
        yield return req.SendWebRequest();
        if (req.result != UnityWebRequest.Result.Success)
        {
          onLoaded?.Invoke(null);
          yield break;
        }

        AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
        if (clip == null || (clip.loadState != AudioDataLoadState.Loaded && clip.length <= 0f) || clip.samples <= 0)
        {
          if (clip != null) UnityEngine.Object.Destroy(clip);
          onLoaded?.Invoke(null);
          yield break;
        }
        onLoaded?.Invoke(clip);
      }
    }

    private static void DisposeRuntimeClip(AudioClip clip)
    {
      if (clip == null) return;
      _ownedRuntimeClips.Remove(clip);
      UnityEngine.Object.Destroy(clip);
    }

    private static void UpsertCustomRecord(CustomSlotRecord record)
    {
      for (int i = 0; i < _manifest.customSlots.Count; i++)
      {
        if (_manifest.customSlots[i].slotIndex == record.slotIndex)
        {
          _manifest.customSlots[i] = record;
          return;
        }
      }
      _manifest.customSlots.Add(record);
    }

    private static void LoadManifest()
    {
      string path = Path.Combine(Application.persistentDataPath, ManifestFileName);
      if (File.Exists(path))
      {
        try
        {
          string json = File.ReadAllText(path);
          RadioManifest parsed = JsonUtility.FromJson<RadioManifest>(json);
          if (parsed != null)
          {
            parsed.customSlots ??= new List<CustomSlotRecord>();
            parsed.hiddenDefaultIds ??= new List<string>();
            _manifest = parsed;
            return;
          }
        }
        catch (Exception)
        {
          // Corrupted manifest -> reset cleanly to default
        }
      }
      _manifest = new RadioManifest();
    }

    private static void SaveManifest()
    {
      if (_manifest == null) _manifest = new RadioManifest();
      string path = Path.Combine(Application.persistentDataPath, ManifestFileName);
      try
      {
        Directory.CreateDirectory(Application.persistentDataPath);
        File.WriteAllText(path, JsonUtility.ToJson(_manifest, true));
      }
      catch (Exception)
      {
        // Ignore disk write failures if storage is full
      }
    }

    private static void CleanupOrphanCustomFiles()
    {
      if (!Directory.Exists(CustomStorageDirectory)) return;
      var activeFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      for (int i = 0; i < _manifest.customSlots.Count; i++)
      {
        if (!string.IsNullOrEmpty(_manifest.customSlots[i].fileName))
          activeFiles.Add(_manifest.customSlots[i].fileName);
      }

      string[] files = Directory.GetFiles(CustomStorageDirectory);
      for (int i = 0; i < files.Length; i++)
      {
        string fn = Path.GetFileName(files[i]);
        if (!activeFiles.Contains(fn))
        {
          SafeDeleteFile(files[i]);
        }
      }
    }

    private static void SafeDeleteFile(string path)
    {
      try
      {
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
          File.Delete(path);
      }
      catch (Exception)
      {
        // Ignore deletion errors on OS-locked files
      }
    }

    private static int CountVisibleSlots()
    {
      int count = 0;
      for (int i = 0; i < AddSlotIndex; i++)
      {
        if (!_slots[i].IsEmpty && !_slots[i].IsHidden) count++;
      }
      return count;
    }

    private static RadioSlotView FindSlotById(string id)
    {
      if (string.IsNullOrEmpty(id)) return null;
      for (int i = 0; i < AddSlotIndex; i++)
      {
        if (!_slots[i].IsEmpty && _slots[i].TrackId == id) return _slots[i];
      }
      return null;
    }

    private static RadioSlotView FindFirstPlayableSlot(int excludeIndex = -1)
    {
      for (int i = 0; i < AddSlotIndex; i++)
      {
        if (i == excludeIndex) continue;
        if (!_slots[i].IsEmpty && !_slots[i].IsHidden && _slots[i].Clip != null)
          return _slots[i];
      }
      return null;
    }

    private static RadioSlotView FindFirstVisibleSlot(int excludeSlotIndex)
    {
      for (int i = 0; i < AddSlotIndex; i++)
      {
        if (i == excludeSlotIndex) continue;
        if (!_slots[i].IsEmpty && !_slots[i].IsHidden)
          return _slots[i];
      }
      return null;
    }

    private static RadioSlotView FindNextAvailableSlot(int fromIndex)
    {
      // Prefer next playable slot with a decoded clip, otherwise fallback to any visible slot
      for (int offset = 1; offset < AddSlotIndex; offset++)
      {
        int idx = (fromIndex + offset) % AddSlotIndex;
        if (!_slots[idx].IsEmpty && !_slots[idx].IsHidden && _slots[idx].Clip != null)
          return _slots[idx];
      }
      for (int offset = 1; offset < AddSlotIndex; offset++)
      {
        int idx = (fromIndex + offset) % AddSlotIndex;
        if (!_slots[idx].IsEmpty && !_slots[idx].IsHidden)
          return _slots[idx];
      }
      return null;
    }

    private static RadioSlotView CreateEmptyCustomSlot(int slotIndex)
    {
      return new RadioSlotView
      {
        SlotIndex = slotIndex,
        IsAddButton = false,
        IsDefault = false,
        IsEmpty = true,
        IsHidden = false,
        TrackId = string.Empty,
        TitleLocKey = LocKey.RadioEmptySlot
      };
    }

    private static void EnsureSlotArray()
    {
      if (_slots[0] != null) return;
      for (int i = 0; i < WheelSlotCount; i++)
      {
        _slots[i] = i == AddSlotIndex
          ? new RadioSlotView { SlotIndex = i, IsAddButton = true, TitleLocKey = LocKey.RadioAddSlot }
          : CreateEmptyCustomSlot(i);
      }
    }
  }
}
