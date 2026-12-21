#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using GheGame.Core;
using UnityEngine;

namespace GheGame.Contracts.Tutorial
{
  /// <summary>
  /// Adapter contract decoupling Features.Tutorial from BoardBuilder3D and PortraitCameraController.
  /// </summary>
  public interface ITutorialBoardAdapter
  {
    Level CurrentLevel { get; }
    bool TryGetFirstTileOfKind(TileKind kind, out Cell cell);
    Vector3 CellToWorldCenter(Cell cell);
    Vector3? GetBoatWorldPosition(int boatNumber);
    Vector3? GetMotherWorldPosition();
    void SetCameraGestureLocked(bool locked);
  }

  /// <summary>
  /// Adapter contract decoupling Features.Tutorial from PathDrawerInput, GameplayRunner, and HintGhostController.
  /// </summary>
  public interface ITutorialGameplayAdapter
  {
    bool IsRunning { get; }
    int PlacedTileCount { get; }
    int AnchorCount { get; }
    event Action<bool> OnRunStateChanged;
    event Action<RunResult> OnRunFinished;
    event Action OnLevelLoaded;
    event Action OnBoardEdited;
    event Action OnPathRetracted;
    event Action OnHintRequested;
    bool TryGetCellUnderScreenPoint(Vector2 screenPos, out Cell cell);
    bool TryGetHintPath(out IReadOnlyList<Cell> cells);
    void ShowHintIfAvailable();
    void ResetBoard();
    Placement CurrentPlacement { get; }
  }

  /// <summary>
  /// Adapter contract decoupling Features.Tutorial from GameplayHUDController.
  /// </summary>
  public interface ITutorialHudAdapter
  {
    RectTransform GetControlRect(string controlKey);
    void SetPlayButtonPulse(bool enabled);
    void SetHintButtonUnlocked(bool unlocked);
    void RefreshBudgetAndModeUI();
  }
}
#endif
