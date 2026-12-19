using System.IO;
using GheGame.Game.Audio;
using GheGame.Game.Localization;
using UnityEditor;
using UnityEngine;

namespace GheGame.Editor
{
  /// <summary>
  /// Automatically configures AudioImporter settings for Assets/Audio/Music (Streaming) and Assets/Audio/SFX (Preload),
  /// and syncs all clips into Assets/_Game/Resources/AudioLibrary.asset.
  /// </summary>
  public sealed class AudioAssetSetupEditor : AssetPostprocessor
  {
    private const string MusicFolder = "Assets/Audio/Music";
    private const string SfxFolder = "Assets/Audio/SFX";
    private const string RadioSpritesFolder = "Assets/_Game/Art/Sprites/UI/Radio";
    private const string LibraryAssetPath = "Assets/_Game/Resources/AudioLibrary.asset";

    private static readonly (string id, string locKey, string artist, string[] fileStems)[] DefaultMusicDefs =
    {
      ("default_01", LocKey.RadioTrack1, "Kevin MacLeod", new[] { "bgm_mekong_morning", "Senbazuru" }),
      ("default_02", LocKey.RadioTrack2, "Kevin MacLeod", new[] { "bgm_river_breeze", "Eastern Thought" }),
      ("default_03", LocKey.RadioTrack3, "Kevin MacLeod", new[] { "bgm_sunny_market", "Carefree" }),
      ("default_04", LocKey.RadioTrack4, "Kevin MacLeod", new[] { "bgm_sunset_chill", "Bossa Antigua" })
    };

    [InitializeOnLoadMethod]
    private static void AutoSyncOnEditorLoad()
    {
      NativeAudioFilePicker.EditorPickerOverride = () =>
      {
        string savedCwd = System.Environment.CurrentDirectory;
        try
        {
          return EditorUtility.OpenFilePanelWithFilters(
            "Select Music Track (.mp3, .ogg, .wav)",
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyMusic),
            new[] { "Audio Files", "mp3,ogg,wav" });
        }
        finally
        {
          try { System.Environment.CurrentDirectory = savedCwd; } catch (System.Exception) { }
        }
      };

      EditorApplication.delayCall += SyncIfLibraryMissingOrIncomplete;
    }

    private static void SyncIfLibraryMissingOrIncomplete()
    {
      AudioLibrary lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryAssetPath);
      if (lib == null)
      {
        SyncAudioLibrary(verbose: false);
        return;
      }

      bool needsSync = lib.defaultTracks == null || lib.defaultTracks.Length != DefaultMusicDefs.Length;
      if (!needsSync)
      {
        for (int i = 0; i < lib.defaultTracks.Length; i++)
        {
          if (lib.defaultTracks[i].clip == null) { needsSync = true; break; }
        }
      }
      if (!needsSync &&
          (lib.sfxClick == null || lib.sfxPlace == null || lib.sfxErase == null || lib.sfxBudgetEmpty == null ||
           lib.sfxAnchorDrop == null || lib.sfxDock == null || lib.sfxVictory == null || lib.sfxFail == null ||
           lib.sfxCloudWhoosh == null || lib.sfxCurrent == null || lib.sfxHyacinth == null ||
           lib.sfxBell == null || lib.sfxGate == null || lib.sfxCulvert == null || lib.sfxCoin == null))
      {
        needsSync = true;
      }

      if (needsSync)
      {
        SyncAudioLibrary(verbose: false);
      }
    }

    private void OnPreprocessAudio()
    {
      string normalized = assetPath.Replace('\\', '/');
      if (normalized.StartsWith(MusicFolder + "/"))
      {
        ConfigureMusicImporter((AudioImporter)assetImporter);
      }
      else if (normalized.StartsWith(SfxFolder + "/"))
      {
        ConfigureSfxImporter((AudioImporter)assetImporter, Path.GetFileNameWithoutExtension(normalized));
      }
    }

    private void OnPreprocessTexture()
    {
      string normalized = assetPath.Replace('\\', '/');
      if (!normalized.StartsWith(RadioSpritesFolder + "/")) return;

      var importer = (TextureImporter)assetImporter;
      importer.textureType = TextureImporterType.Sprite;
      importer.spriteImportMode = SpriteImportMode.Single;
      importer.mipmapEnabled = false;
      importer.filterMode = FilterMode.Bilinear;
      importer.wrapMode = TextureWrapMode.Clamp;
      importer.alphaIsTransparency = true;
      if (normalized.EndsWith("/radio_wheel_bg.png", System.StringComparison.OrdinalIgnoreCase))
      {
        importer.isReadable = false;
      }
      else if (normalized.EndsWith("/radio_pill_white.png", System.StringComparison.OrdinalIgnoreCase))
      {
        importer.spriteBorder = new Vector4(32f, 0f, 32f, 0f);
      }
    }

    private static void OnPostprocessAllAssets(
      string[] importedAssets,
      string[] deletedAssets,
      string[] movedAssets,
      string[] movedFromAssetPaths)
    {
      if (TouchesAudioFolders(importedAssets) ||
          TouchesAudioFolders(deletedAssets) ||
          TouchesAudioFolders(movedAssets) ||
          TouchesAudioFolders(movedFromAssetPaths))
      {
        EditorApplication.delayCall += SyncAudioLibrarySilent;
      }
    }

    private static bool TouchesAudioFolders(string[] paths)
    {
      if (paths == null) return false;
      for (int i = 0; i < paths.Length; i++)
      {
        string p = paths[i].Replace('\\', '/');
        if (p.StartsWith(MusicFolder + "/") || p.StartsWith(SfxFolder + "/"))
          return true;
      }
      return false;
    }

    private static void ConfigureMusicImporter(AudioImporter importer)
    {
      importer.forceToMono = false;
      importer.loadInBackground = true;
      importer.ambisonic = false;

      AudioImporterSampleSettings defSettings = importer.defaultSampleSettings;
      defSettings.loadType = AudioClipLoadType.Streaming;
      defSettings.compressionFormat = AudioCompressionFormat.Vorbis;
      defSettings.quality = 0.65f;
      defSettings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
      defSettings.preloadAudioData = false;
      importer.defaultSampleSettings = defSettings;

      AudioImporterSampleSettings androidSettings = defSettings;
      androidSettings.quality = 0.60f;
      importer.SetOverrideSampleSettings("Android", androidSettings);
    }

    private static void ConfigureSfxImporter(AudioImporter importer, string stem)
    {
      string lower = (stem ?? string.Empty).ToLowerInvariant();
      bool longStinger = lower == "sfx_victory" || lower == "sfx_anchor" || lower == "sfx_cloud" || lower == "sfx_coin" || lower.Contains("swoosh");

      importer.forceToMono = true;
      importer.loadInBackground = false;
      importer.ambisonic = false;

      AudioImporterSampleSettings defSettings = importer.defaultSampleSettings;
      defSettings.loadType = longStinger ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
      defSettings.compressionFormat = AudioCompressionFormat.Vorbis;
      defSettings.quality = 0.75f;
      defSettings.sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate;
      defSettings.preloadAudioData = true;
      importer.defaultSampleSettings = defSettings;

      importer.SetOverrideSampleSettings("Android", defSettings);
    }

    public static void SyncAudioLibraryMenu()
    {
      SyncAudioLibrary(verbose: true);
    }

    public static void ReimportAllAudioMenu()
    {
      ReimportFolder(MusicFolder);
      ReimportFolder(SfxFolder);
      SyncAudioLibrary(verbose: true);
    }

    private static void ReimportFolder(string folder)
    {
      if (!AssetDatabase.IsValidFolder(folder)) return;
      string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { folder });
      for (int i = 0; i < guids.Length; i++)
      {
        string path = AssetDatabase.GUIDToAssetPath(guids[i]);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
      }
    }

    private static void SyncAudioLibrarySilent()
    {
      SyncAudioLibrary(verbose: false);
    }

    public static void SyncAudioLibrary(bool verbose)
    {
      AudioLibrary lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryAssetPath);
      if (lib == null)
      {
        EnsureResourcesFolder();
        lib = ScriptableObject.CreateInstance<AudioLibrary>();
        AssetDatabase.CreateAsset(lib, LibraryAssetPath);
      }

      if (lib.defaultTracks == null || lib.defaultTracks.Length != DefaultMusicDefs.Length)
      {
        lib.defaultTracks = new AudioLibrary.DefaultMusicTrack[DefaultMusicDefs.Length];
      }

      int linkedMusic = 0;
      for (int i = 0; i < DefaultMusicDefs.Length; i++)
      {
        var def = DefaultMusicDefs[i];
        AudioClip clip = FindClipByStem(MusicFolder, def.fileStems);
        if (clip != null) linkedMusic++;

        lib.defaultTracks[i] = new AudioLibrary.DefaultMusicTrack
        {
          id = def.id,
          titleLocKey = def.locKey,
          artist = def.artist,
          clip = clip
        };
      }

      var missingSfx = new System.Collections.Generic.List<string>();
      int linkedSfx = 0;

      AudioClip ResolveSfx(string label, params string[] stems)
      {
        AudioClip c = FindClipByStem(SfxFolder, stems);
        if (c != null) linkedSfx++;
        else missingSfx.Add(label);
        return c;
      }

      lib.sfxClick = ResolveSfx("sfx_click", "sfx_click", "click_002");
      lib.sfxPlace = ResolveSfx("sfx_place", "sfx_place", "Water Drop Sound");
      lib.sfxErase = ResolveSfx("sfx_erase", "sfx_erase", "drop_002");
      lib.sfxBudgetEmpty = ResolveSfx("sfx_empty", "sfx_empty", "error_004");
      lib.sfxAnchorDrop = ResolveSfx("sfx_anchor", "sfx_anchor", "Big Water Splash");
      lib.sfxDock = ResolveSfx("sfx_dock", "sfx_dock", "confirmation_002");
      lib.sfxVictory = ResolveSfx("sfx_victory", "sfx_victory", "Game SFX - Victory Sound");
      lib.sfxFail = ResolveSfx("sfx_fail", "sfx_fail", "Wrong Answer Buzzer");
      lib.sfxCloudWhoosh = ResolveSfx("sfx_cloud", "sfx_cloud", "cloud", "wind", "breeze", "whoosh", "swoosh", "575836", "open_003", "scroll_003");
      lib.sfxCurrent = ResolveSfx("sfx_current", "sfx_current");
      lib.sfxHyacinth = ResolveSfx("sfx_hyacinth", "sfx_hyacinth");
      lib.sfxBell = ResolveSfx("sfx_bell", "sfx_bell");
      lib.sfxGate = ResolveSfx("sfx_gate", "sfx_gate");
      lib.sfxCulvert = ResolveSfx("sfx_culvert", "sfx_culvert");
      lib.sfxCoin = ResolveSfx("sfx_coin", "sfx_coin", "handleCoins", "handleCoins2", "coin", "chipsStack");

      EditorUtility.SetDirty(lib);
      AssetDatabase.SaveAssets();

      if (verbose)
      {
        Debug.Log($"[AudioAssetSetupEditor] Synced AudioLibrary (Music: {linkedMusic}/4, SFX: {linkedSfx}/15).");
        if (missingSfx.Count > 0)
        {
          Debug.LogWarning($"[AudioAssetSetupEditor] Missing SFX in {SfxFolder}: {string.Join(", ", missingSfx)}");
        }
      }
    }

    private static AudioClip FindClipByStem(string folder, params string[] candidateStems)
    {
      if (!AssetDatabase.IsValidFolder(folder) || candidateStems == null || candidateStems.Length == 0)
        return null;

      string[] exts = { ".mp3", ".ogg", ".wav", ".aiff" };
      for (int c = 0; c < candidateStems.Length; c++)
      {
        string stem = candidateStems[c];
        for (int i = 0; i < exts.Length; i++)
        {
          string path = $"{folder}/{stem}{exts[i]}";
          AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
          if (clip != null) return clip;
        }
      }

      string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { folder });
      for (int c = 0; c < candidateStems.Length; c++)
      {
        string target = candidateStems[c];
        for (int i = 0; i < guids.Length; i++)
        {
          string path = AssetDatabase.GUIDToAssetPath(guids[i]);
          string fileStem = Path.GetFileNameWithoutExtension(path);
          if (string.Equals(fileStem, target, System.StringComparison.OrdinalIgnoreCase))
          {
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
          }
        }
      }

      for (int c = 0; c < candidateStems.Length; c++)
      {
        string target = candidateStems[c];
        for (int i = 0; i < guids.Length; i++)
        {
          string path = AssetDatabase.GUIDToAssetPath(guids[i]);
          string fileStem = Path.GetFileNameWithoutExtension(path);
          if (fileStem.IndexOf(target, System.StringComparison.OrdinalIgnoreCase) >= 0)
          {
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
          }
        }
      }

      return null;
    }

    private static void EnsureResourcesFolder()
    {
      if (!AssetDatabase.IsValidFolder("Assets/_Game/Resources"))
      {
        AssetDatabase.CreateFolder("Assets/_Game", "Resources");
      }
    }
  }
}
