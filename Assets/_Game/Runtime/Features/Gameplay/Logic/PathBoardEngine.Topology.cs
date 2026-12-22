using System;
using System.Collections.Generic;

namespace GheGame.Core
{
    public sealed partial class PathBoardEngine
    {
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
