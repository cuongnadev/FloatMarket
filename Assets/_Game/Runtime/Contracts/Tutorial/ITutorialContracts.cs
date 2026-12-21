using System;
using System.Collections.Generic;
using GheGame.Core;

namespace GheGame.Contracts.Tutorial
{
  /// <summary>
  /// Cross-feature input lock contract so Gameplay, Camera, and UI respect tutorial locks
  /// without referencing Features.Tutorial directly.
  /// </summary>
  public interface IInputLockService
  {
    bool IsActive { get; }
    bool BlocksBoardInput { get; }
    bool BlocksCameraInput { get; }
    bool IsActionNameLocked(string actionName);
    bool IsUiTargetAllowed(string targetKey);
    bool BlocksKeyName(string keyName);
    void NotifyLockedTap(string targetKey);
    event Action OnLockStateChanged;
  }

  /// <summary>Reads raw tutorial JSON config text without exposing Resources.Load.</summary>
  public interface ITutorialConfigProvider
  {
    string LoadTutorialConfigJson();
#if UNITY_5_3_OR_NEWER
    TMPro.TMP_FontAsset LoadGameFont();
#endif
  }

  /// <summary>Persists tutorial chain progress independently of storage backend.</summary>
  public interface ITutorialProgressService
  {
    bool IsChainCompleted(string chainId);
    bool IsChainSkipped(string chainId);
    string ActiveChainId { get; }
    int ActiveStepIndex { get; }
    void MarkChainCompleted(string chainId);
    void MarkChainSkipped(string chainId);
    void SetActiveStep(string chainId, int stepIndex);
    void ClearActiveStep();
    void ResetAll();
  }
}
