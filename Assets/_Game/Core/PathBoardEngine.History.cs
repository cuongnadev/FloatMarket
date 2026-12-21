using System;
using System.Collections.Generic;

namespace GheGame.Core
{
    public sealed partial class PathBoardEngine
    {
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

    }
}
