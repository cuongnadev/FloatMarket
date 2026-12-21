using System;
using GheGame.Contracts.Audio;

namespace GheGame.Game.Audio
{
  /// <summary>DI-friendly adapter exposing AudioManager through IAudioService.</summary>
  public sealed class AudioServiceAdapter : IAudioService
  {
    public float BgmVolume => AudioManager.BgmVolume;
    public float SfxVolume => AudioManager.SfxVolume;
    public bool IsMuted => AudioManager.IsMuted;
    public bool IsMusicPaused => AudioManager.IsMusicPaused;
    public bool IsMusicPlaying => AudioManager.IsMusicPlaying;
    public bool IsCoinClipLongStinger => AudioManager.IsCoinClipLongStinger;

    public event Action<float> OnBgmVolumeChanged
    {
      add => AudioManager.OnBgmVolumeChanged += value;
      remove => AudioManager.OnBgmVolumeChanged -= value;
    }

    public event Action OnPlaybackStateChanged
    {
      add => AudioManager.OnPlaybackStateChanged += value;
      remove => AudioManager.OnPlaybackStateChanged -= value;
    }

    public void SetBgmVolume(float volume) => AudioManager.SetBgmVolume(volume);
    public void SetSfxVolume(float volume) => AudioManager.SetSfxVolume(volume);
    public void SetMusicDucked(bool ducked) => AudioManager.SetMusicDucked(ducked);
    public void SetMusicPaused(bool paused) => AudioManager.SetMusicPaused(paused);
    public void PlayButtonClick() => AudioManager.PlayButtonClick();
    public void PlayPlace() => AudioManager.PlayPlaceTrack();
    public void PlayPlace(int comboStep) => AudioManager.PlayPlaceTrack(comboStep);
    public void PlayErase() => AudioManager.PlayEraseTrack();
    public void PlayErase(int retractStep) => AudioManager.PlayEraseTrack(retractStep);
    public void PlayBudgetEmpty() => AudioManager.PlayBudgetEmpty();
    public void PlayAnchorDrop() => AudioManager.PlayDropAnchor();
    public void PlayDock() => AudioManager.PlayDockSuccess();
    public void PlayVictory() => AudioManager.PlayVictory();
    public void PlayFail() => AudioManager.PlayFail();
    public void PlayCloudWhoosh() => AudioManager.PlayCloudWhoosh();
    public void PlayCurrent(bool isFastForward = false) => AudioManager.PlayCurrentBoost(isFastForward);
    public void PlayHyacinth(bool isFastForward = false) => AudioManager.PlayHyacinthClear(isFastForward);
    public void PlayBell(bool isFastForward = false) => AudioManager.PlayBellRing(isFastForward);
    public void PlayGate(bool opened, bool isFastForward = false) => AudioManager.PlayGateToggle(opened, isFastForward);
    public void PlayCulvert(bool isFastForward = false) => AudioManager.PlayCulvertEnter(isFastForward);
    public void PlayCoin(int stepIndex = 0) => AudioManager.PlayCoinReward(stepIndex > 0 ? 0.72f : 1f);
    public void PlayCoinReward(float volumeScale = 1f) => AudioManager.PlayCoinReward(volumeScale);
    public void PlayCoinTick(int stepIndex, int totalSteps, float volumeScale = 1f) => AudioManager.PlayCoinTick(stepIndex, totalSteps, volumeScale);
  }

  /// <summary>DI-friendly adapter exposing RadioService through IRadioService.</summary>
  public sealed class RadioServiceAdapter : IRadioService
  {
    public string ActiveTrackId => RadioService.ActiveTrackId;
    public int FreeCustomSlotIndex => RadioService.FreeCustomSlotIndex;

    public event Action OnPlaylistChanged
    {
      add => RadioService.OnPlaylistChanged += value;
      remove => RadioService.OnPlaylistChanged -= value;
    }

    public event Action OnActiveTrackChanged
    {
      add => RadioService.OnActiveTrackChanged += value;
      remove => RadioService.OnActiveTrackChanged -= value;
    }

    public event Action<string, bool> OnStatusMessage
    {
      add => RadioService.OnStatusMessage += value;
      remove => RadioService.OnStatusMessage -= value;
    }

    public void SelectSlot(int slotIndex) => RadioService.SelectSlot(slotIndex);
    public void TogglePlayPause() => AudioManager.SetMusicPaused(!AudioManager.IsMusicPaused);
    public void NextTrack()
    {
      int cur = 0;
      for (int i = 0; i < RadioService.AddSlotIndex; i++)
      {
        if (!RadioService.Slots[i].IsEmpty && RadioService.Slots[i].TrackId == RadioService.ActiveTrackId)
        {
          cur = i;
          break;
        }
      }
      for (int offset = 1; offset <= RadioService.AddSlotIndex; offset++)
      {
        int next = (cur + offset) % RadioService.AddSlotIndex;
        if (!RadioService.Slots[next].IsEmpty && !RadioService.Slots[next].IsHidden)
        {
          RadioService.SelectSlot(next);
          return;
        }
      }
    }

    public void PreviousTrack()
    {
      int cur = 0;
      for (int i = 0; i < RadioService.AddSlotIndex; i++)
      {
        if (!RadioService.Slots[i].IsEmpty && RadioService.Slots[i].TrackId == RadioService.ActiveTrackId)
        {
          cur = i;
          break;
        }
      }
      for (int offset = 1; offset <= RadioService.AddSlotIndex; offset++)
      {
        int prev = (cur - offset + RadioService.AddSlotIndex) % RadioService.AddSlotIndex;
        if (!RadioService.Slots[prev].IsEmpty && !RadioService.Slots[prev].IsHidden)
        {
          RadioService.SelectSlot(prev);
          return;
        }
      }
    }
  }
}
