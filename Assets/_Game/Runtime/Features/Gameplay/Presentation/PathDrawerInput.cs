using System;
using System.Collections.Generic;
using GheGame.Contracts.Audio;
using GheGame.Contracts.Navigation;
using GheGame.Contracts.Tutorial;
using GheGame.Core;
using GheGame.Game.Board;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GheGame.Game.Gameplay
{
  /// <summary>
  /// Smooth LinkedIn Zip-style waterway &amp; Anchor input controller backed by GheGame.Core.PathBoardEngine:
  /// - Backtracking smoothly retracts consecutive cells without stalling after 1 tile or spawning wrong 3-way merges.
  /// - BFS interpolation avoids Bank islands, Mother Boat, and perpendicularly oriented fixed channels.
  /// - Auto-curves tips cleanly into open dock entries upon release next to fixed channels.
  /// - Glowing active tip ring + directional arrow and cell-border hysteresis to prevent edge jitter.
  /// - Clean per-stroke Undo/Redo and pitch-stepped audio feedback.
  /// </summary>
  public partial class PathDrawerInput : MonoBehaviour
  {
    [SerializeField] private BoardBuilder3D board;
    [SerializeField] private PortraitCameraController cameraController;

    public bool InputEnabled { get; set; } = true;
    public EditToolMode CurrentMode => _engine.CurrentMode;

    public event Action OnBoardEdited;
    public event Action<PathEditDiff> OnBoardEditedDetailed;
    public event Action OnStrokeEnded;
    public event Action<EditToolMode> OnModeChanged;
    public event Action OnBudgetDepleted;

    public bool LastEditWasClearAll { get; private set; }
    public bool LastEditWasUndoRedo { get; private set; }
    public bool HasLastDrawnPiece => _hasLastDrawnPiece;
    public Cell LastDrawnPieceCell => _lastDrawnPieceCell;
    public bool IsDragging => _isDragging;
    public bool HasCurrentDragCell => _isDragging && _hasLastCell;
    public Cell CurrentDragCell => _hasLastCell ? _lastCell : _lastDrawnPieceCell;
    public IReadOnlyDictionary<Cell, PlacedPiece> PlacedPieces => _engine.PlacedPieces;

    private readonly PathBoardEngine _engine = new PathBoardEngine();
    private readonly Dictionary<Cell, GameObject> _views = new Dictionary<Cell, GameObject>();
    private readonly Dictionary<Cell, SpriteRenderer> _viewRenderers = new Dictionary<Cell, SpriteRenderer>();
    private readonly Dictionary<Cell, GameObject> _anchorViews = new Dictionary<Cell, GameObject>();
    private readonly List<Cell> _stepBuffer = new List<Cell>(16);
    private readonly Queue<Cell> _connectQueue = new Queue<Cell>(16);
    private readonly HashSet<Cell> _connectVisited = new HashSet<Cell>();

    private bool _hasLastDrawnPiece;
    private Cell _lastDrawnPieceCell;
    private bool _isClearingAll;
    private bool _isUndoRedo;

    private readonly Plane _waterPlane = new Plane(Vector3.up, new Vector3(0f, -0.044f, 0f));

    private static readonly Color CursorColorPlace = new Color(0.70f, 0.99f, 0.98f, 0.85f);
    private static readonly Color CursorColorBoatHint = new Color(0.70f, 0.99f, 0.98f, 0.58f);
    private static readonly Color CursorColorErase = new Color(0.95f, 0.34f, 0.27f, 0.88f);
    private static readonly Color CursorColorAnchor = new Color(0.99f, 0.82f, 0.28f, 0.92f);
    private static readonly Color CursorColorWarn = new Color(0.95f, 0.42f, 0.30f, 0.65f);
    private static readonly Color HeadColorForward = new Color(0.78f, 1.00f, 0.98f, 0.95f);
    private static readonly Color HeadColorRetract = new Color(0.96f, 0.38f, 0.30f, 0.92f);

    private const float DragCellHysteresisHalfWidth = 0.545f;

    private bool _isDragging;
    private bool _strokeIsErase;
    private bool _movedDuringDrag;
    private bool _hasLastCell;
    private int _strokePlaceCombo;
    private int _strokeRetractCombo;
    private Cell _lastCell;
    private Dir? _lastHeading;

    // Highlight tile frame under pointer and active stroke tip ring
    private static Sprite _cursorSprite;
    private static Sprite _headSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      _cursorSprite = null;
      _headSprite = null;
    }
    private GameObject _cursorObj;
    private SpriteRenderer _cursorSr;
    private bool _cursorHasTarget;
    private GameObject _headObj;
    private SpriteRenderer _headSr;
    private Camera _mainCam;
    private bool _mainCamLookedUp;

    private IAudioService _audio;
    private IInputLockService _inputLock;
    private ISceneNavigator _sceneNavigator;
    private IModalStateRegistry _modalStates;
    private Func<Cell, bool> _boardStartLockCheck;

    public void InitializeServices(
      IAudioService audio,
      IInputLockService inputLock,
      ISceneNavigator sceneNavigator,
      IModalStateRegistry modalStates,
      PortraitCameraController cameraControllerRef,
      Func<Cell, bool> boardStartLockCheck = null)
    {
      _audio = audio;
      _inputLock = inputLock;
      _sceneNavigator = sceneNavigator;
      _modalStates = modalStates;
      _boardStartLockCheck = boardStartLockCheck;
      if (cameraController == null) cameraController = cameraControllerRef;
    }

    public int MaxTotalBudget { get { SyncBoardIfNeeded(); return _engine.MaxTotalBudget; } }
    public int TotalUsed { get { SyncBoardIfNeeded(); return _engine.TotalUsed; } }
    public int TotalRemaining { get { SyncBoardIfNeeded(); return _engine.TotalRemaining; } }
    public int MaxAnchorBudget { get { SyncBoardIfNeeded(); return _engine.MaxAnchorBudget; } }
    public int AnchorsUsed { get { SyncBoardIfNeeded(); return _engine.AnchorsUsed; } }
    public int AnchorsRemaining { get { SyncBoardIfNeeded(); return _engine.AnchorsRemaining; } }
    public bool CanUndo { get { SyncBoardIfNeeded(); return _engine.CanUndo; } }
    public bool CanRedo { get { SyncBoardIfNeeded(); return _engine.CanRedo; } }

    private void Awake()
    {
      CreateCursorHighlight();
      CreateHeadMarker();
    }

    private void Start()
    {
      SyncBoardIfNeeded();
    }

    public void CancelActiveStroke()
    {
      HideHeadMarker();
      if (_isDragging || _hasLastCell)
      {
        _isDragging = false;
        _hasLastCell = false;
        _lastHeading = null;
        _strokePlaceCombo = 0;
        _strokeRetractCombo = 0;
        _engine.EndStroke();
      }
    }

    private void OnDisable()
    {
      HideCursor();
      HideHeadMarker();
      _isDragging = false;
      _hasLastCell = false;
      _lastHeading = null;
      _engine.EndStroke();
    }

    public void SetMode(EditToolMode mode)
    {
      if (_engine.SetMode(mode))
      {
        HapticFeedback.LightTap();
        OnModeChanged?.Invoke(_engine.CurrentMode);
      }
    }

    public void SyncBoardIfNeeded()
    {
      if (board != null && !ReferenceEquals(_engine.CurrentLevel, board.CurrentLevel))
      {
        ClearViewObjectsOnly();
        _engine.ResetForLevel(board.CurrentLevel);
      }
    }

    private void Update()
    {
      bool isTransitioning = _sceneNavigator != null && _sceneNavigator.IsTransitioning;
      bool blocksBoard = _inputLock != null && _inputLock.BlocksBoardInput;
      bool isRadioOpen = _modalStates != null && _modalStates.IsModalOpen("radio_wheel");
      if (!InputEnabled || isTransitioning || blocksBoard || isRadioOpen || board == null || board.CurrentLevel == null)
      {
        HideCursor();
        CancelActiveStroke();
        return;
      }

      if (Input.touchCount >= 2 || (cameraController != null && (cameraController.IsGestureActive || cameraController.IsPanModeActive)))
      {
        HideCursor();
        CancelActiveStroke();
        return;
      }

      SyncBoardIfNeeded();
      UpdateCursorHighlight();

      bool leftDown = Input.GetMouseButtonDown(0);
      bool rightDown = Input.GetMouseButtonDown(1);

      if (leftDown || rightDown)
      {
        if (IsPointerOverUI())
          return;

        if (!TryRaycastWorld(out Vector3 hitWorld, out Cell cell) || !board.CurrentLevel.InBounds(cell))
        {
          return;
        }

        if (_inputLock != null && _inputLock.IsActive && _boardStartLockCheck != null && !_boardStartLockCheck(cell))
        {
          _inputLock.NotifyLockedTap("board_locked_cell");
          return;
        }

        if (!rightDown && CurrentMode == EditToolMode.Anchor)
        {
          ApplyEditDiff(_engine.ToggleAnchorAt(cell));
          OnStrokeEnded?.Invoke();
          return;
        }

        bool eraseStroke = rightDown || CurrentMode == EditToolMode.Erase;
        if (!eraseStroke && !_engine.IsWalkableDrawCell(cell) && cameraController != null && cameraController.IsZoomedIn)
        {
          // While zoomed in, starting a drag on sand/off-river prioritizes camera panning over drawing
          return;
        }

        _isDragging = true;
        _strokeIsErase = eraseStroke;
        _movedDuringDrag = false;
        _strokePlaceCombo = 0;
        _strokeRetractCombo = 0;
        _lastHeading = null;

        if (_strokeIsErase || _engine.IsWalkableDrawCell(cell))
        {
          _hasLastCell = true;
          _lastCell = cell;
          _engine.BeginStroke(cell, _strokeIsErase);

          if (_strokeIsErase)
          {
            ApplyEditDiff(_engine.EraseAt(cell, partOfActiveStroke: true));
          }
          else
          {
            UpdateHeadMarker(hitWorld);
          }
        }
        else
        {
          // Touched river bank edge: wait until pointer slides onto the first valid water cell to begin stroke
          _hasLastCell = false;
        }
      }
      else if (_isDragging && (Input.GetMouseButton(0) || Input.GetMouseButton(1)))
      {
        if (TryRaycastWorld(out Vector3 hitWorld, out Cell rawCell))
        {
          if (!_hasLastCell)
          {
            if (board.CurrentLevel.InBounds(rawCell) && (_strokeIsErase || _engine.IsWalkableDrawCell(rawCell)))
            {
              _hasLastCell = true;
              _lastCell = rawCell;
              _engine.BeginStroke(rawCell, _strokeIsErase);
              if (_strokeIsErase)
              {
                ApplyEditDiff(_engine.EraseAt(rawCell, partOfActiveStroke: true));
              }
            }
          }
          else if (TryResolveDragCell(hitWorld, rawCell, out Cell cell) && cell != _lastCell && board.CurrentLevel.InBounds(cell))
          {
            if (_engine.BuildWalkableSteps(_lastCell, cell, _strokeIsErase, _lastHeading, _stepBuffer))
            {
              for (int i = 0; i < _stepBuffer.Count; i++)
              {
                Cell next = _stepBuffer[i];
                if (_strokeIsErase)
                {
                  ApplyEditDiff(_engine.EraseAt(next, partOfActiveStroke: true));
                  _movedDuringDrag = true;
                  if (PathBoardEngine.TryGetStepDir(_lastCell, next, out Dir eraseDir))
                    _lastHeading = eraseDir;
                  _lastCell = next;
                }
                else
                {
                  PathEditDiff diff = _engine.StepPlace(_lastCell, next);
                  if (diff.Moved)
                  {
                    if (PathBoardEngine.TryGetStepDir(_lastCell, next, out Dir moveDir))
                      _lastHeading = moveDir;
                    _movedDuringDrag = true;
                    _lastCell = next;
                  }
                  ApplyEditDiff(diff);
                  if (diff.BudgetBlocked) break;
                }
              }
            }
          }

          if (_hasLastCell && !_strokeIsErase)
          {
            UpdateHeadMarker(hitWorld);
          }
        }
      }
      else if (_isDragging && (Input.GetMouseButtonUp(0) || Input.GetMouseButtonUp(1)))
      {
        if (_hasLastCell && !_movedDuringDrag && !_strokeIsErase)
        {
          ApplyEditDiff(_engine.TapPlace(_lastCell));
        }
        else if (_hasLastCell && _movedDuringDrag && !_strokeIsErase)
        {
          ApplyEditDiff(_engine.EndStroke());
        }
        else
        {
          _engine.EndStroke();
        }

        _isDragging = false;
        _hasLastCell = false;
        _lastHeading = null;
        _strokePlaceCombo = 0;
        _strokeRetractCombo = 0;
        HideHeadMarker();
        OnStrokeEnded?.Invoke();
      }
    }

    // ==================== VISUAL, VFX & AUDIO DIFF APPLICATION ====================

    private void ApplyEditDiff(PathEditDiff diff)
    {
      if (diff == null) return;

      for (int i = 0; i < diff.RemovedPieces.Count; i++)
      {
        Cell c = diff.RemovedPieces[i];
        _viewRenderers.TryGetValue(c, out SpriteRenderer oldSr);
        _viewRenderers.Remove(c);
        if (_views.TryGetValue(c, out GameObject oldView))
        {
          _views.Remove(c);
          if (oldView != null)
          {
            GameplayVFX.ShrinkAndDestroyTrack(oldView, oldSr);
          }
        }
        GameplayVFX.SpawnWaterRipple(GridCoords.CellToWorld(c, -0.042f), maxScale: 0.85f, duration: 0.28f, alpha: 0.45f);
      }

      for (int i = 0; i < diff.AddedOrUpdatedPieces.Count; i++)
      {
        Cell c = diff.AddedOrUpdatedPieces[i];
        _viewRenderers.Remove(c);
        if (_views.TryGetValue(c, out GameObject oldView) && oldView != null)
        {
          Destroy(oldView);
        }

        if (_engine.TryGetPlacedPiece(c, out PlacedPiece p))
        {
          GameObject view = board.BuildChannelVisual(c, p.Sides, isFixed: false, board.DynamicRoot, p.MergeOut);
          _views[c] = view;
          _viewRenderers[c] = view != null ? view.GetComponentInChildren<SpriteRenderer>() : null;
          GameplayVFX.PopTrack(view.transform);
          GameplayVFX.SpawnWaterRipple(GridCoords.CellToWorld(c, -0.042f), maxScale: 1.15f, duration: 0.38f);
        }
      }

      for (int i = 0; i < diff.RemovedAnchors.Count; i++)
      {
        Cell c = diff.RemovedAnchors[i];
        if (_anchorViews.TryGetValue(c, out GameObject av) && av != null)
        {
          Destroy(av);
        }
        _anchorViews.Remove(c);
        if (!diff.Modified) continue;
        if (diff.RemovedPieces.Count == 0)
        {
          GameplayVFX.SpawnWaterRipple(GridCoords.CellToWorld(c, -0.042f), maxScale: 0.85f, duration: 0.28f, alpha: 0.45f);
        }
      }

      for (int i = 0; i < diff.AddedAnchors.Count; i++)
      {
        Cell c = diff.AddedAnchors[i];
        if (_anchorViews.TryGetValue(c, out GameObject existing) && existing != null)
        {
          Destroy(existing);
        }
        GameObject view = board.SpawnAnchorVisual(c);
        if (view != null)
        {
          _anchorViews[c] = view;
          if (diff.AnchorDropped)
          {
            GameplayVFX.DropAnchor(view.transform, GridCoords.CellToWorld(c, -0.042f));
          }
        }
      }

      if (diff.AnchorDropped)
      {
        _audio?.PlayAnchorDrop();
        HapticFeedback.MediumTap();
      }
      else if (diff.PlayPlaceAudio)
      {
        _strokeRetractCombo = 0;
        _audio?.PlayPlace(_strokePlaceCombo++);
        HapticFeedback.LightTap();
      }
      else if (diff.PlayEraseAudio)
      {
        _strokePlaceCombo = 0;
        _audio?.PlayErase(_strokeRetractCombo++);
        HapticFeedback.LightTap();
      }

      if (diff.EmitBudgetWarning)
      {
        _audio?.PlayBudgetEmpty();
        HapticFeedback.ErrorBuzz();
        OnBudgetDepleted?.Invoke();
      }

      if (diff.Modified)
      {
        UpdateLastDrawnPieceTracking(diff);
        LastEditWasClearAll = _isClearingAll;
        LastEditWasUndoRedo = _isUndoRedo;
        OnBoardEdited?.Invoke();
        OnBoardEditedDetailed?.Invoke(diff);
      }
    }


    // ==================== PUBLIC API FOR RUNNER / HUD / HINT ====================

    public void RemoveAnchor(Cell cell, bool recordUndo = true)
    {
      SyncBoardIfNeeded();
      ApplyEditDiff(_engine.EraseAt(cell, partOfActiveStroke: false));
    }

    public void RemovePiece(Cell cell, bool recordUndo = true)
    {
      SyncBoardIfNeeded();
      ApplyEditDiff(_engine.EraseAt(cell, partOfActiveStroke: false));
    }

    public void ClearAllPieces(bool recordUndo = true)
    {
      SyncBoardIfNeeded();
      _isClearingAll = true;
      try
      {
        ApplyEditDiff(_engine.ClearAll(recordUndo));
      }
      finally
      {
        _isClearingAll = false;
      }
      OnStrokeEnded?.Invoke();
    }

    public void Undo()
    {
      SyncBoardIfNeeded();
      if (board == null) return;
      PathEditDiff diff = _engine.Undo();
      if (!diff.Modified) return;
      _isUndoRedo = true;
      try
      {
        ApplyEditDiff(diff);
      }
      finally
      {
        _isUndoRedo = false;
      }
      _audio?.PlayButtonClick();
      HapticFeedback.LightTap();
      OnStrokeEnded?.Invoke();
    }

    public void Redo()
    {
      SyncBoardIfNeeded();
      if (board == null) return;
      PathEditDiff diff = _engine.Redo();
      if (!diff.Modified) return;
      _isUndoRedo = true;
      try
      {
        ApplyEditDiff(diff);
      }
      finally
      {
        _isUndoRedo = false;
      }
      _audio?.PlayButtonClick();
      HapticFeedback.LightTap();
      OnStrokeEnded?.Invoke();
    }

    public void ResetForNewLevel()
    {
      ClearViewObjectsOnly();
      _engine.ResetForLevel(board != null ? board.CurrentLevel : null);
      _hasLastDrawnPiece = false;
      _lastDrawnPieceCell = default;
      LastEditWasClearAll = false;
      LastEditWasUndoRedo = false;
      HideCursor();
      HideHeadMarker();
      _isDragging = false;
      _hasLastCell = false;
      _lastHeading = null;
      _strokePlaceCombo = 0;
      _strokeRetractCombo = 0;
      OnModeChanged?.Invoke(_engine.CurrentMode);
      OnBoardEdited?.Invoke();
    }

    public Placement BuildPlacement()
    {
      SyncBoardIfNeeded();
      return _engine.BuildPlacement();
    }

    /// <summary>Checks whether the player placed a channel matching the target hint piece.</summary>
    public bool MatchesSolutionPiece(PlacedPiece target) => _engine.MatchesSolutionPiece(target);

    /// <summary>Checks whether the player placed an Anchor at the specified cell.</summary>
    public bool HasAnchorAt(Cell cell) => _engine.HasAnchorAt(cell);

    /// <summary>Checks whether a channel cell can currently accept an Anchor.</summary>
    public bool CanPlaceAnchorAt(Cell cell)
    {
      SyncBoardIfNeeded();
      return _engine.CanPlaceAnchorAt(cell);
    }

    /// <summary>Finds a player-placed 3-way Merge cell on the board, if any exists.</summary>
    public bool TryGetAnyPlayerMergeCell(out Cell cell)
    {
      foreach (var kv in _engine.PlacedPieces)
      {
        if (kv.Value != null && kv.Value.Sides != null && kv.Value.Sides.Length >= 3)
        {
          cell = kv.Key;
          return true;
        }
      }
      cell = default;
      return false;
    }

    /// <summary>Checks if at least one straight tile is ready to accept an Anchor.</summary>
    public bool HasAnyValidAnchorCell() => TryGetFirstValidAnchorCell(out _);

    /// <summary>Finds a valid Anchor placement cell, preferring the level reference solution cell if placed.</summary>
    public bool TryGetFirstValidAnchorCell(out Cell cell)
    {
      Level level = board != null ? board.CurrentLevel : null;
      if (level != null)
      {
        if (level.Solution != null && level.Solution.Anchors != null)
        {
          for (int i = 0; i < level.Solution.Anchors.Count; i++)
          {
            Cell solCell = level.Solution.Anchors[i];
            if (_engine.CanPlaceAnchorAt(solCell))
            {
              cell = solCell;
              return true;
            }
          }
        }

        foreach (var kv in _engine.PlacedPieces)
        {
          if (_engine.CanPlaceAnchorAt(kv.Key))
          {
            cell = kv.Key;
            return true;
          }
        }

        for (int y = 0; y < level.Height; y++)
        {
          for (int x = 0; x < level.Width; x++)
          {
            Cell c = new Cell(x, y);
            if (_engine.CanPlaceAnchorAt(c))
            {
              cell = c;
              return true;
            }
          }
        }
      }

      cell = default;
      return false;
    }

    /// <summary>Suggests the target cell for guiding Anchor preparation or placement during tutorials.</summary>
    public bool TryGetFirstSolutionAnchorTarget(out Cell cell)
    {
      if (TryGetFirstValidAnchorCell(out cell))
      {
        return true;
      }

      Level level = board != null ? board.CurrentLevel : null;
      if (level != null && level.Solution != null && level.Solution.Anchors != null && level.Solution.Anchors.Count > 0)
      {
        cell = level.Solution.Anchors[0];
        return true;
      }

      if (level != null && level.Boats != null && level.Boats.Count > 0)
      {
        BoatDef b = level.Boats[0];
        Cell ahead = b.Start + b.Heading.Delta();
        cell = level.InBounds(ahead) ? ahead : b.Start;
        return true;
      }

      cell = default;
      return false;
    }

    /// <summary>Checks whether a player-placed channel piece exists at the given cell.</summary>
    public bool TryGetPlacedPiece(Cell cell, out PlacedPiece piece)
    {
      SyncBoardIfNeeded();
      return _engine.TryGetPlacedPiece(cell, out piece);
    }

    /// <summary>Returns effective connected sides of a player-placed or fixed grid tile.</summary>
    public Dir[] GetEffectiveCellSides(Level level, Cell cell) => GetCellSides(level, cell);

    /// <summary>Exposes direction array containment check without extra allocations.</summary>
    public static bool HasSide(Dir[] sides, Dir target) => HasSideDir(sides, target);

    /// <summary>Counts how many player-placed waterway pieces connect back to the specified boat start cell.</summary>
    public int CountPlacedPiecesConnectedToBoat(int boatN)
    {
      TraverseBoatComponent(boatN, targetCell: null, includeOpenTipNeighbors: false, out int count);
      return count;
    }

    /// <summary>Returns true if targetCell is in boatN's connected channel component or adjacent to its open channel tip.</summary>
    public bool IsCellInBoatComponent(Cell targetCell, int boatN)
    {
      return TraverseBoatComponent(boatN, targetCell, includeOpenTipNeighbors: true, out _);
    }

    /// <summary>Returns true if a player-placed 3-way merge piece is reachable from both boatA and boatB.</summary>
    public bool AreBoatLanesMerged(int boatA, int boatB)
    {
      foreach (var kv in _engine.PlacedPieces)
      {
        if (kv.Value != null && kv.Value.Sides != null && kv.Value.Sides.Length >= 3)
        {
          bool reachA = TraverseBoatComponent(boatA, kv.Key, includeOpenTipNeighbors: false, out _);
          bool reachB = reachA && TraverseBoatComponent(boatB, kv.Key, includeOpenTipNeighbors: false, out _);
          if (reachB)
          {
            return true;
          }
        }
      }
      return false;
    }

    private bool TraverseBoatComponent(int boatN, Cell? targetCell, bool includeOpenTipNeighbors, out int placedCount)
    {
      placedCount = 0;
      Level level = board != null ? board.CurrentLevel : null;
      BoatDef boat = FindBoatDef(level, boatN);
      if (level == null || boat == null) return false;

      _connectQueue.Clear();
      _connectVisited.Clear();
      _connectQueue.Enqueue(boat.Start);
      _connectVisited.Add(boat.Start);

      while (_connectQueue.Count > 0)
      {
        Cell cur = _connectQueue.Dequeue();
        if (_engine.TryGetPlacedPiece(cur, out _))
        {
          placedCount++;
        }
        if (targetCell.HasValue && cur == targetCell.Value)
        {
          return true;
        }

        Dir[] sides = GetCellSides(level, cur);
        if (sides == null) continue;

        for (int i = 0; i < sides.Length; i++)
        {
          Dir d = sides[i];
          Cell nb = cur + d.Delta();
          if (!level.InBounds(nb)) continue;

          if (includeOpenTipNeighbors && targetCell.HasValue && nb == targetCell.Value && _engine.IsWalkableDrawCell(nb))
          {
            return true;
          }

          if (_connectVisited.Contains(nb)) continue;

          Dir[] nbSides = GetCellSides(level, nb);
          if (nbSides != null && HasSideDir(nbSides, d.Opp()))
          {
            _connectVisited.Add(nb);
            _connectQueue.Enqueue(nb);
          }
        }
      }

      return false;
    }

    private static BoatDef FindBoatDef(Level level, int boatN)
    {
      if (level == null || level.Boats == null) return null;
      for (int i = 0; i < level.Boats.Count; i++)
      {
        if (level.Boats[i].N == boatN) return level.Boats[i];
      }
      return null;
    }

    /// <summary>Returns true if at least one player-placed waterway tile connects back to the specified boat start cell.</summary>
    public bool IsPieceConnectedToBoat(int boatN) => CountPlacedPiecesConnectedToBoat(boatN) > 0;

    private Dir[] GetCellSides(Level level, Cell cell)
    {
      if (_engine.TryGetPlacedPiece(cell, out PlacedPiece placed))
      {
        return placed.Sides;
      }

      Tile t = level.Grid[cell.X, cell.Y];
      if (t != null && t.Kind != TileKind.Empty && t.Kind != TileKind.Bank && t.Kind != TileKind.Mother)
      {
        return t.Sides;
      }
      return null;
    }

    private static bool HasSideDir(Dir[] sides, Dir target)
    {
      for (int i = 0; i < sides.Length; i++)
      {
        if (sides[i] == target) return true;
      }
      return false;
    }

    private void UpdateLastDrawnPieceTracking(PathEditDiff diff)
    {
      if (diff.AddedOrUpdatedPieces != null && diff.AddedOrUpdatedPieces.Count > 0)
      {
        _lastDrawnPieceCell = diff.AddedOrUpdatedPieces[diff.AddedOrUpdatedPieces.Count - 1];
        _hasLastDrawnPiece = true;
        return;
      }

      if (_hasLastDrawnPiece && _engine.TryGetPlacedPiece(_lastDrawnPieceCell, out _))
      {
        return;
      }

      foreach (var kv in _engine.PlacedPieces)
      {
        _lastDrawnPieceCell = kv.Key;
        _hasLastDrawnPiece = true;
        return;
      }

      _hasLastDrawnPiece = false;
      _lastDrawnPieceCell = default;
    }

    private void ClearViewObjectsOnly()
    {
      foreach (var kv in _views)
      {
        if (kv.Value != null) Destroy(kv.Value);
      }
      foreach (var kv in _anchorViews)
      {
        if (kv.Value != null) Destroy(kv.Value);
      }
      _views.Clear();
      _viewRenderers.Clear();
      _anchorViews.Clear();
    }

    private bool TryRaycastWorld(out Vector3 hitWorld, out Cell cell)
    {
      if (!_mainCamLookedUp && _mainCam == null)
      {
        _mainCamLookedUp = true;
        _mainCam = Camera.main;
      }
      if (_mainCam == null)
      {
        hitWorld = default;
        cell = default;
        return false;
      }
      Ray ray = _mainCam.ScreenPointToRay(Input.mousePosition);
      if (_waterPlane.Raycast(ray, out float enter))
      {
        hitWorld = ray.GetPoint(enter);
        cell = GridCoords.WorldToCell(hitWorld);
        return true;
      }
      hitWorld = default;
      cell = default;
      return false;
    }

    private static bool IsPointerOverUI()
    {
      if (EventSystem.current == null) return false;
      if (Input.touchCount > 0)
      {
        return EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
      }
      return EventSystem.current.IsPointerOverGameObject();
    }

#if UNITY_EDITOR
    public void EditorBeginStroke(Cell startCell)
    {
      SyncBoardIfNeeded();
      _engine.SetMode(EditToolMode.Place);
      _engine.BeginStroke(startCell, isErase: false);
    }

    public bool EditorStepStroke(Cell from, Cell to)
    {
      SyncBoardIfNeeded();
      PathEditDiff diff = _engine.StepPlace(from, to);
      ApplyEditDiff(diff);
      return diff.Moved;
    }

    public void EditorEndStroke()
    {
      ApplyEditDiff(_engine.EndStroke());
      OnStrokeEnded?.Invoke();
    }
#endif
  }
}
