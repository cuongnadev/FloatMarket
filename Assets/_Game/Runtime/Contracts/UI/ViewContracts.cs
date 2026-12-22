#if UNITY_5_3_OR_NEWER
using System;
using TMPro;
using UnityEngine;

namespace GheGame.Contracts.UI
{
  /// <summary>Cross-feature view contract for the floating Radio Wheel UI.</summary>
  public interface IRadioWheelView
  {
    bool IsWheelOpen { get; }
    bool IsModalOpen { get; }
    RectTransform FloatingButtonRect { get; }
    void SetToastCallback(Action<string, float> callback);
  }

  /// <summary>Cross-feature view contract for the Daily Reward popup.</summary>
  public interface IDailyRewardPopupView
  {
    bool IsOpen { get; }
    void Open();
    void Close();
    void Refresh();
    void SetOnStateMutated(Action callback);
    void SetOnCoinsClaimed(Action<int, Vector3, int, int> callback);
  }

  /// <summary>Cross-feature view contract for animated coin-burst VFX.</summary>
  public interface ICoinFlyVfxView
  {
    void PlayCoinBurst(
      Vector3 sourceScreenPos,
      RectTransform targetRt,
      int coinsAdded,
      int startBalance,
      int endBalance,
      TMP_Text targetBalanceText = null,
      Action onComplete = null,
      float audioVolumeScale = 1f,
      bool playFinalRewardChime = true,
      float paceScale = 1f);
    void StopAndReset();
  }
}
#endif
