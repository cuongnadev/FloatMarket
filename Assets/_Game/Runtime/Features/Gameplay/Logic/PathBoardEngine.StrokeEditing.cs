using System;
using System.Collections.Generic;

namespace GheGame.Core
{
    public sealed partial class PathBoardEngine
    {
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
    }
}
