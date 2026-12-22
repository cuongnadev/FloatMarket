using System;
using System.Collections.Generic;
using GheGame.Contracts.Tutorial;
using GheGame.Core;
using GheGame.Game.Board;
using GheGame.Game.UI;
using UnityEngine;

namespace GheGame.Game.Gameplay
{
  /// <summary>Adapts BoardBuilder3D, GridCoords, and PortraitCameraController behind ITutorialBoardAdapter.</summary>
  public sealed class BoardTutorialAdapter : ITutorialBoardAdapter
  {
    private readonly BoardBuilder3D _board;
    private readonly PortraitCameraController _camera;

    public BoardTutorialAdapter(BoardBuilder3D board, PortraitCameraController camera)
    {
      _board = board;
      _camera = camera;
    }

    public Level CurrentLevel => _board != null ? _board.CurrentLevel : null;

    public bool TryGetFirstTileOfKind(TileKind kind, out Cell cell)
    {
      if (_board != null) return _board.TryGetFirstTileOfKind(kind, out cell);
      cell = default;
      return false;
    }

    public bool TryGetBoatTransform(int boatN, out Transform tr)
    {
      if (_board != null && _board.BoatTransforms != null)
      {
        return _board.BoatTransforms.TryGetValue(boatN, out tr);
      }
      tr = null;
      return false;
    }

    public bool TryGetDockBounds(out Vector3 worldCenter, out float worldRadius)
    {
      if (_board != null) return _board.TryGetDockBounds(out worldCenter, out worldRadius);
      worldCenter = Vector3.zero;
      worldRadius = 0f;
      return false;
    }

    public Vector3 CellToWorld(Cell cell, float yBias = 0f) => GridCoords.CellToWorld(cell, yBias);
    public Cell WorldToCell(Vector3 worldPos) => GridCoords.WorldToCell(worldPos);
    public void SetPanMode(bool enabled) => _camera?.SetPanMode(enabled);
    public void ResetCameraToOverview(bool instant = false) => _camera?.ResetToOverview(instant);
  }

  /// <summary>Adapts PathDrawerInput and GameplayRunner behind ITutorialGameplayAdapter.</summary>
  public sealed class GameplayTutorialAdapter : ITutorialGameplayAdapter
  {
    private readonly PathDrawerInput _pathDrawer;
    private readonly GameplayRunner _runner;

    public GameplayTutorialAdapter(PathDrawerInput pathDrawer, GameplayRunner runner)
    {
      _pathDrawer = pathDrawer;
      _runner = runner;
    }

    public bool IsRunning => _runner != null && _runner.IsRunning;
    public int TotalUsed => _pathDrawer != null ? _pathDrawer.TotalUsed : 0;
    public int AnchorsUsed => _pathDrawer != null ? _pathDrawer.AnchorsUsed : 0;
    public bool IsDragging => _pathDrawer != null && _pathDrawer.IsDragging;
    public bool HasCurrentDragCell => _pathDrawer != null && _pathDrawer.HasCurrentDragCell;
    public Cell CurrentDragCell => _pathDrawer != null ? _pathDrawer.CurrentDragCell : default;
    public bool HasLastDrawnPiece => _pathDrawer != null && _pathDrawer.HasLastDrawnPiece;
    public Cell LastDrawnPieceCell => _pathDrawer != null ? _pathDrawer.LastDrawnPieceCell : default;
    public bool LastEditWasClearAll => _pathDrawer != null && _pathDrawer.LastEditWasClearAll;
    public bool LastEditWasUndoRedo => _pathDrawer != null && _pathDrawer.LastEditWasUndoRedo;
    public EditToolMode CurrentMode => _pathDrawer != null ? _pathDrawer.CurrentMode : EditToolMode.Place;
    public IReadOnlyDictionary<Cell, PlacedPiece> PlacedPieces =>
      _pathDrawer != null ? _pathDrawer.PlacedPieces : null;

    public bool TryGetPlacedPiece(Cell cell, out PlacedPiece piece)
    {
      if (_pathDrawer != null) return _pathDrawer.TryGetPlacedPiece(cell, out piece);
      piece = null;
      return false;
    }

    public bool CanPlaceAnchorAt(Cell cell) => _pathDrawer != null && _pathDrawer.CanPlaceAnchorAt(cell);
    public bool HasAnyValidAnchorCell() => _pathDrawer != null && _pathDrawer.HasAnyValidAnchorCell();

    public bool TryGetFirstSolutionAnchorTarget(out Cell cell)
    {
      if (_pathDrawer != null) return _pathDrawer.TryGetFirstSolutionAnchorTarget(out cell);
      cell = default;
      return false;
    }

    public bool IsCellInBoatComponent(Cell cell, int boatN) => _pathDrawer != null && _pathDrawer.IsCellInBoatComponent(cell, boatN);
    public int CountPlacedPiecesConnectedToBoat(int boatN) => _pathDrawer != null ? _pathDrawer.CountPlacedPiecesConnectedToBoat(boatN) : 0;
    public bool AreBoatLanesMerged(int boatA, int boatB) => _pathDrawer != null && _pathDrawer.AreBoatLanesMerged(boatA, boatB);
    public Dir[] GetEffectiveCellSides(Level level, Cell cell) => _pathDrawer != null ? _pathDrawer.GetEffectiveCellSides(level, cell) : null;
    public Placement BuildPlacement() => _pathDrawer != null ? _pathDrawer.BuildPlacement() : new Placement();
    public bool IsPlacementWinning(Level level, Placement placement)
    {
      if (level == null || placement == null) return false;
      RunResult result = Simulation.Run(level, placement);
      return result != null && result.Outcome == Outcome.Won;
    }

    public event Action<PathEditDiff> OnBoardEditedDetailed
    {
      add { if (_pathDrawer != null) _pathDrawer.OnBoardEditedDetailed += value; }
      remove { if (_pathDrawer != null) _pathDrawer.OnBoardEditedDetailed -= value; }
    }

    public event Action OnStrokeEnded
    {
      add { if (_pathDrawer != null) _pathDrawer.OnStrokeEnded += value; }
      remove { if (_pathDrawer != null) _pathDrawer.OnStrokeEnded -= value; }
    }

    public event Action<EditToolMode> OnModeChanged
    {
      add { if (_pathDrawer != null) _pathDrawer.OnModeChanged += value; }
      remove { if (_pathDrawer != null) _pathDrawer.OnModeChanged -= value; }
    }

    public event Action<bool> OnRunStateChanged
    {
      add { if (_runner != null) _runner.OnRunStateChanged += value; }
      remove { if (_runner != null) _runner.OnRunStateChanged -= value; }
    }

    public event Action OnLevelLoaded
    {
      add { if (_runner != null) _runner.OnLevelLoaded += value; }
      remove { if (_runner != null) _runner.OnLevelLoaded -= value; }
    }
  }

  /// <summary>Adapts GameplayHUDController behind ITutorialHudAdapter.</summary>
  public sealed class HudTutorialAdapter : ITutorialHudAdapter
  {
    private readonly GameplayHUDController _hud;

    public HudTutorialAdapter(GameplayHUDController hud)
    {
      _hud = hud;
    }

    public RectTransform TopHudBarRect => _hud != null ? _hud.TopHudBarRect : null;
    public RectTransform BottomHudBarRect => _hud != null ? _hud.BottomHudBarRect : null;
    public RectTransform BtnUndoRect => _hud != null ? _hud.BtnUndoRect : null;
    public RectTransform BtnRedoRect => _hud != null ? _hud.BtnRedoRect : null;
    public RectTransform BtnResetRect => _hud != null ? _hud.BtnResetRect : null;
    public RectTransform BtnHintRect => _hud != null ? _hud.BtnHintRect : null;
    public RectTransform BtnPlayStopRect => _hud != null ? _hud.BtnPlayStopRect : null;
    public RectTransform RadioWheelButtonRect => _hud != null ? _hud.RadioWheelButtonRect : null;

    public bool TryGetTutorialTargetRect(string uiId, out RectTransform rect)
    {
      if (_hud != null) return _hud.TryGetTutorialTargetRect(uiId, out rect);
      rect = null;
      return false;
    }

    public void SetPlayButtonPulse(bool enabled) => _hud?.SetPlayButtonPulse(enabled);
    public void SetHintButtonHighlight(bool enabled) => _hud?.SetHintButtonHighlight(enabled);

    public event Action OnHintButtonUsed
    {
      add { if (_hud != null) _hud.OnHintButtonUsed += value; }
      remove { if (_hud != null) _hud.OnHintButtonUsed -= value; }
    }
  }
}
