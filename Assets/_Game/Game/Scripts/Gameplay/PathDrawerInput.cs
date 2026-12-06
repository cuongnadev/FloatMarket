using System;
using System.Collections.Generic;
using GheGame.Core;
using GheGame.Game.Audio;
using GheGame.Game.Board;
using GheGame.Game.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GheGame.Game.Gameplay
{
  public enum EditToolMode
  {
    Place,  // Chế độ Đặt / Bẻ cong / Tạo ngã 3 / Xoay (↓)
    Erase,  // Chế độ Xóa luồng hoặc Nhấc Neo (↑)
    Anchor  // Chế độ Thả / Nhấc Mỏ Neo (hãm ghe chờ 2 tick)
  }

  /// <summary>
  /// Hệ thống vẽ luồng &amp; thả Mỏ Neo thống nhất kiểu Railbound (M3 Polished):
  /// - Nội suy Manhattan thông minh: vuốt cực nhanh trên Mobile không bao giờ rớt ô &amp; tự né bờ cát.
  /// - Con trỏ khung sáng đổi màu theo chế độ (Xanh ngọc = Đặt, Đỏ = Xóa/Hết mảnh, Vàng = Đặt Mỏ Neo hợp lệ).
  /// - Âm thanh đặt luồng tăng dần cao độ khi kéo chuỗi + Rung Haptic nhẹ trên Android.
  /// </summary>
  public class PathDrawerInput : MonoBehaviour
  {
    private sealed class BoardSnapshot
    {
      public readonly List<PlacedPiece> Pieces;
      public readonly List<Cell> Anchors;

      public BoardSnapshot(List<PlacedPiece> pieces, List<Cell> anchors)
      {
        Pieces = pieces;
        Anchors = anchors;
      }
    }

    [SerializeField] private BoardBuilder3D board;

    public bool InputEnabled { get; set; } = true;
    public EditToolMode CurrentMode { get; private set; } = EditToolMode.Place;

    public event Action OnBoardEdited;
    public event Action<EditToolMode> OnModeChanged;
    public event Action OnBudgetDepleted;

    private readonly Dictionary<Cell, PlacedPiece> _placed = new Dictionary<Cell, PlacedPiece>();
    private readonly Dictionary<Cell, GameObject> _views = new Dictionary<Cell, GameObject>();
    private readonly Dictionary<Cell, Dir> _entryDirs = new Dictionary<Cell, Dir>();
    private readonly HashSet<Cell> _anchors = new HashSet<Cell>();
    private readonly Dictionary<Cell, GameObject> _anchorViews = new Dictionary<Cell, GameObject>();
    private readonly Stack<BoardSnapshot> _undoStack = new Stack<BoardSnapshot>();
    private readonly Stack<BoardSnapshot> _redoStack = new Stack<BoardSnapshot>();
    private readonly List<Cell> _stepBuffer = new List<Cell>(12);

    private readonly Plane _waterPlane = new Plane(Vector3.up, new Vector3(0f, -0.044f, 0f));

    private static readonly Dir[][] TwoWayOrientations =
    {
      new[] { Dir.W, Dir.E },
      new[] { Dir.N, Dir.S },
      new[] { Dir.E, Dir.S },
      new[] { Dir.S, Dir.W },
      new[] { Dir.W, Dir.N },
      new[] { Dir.N, Dir.E }
    };

    private static readonly Color CursorColorPlace = new Color(0.70f, 0.99f, 0.98f, 0.85f);
    private static readonly Color CursorColorErase = new Color(0.95f, 0.34f, 0.27f, 0.88f);
    private static readonly Color CursorColorAnchor = new Color(0.99f, 0.82f, 0.28f, 0.92f);
    private static readonly Color CursorColorWarn = new Color(0.95f, 0.42f, 0.30f, 0.65f);

    private bool _isDragging;
    private bool _strokeIsErase;
    private bool _movedDuringDrag;
    private int _strokePlaceCombo;
    private Cell _lastCell;
    private Cell? _prevCell;

    // Con trỏ sáng báo ô dưới tay / chuột (gắn trực tiếp dưới PathDrawerInput để sống qua mọi màn)
    private static Sprite _cursorSprite;
    private GameObject _cursorObj;
    private SpriteRenderer _cursorSr;
    private bool _cursorHasTarget;
    private Camera _mainCam;

    public int MaxTotalBudget
    {
      get
      {
        if (board == null || board.CurrentLevel == null) return 0;
        Budget b = board.CurrentLevel.Budget;
        return b.Straight + b.Curve;
      }
    }

    public int TotalUsed => _placed.Count;
    public int TotalRemaining => Mathf.Max(0, MaxTotalBudget - TotalUsed);

    public int MaxAnchorBudget => board != null && board.CurrentLevel != null ? board.CurrentLevel.Budget.Anchor : 0;
    public int AnchorsUsed => _anchors.Count;
    public int AnchorsRemaining => Mathf.Max(0, MaxAnchorBudget - AnchorsUsed);
    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;

    private void Awake()
    {
      CreateCursorHighlight();
    }

    private void OnDisable()
    {
      HideCursor();
      _isDragging = false;
      _prevCell = null;
    }

    public void SetMode(EditToolMode mode)
    {
      if (mode == EditToolMode.Anchor && MaxAnchorBudget <= 0) return;
      if (CurrentMode == mode) return;
      CurrentMode = mode;
      HapticFeedback.LightTap();
      OnModeChanged?.Invoke(CurrentMode);
    }

    private void Update()
    {
      if (!InputEnabled || CloudTransition.IsTransitioning || GameGuideController.IsOpen || RadioWheelUI.IsModalOpen || board == null || board.CurrentLevel == null)
      {
        HideCursor();
        _isDragging = false;
        return;
      }

      UpdateCursorHighlight();

      bool leftDown = Input.GetMouseButtonDown(0);
      bool rightDown = Input.GetMouseButtonDown(1);

      if (leftDown || rightDown)
      {
        if (IsPointerOverUI())
          return;

        if (TryRaycastCell(out Cell cell) && board.CurrentLevel.InBounds(cell))
        {
          if (!rightDown && CurrentMode == EditToolMode.Anchor)
          {
            ToggleAnchorAt(cell);
            return;
          }

          _isDragging = true;
          _strokeIsErase = rightDown || CurrentMode == EditToolMode.Erase;
          _movedDuringDrag = false;
          _strokePlaceCombo = 0;
          _lastCell = cell;
          _prevCell = null;

          if (_strokeIsErase)
          {
            HandleEraseAt(cell);
          }
        }
      }
      else if (_isDragging && (Input.GetMouseButton(0) || Input.GetMouseButton(1)))
      {
        if (TryRaycastCell(out Cell cell) && cell != _lastCell && board.CurrentLevel.InBounds(cell))
        {
          if (BuildManhattanSteps(_lastCell, cell, _stepBuffer))
          {
            for (int i = 0; i < _stepBuffer.Count; i++)
            {
              Cell next = _stepBuffer[i];
              if (_strokeIsErase)
              {
                HandleEraseAt(next);
                _movedDuringDrag = true;
                _lastCell = next;
              }
              else if (TryGetStepDir(_lastCell, next, out Dir moveDir))
              {
                HandlePlaceStep(_lastCell, next, moveDir);
                _movedDuringDrag = true;
                _prevCell = _lastCell;
                _lastCell = next;
              }
            }
          }
        }
      }
      else if (_isDragging && (Input.GetMouseButtonUp(0) || Input.GetMouseButtonUp(1)))
      {
        if (!_movedDuringDrag && !_strokeIsErase)
        {
          HandleTapPlace(_lastCell);
        }
        _isDragging = false;
        _prevCell = null;
        _strokePlaceCombo = 0;
      }
    }

    // ==================== NỘI SUY VUỐT NHANH MANHATTAN (M3) ====================

    private bool BuildManhattanSteps(Cell from, Cell to, List<Cell> output)
    {
      output.Clear();
      int dist = Mathf.Abs(to.X - from.X) + Mathf.Abs(to.Y - from.Y);
      if (dist <= 0 || dist > 8) return false;

      if (dist == 1)
      {
        output.Add(to);
        return true;
      }

      Cell cur = from;
      Cell? prev = _prevCell;
      Level level = board.CurrentLevel;

      for (int guard = 0; guard < dist; guard++)
      {
        int dx = to.X - cur.X;
        int dy = to.Y - cur.Y;
        if (dx == 0 && dy == 0) break;

        Cell next;
        if (dx != 0 && dy == 0)
        {
          next = new Cell(cur.X + (dx > 0 ? 1 : -1), cur.Y);
        }
        else if (dy != 0 && dx == 0)
        {
          next = new Cell(cur.X, cur.Y + (dy > 0 ? 1 : -1));
        }
        else
        {
          // Đi chéo: ưu tiên ô nước trống (né bờ cát Bank), nếu cả hai hợp lệ thì giữ hướng kéo hiện tại
          Cell candX = new Cell(cur.X + (dx > 0 ? 1 : -1), cur.Y);
          Cell candY = new Cell(cur.X, cur.Y + (dy > 0 ? 1 : -1));

          bool xOpen = IsWalkableDrawCell(level, candX);
          bool yOpen = IsWalkableDrawCell(level, candY);

          if (xOpen && !yOpen)
          {
            next = candX;
          }
          else if (yOpen && !xOpen)
          {
            next = candY;
          }
          else if (prev.HasValue)
          {
            bool wasHorizontal = prev.Value.Y == cur.Y;
            next = wasHorizontal ? candX : candY;
          }
          else
          {
            next = Mathf.Abs(dx) >= Mathf.Abs(dy) ? candX : candY;
          }
        }

        if (!level.InBounds(next)) break;
        output.Add(next);
        prev = cur;
        cur = next;
      }

      return output.Count > 0;
    }

    private static bool IsWalkableDrawCell(Level level, Cell c)
    {
      if (!level.InBounds(c)) return false;
      TileKind k = level.Grid[c.X, c.Y].Kind;
      return k != TileKind.Bank && k != TileKind.Mother;
    }

    // ==================== CON TRỎ KHUNG SÁNG BÁO Ô (M3) ====================

    private void CreateCursorHighlight()
    {
      if (_cursorSprite == null) _cursorSprite = CreateCursorFrameSprite(128);
      _cursorObj = new GameObject("TileCursorHighlight");
      _cursorObj.transform.SetParent(transform, false);
      _cursorObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

      _cursorSr = _cursorObj.AddComponent<SpriteRenderer>();
      _cursorSr.sprite = _cursorSprite;
      _cursorSr.sortingOrder = 4;
      _cursorObj.SetActive(false);
    }

    private void HideCursor()
    {
      if (_cursorObj != null && _cursorObj.activeSelf)
        _cursorObj.SetActive(false);
      _cursorHasTarget = false;
    }

    private void UpdateCursorHighlight()
    {
      if (_cursorObj == null || _cursorSr == null) return;

      // Trên Mobile chỉ hiện con trỏ khi ngón tay đang chạm/kéo; trên PC hiện ngay khi rê chuột
      bool pointerActive = !Application.isMobilePlatform || _isDragging || Input.touchCount > 0;
      if (!pointerActive || (!_isDragging && IsPointerOverUI()))
      {
        HideCursor();
        return;
      }

      if (!TryRaycastCell(out Cell cell) || !board.CurrentLevel.InBounds(cell))
      {
        HideCursor();
        return;
      }

      if (!TryGetCursorColor(cell, out Color col))
      {
        HideCursor();
        return;
      }

      Vector3 targetWorld = GridCoords.CellToWorld(cell, -0.041f);
      if (!_cursorObj.activeSelf || !_cursorHasTarget)
      {
        _cursorObj.transform.position = targetWorld;
        _cursorObj.SetActive(true);
        _cursorHasTarget = true;
      }
      else
      {
        _cursorObj.transform.position = Vector3.Lerp(_cursorObj.transform.position, targetWorld, Mathf.Clamp01(Time.deltaTime * 28f));
      }

      float pulse = 0.96f + Mathf.Sin(Time.unscaledTime * 7f) * 0.035f;
      _cursorObj.transform.localScale = new Vector3(pulse, pulse, 1f);
      _cursorSr.color = col;
    }

    private bool TryGetCursorColor(Cell cell, out Color color)
    {
      Level level = board.CurrentLevel;
      Tile tile = level.Grid[cell.X, cell.Y];

      bool eraseMode = _isDragging ? _strokeIsErase : (CurrentMode == EditToolMode.Erase);
      if (eraseMode)
      {
        if (_anchors.Contains(cell) || _placed.ContainsKey(cell))
        {
          color = CursorColorErase;
          return true;
        }
        color = default;
        return false;
      }

      if (CurrentMode == EditToolMode.Anchor)
      {
        if (_anchors.Contains(cell) || CanPlaceAnchorAt(cell))
        {
          color = (_anchors.Contains(cell) || AnchorsRemaining > 0) ? CursorColorAnchor : CursorColorWarn;
          return true;
        }
        color = default;
        return false;
      }

      // Chế độ Đặt luồng: chỉ hiện trên ô nước trống (Empty)
      if (tile.Kind == TileKind.Empty)
      {
        bool canModify = _placed.ContainsKey(cell) || TotalRemaining > 0;
        color = canModify ? CursorColorPlace : CursorColorWarn;
        return true;
      }

      color = default;
      return false;
    }

    private static Sprite CreateCursorFrameSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      var pixels = new Color32[size * size];
      for (int y = 0; y < size; y++)
      {
        float ny = Mathf.Abs((y / (float)(size - 1)) * 2f - 1f);
        for (int x = 0; x < size; x++)
        {
          float nx = Mathf.Abs((x / (float)(size - 1)) * 2f - 1f);

          // Khung vuông bo tròn mềm với lòng bán trong suốt siêu nhẹ
          float cornerR = 0.22f;
          float bx = Mathf.Max(nx - (0.92f - cornerR), 0f);
          float by = Mathf.Max(ny - (0.92f - cornerR), 0f);
          float sd = Mathf.Sqrt(bx * bx + by * by) - cornerR;

          float outerMask = Mathf.Clamp01(-sd / 0.045f);
          float ringMask = Mathf.Clamp01(1f - Mathf.Abs(sd + 0.045f) / 0.055f);
          float fillMask = outerMask * 0.16f;
          float alpha = Mathf.Clamp01(Mathf.Max(ringMask * 0.92f, fillMask) * outerMask);

          pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    // ==================== LOGIC VẼ LUỒNG & MỎ NEO ====================

    private void HandleEraseAt(Cell cell)
    {
      if (_anchors.Contains(cell))
      {
        RemoveAnchor(cell, recordUndo: true);
      }
      else if (_placed.ContainsKey(cell))
      {
        RemovePiece(cell, recordUndo: true);
      }
    }

    private void ToggleAnchorAt(Cell cell)
    {
      if (_anchors.Contains(cell))
      {
        RemoveAnchor(cell, recordUndo: true);
        return;
      }

      if (!CanPlaceAnchorAt(cell)) return;

      if (AnchorsUsed >= MaxAnchorBudget)
      {
        AudioManager.PlayBudgetEmpty();
        HapticFeedback.ErrorBuzz();
        OnBudgetDepleted?.Invoke();
        return;
      }

      PushCurrentSnapshot();
      SpawnAnchorInternal(cell, animate: true);
      OnBoardEdited?.Invoke();
    }

    /// <summary>Khớp quy tắc Validator.cs: đặt trên ô luồng thẳng, không đặt lên ô xuất phát hoặc bến ghép.</summary>
    private bool CanPlaceAnchorAt(Cell cell)
    {
      Level level = board.CurrentLevel;
      if (!level.InBounds(cell)) return false;

      for (int i = 0; i < level.Boats.Count; i++)
      {
        if (level.Boats[i].Start == cell) return false;
      }
      for (int i = 0; i < level.Slots.Count; i++)
      {
        if (level.Slots[i].Pos == cell) return false;
      }

      if (_placed.TryGetValue(cell, out PlacedPiece piece))
      {
        return piece.Sides != null && piece.Sides.Length == 2 && piece.Sides[0] == piece.Sides[1].Opp();
      }

      Tile t = level.Grid[cell.X, cell.Y];
      return t.Kind == TileKind.Channel && t.Sides.Length == 2 && t.Sides[0] == t.Sides[1].Opp();
    }

    private void SpawnAnchorInternal(Cell cell, bool animate)
    {
      _anchors.Add(cell);
      GameObject view = board.SpawnAnchorVisual(cell);
      if (view != null)
      {
        _anchorViews[cell] = view;
        if (animate)
        {
          AudioManager.PlayDropAnchor();
          HapticFeedback.MediumTap();
          GameplayVFX.DropAnchor(view.transform, GridCoords.CellToWorld(cell, -0.042f));
        }
      }
    }

    public void RemoveAnchor(Cell cell, bool recordUndo = true)
    {
      if (!_anchors.Contains(cell)) return;
      if (recordUndo) PushCurrentSnapshot();

      _anchors.Remove(cell);
      if (_anchorViews.TryGetValue(cell, out GameObject view) && view != null)
      {
        Destroy(view);
      }
      _anchorViews.Remove(cell);
      AudioManager.PlayEraseTrack();
      HapticFeedback.LightTap();
      GameplayVFX.SpawnWaterRipple(GridCoords.CellToWorld(cell, -0.042f), maxScale: 0.85f, duration: 0.28f, alpha: 0.45f);
      OnBoardEdited?.Invoke();
    }

    private void HandlePlaceStep(Cell from, Cell to, Dir moveDir)
    {
      if (_prevCell.HasValue && to == _prevCell.Value && _placed.ContainsKey(from))
      {
        RemovePiece(from, recordUndo: true);
        return;
      }

      Level level = board.CurrentLevel;
      Dir backDir = moveDir.Opp();

      // 1. CẬP NHẬT Ô RỜI ĐI ('from')
      if (level.Grid[from.X, from.Y].Kind == TileKind.Empty)
      {
        if (!_placed.TryGetValue(from, out PlacedPiece oldFrom))
        {
          TryApplyPiece(from, new[] { backDir, moveDir }, null, null, recordUndo: true);
        }
        else if (oldFrom.Sides.Length == 2)
        {
          Dir entry = _entryDirs.TryGetValue(from, out Dir savedEntry) && savedEntry != moveDir
              ? savedEntry
              : (oldFrom.Sides[0] == moveDir ? oldFrom.Sides[1] : oldFrom.Sides[0]);

          Dir otherOld = oldFrom.Sides[0] == entry ? oldFrom.Sides[1] : oldFrom.Sides[0];

          if (otherOld == moveDir)
          {
            // Vẫn đi thẳng theo hướng cũ -> giữ nguyên
          }
          else if (IsConnectedToNeighbor(from, otherOld))
          {
            var sides3 = new[] { entry, otherOld, moveDir };
            Dir trunk = ChooseBestTrunk(from, sides3, preferredOut: moveDir);
            Dir switchOut = FindSwitchBranch(sides3, trunk, preferredBranch: otherOld);
            TryApplyPiece(from, sides3, trunk, switchOut, recordUndo: true);
          }
          else
          {
            TryApplyPiece(from, new[] { entry, moveDir }, null, null, recordUndo: true);
          }
        }
        else if (oldFrom.Sides.Length == 3)
        {
          if (IsStraightEndOfMerge(oldFrom.Sides, moveDir))
          {
            Dir switchOut = FindSwitchBranch(oldFrom.Sides, moveDir, oldFrom.SwitchOut);
            TryApplyPiece(from, oldFrom.Sides, moveDir, switchOut, recordUndo: true);
          }
        }
      }

      // 2. CẬP NHẬT Ô ĐÍCH ('to')
      if (level.Grid[to.X, to.Y].Kind == TileKind.Empty)
      {
        _entryDirs[to] = backDir;

        if (!_placed.TryGetValue(to, out PlacedPiece oldTo))
        {
          TryApplyPiece(to, new[] { backDir, moveDir }, null, null, recordUndo: true);
        }
        else if (oldTo.Sides.Length == 2 && !GridCoords.HasDir(oldTo.Sides, backDir))
        {
          var sides3 = new[] { oldTo.Sides[0], oldTo.Sides[1], backDir };
          Dir trunk = ChooseBestTrunk(to, sides3, preferredOut: null);
          Dir switchOut = FindSwitchBranch(sides3, trunk, preferredBranch: null);
          TryApplyPiece(to, sides3, trunk, switchOut, recordUndo: true);
        }
      }
    }

    private void HandleTapPlace(Cell cell)
    {
      Level level = board.CurrentLevel;
      if (!level.InBounds(cell) || level.Grid[cell.X, cell.Y].Kind != TileKind.Empty)
        return;

      if (_placed.TryGetValue(cell, out PlacedPiece existing))
      {
        if (existing.Sides.Length == 3)
        {
          Dir curTrunk = existing.MergeOut ?? FindStraightPair(existing.Sides, out _);
          Dir newTrunk = curTrunk.Opp();
          Dir newSwitch = FindSwitchBranch(existing.Sides, newTrunk, null);
          TryApplyPiece(cell, existing.Sides, newTrunk, newSwitch, recordUndo: true);
          return;
        }

        int idx = FindTwoWayIndex(existing.Sides);
        Dir[] next = TwoWayOrientations[(idx + 1) % TwoWayOrientations.Length];
        TryApplyPiece(cell, next, null, null, recordUndo: true);
        return;
      }

      List<Dir> connected = FindConnectedNeighborDirs(cell);
      if (connected.Count >= 3)
      {
        var sides3 = new[] { connected[0], connected[1], connected[2] };
        Dir trunk = ChooseBestTrunk(cell, sides3, null);
        Dir sw = FindSwitchBranch(sides3, trunk, null);
        TryApplyPiece(cell, sides3, trunk, sw, recordUndo: true);
      }
      else if (connected.Count == 2)
      {
        TryApplyPiece(cell, new[] { connected[0], connected[1] }, null, null, recordUndo: true);
      }
      else if (connected.Count == 1)
      {
        TryApplyPiece(cell, new[] { connected[0], connected[0].Opp() }, null, null, recordUndo: true);
      }
      else
      {
        TryApplyPiece(cell, new[] { Dir.W, Dir.E }, null, null, recordUndo: true);
      }
    }

    private bool TryApplyPiece(Cell cell, Dir[] sides, Dir? mergeOut, Dir? switchOut, bool recordUndo)
    {
      if (sides == null || (sides.Length != 2 && sides.Length != 3)) return false;

      bool hasOld = _placed.TryGetValue(cell, out PlacedPiece oldPiece);
      if (hasOld && IsSamePiece(oldPiece, sides, mergeOut, switchOut))
        return true;

      if (!hasOld && TotalUsed >= MaxTotalBudget)
      {
        AudioManager.PlayBudgetEmpty();
        HapticFeedback.ErrorBuzz();
        OnBudgetDepleted?.Invoke();
        return false;
      }

      if (recordUndo) PushCurrentSnapshot();

      if (_views.TryGetValue(cell, out GameObject oldView) && oldView != null)
      {
        Destroy(oldView);
      }

      var sidesCopy = new Dir[sides.Length];
      Array.Copy(sides, sidesCopy, sides.Length);
      bool isStraight = sidesCopy.Length == 2 && sidesCopy[0] == sidesCopy[1].Opp();
      bool isCurve = sidesCopy.Length == 2 && !isStraight;

      // Nếu bẻ ô đang có Neo sang Cong hoặc Ngã 3 -> tự nhấc Neo trả Budget
      if (!isStraight && _anchors.Contains(cell))
      {
        _anchors.Remove(cell);
        if (_anchorViews.TryGetValue(cell, out GameObject av) && av != null) Destroy(av);
        _anchorViews.Remove(cell);
      }

      _placed[cell] = new PlacedPiece(cell, isCurve, sidesCopy, mergeOut, switchOut);
      _views[cell] = board.BuildChannelVisual(cell, sidesCopy, isFixed: false, board.DynamicRoot, mergeOut);
      GameplayVFX.PopTrack(_views[cell].transform);
      AudioManager.PlayPlaceTrack(_strokePlaceCombo++);
      HapticFeedback.LightTap();
      GameplayVFX.SpawnWaterRipple(GridCoords.CellToWorld(cell, -0.042f), maxScale: 1.15f, duration: 0.38f);
      OnBoardEdited?.Invoke();
      return true;
    }

    public void RemovePiece(Cell cell, bool recordUndo = true)
    {
      if (!_placed.ContainsKey(cell)) return;
      if (recordUndo) PushCurrentSnapshot();

      _placed.Remove(cell);
      _entryDirs.Remove(cell);
      if (_views.TryGetValue(cell, out GameObject view) && view != null)
      {
        Destroy(view);
      }
      _views.Remove(cell);

      if (_anchors.Contains(cell))
      {
        _anchors.Remove(cell);
        if (_anchorViews.TryGetValue(cell, out GameObject av) && av != null) Destroy(av);
        _anchorViews.Remove(cell);
      }

      AudioManager.PlayEraseTrack();
      HapticFeedback.LightTap();
      GameplayVFX.SpawnWaterRipple(GridCoords.CellToWorld(cell, -0.042f), maxScale: 0.85f, duration: 0.28f, alpha: 0.45f);
      OnBoardEdited?.Invoke();
    }

    public void ClearAllPieces(bool recordUndo = true)
    {
      if (_placed.Count == 0 && _anchors.Count == 0) return;
      if (recordUndo) PushCurrentSnapshot();
      ClearVisualsOnly();
      HapticFeedback.LightTap();
      OnBoardEdited?.Invoke();
    }

    public void Undo()
    {
      if (_undoStack.Count == 0 || board == null) return;

      _redoStack.Push(CaptureCurrentSnapshot());
      BoardSnapshot prev = _undoStack.Pop();
      ApplySnapshot(prev);

      AudioManager.PlayButtonClick();
      HapticFeedback.LightTap();
      OnBoardEdited?.Invoke();
    }

    public void Redo()
    {
      if (_redoStack.Count == 0 || board == null) return;

      _undoStack.Push(CaptureCurrentSnapshot());
      BoardSnapshot next = _redoStack.Pop();
      ApplySnapshot(next);

      AudioManager.PlayButtonClick();
      HapticFeedback.LightTap();
      OnBoardEdited?.Invoke();
    }

    public void ResetForNewLevel()
    {
      _undoStack.Clear();
      _redoStack.Clear();
      ClearVisualsOnly();
      HideCursor();
      _isDragging = false;
      _prevCell = null;
      CurrentMode = EditToolMode.Place;
      OnModeChanged?.Invoke(CurrentMode);
      OnBoardEdited?.Invoke();
    }

    private void ApplySnapshot(BoardSnapshot snap)
    {
      ClearVisualsOnly();

      for (int i = 0; i < snap.Pieces.Count; i++)
      {
        PlacedPiece p = snap.Pieces[i];
        var sidesCopy = new Dir[p.Sides.Length];
        Array.Copy(p.Sides, sidesCopy, p.Sides.Length);
        _placed[p.Pos] = new PlacedPiece(p.Pos, p.IsCurve, sidesCopy, p.MergeOut, p.SwitchOut);
        _views[p.Pos] = board.BuildChannelVisual(p.Pos, sidesCopy, isFixed: false, board.DynamicRoot, p.MergeOut);
      }

      for (int i = 0; i < snap.Anchors.Count; i++)
      {
        SpawnAnchorInternal(snap.Anchors[i], animate: false);
      }
    }

    private BoardSnapshot CaptureCurrentSnapshot()
    {
      var snapPieces = new List<PlacedPiece>(_placed.Count);
      foreach (var kv in _placed)
      {
        PlacedPiece p = kv.Value;
        var copy = new Dir[p.Sides.Length];
        Array.Copy(p.Sides, copy, p.Sides.Length);
        snapPieces.Add(new PlacedPiece(p.Pos, p.IsCurve, copy, p.MergeOut, p.SwitchOut));
      }
      var snapAnchors = new List<Cell>(_anchors);
      return new BoardSnapshot(snapPieces, snapAnchors);
    }

    private void PushCurrentSnapshot()
    {
      _undoStack.Push(CaptureCurrentSnapshot());
      _redoStack.Clear();
    }

    public Placement BuildPlacement()
    {
      var placement = new Placement();
      foreach (var kv in _placed)
      {
        placement.Pieces.Add(kv.Value);
      }
      foreach (Cell anchorCell in _anchors)
      {
        placement.Anchors.Add(anchorCell);
      }
      return placement;
    }

    /// <summary>Kiểm tra người chơi đã đặt đúng mảnh luồng khớp với mảnh đáp án gợi ý chưa.</summary>
    public bool MatchesSolutionPiece(PlacedPiece target)
    {
      if (target == null || target.Sides == null) return false;
      if (!_placed.TryGetValue(target.Pos, out PlacedPiece placed)) return false;
      if (placed.Sides == null || placed.Sides.Length != target.Sides.Length) return false;

      for (int i = 0; i < target.Sides.Length; i++)
      {
        if (!GridCoords.HasDir(placed.Sides, target.Sides[i])) return false;
      }

      if (target.Sides.Length == 3 && target.MergeOut.HasValue && placed.MergeOut != target.MergeOut)
        return false;

      return true;
    }

    /// <summary>Kiểm tra người chơi đã thả Mỏ Neo tại ô cell chưa.</summary>
    public bool HasAnchorAt(Cell cell) => _anchors.Contains(cell);

    private void ClearVisualsOnly()
    {
      foreach (var kv in _views)
      {
        if (kv.Value != null) Destroy(kv.Value);
      }
      foreach (var kv in _anchorViews)
      {
        if (kv.Value != null) Destroy(kv.Value);
      }
      _placed.Clear();
      _views.Clear();
      _entryDirs.Clear();
      _anchors.Clear();
      _anchorViews.Clear();
    }

    private bool IsConnectedToNeighbor(Cell cell, Dir dir)
    {
      Level level = board.CurrentLevel;
      Cell nb = cell + dir.Delta();
      if (!level.InBounds(nb)) return false;

      Dir needSide = dir.Opp();
      Tile nt = level.Grid[nb.X, nb.Y];
      if (nt.HasSide(needSide)) return true;

      if (_placed.TryGetValue(nb, out PlacedPiece np) && GridCoords.HasDir(np.Sides, needSide))
        return true;

      return false;
    }

    private List<Dir> FindConnectedNeighborDirs(Cell cell)
    {
      var result = new List<Dir>(4);
      Dir[] allDirs = { Dir.W, Dir.E, Dir.N, Dir.S };
      for (int i = 0; i < allDirs.Length; i++)
      {
        if (IsConnectedToNeighbor(cell, allDirs[i]))
          result.Add(allDirs[i]);
      }
      return result;
    }

    private Dir ChooseBestTrunk(Cell cell, Dir[] sides3, Dir? preferredOut)
    {
      Dir a = FindStraightPair(sides3, out Dir b);
      if (preferredOut.HasValue && (preferredOut.Value == a || preferredOut.Value == b))
        return preferredOut.Value;

      if (board.CurrentLevel.Mother.HasValue)
      {
        Cell m = board.CurrentLevel.Mother.Value;
        Cell aPos = cell + a.Delta();
        Cell bPos = cell + b.Delta();
        int distA = Mathf.Abs(m.X - aPos.X) + Mathf.Abs(m.Y - aPos.Y);
        int distB = Mathf.Abs(m.X - bPos.X) + Mathf.Abs(m.Y - bPos.Y);
        return distA <= distB ? a : b;
      }
      return a;
    }

    private static Dir FindStraightPair(Dir[] sides3, out Dir opposite)
    {
      for (int i = 0; i < sides3.Length; i++)
      {
        for (int j = i + 1; j < sides3.Length; j++)
        {
          if (sides3[i] == sides3[j].Opp())
          {
            opposite = sides3[j];
            return sides3[i];
          }
        }
      }
      opposite = sides3[1];
      return sides3[0];
    }

    private static bool IsStraightEndOfMerge(Dir[] sides3, Dir dir)
    {
      Dir a = FindStraightPair(sides3, out Dir b);
      return dir == a || dir == b;
    }

    private static Dir FindSwitchBranch(Dir[] sides3, Dir trunk, Dir? preferredBranch)
    {
      if (preferredBranch.HasValue && preferredBranch.Value != trunk && GridCoords.HasDir(sides3, preferredBranch.Value))
        return preferredBranch.Value;
      return trunk.Opp();
    }

    private static bool IsSamePiece(PlacedPiece old, Dir[] newSides, Dir? mergeOut, Dir? switchOut)
    {
      if (old.Sides.Length != newSides.Length) return false;
      if (old.MergeOut != mergeOut || old.SwitchOut != switchOut) return false;
      for (int i = 0; i < newSides.Length; i++)
        if (!GridCoords.HasDir(old.Sides, newSides[i])) return false;
      return true;
    }

    private static int FindTwoWayIndex(Dir[] sides)
    {
      for (int i = 0; i < TwoWayOrientations.Length; i++)
      {
        Dir[] o = TwoWayOrientations[i];
        if (GridCoords.HasDir(sides, o[0]) && GridCoords.HasDir(sides, o[1])) return i;
      }
      return 0;
    }

    private bool TryRaycastCell(out Cell cell)
    {
      if (_mainCam == null) _mainCam = Camera.main;
      if (_mainCam == null) { cell = default; return false; }
      Ray ray = _mainCam.ScreenPointToRay(Input.mousePosition);
      if (_waterPlane.Raycast(ray, out float enter))
      {
        cell = GridCoords.WorldToCell(ray.GetPoint(enter));
        return true;
      }
      cell = default;
      return false;
    }

    private static bool TryGetStepDir(Cell from, Cell to, out Dir dir)
    {
      int dx = to.X - from.X;
      int dy = to.Y - from.Y;
      if (dx == 1 && dy == 0) { dir = Dir.E; return true; }
      if (dx == -1 && dy == 0) { dir = Dir.W; return true; }
      if (dx == 0 && dy == 1) { dir = Dir.S; return true; }
      if (dx == 0 && dy == -1) { dir = Dir.N; return true; }
      dir = Dir.E;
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
  }
}