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
    public sealed class PathBoardEngine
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

        /// <summary>
        /// Reconstructs the existing trail leading to startCell so the player can grab a tip or branch
        /// and retract smoothly from the very first step (LinkedIn Zip style).
        /// </summary>
        private void SeedActiveTrail(Cell startCell)
        {
            _activeTrail.Clear();

            if (!_placed.TryGetValue(startCell, out PlacedPiece piece) || piece.Sides == null || piece.Sides.Length != 2)
            {
                _activeTrail.Add(startCell);
                return;
            }

            Dir? backDir = ChooseUpstreamSide(startCell, piece);
            if (!backDir.HasValue)
            {
                _activeTrail.Add(startCell);
                return;
            }

            var upstreamRev = new List<Cell>(16);
            var visited = new HashSet<Cell> { startCell };
            Cell cur = startCell;
            Dir walkDir = backDir.Value;

            for (int guard = 0; guard < 64; guard++)
            {
                Cell nb = cur + walkDir.Delta();
                if (!CurrentLevel.InBounds(nb) || visited.Contains(nb)) break;

                Tile nt = CurrentLevel.Grid[nb.X, nb.Y];
                Dir enteredFrom = walkDir.Opp();

                if (nt.Kind == TileKind.Empty)
                {
                    if (!_placed.TryGetValue(nb, out PlacedPiece np) || np.Sides == null || !HasDir(np.Sides, enteredFrom))
                        break;

                    visited.Add(nb);
                    upstreamRev.Add(nb);

                    if (np.Sides.Length == 3)
                    {
                        // 3-way Merge is a confluence root: stop upstream walk to preserve other branches
                        break;
                    }

                    walkDir = np.Sides[0] == enteredFrom ? np.Sides[1] : np.Sides[0];
                    cur = nb;
                }
                else if (nt.Kind != TileKind.Bank && nt.Kind != TileKind.Mother && nt.HasSide(enteredFrom))
                {
                    // Include the adjacent fixed tile (e.g., boat start tile) as the chain anchor
                    upstreamRev.Add(nb);
                    break;
                }
                else
                {
                    break;
                }
            }

            for (int i = upstreamRev.Count - 1; i >= 0; i--)
            {
                _activeTrail.Add(upstreamRev[i]);
            }
            _activeTrail.Add(startCell);
        }

        private Dir? ChooseUpstreamSide(Cell cell, PlacedPiece piece)
        {
            Dir s0 = piece.Sides[0];
            Dir s1 = piece.Sides[1];

            bool c0 = IsConnectedToNeighbor(cell, s0);
            bool c1 = IsConnectedToNeighbor(cell, s1);

            if (!c0 && !c1) return null;
            if (c0 && !c1) return s0;
            if (c1 && !c0) return s1;

            // Both ends connected: prefer the branch connected to a boat or incoming _entryDirs (not the DockSlot outlet)
            bool boat0 = BranchReachesBoatOrMerge(cell + s0.Delta(), s0.Opp());
            bool boat1 = BranchReachesBoatOrMerge(cell + s1.Delta(), s1.Opp());
            if (boat0 && !boat1) return s0;
            if (boat1 && !boat0) return s1;

            if (_entryDirs.TryGetValue(cell, out Dir saved) && (saved == s0 || saved == s1))
                return saved;

            return s0;
        }

        // ==================== GRID STEP INTERPOLATION (OBSTACLE-AVOIDING BFS) ====================

        public bool BuildWalkableSteps(Cell from, Cell to, bool isErase, Dir? preferredHeading, List<Cell> output)
        {
            output.Clear();
            if (CurrentLevel == null || !CurrentLevel.InBounds(from) || !CurrentLevel.InBounds(to))
                return false;
            if (from == to) return false;

            int dist = Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y);
            if (dist <= 0 || dist > 16) return false;

            if (dist == 1)
            {
                if (!isErase && !CanTraverseEdge(from, to))
                    return false;
                output.Add(to);
                return true;
            }

            if (isErase)
            {
                BuildUnconstrainedManhattanSteps(from, to, preferredHeading, output);
                return output.Count > 0;
            }

            if (!IsWalkableDrawCell(to))
                return false;

            // Short BFS across valid water cells, prioritizing straight continuation along preferredHeading
            var queue = new Queue<Cell>(32);
            var parent = new Dictionary<Cell, Cell>(32);
            var arrivedVia = new Dictionary<Cell, Dir>(32);

            queue.Enqueue(from);
            parent[from] = from;

            bool found = false;
            int maxDistAllowed = Math.Min(20, dist + 6);
            var depth = new Dictionary<Cell, int>(32) { [from] = 0 };

            while (queue.Count > 0)
            {
                Cell cur = queue.Dequeue();
                int d = depth[cur];
                if (d >= maxDistAllowed) continue;

                Dir? biasDir = cur == from ? preferredHeading : arrivedVia[cur];
                Dir[] order = GetOrderedDirs(to - cur, biasDir);

                for (int i = 0; i < order.Length; i++)
                {
                    Dir dir = order[i];
                    Cell next = cur + dir.Delta();
                    if (parent.ContainsKey(next)) continue;
                    if (!CanTraverseEdge(cur, next)) continue;

                    parent[next] = cur;
                    arrivedVia[next] = dir;
                    depth[next] = d + 1;

                    if (next == to)
                    {
                        found = true;
                        break;
                    }
                    queue.Enqueue(next);
                }
                if (found) break;
            }

            if (!found) return false;

            var rev = new List<Cell>(depth[to]);
            Cell trace = to;
            while (trace != from)
            {
                rev.Add(trace);
                trace = parent[trace];
            }
            for (int i = rev.Count - 1; i >= 0; i--)
            {
                output.Add(rev[i]);
            }
            return output.Count > 0;
        }

        private void BuildUnconstrainedManhattanSteps(Cell from, Cell to, Dir? preferredHeading, List<Cell> output)
        {
            Cell cur = from;
            Dir? curDir = preferredHeading;
            int total = Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y);
            for (int i = 0; i < total; i++)
            {
                int dx = to.X - cur.X;
                int dy = to.Y - cur.Y;
                if (dx == 0 && dy == 0) break;

                Cell candX = new Cell(cur.X + (dx > 0 ? 1 : -1), cur.Y);
                Cell candY = new Cell(cur.X, cur.Y + (dy > 0 ? 1 : -1));
                Cell next;
                if (dx != 0 && dy == 0) next = candX;
                else if (dy != 0 && dx == 0) next = candY;
                else if (curDir.HasValue && (curDir.Value == Dir.E || curDir.Value == Dir.W)) next = candX;
                else if (curDir.HasValue && (curDir.Value == Dir.N || curDir.Value == Dir.S)) next = candY;
                else next = Math.Abs(dx) >= Math.Abs(dy) ? candX : candY;

                if (!CurrentLevel.InBounds(next)) break;
                TryGetStepDir(cur, next, out Dir stepD);
                curDir = stepD;
                output.Add(next);
                cur = next;
            }
        }

        private bool CanTraverseEdge(Cell from, Cell to)
        {
            if (CurrentLevel == null || !CurrentLevel.InBounds(from) || !CurrentLevel.InBounds(to))
                return false;
            if (!TryGetStepDir(from, to, out Dir moveDir))
                return false;
            if (!IsWalkableDrawCell(from) || !IsWalkableDrawCell(to))
                return false;

            Tile fromTile = CurrentLevel.Grid[from.X, from.Y];
            if (fromTile.Kind != TileKind.Empty && !fromTile.HasSide(moveDir))
                return false;

            Tile toTile = CurrentLevel.Grid[to.X, to.Y];
            if (toTile.Kind != TileKind.Empty && !toTile.HasSide(moveDir.Opp()))
                return false;

            return true;
        }

        private static Dir[] GetOrderedDirs(Cell deltaToTarget, Dir? bias)
        {
            var result = new List<Dir>(4);

            // 1. Preserve current drag direction if it makes progress toward target
            if (bias.HasValue)
            {
                Cell bd = bias.Value.Delta();
                if ((bd.X != 0 && Math.Sign(deltaToTarget.X) == Math.Sign(bd.X)) ||
                    (bd.Y != 0 && Math.Sign(deltaToTarget.Y) == Math.Sign(bd.Y)))
                {
                    result.Add(bias.Value);
                }
            }

            // 2. Directions making progress along X/Y toward target
            if (deltaToTarget.X != 0)
            {
                Dir dx = deltaToTarget.X > 0 ? Dir.E : Dir.W;
                if (!result.Contains(dx)) result.Add(dx);
            }
            if (deltaToTarget.Y != 0)
            {
                Dir dy = deltaToTarget.Y > 0 ? Dir.S : Dir.N;
                if (!result.Contains(dy)) result.Add(dy);
            }

            // 3. Remaining cardinal directions (to route around sand islands when needed)
            for (int i = 0; i < CardinalDirs.Length; i++)
            {
                if (!result.Contains(CardinalDirs[i])) result.Add(CardinalDirs[i]);
            }

            return result.ToArray();
        }

        // ==================== STEP-BY-STEP DRAW & RETRACTION ====================

        public PathEditDiff StepPlace(Cell from, Cell to)
        {
            var diff = new PathEditDiff();
            if (CurrentLevel == null || !TryGetStepDir(from, to, out Dir moveDir))
                return diff;

            if (!CanTraverseEdge(from, to))
                return diff;

            if (_activeTrail.Count == 0)
            {
                SeedActiveTrail(from);
            }

            // 1. CHECK BACKTRACK / RE-ENTERING CURRENT STROKE TRAIL (_activeTrail) -> SMOOTH RETRACT!
            int hitIdx = FindTrailIndex(to);
            if (hitIdx >= 0 && hitIdx < _activeTrail.Count - 1)
            {
                ExecuteBacktrackPeel(hitIdx, diff);
                diff.Moved = true;
                diff.IsBacktrack = true;
                _strokeBacktrackActive = true;
                return diff;
            }

            _strokeBacktrackActive = false;

            // 2. CHECK PIECE BUDGET BEFORE PLACING NEW CELLS
            bool needNewFrom = CurrentLevel.Grid[from.X, from.Y].Kind == TileKind.Empty && !_placed.ContainsKey(from);
            bool needNewTo = CurrentLevel.Grid[to.X, to.Y].Kind == TileKind.Empty && !_placed.ContainsKey(to);
            int neededCost = (needNewFrom ? 1 : 0) + (needNewTo ? 1 : 0);

            if (neededCost > 0 && TotalRemaining < neededCost)
            {
                if (needNewFrom && TotalRemaining >= 1)
                {
                    // Budget left for 'from' only; keep _lastCell at 'from'
                    UpdateStartCellAndExit(from, moveDir, diff);
                    TriggerBudgetWarnOnce(diff);
                    return diff;
                }
                diff.BudgetBlocked = true;
                TriggerBudgetWarnOnce(diff);
                return diff;
            }

            // 3. UPDATE DEPARTING CELL ('from')
            UpdateStartCellAndExit(from, moveDir, diff);

            // 4. UPDATE DESTINATION CELL ('to')
            UpdateArrivedCell(from, to, moveDir, diff);

            if (_activeTrail.Count == 0 || _activeTrail[_activeTrail.Count - 1] != to)
            {
                _activeTrail.Add(to);
            }
            diff.Moved = true;
            return diff;
        }

        private int FindTrailIndex(Cell target)
        {
            for (int i = _activeTrail.Count - 2; i >= 0; i--)
            {
                if (_activeTrail[i] == target) return i;
            }
            return -1;
        }

        private void ExecuteBacktrackPeel(int hitIdx, PathEditDiff diff)
        {
            Cell targetCell = _activeTrail[hitIdx];
            bool multiBoat = CurrentLevel.Boats != null && CurrentLevel.Boats.Count > 1;

            for (int i = _activeTrail.Count - 1; i > hitIdx; i--)
            {
                Cell peeled = _activeTrail[i];
                Cell prevInTrail = _activeTrail[i - 1];
                TryGetStepDir(prevInTrail, peeled, out Dir stepIntoPeeled);

                if (_strokeUntouchedVisited.Remove(peeled))
                {
                    continue;
                }

                if (CurrentLevel.Grid[peeled.X, peeled.Y].Kind == TileKind.Empty && _placed.TryGetValue(peeled, out PlacedPiece peeledPiece))
                {
                    if (_strokePreMergeBackup.TryGetValue(peeled, out PlacedPiece backup))
                    {
                        ApplyPieceInternal(peeled, backup.Sides, backup.MergeOut, backup.SwitchOut, recordUndo: true, diff, countAsEraseAudio: true);
                        _strokePreMergeBackup.Remove(peeled);
                    }
                    else if (peeledPiece.Sides.Length == 3)
                    {
                        // Retracting back through a pre-existing 3-way Merge: drop only the retracting incoming side, keep the remaining path
                        Dir removeSide = stepIntoPeeled;
                        if (!HasDir(peeledPiece.Sides, removeSide))
                        {
                            removeSide = FindDanglingSide(peeled, peeledPiece.Sides) ?? stepIntoPeeled.Opp();
                        }
                        if (TryCollapseThreeWay(peeled, peeledPiece, removeSide, diff))
                        {
                            // Collapsed 3-way merge back to a 2-way tile
                        }
                        else
                        {
                            RemovePieceInternal(peeled, recordUndo: true, diff);
                        }
                    }
                    else
                    {
                        Dir enteredPeeledFrom = stepIntoPeeled.Opp();
                        Dir? maybeTailDir = null;
                        if (!multiBoat && peeledPiece.Sides.Length == 2 && HasDir(peeledPiece.Sides, enteredPeeledFrom))
                        {
                            maybeTailDir = peeledPiece.Sides[0] == enteredPeeledFrom ? peeledPiece.Sides[1] : peeledPiece.Sides[0];
                        }

                        RemovePieceInternal(peeled, recordUndo: true, diff);

                        if (maybeTailDir.HasValue && !BranchReachesFixed(peeled + maybeTailDir.Value.Delta(), maybeTailDir.Value.Opp()))
                        {
                            TrimDeadEndChain(peeled + maybeTailDir.Value.Delta(), maybeTailDir.Value.Opp(), diff);
                        }
                    }
                }

                // If the preceding cell was a newly created 3-way Merge feeding 'peeled', collapse it once 'peeled' is removed
                if (CurrentLevel.Grid[prevInTrail.X, prevInTrail.Y].Kind == TileKind.Empty &&
                    _placed.TryGetValue(prevInTrail, out PlacedPiece prevPiece) &&
                    prevPiece.Sides.Length == 3)
                {
                    bool peeledGone = CurrentLevel.Grid[peeled.X, peeled.Y].Kind == TileKind.Empty && !_placed.ContainsKey(peeled);
                    if (peeledGone)
                    {
                        if (_strokePreMergeBackup.TryGetValue(prevInTrail, out PlacedPiece prevBackup))
                        {
                            ApplyPieceInternal(prevInTrail, prevBackup.Sides, prevBackup.MergeOut, prevBackup.SwitchOut, recordUndo: true, diff, countAsEraseAudio: false);
                            _strokePreMergeBackup.Remove(prevInTrail);
                        }
                        else
                        {
                            TryCollapseThreeWay(prevInTrail, prevPiece, stepIntoPeeled, diff);
                        }
                    }
                }
            }

            _activeTrail.RemoveRange(hitIdx + 1, _activeTrail.Count - (hitIdx + 1));

            // Keep _entryDirs consistent on targetCell
            if (_activeTrail.Count >= 2 && hitIdx > 0 && TryGetStepDir(_activeTrail[hitIdx - 1], targetCell, out Dir intoTarget))
            {
                _entryDirs[targetCell] = intoTarget.Opp();
            }
        }

        private bool TryCollapseThreeWay(Cell cell, PlacedPiece piece3, Dir sideToDrop, PathEditDiff diff)
        {
            if (piece3.Sides == null || piece3.Sides.Length != 3 || !HasDir(piece3.Sides, sideToDrop))
                return false;

            var kept = new List<Dir>(2);
            for (int i = 0; i < piece3.Sides.Length; i++)
            {
                if (piece3.Sides[i] != sideToDrop) kept.Add(piece3.Sides[i]);
            }
            if (kept.Count != 2) return false;

            ApplyPieceInternal(cell, new[] { kept[0], kept[1] }, null, null, recordUndo: true, diff, countAsEraseAudio: true);
            return true;
        }

        private void UpdateStartCellAndExit(Cell from, Dir moveDir, PathEditDiff diff)
        {
            if (CurrentLevel.Grid[from.X, from.Y].Kind != TileKind.Empty)
                return;

            Dir backDir = moveDir.Opp();
            bool multiBoat = CurrentLevel.Boats != null && CurrentLevel.Boats.Count > 1;

            if (!_placed.TryGetValue(from, out PlacedPiece oldFrom))
            {
                Dir startEntry = ChooseEntrySideForFreshStart(from, moveDir, backDir);
                _entryDirs[from] = startEntry;
                _strokeNewlyPlaced.Add(from);
                ApplyPieceInternal(from, new[] { startEntry, moveDir }, null, null, recordUndo: true, diff, countAsEraseAudio: false);
                return;
            }

            if (oldFrom.Sides.Length == 2)
            {
                Dir s0 = oldFrom.Sides[0];
                Dir s1 = oldFrom.Sides[1];

                Dir entry;
                if (s0 == moveDir) entry = s1;
                else if (s1 == moveDir) entry = s0;
                else if (_entryDirs.TryGetValue(from, out Dir saved) && (saved == s0 || saved == s1) && IsConnectedToNeighbor(from, saved))
                    entry = saved;
                else if (IsConnectedToNeighbor(from, s0) && !IsConnectedToNeighbor(from, s1))
                    entry = s0;
                else if (IsConnectedToNeighbor(from, s1) && !IsConnectedToNeighbor(from, s0))
                    entry = s1;
                else if (_entryDirs.TryGetValue(from, out Dir savedAny) && (savedAny == s0 || savedAny == s1))
                    entry = savedAny;
                else
                    entry = s0;

                Dir otherOld = (s0 == entry) ? s1 : s0;

                if (otherOld == moveDir)
                {
                    // Continuing straight along previous heading -> keep intact
                    _entryDirs[from] = entry;
                    return;
                }

                bool entryConnected = IsConnectedToNeighbor(from, entry);
                bool otherConnected = IsConnectedToNeighbor(from, otherOld) && !IsOpposingCurrentNeighbor(from, otherOld);

                if (!entryConnected && !otherConnected)
                {
                    // Isolated piece with no neighbors connected -> align straight along new stroke
                    Dir freshEntry = ChooseEntrySideForFreshStart(from, moveDir, backDir);
                    _entryDirs[from] = freshEntry;
                    ApplyPieceInternal(from, new[] { freshEntry, moveDir }, null, null, recordUndo: true, diff, countAsEraseAudio: false);
                    return;
                }

                if (entryConnected && !otherConnected)
                {
                    _entryDirs[from] = entry;
                    ApplyPieceInternal(from, new[] { entry, moveDir }, null, null, recordUndo: true, diff, countAsEraseAudio: false);
                    return;
                }

                if (_strokeNewlyPlaced.Contains(from) && entryConnected)
                {
                    // Turning a cell placed during the current stroke bends it cleanly instead of spawning a 3-way T-junction
                    _entryDirs[from] = entry;
                    ApplyPieceInternal(from, new[] { entry, moveDir }, null, null, recordUndo: true, diff, countAsEraseAudio: false);
                    return;
                }

                // Both existing ends are already connected
                if (!multiBoat)
                {
                    // Single-boat level: NEVER spawn accidental 3-way merges! Keep fixed connection and trim dead-end tail if needed
                    bool entryFixes = BranchReachesFixed(from + entry.Delta(), entry.Opp());
                    bool otherFixes = BranchReachesFixed(from + otherOld.Delta(), otherOld.Opp());

                    Dir keepSide = entry;
                    Dir dropSide = otherOld;
                    if (!entryFixes && otherFixes)
                    {
                        keepSide = otherOld;
                        dropSide = entry;
                    }

                    _entryDirs[from] = keepSide;
                    ApplyPieceInternal(from, new[] { keepSide, moveDir }, null, null, recordUndo: true, diff, countAsEraseAudio: false);

                    if (!BranchReachesFixed(from + dropSide.Delta(), dropSide.Opp()))
                    {
                        TrimDeadEndChain(from + dropSide.Delta(), dropSide.Opp(), diff);
                    }
                    return;
                }

                // Multi-boat level (>= 2 boats): create clean 3-way merge and store backup for smooth retraction
                if (!_strokePreMergeBackup.ContainsKey(from))
                {
                    _strokePreMergeBackup[from] = ClonePiece(oldFrom);
                }
                var sides3 = new[] { entry, otherOld, moveDir };
                Dir trunk = ChooseBestTrunk(from, sides3, preferredOut: null);
                Dir switchOut = FindSwitchBranch(sides3, trunk, preferredBranch: otherOld);
                ApplyPieceInternal(from, sides3, trunk, switchOut, recordUndo: true, diff, countAsEraseAudio: false);
            }
            else if (oldFrom.Sides.Length == 3)
            {
                if (IsStraightEndOfMerge(oldFrom.Sides, moveDir))
                {
                    Dir switchOut = FindSwitchBranch(oldFrom.Sides, moveDir, oldFrom.SwitchOut);
                    ApplyPieceInternal(from, oldFrom.Sides, moveDir, switchOut, recordUndo: true, diff, countAsEraseAudio: false);
                }
            }
        }

        private void UpdateArrivedCell(Cell from, Cell to, Dir moveDir, PathEditDiff diff)
        {
            if (CurrentLevel.Grid[to.X, to.Y].Kind != TileKind.Empty)
                return;

            Dir backDir = moveDir.Opp();
            _entryDirs[to] = backDir;

            if (!_placed.TryGetValue(to, out PlacedPiece oldTo))
            {
                Dir outDir = ChooseAutoSnapOutDir(to, backDir, moveDir);
                _strokeNewlyPlaced.Add(to);
                ApplyPieceInternal(to, new[] { backDir, outDir }, null, null, recordUndo: true, diff, countAsEraseAudio: false);
                return;
            }

            if (HasDir(oldTo.Sides, backDir))
            {
                // Passing through a 3-way Merge onto an already-existing track -> mark protected against backtrack peel
                if (_placed.TryGetValue(from, out PlacedPiece fromPiece) && (fromPiece.Sides.Length == 3 || _strokePreMergeBackup.ContainsKey(from)))
                {
                    _strokeUntouchedVisited.Add(to);
                }
                return;
            }

            if (oldTo.Sides.Length == 2 && !HasDir(oldTo.Sides, backDir))
            {
                bool multiBoat = CurrentLevel.Boats != null && CurrentLevel.Boats.Count > 1;
                bool c0 = IsConnectedToNeighbor(to, oldTo.Sides[0]);
                bool c1 = IsConnectedToNeighbor(to, oldTo.Sides[1]);

                if (!c0 && !c1)
                {
                    Dir outDir = ChooseAutoSnapOutDir(to, backDir, moveDir);
                    ApplyPieceInternal(to, new[] { backDir, outDir }, null, null, recordUndo: true, diff, countAsEraseAudio: false);
                    return;
                }

                if (!multiBoat)
                {
                    Dir keepSide = c0 ? oldTo.Sides[0] : oldTo.Sides[1];
                    if (c0 && c1 && !BranchReachesFixed(to + oldTo.Sides[0].Delta(), oldTo.Sides[0].Opp()) &&
                        BranchReachesFixed(to + oldTo.Sides[1].Delta(), oldTo.Sides[1].Opp()))
                    {
                        keepSide = oldTo.Sides[1];
                    }
                    ApplyPieceInternal(to, new[] { backDir, keepSide }, null, null, recordUndo: true, diff, countAsEraseAudio: false);
                    return;
                }

                if (!_strokePreMergeBackup.ContainsKey(to))
                {
                    _strokePreMergeBackup[to] = ClonePiece(oldTo);
                }
                var sides3 = new[] { oldTo.Sides[0], oldTo.Sides[1], backDir };
                Dir trunk = ChooseBestTrunk(to, sides3, preferredOut: null);
                Dir switchOut = FindSwitchBranch(sides3, trunk, preferredBranch: null);
                ApplyPieceInternal(to, sides3, trunk, switchOut, recordUndo: true, diff, countAsEraseAudio: false);
            }
        }

        private Dir ChooseEntrySideForFreshStart(Cell cell, Dir moveDir, Dir defaultBackDir)
        {
            if (IsConnectedToNeighbor(cell, defaultBackDir))
                return defaultBackDir;

            // Prefer connecting directly to an adjacent neighbor whose open side faces into cell (e.g. boat bow next door)
            Dir? openNeighbor = null;
            int openCount = 0;
            for (int i = 0; i < CardinalDirs.Length; i++)
            {
                Dir d = CardinalDirs[i];
                if (d == moveDir) continue;
                if (IsConnectedToNeighbor(cell, d))
                {
                    openNeighbor = d;
                    openCount++;
                }
            }
            if (openCount >= 1 && openNeighbor.HasValue)
                return openNeighbor.Value;

            if (IsCellWalkableOrOpenFrom(cell, defaultBackDir))
                return defaultBackDir;

            return defaultBackDir;
        }

        private Dir ChooseAutoSnapOutDir(Cell to, Dir backDir, Dir moveDir)
        {
            // If straight ahead is blocked (Bank / Mother / border / perpendicular fixed lane) AND exactly 1 perpendicular fixed tile is open -> auto-corner!
            if (IsCellWalkableOrOpenFrom(to, moveDir))
                return moveDir;

            Dir? fixedOpenDir = null;
            int openCount = 0;
            for (int i = 0; i < CardinalDirs.Length; i++)
            {
                Dir d = CardinalDirs[i];
                if (d == backDir || d == moveDir) continue;

                Cell nb = to + d.Delta();
                if (!CurrentLevel.InBounds(nb)) continue;
                Tile nt = CurrentLevel.Grid[nb.X, nb.Y];
                if (nt.Kind != TileKind.Empty && nt.Kind != TileKind.Bank && nt.Kind != TileKind.Mother && nt.HasSide(d.Opp()))
                {
                    fixedOpenDir = d;
                    openCount++;
                }
            }

            if (openCount == 1 && fixedOpenDir.HasValue)
                return fixedOpenDir.Value;

            return moveDir;
        }

        // ==================== QUICK TAP, ERASE & ANCHOR ====================

        /// <summary>
        /// Handles a single tap on a cell in Place mode:
        /// - 3-way Merge: cycles the MergeOut branch direction.
        /// - Existing 2-way piece: quick-erases it without switching to Erase mode.
        /// - Empty water cell: smart-connects to open neighboring channels.
        /// </summary>
        public PathEditDiff TapPlace(Cell cell)
        {
            ResetStrokeState();
            var diff = new PathEditDiff();
            if (CurrentLevel == null || !CurrentLevel.InBounds(cell)) return diff;
            if (CurrentLevel.Grid[cell.X, cell.Y].Kind != TileKind.Empty) return diff;

            if (_placed.TryGetValue(cell, out PlacedPiece existing))
            {
                if (existing.Sides.Length == 3)
                {
                    Dir curTrunk = existing.MergeOut ?? FindStraightPair(existing.Sides, out _);
                    Dir newTrunk = curTrunk.Opp();
                    Dir newSwitch = FindSwitchBranch(existing.Sides, newTrunk, null);
                    ApplyPieceInternal(cell, existing.Sides, newTrunk, newSwitch, recordUndo: true, diff, countAsEraseAudio: false);
                    return diff;
                }

                RemovePieceInternal(cell, recordUndo: true, diff);
                return diff;
            }

            if (TotalRemaining <= 0)
            {
                diff.BudgetBlocked = true;
                diff.EmitBudgetWarning = true;
                return diff;
            }

            List<Dir> connected = FindConnectedNeighborDirs(cell);
            if (connected.Count >= 3 && CurrentLevel.Boats != null && CurrentLevel.Boats.Count > 1)
            {
                var sides3 = new[] { connected[0], connected[1], connected[2] };
                Dir trunk = ChooseBestTrunk(cell, sides3, null);
                Dir sw = FindSwitchBranch(sides3, trunk, null);
                ApplyPieceInternal(cell, sides3, trunk, sw, recordUndo: true, diff, countAsEraseAudio: false);
            }
            else if (connected.Count >= 2)
            {
                ApplyPieceInternal(cell, new[] { connected[0], connected[1] }, null, null, recordUndo: true, diff, countAsEraseAudio: false);
            }
            else if (connected.Count == 1)
            {
                ApplyPieceInternal(cell, new[] { connected[0], connected[0].Opp() }, null, null, recordUndo: true, diff, countAsEraseAudio: false);
            }
            else
            {
                ApplyPieceInternal(cell, new[] { Dir.W, Dir.E }, null, null, recordUndo: true, diff, countAsEraseAudio: false);
            }

            return diff;
        }

        public PathEditDiff EraseAt(Cell cell, bool partOfActiveStroke = true)
        {
            if (!partOfActiveStroke) ResetStrokeState();
            var diff = new PathEditDiff();
            if (CurrentLevel == null || !CurrentLevel.InBounds(cell)) return diff;

            if (_anchors.Contains(cell))
            {
                RemoveAnchorInternal(cell, recordUndo: true, diff);
            }
            else if (_placed.ContainsKey(cell))
            {
                RemovePieceInternal(cell, recordUndo: true, diff);
            }
            return diff;
        }

        public PathEditDiff ToggleAnchorAt(Cell cell)
        {
            ResetStrokeState();
            var diff = new PathEditDiff();
            if (CurrentLevel == null || !CurrentLevel.InBounds(cell)) return diff;

            if (_anchors.Contains(cell))
            {
                RemoveAnchorInternal(cell, recordUndo: true, diff);
                return diff;
            }

            if (!CanPlaceAnchorAt(cell)) return diff;

            if (AnchorsUsed >= MaxAnchorBudget)
            {
                diff.BudgetBlocked = true;
                diff.EmitBudgetWarning = true;
                return diff;
            }

            EnsureStrokeSnapshot();
            _anchors.Add(cell);
            diff.Modified = true;
            diff.AnchorDropped = true;
            diff.AddedAnchors.Add(cell);
            return diff;
        }

        public PathEditDiff ClearAll(bool recordUndo = true)
        {
            ResetStrokeState();
            var diff = new PathEditDiff();
            if (_placed.Count == 0 && _anchors.Count == 0) return diff;

            if (recordUndo) PushSnapshot();

            foreach (Cell c in _placed.Keys) diff.RemovedPieces.Add(c);
            foreach (Cell a in _anchors) diff.RemovedAnchors.Add(a);

            _placed.Clear();
            _entryDirs.Clear();
            _anchors.Clear();
            diff.Modified = true;
            diff.PlayEraseAudio = diff.RemovedPieces.Count > 0 || diff.RemovedAnchors.Count > 0;
            return diff;
        }

        public PathEditDiff Undo()
        {
            ResetStrokeState();
            var diff = new PathEditDiff();
            if (_undoStack.Count == 0) return diff;

            _redoStack.Push(CaptureSnapshot());
            BoardSnapshot prev = _undoStack.Pop();
            ApplySnapshotWithDiff(prev, diff);
            return diff;
        }

        public PathEditDiff Redo()
        {
            ResetStrokeState();
            var diff = new PathEditDiff();
            if (_redoStack.Count == 0) return diff;

            _undoStack.Push(CaptureSnapshot());
            BoardSnapshot next = _redoStack.Pop();
            ApplySnapshotWithDiff(next, diff);
            return diff;
        }

        // ==================== INTERNAL STATE UPDATES & DIFF ====================

        private void ApplyPieceInternal(
            Cell cell,
            Dir[] sides,
            Dir? mergeOut,
            Dir? switchOut,
            bool recordUndo,
            PathEditDiff diff,
            bool countAsEraseAudio)
        {
            if (sides == null || (sides.Length != 2 && sides.Length != 3)) return;

            bool hasOld = _placed.TryGetValue(cell, out PlacedPiece oldPiece);
            if (hasOld && IsSamePiece(oldPiece, sides, mergeOut, switchOut))
                return;

            if (!hasOld && TotalUsed >= MaxTotalBudget)
            {
                diff.BudgetBlocked = true;
                TriggerBudgetWarnOnce(diff);
                return;
            }

            if (recordUndo) EnsureStrokeSnapshot();

            var sidesCopy = new Dir[sides.Length];
            Array.Copy(sides, sidesCopy, sides.Length);
            bool isStraight = sidesCopy.Length == 2 && sidesCopy[0] == sidesCopy[1].Opp();
            bool isCurve = sidesCopy.Length == 2 && !isStraight;

            // Bending an anchored straight tile -> automatically lift Anchor and refund budget
            if (!isStraight && _anchors.Contains(cell))
            {
                _anchors.Remove(cell);
                diff.AnchorRemoved = true;
                diff.RemovedAnchors.Add(cell);
            }

            _placed[cell] = new PlacedPiece(cell, isCurve, sidesCopy, mergeOut, switchOut);
            diff.Modified = true;
            diff.AddedOrUpdatedPieces.Add(cell);
            if (countAsEraseAudio) diff.PlayEraseAudio = true;
            else diff.PlayPlaceAudio = true;
        }

        private void RemovePieceInternal(Cell cell, bool recordUndo, PathEditDiff diff)
        {
            if (!_placed.ContainsKey(cell)) return;
            if (recordUndo) EnsureStrokeSnapshot();

            _placed.Remove(cell);
            _entryDirs.Remove(cell);
            diff.Modified = true;
            diff.PlayEraseAudio = true;
            diff.RemovedPieces.Add(cell);

            if (_anchors.Contains(cell))
            {
                _anchors.Remove(cell);
                diff.AnchorRemoved = true;
                diff.RemovedAnchors.Add(cell);
            }
        }

        private void RemoveAnchorInternal(Cell cell, bool recordUndo, PathEditDiff diff)
        {
            if (!_anchors.Contains(cell)) return;
            if (recordUndo) EnsureStrokeSnapshot();

            _anchors.Remove(cell);
            diff.Modified = true;
            diff.PlayEraseAudio = true;
            diff.AnchorRemoved = true;
            diff.RemovedAnchors.Add(cell);
        }

        private void TrimDeadEndChain(Cell start, Dir enteredFrom, PathEditDiff diff)
        {
            var visited = new HashSet<Cell>();
            Cell cur = start;
            Dir inDir = enteredFrom;

            for (int guard = 0; guard < 64; guard++)
            {
                if (CurrentLevel == null || !CurrentLevel.InBounds(cur) || visited.Contains(cur)) break;
                if (CurrentLevel.Grid[cur.X, cur.Y].Kind != TileKind.Empty) break;
                if (!_placed.TryGetValue(cur, out PlacedPiece p) || p.Sides == null || p.Sides.Length != 2) break;
                if (!HasDir(p.Sides, inDir)) break;

                visited.Add(cur);
                Dir outDir = p.Sides[0] == inDir ? p.Sides[1] : p.Sides[0];
                RemovePieceInternal(cur, recordUndo: true, diff);

                cur = cur + outDir.Delta();
                inDir = outDir.Opp();
            }
        }

        private void TriggerBudgetWarnOnce(PathEditDiff diff)
        {
            if (!_strokeBudgetWarned)
            {
                _strokeBudgetWarned = true;
                diff.EmitBudgetWarning = true;
            }
        }

        private void EnsureStrokeSnapshot()
        {
            if (!_strokeSnapshotPushed)
            {
                PushSnapshot();
                _strokeSnapshotPushed = true;
            }
        }

        private void PushSnapshot()
        {
            _undoStack.Push(CaptureSnapshot());
            _redoStack.Clear();
        }

        private BoardSnapshot CaptureSnapshot()
        {
            var pieces = new List<PlacedPiece>(_placed.Count);
            foreach (KeyValuePair<Cell, PlacedPiece> kv in _placed)
            {
                pieces.Add(ClonePiece(kv.Value));
            }
            var anchors = new List<Cell>(_anchors);
            var entries = new List<KeyValuePair<Cell, Dir>>(_entryDirs.Count);
            foreach (KeyValuePair<Cell, Dir> kv in _entryDirs)
            {
                entries.Add(kv);
            }
            return new BoardSnapshot(pieces, anchors, entries);
        }

        private void ApplySnapshotWithDiff(BoardSnapshot target, PathEditDiff diff)
        {
            var nextMap = new Dictionary<Cell, PlacedPiece>(target.Pieces.Count);
            for (int i = 0; i < target.Pieces.Count; i++)
            {
                PlacedPiece p = target.Pieces[i];
                nextMap[p.Pos] = ClonePiece(p);
            }

            foreach (Cell oldCell in _placed.Keys)
            {
                if (!nextMap.ContainsKey(oldCell))
                    diff.RemovedPieces.Add(oldCell);
            }

            foreach (KeyValuePair<Cell, PlacedPiece> kv in nextMap)
            {
                if (!_placed.TryGetValue(kv.Key, out PlacedPiece cur) ||
                    !IsSamePiece(cur, kv.Value.Sides, kv.Value.MergeOut, kv.Value.SwitchOut))
                {
                    diff.AddedOrUpdatedPieces.Add(kv.Key);
                }
            }

            var nextAnchors = new HashSet<Cell>(target.Anchors);
            foreach (Cell oldA in _anchors)
            {
                if (!nextAnchors.Contains(oldA))
                    diff.RemovedAnchors.Add(oldA);
            }
            foreach (Cell newA in nextAnchors)
            {
                if (!_anchors.Contains(newA))
                    diff.AddedAnchors.Add(newA);
            }

            _placed.Clear();
            foreach (KeyValuePair<Cell, PlacedPiece> kv in nextMap)
            {
                _placed[kv.Key] = kv.Value;
            }

            _anchors.Clear();
            foreach (Cell a in nextAnchors)
            {
                _anchors.Add(a);
            }

            _entryDirs.Clear();
            for (int i = 0; i < target.EntryDirs.Count; i++)
            {
                KeyValuePair<Cell, Dir> kv = target.EntryDirs[i];
                _entryDirs[kv.Key] = kv.Value;
            }

            diff.Modified = diff.AddedOrUpdatedPieces.Count > 0 || diff.RemovedPieces.Count > 0 ||
                            diff.AddedAnchors.Count > 0 || diff.RemovedAnchors.Count > 0;
        }

        // ==================== GRAPH & DIRECTION HELPERS ====================

        private bool IsCellWalkableOrOpenFrom(Cell cell, Dir dir)
        {
            Cell nb = cell + dir.Delta();
            if (CurrentLevel == null || !CurrentLevel.InBounds(nb)) return false;
            Tile nt = CurrentLevel.Grid[nb.X, nb.Y];
            if (nt.Kind == TileKind.Bank || nt.Kind == TileKind.Mother) return false;
            if (nt.Kind != TileKind.Empty && !nt.HasSide(dir.Opp())) return false;
            return true;
        }

        private bool IsConnectedToNeighbor(Cell cell, Dir dir)
        {
            if (CurrentLevel == null) return false;
            Cell nb = cell + dir.Delta();
            if (!CurrentLevel.InBounds(nb)) return false;

            Dir needSide = dir.Opp();
            Tile nt = CurrentLevel.Grid[nb.X, nb.Y];
            if (nt.Kind != TileKind.Empty && nt.Kind != TileKind.Bank && nt.Kind != TileKind.Mother && nt.HasSide(needSide))
                return true;

            if (_placed.TryGetValue(nb, out PlacedPiece np) && np.Sides != null && HasDir(np.Sides, needSide))
                return true;

            return false;
        }

        private bool IsOpposingCurrentNeighbor(Cell cell, Dir dir)
        {
            if (CurrentLevel == null) return false;
            Cell nb = cell + dir.Delta();
            if (!CurrentLevel.InBounds(nb)) return false;
            Tile nt = CurrentLevel.Grid[nb.X, nb.Y];
            return nt.Kind == TileKind.Current && nt.FlowDir.HasValue && nt.FlowDir.Value == dir.Opp();
        }

        private bool BranchReachesFixed(Cell start, Dir enteredFrom)
        {
            var visited = new HashSet<Cell>();
            Cell cur = start;
            Dir inDir = enteredFrom;

            for (int guard = 0; guard < 64; guard++)
            {
                if (CurrentLevel == null || !CurrentLevel.InBounds(cur) || visited.Contains(cur)) return false;
                Tile t = CurrentLevel.Grid[cur.X, cur.Y];
                if (t.Kind != TileKind.Empty)
                {
                    return t.Kind != TileKind.Bank && t.Kind != TileKind.Mother && t.HasSide(inDir);
                }

                if (!_placed.TryGetValue(cur, out PlacedPiece p) || p.Sides == null || !HasDir(p.Sides, inDir))
                    return false;
                if (p.Sides.Length == 3)
                    return true;

                visited.Add(cur);
                Dir outDir = p.Sides[0] == inDir ? p.Sides[1] : p.Sides[0];
                cur = cur + outDir.Delta();
                inDir = outDir.Opp();
            }
            return false;
        }

        private bool BranchReachesBoatOrMerge(Cell start, Dir enteredFrom)
        {
            var visited = new HashSet<Cell>();
            Cell cur = start;
            Dir inDir = enteredFrom;

            for (int guard = 0; guard < 64; guard++)
            {
                if (CurrentLevel == null || !CurrentLevel.InBounds(cur) || visited.Contains(cur)) return false;
                if (IsBoatStartCell(cur)) return true;

                Tile t = CurrentLevel.Grid[cur.X, cur.Y];
                if (t.Kind != TileKind.Empty)
                {
                    return t.Kind == TileKind.Merge && t.HasSide(inDir);
                }

                if (!_placed.TryGetValue(cur, out PlacedPiece p) || p.Sides == null || !HasDir(p.Sides, inDir))
                    return false;
                if (p.Sides.Length == 3)
                    return true;

                visited.Add(cur);
                Dir outDir = p.Sides[0] == inDir ? p.Sides[1] : p.Sides[0];
                cur = cur + outDir.Delta();
                inDir = outDir.Opp();
            }
            return false;
        }

        private Dir? FindDanglingSide(Cell cell, Dir[] sides)
        {
            for (int i = 0; i < sides.Length; i++)
            {
                if (!IsConnectedToNeighbor(cell, sides[i])) return sides[i];
            }
            return null;
        }

        private List<Dir> FindConnectedNeighborDirs(Cell cell)
        {
            var result = new List<Dir>(4);
            for (int i = 0; i < CardinalDirs.Length; i++)
            {
                if (IsConnectedToNeighbor(cell, CardinalDirs[i]))
                    result.Add(CardinalDirs[i]);
            }
            return result;
        }

        private Dir ChooseBestTrunk(Cell cell, Dir[] sides3, Dir? preferredOut)
        {
            Dir a = FindStraightPair(sides3, out Dir b);
            if (CurrentLevel != null && CurrentLevel.Mother.HasValue)
            {
                Cell m = CurrentLevel.Mother.Value;
                Cell aPos = cell + a.Delta();
                Cell bPos = cell + b.Delta();
                int distA = Math.Abs(m.X - aPos.X) + Math.Abs(m.Y - aPos.Y);
                int distB = Math.Abs(m.X - bPos.X) + Math.Abs(m.Y - bPos.Y);
                if (distA != distB) return distA < distB ? a : b;
            }
            if (preferredOut.HasValue && (preferredOut.Value == a || preferredOut.Value == b))
                return preferredOut.Value;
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
            if (preferredBranch.HasValue && preferredBranch.Value != trunk && HasDir(sides3, preferredBranch.Value))
                return preferredBranch.Value;
            return trunk.Opp();
        }

        private static PlacedPiece ClonePiece(PlacedPiece p)
        {
            var copy = new Dir[p.Sides.Length];
            Array.Copy(p.Sides, copy, p.Sides.Length);
            return new PlacedPiece(p.Pos, p.IsCurve, copy, p.MergeOut, p.SwitchOut);
        }

        private static bool IsSamePiece(PlacedPiece old, Dir[] newSides, Dir? mergeOut, Dir? switchOut)
        {
            if (old.Sides.Length != newSides.Length) return false;
            if (old.MergeOut != mergeOut || old.SwitchOut != switchOut) return false;
            for (int i = 0; i < newSides.Length; i++)
                if (!HasDir(old.Sides, newSides[i])) return false;
            return true;
        }

        private static bool HasDir(Dir[] sides, Dir target)
        {
            if (sides == null) return false;
            for (int i = 0; i < sides.Length; i++)
            {
                if (sides[i] == target) return true;
            }
            return false;
        }

        public static bool TryGetStepDir(Cell from, Cell to, out Dir dir)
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
    }
}
