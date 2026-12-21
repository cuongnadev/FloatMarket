using System;
using System.Collections.Generic;

namespace GheGame.Core
{
    public enum EditToolMode
    {
        Place,  // Place / bend / smooth-backtrack / 3-way merge mode
        Erase,  // Batch erase waterway tiles or lift anchors mode
        Anchor  // Drop / lift Anchors (pause boats for 2 ticks) mode
    }

    public sealed class PathEditDiff
    {
        public bool Moved;
        public bool Modified;
        public bool IsBacktrack;
        public bool BudgetBlocked;
        public bool EmitBudgetWarning;
        public bool PlayPlaceAudio;
        public bool PlayEraseAudio;
        public bool AnchorDropped;
        public bool AnchorRemoved;
        public readonly List<Cell> AddedOrUpdatedPieces = new List<Cell>();
        public readonly List<Cell> RemovedPieces = new List<Cell>();
        public readonly List<Cell> AddedAnchors = new List<Cell>();
        public readonly List<Cell> RemovedAnchors = new List<Cell>();
    }

    /// <summary>
    /// Pure C# deterministic controller for path drawing, smooth retraction, branch trimming,
    /// 3-way merges, and anchor placement (zero UnityEngine dependencies).
    /// LinkedIn Zip-inspired tactile editing:
    /// - Dragging backward retracts multiple tiles continuously without stalling at 1 cell.
    /// - Re-entering your own single-boat trail bends smoothly and trims the dead-end tail; preserves merges on multi-boat maps.
    /// - Grid BFS interpolation avoids banks, the Mother Boat, and perpendicularly oriented fixed currents/hyacinths.
    /// - Per-stroke Undo/Redo snapshots preserving entry directions (_entryDirs).
    /// </summary>
    public sealed partial class PathBoardEngine
    {
        private sealed class BoardSnapshot
        {
            public readonly List<PlacedPiece> Pieces;
            public readonly List<Cell> Anchors;
            public readonly List<KeyValuePair<Cell, Dir>> EntryDirs;

            public BoardSnapshot(
                List<PlacedPiece> pieces,
                List<Cell> anchors,
                List<KeyValuePair<Cell, Dir>> entryDirs)
            {
                Pieces = pieces;
                Anchors = anchors;
                EntryDirs = entryDirs;
            }
        }

        private static readonly Dir[] CardinalDirs = { Dir.W, Dir.E, Dir.N, Dir.S };

        public Level CurrentLevel { get; private set; }
        public EditToolMode CurrentMode { get; private set; } = EditToolMode.Place;

        private readonly Dictionary<Cell, PlacedPiece> _placed = new Dictionary<Cell, PlacedPiece>();
        private readonly Dictionary<Cell, Dir> _entryDirs = new Dictionary<Cell, Dir>();
        private readonly HashSet<Cell> _anchors = new HashSet<Cell>();
        private readonly Stack<BoardSnapshot> _undoStack = new Stack<BoardSnapshot>();
        private readonly Stack<BoardSnapshot> _redoStack = new Stack<BoardSnapshot>();

        // Active drag stroke tracking state
        private readonly List<Cell> _activeTrail = new List<Cell>();
        private readonly Dictionary<Cell, PlacedPiece> _strokePreMergeBackup = new Dictionary<Cell, PlacedPiece>();
        private readonly HashSet<Cell> _strokeUntouchedVisited = new HashSet<Cell>();
        private readonly HashSet<Cell> _strokeNewlyPlaced = new HashSet<Cell>();
        private bool _strokeSnapshotPushed;
        private bool _strokeBudgetWarned;
        private bool _strokeBacktrackActive;

        public IReadOnlyDictionary<Cell, PlacedPiece> PlacedPieces => _placed;
        public IReadOnlyCollection<Cell> Anchors => _anchors;
        public IReadOnlyList<Cell> ActiveTrail => _activeTrail;
        public bool IsStrokeBacktracking => _strokeBacktrackActive;

        public int MaxTotalBudget
        {
            get
            {
                if (CurrentLevel == null || CurrentLevel.Budget == null) return 0;
                return CurrentLevel.Budget.Straight + CurrentLevel.Budget.Curve;
            }
        }

        public int TotalUsed => _placed.Count;
        public int TotalRemaining => Math.Max(0, MaxTotalBudget - TotalUsed);
        public int MaxAnchorBudget => CurrentLevel != null && CurrentLevel.Budget != null ? CurrentLevel.Budget.Anchor : 0;
        public int AnchorsUsed => _anchors.Count;
        public int AnchorsRemaining => Math.Max(0, MaxAnchorBudget - AnchorsUsed);
        public bool CanUndo => _undoStack.Count > 0;
        public bool CanRedo => _redoStack.Count > 0;

        public void ResetForLevel(Level level)
        {
            CurrentLevel = level;
            _placed.Clear();
            _entryDirs.Clear();
            _anchors.Clear();
            _undoStack.Clear();
            _redoStack.Clear();
            ResetStrokeState();
            CurrentMode = EditToolMode.Place;
        }

        public bool SetMode(EditToolMode mode)
        {
            if (mode == EditToolMode.Anchor && MaxAnchorBudget <= 0) return false;
            if (CurrentMode == mode) return false;
            CurrentMode = mode;
            return true;
        }

        public bool TryGetPlacedPiece(Cell cell, out PlacedPiece piece) => _placed.TryGetValue(cell, out piece);
        public bool HasAnchorAt(Cell cell) => _anchors.Contains(cell);

        public Placement BuildPlacement()
        {
            var placement = new Placement();
            foreach (KeyValuePair<Cell, PlacedPiece> kv in _placed)
            {
                var sidesCopy = new Dir[kv.Value.Sides.Length];
                Array.Copy(kv.Value.Sides, sidesCopy, kv.Value.Sides.Length);
                placement.Pieces.Add(new PlacedPiece(kv.Key, kv.Value.IsCurve, sidesCopy, kv.Value.MergeOut, kv.Value.SwitchOut));
            }
            foreach (Cell a in _anchors)
            {
                placement.Anchors.Add(a);
            }
            return placement;
        }

        public bool MatchesSolutionPiece(PlacedPiece target)
        {
            if (target == null || target.Sides == null) return false;
            if (!_placed.TryGetValue(target.Pos, out PlacedPiece placed)) return false;
            if (placed.Sides == null || placed.Sides.Length != target.Sides.Length) return false;

            for (int i = 0; i < target.Sides.Length; i++)
            {
                if (!HasDir(placed.Sides, target.Sides[i])) return false;
            }

            if (target.Sides.Length == 3 && target.MergeOut.HasValue && placed.MergeOut != target.MergeOut)
                return false;

            return true;
        }

        public bool IsWalkableDrawCell(Cell cell)
        {
            if (CurrentLevel == null || !CurrentLevel.InBounds(cell)) return false;
            TileKind k = CurrentLevel.Grid[cell.X, cell.Y].Kind;
            return k != TileKind.Bank && k != TileKind.Mother;
        }

        public bool IsBoatStartCell(Cell cell)
        {
            if (CurrentLevel == null || CurrentLevel.Boats == null) return false;
            for (int i = 0; i < CurrentLevel.Boats.Count; i++)
            {
                if (CurrentLevel.Boats[i].Start == cell) return true;
            }
            return false;
        }

        public bool IsOpenFixedChannelEnd(Cell cell)
        {
            if (CurrentLevel == null || !CurrentLevel.InBounds(cell)) return false;
            Tile t = CurrentLevel.Grid[cell.X, cell.Y];
            if (t.Kind != TileKind.Channel && t.Kind != TileKind.Hyacinth && t.Kind != TileKind.Current &&
                t.Kind != TileKind.Merge && t.Kind != TileKind.Bell && t.Kind != TileKind.Gate &&
                t.Kind != TileKind.Culvert)
                return false;
            for (int i = 0; i < t.Sides.Length; i++)
            {
                Cell nb = cell + t.Sides[i].Delta();
                if (CurrentLevel.InBounds(nb) && CurrentLevel.Grid[nb.X, nb.Y].Kind == TileKind.Empty && !_placed.ContainsKey(nb))
                    return true;
            }
            return false;
        }

        public bool CanPlaceAnchorAt(Cell cell)
        {
            if (CurrentLevel == null || !CurrentLevel.InBounds(cell)) return false;

            for (int i = 0; i < CurrentLevel.Boats.Count; i++)
            {
                if (CurrentLevel.Boats[i].Start == cell) return false;
            }
            for (int i = 0; i < CurrentLevel.Slots.Count; i++)
            {
                if (CurrentLevel.Slots[i].Pos == cell) return false;
            }

            if (_placed.TryGetValue(cell, out PlacedPiece piece))
            {
                return piece.Sides != null && piece.Sides.Length == 2 && piece.Sides[0] == piece.Sides[1].Opp();
            }

            Tile t = CurrentLevel.Grid[cell.X, cell.Y];
            return t.Kind == TileKind.Channel && t.Sides.Length == 2 && t.Sides[0] == t.Sides[1].Opp();
        }

        // ==================== STROKE LIFECYCLE MANAGEMENT ====================

        public void BeginStroke(Cell startCell, bool isErase)
        {
            ResetStrokeState();
            if (CurrentLevel == null || !CurrentLevel.InBounds(startCell)) return;

            if (!isErase && IsWalkableDrawCell(startCell))
            {
                SeedActiveTrail(startCell);
            }
            else if (isErase)
            {
                _activeTrail.Add(startCell);
            }
        }

        public PathEditDiff EndStroke()
        {
            var diff = new PathEditDiff();
            if (CurrentLevel != null && !_strokeBacktrackActive && _activeTrail.Count >= 2)
            {
                Cell tip = _activeTrail[_activeTrail.Count - 1];
                Cell prev = _activeTrail[_activeTrail.Count - 2];
                if (CurrentLevel.Grid[tip.X, tip.Y].Kind == TileKind.Empty &&
                    _placed.TryGetValue(tip, out PlacedPiece tipPiece) &&
                    tipPiece.Sides.Length == 2 &&
                    TryGetStepDir(prev, tip, out Dir moveDir))
                {
                    Dir backDir = moveDir.Opp();
                    if (HasDir(tipPiece.Sides, backDir))
                    {
                        Dir curOut = tipPiece.Sides[0] == backDir ? tipPiece.Sides[1] : tipPiece.Sides[0];
                        if (!IsConnectedToNeighbor(tip, curOut))
                        {
                            Dir? snapDir = FindReleaseDockSnapDir(tip, backDir, curOut);
                            if (snapDir.HasValue && snapDir.Value != curOut)
                            {
                                ApplyPieceInternal(tip, new[] { backDir, snapDir.Value }, null, null, recordUndo: true, diff, countAsEraseAudio: false);
                            }
                        }
                    }
                }
            }

            ResetStrokeState();
            return diff;
        }

        private Dir? FindReleaseDockSnapDir(Cell tip, Dir backDir, Dir curOut)
        {
            Dir? dockCandidate = null;
            int dockCount = 0;

            for (int i = 0; i < CardinalDirs.Length; i++)
            {
                Dir d = CardinalDirs[i];
                if (d == backDir || d == curOut) continue;

                Cell nb = tip + d.Delta();
                if (!CurrentLevel.InBounds(nb)) continue;
                Tile nt = CurrentLevel.Grid[nb.X, nb.Y];
                if (nt.Kind == TileKind.Empty || nt.Kind == TileKind.Bank || nt.Kind == TileKind.Mother) continue;
                if (!nt.HasSide(d.Opp())) continue;

                if (IsDockSlotCell(nb) || BranchReachesMother(nb))
                {
                    dockCandidate = d;
                    dockCount++;
                }
            }

            return dockCount == 1 ? dockCandidate : null;
        }

        private bool IsDockSlotCell(Cell cell)
        {
            if (CurrentLevel == null || CurrentLevel.Slots == null) return false;
            for (int i = 0; i < CurrentLevel.Slots.Count; i++)
            {
                if (CurrentLevel.Slots[i].Pos == cell) return true;
            }
            return false;
        }

        private bool BranchReachesMother(Cell fixedCell)
        {
            if (CurrentLevel == null || !CurrentLevel.Mother.HasValue) return false;
            Cell mother = CurrentLevel.Mother.Value;
            // Check fixed adjacent tiles leading directly toward Mother
            var queue = new Queue<Cell>(8);
            var seen = new HashSet<Cell> { fixedCell };
            queue.Enqueue(fixedCell);
            while (queue.Count > 0)
            {
                Cell c = queue.Dequeue();
                Tile t = CurrentLevel.Grid[c.X, c.Y];
                for (int i = 0; i < t.Sides.Length; i++)
                {
                    Cell nb = c + t.Sides[i].Delta();
                    if (!CurrentLevel.InBounds(nb) || seen.Contains(nb)) continue;
                    if (nb == mother) return true;
                    Tile nt = CurrentLevel.Grid[nb.X, nb.Y];
                    if (nt.Kind != TileKind.Empty && nt.Kind != TileKind.Bank && nt.HasSide(t.Sides[i].Opp()))
                    {
                        seen.Add(nb);
                        queue.Enqueue(nb);
                    }
                }
            }
            return false;
        }

        private void ResetStrokeState()
        {
            _activeTrail.Clear();
            _strokePreMergeBackup.Clear();
            _strokeUntouchedVisited.Clear();
            _strokeNewlyPlaced.Clear();
            _strokeSnapshotPushed = false;
            _strokeBudgetWarned = false;
            _strokeBacktrackActive = false;
        }

    }
}
