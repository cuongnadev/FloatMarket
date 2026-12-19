// Algorithm 4.5: Greedy baseline (chiến lược tham lam hướng đích không quay lui).
// Evaluates deterministic non-backtracking greedy bots (straight, hv, vh) that always choose
// the first valid step toward each boat's dock slot. A good puzzle MUST defeat all greedy bots.
// Zero UnityEngine / UnityEditor dependencies.

using System;
using System.Collections.Generic;
using GheGame.Core;

namespace GheGame.Editor.LevelGen
{
    public sealed class GreedyCheckResult
    {
        public bool GreedyFailed = true;
        public string BotThatWon = string.Empty;
    }

    public static class GreedyBaselineChecker
    {
        private static readonly string[] BotNames = { "greedy_straight", "greedy_hv", "greedy_vh" };

        public static GreedyCheckResult EvaluateGreedy(Level level)
        {
            var result = new GreedyCheckResult();
            if (level == null || level.Grid == null) return result;

            int maxBudget = level.Budget != null ? level.Budget.Straight + level.Budget.Curve : int.MaxValue;
            for (int b = 0; b < BotNames.Length; b++)
            {
                string bot = BotNames[b];
                Placement p = BuildGreedyPlacement(level, bot);
                if (p == null) continue;
                if (maxBudget > 0 && p.Pieces.Count > maxBudget) continue;
                RunResult sim = Simulation.Run(level, p);
                if (sim.Outcome == Outcome.Won)
                {
                    result.GreedyFailed = false;
                    result.BotThatWon = bot;
                    return result;
                }
            }
            return result;
        }

        private static Placement BuildGreedyPlacement(Level level, string mode)
        {
            var placed = new Dictionary<Cell, PlacedPiece>();
            var boats = new List<BoatDef>(level.Boats);
            boats.Sort((a, b) => a.N.CompareTo(b.N));

            var culvPartner = new Dictionary<Cell, Cell>();
            var culvByPair = new Dictionary<int, List<Cell>>();
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    Tile t = level.Grid[x, y];
                    if (t.Kind == TileKind.Culvert)
                    {
                        if (!culvByPair.TryGetValue(t.PairId, out var list))
                        {
                            list = new List<Cell>(2);
                            culvByPair[t.PairId] = list;
                        }
                        list.Add(new Cell(x, y));
                    }
                }
            }
            foreach (var kv in culvByPair)
            {
                if (kv.Value.Count == 2)
                {
                    culvPartner[kv.Value[0]] = kv.Value[1];
                    culvPartner[kv.Value[1]] = kv.Value[0];
                }
            }

            for (int bi = 0; bi < boats.Count; bi++)
            {
                BoatDef boat = boats[bi];
                int slotIdx = Math.Max(0, Math.Min(level.Slots.Count - 1, boat.N - 1));
                Cell target = level.Slots[slotIdx].Pos;

                Cell cur = boat.Start;
                Dir heading = boat.Heading;
                var seen = new HashSet<Cell> { cur };
                int maxSteps = level.Width * level.Height;

                for (int step = 0; step < maxSteps; step++)
                {
                    if (cur == target) break;

                    Cell next = cur + heading.Delta();
                    if (!level.InBounds(next) || seen.Contains(next)) return null;
                    Tile nt = level.Grid[next.X, next.Y];
                    if (nt.Kind == TileKind.Bank || nt.Kind == TileKind.Mother) return null;

                    Dir inSide = heading.Opp();
                    if (nt.Kind != TileKind.Empty)
                    {
                        if (nt.Kind == TileKind.Culvert)
                        {
                            if (!nt.OpenSide.HasValue || inSide != nt.OpenSide.Value) return null;
                            if (!culvPartner.TryGetValue(next, out Cell exitDoor) || !level.Grid[exitDoor.X, exitDoor.Y].OpenSide.HasValue) return null;
                            seen.Add(next);
                            cur = exitDoor;
                            heading = level.Grid[exitDoor.X, exitDoor.Y].OpenSide.Value;
                            seen.Add(cur);
                            continue;
                        }
                        if (nt.Kind == TileKind.Current)
                        {
                            if (!nt.FlowDir.HasValue || inSide != nt.FlowDir.Value.Opp()) return null;
                            cur = next;
                            heading = nt.FlowDir.Value;
                            seen.Add(cur);
                            continue;
                        }
                        if (nt.Kind == TileKind.Merge)
                        {
                            if (!nt.MergeOut.HasValue || !nt.HasSide(inSide) || inSide == nt.MergeOut.Value) return null;
                            cur = next;
                            heading = nt.MergeOut.Value;
                            seen.Add(cur);
                            continue;
                        }
                        if (nt.Sides.Length != 2 || !nt.HasSide(inSide)) return null;
                        cur = next;
                        heading = nt.Sides[0] == inSide ? nt.Sides[1] : nt.Sides[0];
                        seen.Add(cur);
                        continue;
                    }

                    // Existing placed piece -> follow or straight-trunk merge
                    if (placed.TryGetValue(next, out PlacedPiece ex))
                    {
                        if (ex.Sides.Length == 2 && (ex.Sides[0] == inSide || ex.Sides[1] == inSide))
                        {
                            cur = next;
                            heading = ex.Sides[0] == inSide ? ex.Sides[1] : ex.Sides[0];
                            seen.Add(cur);
                            continue;
                        }
                        if (ex.Sides.Length == 3 && ex.MergeOut.HasValue && LevelSolverAStar.ContainsDir(ex.Sides, inSide) && inSide != ex.MergeOut.Value)
                        {
                            cur = next;
                            heading = ex.MergeOut.Value;
                            seen.Add(cur);
                            continue;
                        }
                        if (ex.Sides.Length == 2 && ex.Sides[0] == ex.Sides[1].Opp())
                        {
                            int d0 = Manhattan(next + ex.Sides[0].Delta(), target);
                            int d1 = Manhattan(next + ex.Sides[1].Delta(), target);
                            Dir mergeOut = d0 <= d1 ? ex.Sides[0] : ex.Sides[1];
                            placed[next] = new PlacedPiece(next, false, new[] { ex.Sides[0], ex.Sides[1], inSide }, mergeOut);
                            cur = next;
                            heading = mergeOut;
                            seen.Add(cur);
                            continue;
                        }
                        return null;
                    }

                    // New Empty cell: pick FIRST valid outgoing direction prioritized by greedy mode toward target
                    Dir[] order = BuildPriorityOrder(next, heading, target, mode);
                    bool placedOk = false;
                    for (int oi = 0; oi < order.Length; oi++)
                    {
                        Dir outDir = order[oi];
                        if (outDir == inSide) continue;
                        Cell nb = next + outDir.Delta();
                        if (nb.X <= 0 || nb.X >= level.Width - 1 || nb.Y <= 0 || nb.Y >= level.Height - 1) continue;
                        if (seen.Contains(nb)) continue;
                        Tile nbt = level.Grid[nb.X, nb.Y];
                        if (nbt.Kind == TileKind.Bank || nbt.Kind == TileKind.Mother) continue;
                        if (nbt.Kind != TileKind.Empty)
                        {
                            Dir entry = outDir.Opp();
                            if (nbt.Kind == TileKind.Current && (!nbt.FlowDir.HasValue || entry != nbt.FlowDir.Value.Opp())) continue;
                            if (nbt.Kind == TileKind.Culvert && (!nbt.OpenSide.HasValue || entry != nbt.OpenSide.Value)) continue;
                            if (nbt.Kind == TileKind.Merge && (!nbt.MergeOut.HasValue || !nbt.HasSide(entry) || entry == nbt.MergeOut.Value)) continue;
                            if (nbt.Kind != TileKind.Current && nbt.Kind != TileKind.Culvert && nbt.Kind != TileKind.Merge && !nbt.HasSide(entry)) continue;
                        }

                        bool isCurve = inSide != outDir.Opp();
                        placed[next] = new PlacedPiece(next, isCurve, new[] { inSide, outDir });
                        cur = next;
                        heading = outDir;
                        seen.Add(cur);
                        placedOk = true;
                        break;
                    }
                    if (!placedOk) return null;
                }
            }

            return LevelSolverAStar.ToPlacement(placed, new HashSet<Cell>());
        }

        private static Dir[] BuildPriorityOrder(Cell from, Dir heading, Cell target, string mode)
        {
            int dx = target.X - from.X;
            int dy = target.Y - from.Y;
            Dir horiz = dx >= 0 ? Dir.E : Dir.W;
            Dir vert = dy >= 0 ? Dir.S : Dir.N;

            if (mode == "greedy_straight")
            {
                return UniqueDirs(heading, Math.Abs(dx) >= Math.Abs(dy) ? horiz : vert, Math.Abs(dx) >= Math.Abs(dy) ? vert : horiz, horiz.Opp(), vert.Opp());
            }
            if (mode == "greedy_hv")
            {
                return UniqueDirs(horiz, vert, heading, horiz.Opp(), vert.Opp());
            }
            return UniqueDirs(vert, horiz, heading, vert.Opp(), horiz.Opp());
        }

        private static Dir[] UniqueDirs(params Dir[] raw)
        {
            var list = new List<Dir>(4);
            for (int i = 0; i < raw.Length; i++)
            {
                if (!list.Contains(raw[i])) list.Add(raw[i]);
            }
            return list.ToArray();
        }

        private static int Manhattan(Cell a, Cell b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
    }
}
