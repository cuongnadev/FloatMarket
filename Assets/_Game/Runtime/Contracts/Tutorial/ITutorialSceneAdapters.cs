#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using GheGame.Core;
using UnityEngine;

namespace GheGame.Contracts.Tutorial
{
  /// <summary>
  /// Adapter contract decoupling Features.Tutorial from BoardBuilder3D, GridCoords, and PortraitCameraController.
  /// </summary>
  public interface ITutorialBoardAdapter
  {
    Level CurrentLevel { get; }
    bool TryGetFirstTileOfKind(TileKind kind, out Cell cell);
    bool TryGetBoatTransform(int boatN, out Transform tr);
    bool TryGetDockBounds(out Vector3 worldCenter, out float worldRadius);
    Vector3 CellToWorld(Cell cell, float yBias = 0f);
    Cell WorldToCell(Vector3 worldPos);
    void SetPanMode(bool enabled);
    void ResetCameraToOverview(bool instant = false);
  }

  /// <summary>
  /// Adapter contract decoupling Features.Tutorial from PathDrawerInput and GameplayRunner.
  /// </summary>
  public interface ITutorialGameplayAdapter
  {
    bool IsRunning { get; }
    int TotalUsed { get; }
    int AnchorsUsed { get; }
    bool IsDragging { get; }
    bool HasCurrentDragCell { get; }
    Cell CurrentDragCell { get; }
    bool HasLastDrawnPiece { get; }
    Cell LastDrawnPieceCell { get; }
    bool LastEditWasClearAll { get; }
    bool LastEditWasUndoRedo { get; }
    EditToolMode CurrentMode { get; }
    IReadOnlyDictionary<Cell, PlacedPiece> PlacedPieces { get; }

    bool TryGetPlacedPiece(Cell cell, out PlacedPiece piece);
    bool CanPlaceAnchorAt(Cell cell);
    bool HasAnyValidAnchorCell();
    bool TryGetFirstSolutionAnchorTarget(out Cell cell);
    bool IsCellInBoatComponent(Cell cell, int boatN);
    int CountPlacedPiecesConnectedToBoat(int boatN);
    bool AreBoatLanesMerged(int boatA, int boatB);
    Dir[] GetEffectiveCellSides(Level level, Cell cell);
    Placement BuildPlacement();
    bool IsPlacementWinning(Level level, Placement placement);

    event Action<PathEditDiff> OnBoardEditedDetailed;
    event Action OnStrokeEnded;
    event Action<EditToolMode> OnModeChanged;
    event Action<bool> OnRunStateChanged;
    event Action OnLevelLoaded;
  }

  /// <summary>
  /// Adapter contract decoupling Features.Tutorial from GameplayHUDController.
  /// </summary>
  public interface ITutorialHudAdapter
  {
    RectTransform TopHudBarRect { get; }
    RectTransform BottomHudBarRect { get; }
    RectTransform BtnUndoRect { get; }
    RectTransform BtnRedoRect { get; }
    RectTransform BtnResetRect { get; }
    RectTransform BtnHintRect { get; }
    RectTransform BtnPlayStopRect { get; }
    RectTransform RadioWheelButtonRect { get; }

    bool TryGetTutorialTargetRect(string uiId, out RectTransform rect);
    void SetPlayButtonPulse(bool enabled);
    void SetHintButtonHighlight(bool enabled);
    event Action OnHintButtonUsed;
  }
}
#endif
