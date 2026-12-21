using System;
using System.Collections.Generic;

namespace GheGame.Core
{
    public sealed partial class PathBoardEngine
    {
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

    }
}
