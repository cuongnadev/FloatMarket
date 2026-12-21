using System;

namespace GheGame.Contracts.Audio
{
  /// <summary>Audio playback and volume control contract implemented by Features.Audio.</summary>
  public interface IAudioService
  {
    float BgmVolume { get; }
    float SfxVolume { get; }
    bool IsMuted { get; }
    bool IsMusicPaused { get; }
    bool IsMusicPlaying { get; }
    bool IsCoinClipLongStinger { get; }

    event Action<float> OnBgmVolumeChanged;
    event Action OnPlaybackStateChanged;

    void SetBgmVolume(float volume);
    void SetSfxVolume(float volume);
    void SetMusicDucked(bool ducked);
    void SetMusicPaused(bool paused);
    void PlayButtonClick();
    void PlayPlace();
    void PlayPlace(int comboStep);
    void PlayErase();
    void PlayErase(int retractStep);
    void PlayBudgetEmpty();
    void PlayAnchorDrop();
    void PlayDock();
    void PlayVictory();
    void PlayFail();
    void PlayCloudWhoosh();
    void PlayCurrent(bool isFastForward = false);
    void PlayHyacinth(bool isFastForward = false);
    void PlayBell(bool isFastForward = false);
    void PlayGate(bool opened, bool isFastForward = false);
    void PlayCulvert(bool isFastForward = false);
    void PlayCoin(int stepIndex = 0);
    void PlayCoinReward(float volumeScale = 1f);
    void PlayCoinTick(int stepIndex, int totalSteps, float volumeScale = 1f);
  }

  /// <summary>Snapshot metadata for a single Radio Wheel slot (Unity-free DTO).</summary>
  public sealed class RadioSlotInfo
  {
    public int SlotIndex { get; set; }
    public bool IsAddButton { get; set; }
    public bool IsDefault { get; set; }
    public bool IsEmpty { get; set; }
    public bool IsHidden { get; set; }
    public string TrackId { get; set; }
    public string TitleLocKey { get; set; }
    public string CustomTitle { get; set; }
    public string Artist { get; set; }
    public string StoredFileName { get; set; }
  }

  /// <summary>Radio playlist contract implemented by Features.Audio.</summary>
  public interface IRadioService
  {
    string ActiveTrackId { get; }
    int FreeCustomSlotIndex { get; }

    event Action OnPlaylistChanged;
    event Action OnActiveTrackChanged;
    event Action<string, bool> OnStatusMessage;

    void SelectSlot(int slotIndex);
    void TogglePlayPause();
    void NextTrack();
    void PreviousTrack();
  }
}
