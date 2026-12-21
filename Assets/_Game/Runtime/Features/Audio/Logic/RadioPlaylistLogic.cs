using System;
using System.Collections.Generic;

namespace GheGame.Game.Audio
{
  [Serializable]
  public sealed class RadioCustomSlotRecord
  {
    public int slotIndex;
    public string id;
    public string title;
    public string fileName;
  }

  [Serializable]
  public sealed class RadioManifestData
  {
    public List<RadioCustomSlotRecord> customSlots = new List<RadioCustomSlotRecord>();
    public List<string> hiddenDefaultIds = new List<string>();
  }

  /// <summary>
  /// Pure C# playlist state logic for the 8-slot Radio Wheel (4 default, 3 custom, 1 add).
  /// Decoupled from UnityEngine and PlayerPrefs so it can be unit-tested in EditMode.
  /// </summary>
  public sealed class RadioPlaylistLogic
  {
    public const int WheelSlotCount = 8;
    public const int DefaultTrackCount = 4;
    public const int MaxCustomSlots = 3;
    public const int AddSlotIndex = 7;

    private readonly RadioManifestData _manifest;
    private readonly string[] _slotIds = new string[WheelSlotCount];
    private readonly bool[] _slotOccupied = new bool[WheelSlotCount];

    public string ActiveTrackId { get; private set; } = "default_01";
    public RadioManifestData Manifest => _manifest;

    public RadioPlaylistLogic(RadioManifestData manifest = null)
    {
      _manifest = manifest ?? new RadioManifestData();
      _manifest.customSlots ??= new List<RadioCustomSlotRecord>();
      _manifest.hiddenDefaultIds ??= new List<string>();
    }

    public void SetSlotTrack(int slotIndex, string trackId, bool occupied)
    {
      if (slotIndex < 0 || slotIndex >= AddSlotIndex) return;
      _slotIds[slotIndex] = trackId ?? string.Empty;
      _slotOccupied[slotIndex] = occupied;
    }

    public int GetFreeCustomSlotIndex()
    {
      for (int i = DefaultTrackCount; i < DefaultTrackCount + MaxCustomSlots; i++)
      {
        if (!_slotOccupied[i]) return i;
      }
      return -1;
    }

    public bool IsDefaultHidden(string trackId)
    {
      return !string.IsNullOrEmpty(trackId) && _manifest.hiddenDefaultIds.Contains(trackId);
    }

    public void SetDefaultHidden(string trackId, bool hidden)
    {
      if (string.IsNullOrEmpty(trackId)) return;
      if (hidden)
      {
        if (!_manifest.hiddenDefaultIds.Contains(trackId))
        {
          _manifest.hiddenDefaultIds.Add(trackId);
        }
      }
      else
      {
        _manifest.hiddenDefaultIds.Remove(trackId);
      }
    }

    public void SelectActiveTrack(string trackId)
    {
      if (!string.IsNullOrEmpty(trackId))
      {
        ActiveTrackId = trackId;
      }
    }

    public string ResolveNextPlayableTrackId(string preferredTrackId)
    {
      if (!string.IsNullOrEmpty(preferredTrackId))
      {
        for (int i = 0; i < AddSlotIndex; i++)
        {
          if (_slotOccupied[i] && string.Equals(_slotIds[i], preferredTrackId, StringComparison.Ordinal))
          {
            return preferredTrackId;
          }
        }
      }

      for (int i = 0; i < AddSlotIndex; i++)
      {
        if (_slotOccupied[i] && !IsDefaultHidden(_slotIds[i]))
        {
          return _slotIds[i];
        }
      }

      return _slotIds[0] ?? "default_01";
    }

    public static bool IsSupportedAudioExtension(string extension)
    {
      if (string.IsNullOrEmpty(extension)) return false;
      string ext = extension.ToLowerInvariant();
      return ext == ".mp3" || ext == ".ogg" || ext == ".wav";
    }

    public static bool IsValidCustomSlotIndex(int slotIndex)
    {
      return slotIndex >= DefaultTrackCount && slotIndex < DefaultTrackCount + MaxCustomSlots;
    }
  }
}
