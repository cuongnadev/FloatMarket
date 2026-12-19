// Algorithm 4.6: Ablation test (thử bỏ đi từng mảnh cố định & cơ chế mới).
// Removes each fixed interior tile/mechanic group (and each anchor) in turn and re-solves
// with A* under the same shortestLen budget:
//   - If still solvable in <= shortestLen -> redundant (flags fail + suggests remove/move).
//   - For intro mechanics, re-solves forbidding the mechanic -> if still solvable in <= shortestLen, fails.
// Zero UnityEngine / UnityEditor dependencies.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using GheGame.Core;

namespace GheGame.Editor.LevelGen
{
    public sealed class AblationResult
    {
        public bool TimedOut;
        public bool NoRedundant = true;
        public bool IntroMechanicUsed = true;
        public List<string> RedundantSuggestions = new List<string>();
        public List<string> MissingIntroMechanics = new List<string>();
    }

    public static class AblationTester
    {
        public static AblationResult RunAblation(
            Level level,
            Placement referenceSolution,
            int shortestLen,
            List<string> introMechanics,
            int timeoutMs)
        {
            var res = new AblationResult();
            if (level == null || referenceSolution == null) return res;

            var sw = Stopwatch.StartNew();
            int RemainingMs() => Math.Max(0, timeoutMs - (int)sw.ElapsedMilliseconds);

            // 1. Run reference solution once to verify every fixed interior mechanic is actually touched
            RunResult baseRun = Simulation.Run(level, referenceSolution);
            if (baseRun.Outcome != Outcome.Won)
            {
                res.NoRedundant = false;
                res.RedundantSuggestions.Add("Lời giải tham chiếu không thắng mô phỏng.");
                return res;
            }

            var visited = new HashSet<Cell>();
            var clearedHyacinths = new HashSet<Cell>();
            var boostedCurrents = new HashSet<Cell>();
            var rungBells = new HashSet<Cell>();
            for (int f = 0; f < baseRun.Frames.Count; f++)
            {
                Frame fr = baseRun.Frames[f];
                for (int b = 0; b < fr.Boats.Length; b++)
                {
                    visited.Add(fr.Boats[b].Pos);
                    if (fr.Boats[b].MidPos.HasValue)
                    {
                        Cell mp = fr.Boats[b].MidPos.Value;
                        visited.Add(mp);
                        if (level.Grid[mp.X, mp.Y].Kind == TileKind.Current) boostedCurrents.Add(mp);
                    }
                }
                if (fr.ClearedHyacinths != null)
                {
                    for (int h = 0; h < fr.ClearedHyacinths.Length; h++) clearedHyacinths.Add(fr.ClearedHyacinths[h]);
                }
                if (fr.RungBells != null)
                {
                    for (int r = 0; r < fr.RungBells.Length; r++) rungBells.Add(fr.RungBells[r]);
                }
            }

            var boatStarts = new HashSet<Cell>();
            for (int i = 0; i < level.Boats.Count; i++) boatStarts.Add(level.Boats[i].Start);
            var slotCells = new HashSet<Cell>();
            for (int i = 0; i < level.Slots.Count; i++) slotCells.Add(level.Slots[i].Pos);

            // Check anchors: removing any single anchor must break the reference solution
            for (int a = 0; a < referenceSolution.Anchors.Count; a++)
            {
                var reduced = LevelCloning.ClonePlacement(referenceSolution);
                Cell removed = reduced.Anchors[a];
                reduced.Anchors.RemoveAt(a);
                RunResult simNoA = Simulation.Run(level, reduced);
                if (simNoA.Outcome == Outcome.Won)
                {
                    res.NoRedundant = false;
                    res.RedundantSuggestions.Add($"Xóa hoặc dời Anchor@{removed} (bỏ đi vẫn thắng).");
                }
            }

            var culvGroups = new Dictionary<int, List<Cell>>();
            var bellChannels = new Dictionary<int, List<Cell>>();
            var fixedSingles = new List<Cell>();

            for (int y = 1; y < level.Height - 1; y++)
            {
                for (int x = 1; x < level.Width - 1; x++)
                {
                    var c = new Cell(x, y);
                    if (boatStarts.Contains(c) || slotCells.Contains(c)) continue;
                    Tile t = level.Grid[x, y];
                    if (t.Kind == TileKind.Empty || t.Kind == TileKind.Bank || t.Kind == TileKind.Mother) continue;

                    if (t.Kind == TileKind.Culvert)
                    {
                        if (!culvGroups.TryGetValue(t.PairId, out var list))
                        {
                            list = new List<Cell>(2);
                            culvGroups[t.PairId] = list;
                        }
                        list.Add(c);
                    }
                    else if (t.Kind == TileKind.Bell)
                    {
                        if (!bellChannels.TryGetValue(t.ChannelId, out var list))
                        {
                            list = new List<Cell>(2);
                            bellChannels[t.ChannelId] = list;
                        }
                        list.Add(c);
                    }
                    else if (t.Kind == TileKind.Gate)
                    {
                        if (!visited.Contains(c))
                        {
                            res.NoRedundant = false;
                            res.RedundantSuggestions.Add($"Xóa hoặc dời Gate@{c} (không được đi qua).");
                        }
                        else if (t.InitialOpen)
                        {
                            fixedSingles.Add(c);
                        }
                    }
                    else
                    {
                        if (t.Kind == TileKind.Hyacinth && !clearedHyacinths.Contains(c))
                        {
                            res.NoRedundant = false;
                            res.RedundantSuggestions.Add($"Xóa hoặc dời Hyacinth@{c} (không bị dọn).");
                        }
                        else if (t.Kind == TileKind.Current && !boostedCurrents.Contains(c))
                        {
                            res.NoRedundant = false;
                            res.RedundantSuggestions.Add($"Xóa hoặc dời Current@{c} (không kích hoạt tăng tốc).");
                        }
                        else if (!visited.Contains(c))
                        {
                            res.NoRedundant = false;
                            res.RedundantSuggestions.Add($"Xóa hoặc dời {t.Kind}@{c} (không nằm trên lời giải).");
                        }
                        else
                        {
                            fixedSingles.Add(c);
                        }
                    }
                }
            }

            // 2. Ablate standalone fixed interior tiles
            int anchorBudget = referenceSolution.Anchors.Count;
            for (int i = 0; i < fixedSingles.Count; i++)
            {
                int rem = RemainingMs();
                if (rem <= 0) { res.TimedOut = true; return res; }

                Cell c = fixedSingles[i];
                TileKind k = level.Grid[c.X, c.Y].Kind;
                Level ablated = LevelCloning.CloneLevel(level);
                ablated.Grid[c.X, c.Y] = new Tile(TileKind.Empty, Array.Empty<Dir>(), isFixed: false);

                AStarResult sol = LevelSolverAStar.FindShortestSolution(ablated, shortestLen, anchorBudget, Math.Min(rem, 450), nodeLimit: 25000);
                if (sol.TimedOut) { res.TimedOut = true; return res; }
                if (sol.Solvable && sol.ShortestLen <= shortestLen)
                {
                    res.NoRedundant = false;
                    res.RedundantSuggestions.Add($"Xóa hoặc dời {k}@{c} (bỏ đi vẫn giải được trong <= {shortestLen} ô).");
                }
            }

            // 3. Ablate each Culvert pair
            foreach (var kv in culvGroups)
            {
                bool anyUsed = false;
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    if (visited.Contains(kv.Value[i])) { anyUsed = true; break; }
                }
                if (!anyUsed)
                {
                    res.NoRedundant = false;
                    res.RedundantSuggestions.Add($"Xóa hoặc dời CulvertPair{kv.Key} (không được đi qua).");
                    continue;
                }

                int rem = RemainingMs();
                if (rem <= 0) { res.TimedOut = true; return res; }

                Level ablated = LevelCloning.CloneLevel(level);
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    Cell c = kv.Value[i];
                    ablated.Grid[c.X, c.Y] = new Tile(TileKind.Empty, Array.Empty<Dir>(), isFixed: false);
                }
                AStarResult sol = LevelSolverAStar.FindShortestSolution(ablated, shortestLen, anchorBudget, Math.Min(rem, 500), nodeLimit: 25000);
                if (sol.TimedOut) { res.TimedOut = true; return res; }
                if (sol.Solvable && sol.ShortestLen <= shortestLen)
                {
                    res.NoRedundant = false;
                    res.RedundantSuggestions.Add($"Xóa hoặc dời CulvertPair{kv.Key} (bỏ đi vẫn giải được trong <= {shortestLen} ô).");
                }
            }

            // 4. Ablate Bell channels (removing all bells of channel ch must make closed Gates unsolvable)
            foreach (var kv in bellChannels)
            {
                bool anyRung = false;
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    if (rungBells.Contains(kv.Value[i])) { anyRung = true; break; }
                }
                if (!anyRung)
                {
                    res.NoRedundant = false;
                    res.RedundantSuggestions.Add($"Xóa hoặc dời BellChannel{kv.Key} (chuông không được rung).");
                    continue;
                }

                int rem = RemainingMs();
                if (rem <= 0) { res.TimedOut = true; return res; }

                Level ablated = LevelCloning.CloneLevel(level);
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    Cell c = kv.Value[i];
                    ablated.Grid[c.X, c.Y] = new Tile(TileKind.Empty, Array.Empty<Dir>(), isFixed: false);
                }
                AStarResult sol = LevelSolverAStar.FindShortestSolution(ablated, shortestLen, anchorBudget, Math.Min(rem, 500), nodeLimit: 25000);
                if (sol.TimedOut) { res.TimedOut = true; return res; }
                if (sol.Solvable && sol.ShortestLen <= shortestLen)
                {
                    res.NoRedundant = false;
                    res.RedundantSuggestions.Add($"Xóa hoặc dời BellChannel{kv.Key} (bỏ chuông vẫn giải được trong <= {shortestLen} ô).");
                }
            }

            // 5. Intro mechanic necessity test: forbid each intro mechanic and verify level is NOT solvable in <= shortestLen
            if (introMechanics != null && introMechanics.Count > 0)
            {
                for (int i = 0; i < introMechanics.Count; i++)
                {
                    string mech = introMechanics[i];
                    int rem = RemainingMs();
                    if (rem <= 0) { res.TimedOut = true; return res; }

                    var forbiddenKinds = new HashSet<TileKind>();
                    int testAnchorBudget = anchorBudget;
                    bool forbidPlayerMerge = false;
                    bool forbidCounterCurrent = false;

                    switch (mech)
                    {
                        case "hyacinth": forbiddenKinds.Add(TileKind.Hyacinth); break;
                        case "current": forbiddenKinds.Add(TileKind.Current); break;
                        case "counter_current": forbidCounterCurrent = true; break;
                        case "bell": forbiddenKinds.Add(TileKind.Bell); break;
                        case "gate": forbiddenKinds.Add(TileKind.Gate); break;
                        case "culvert": forbiddenKinds.Add(TileKind.Culvert); break;
                        case "fixed_merge": forbiddenKinds.Add(TileKind.Merge); break;
                        case "anchor": testAnchorBudget = 0; break;
                        case "merge": forbidPlayerMerge = true; break;
                        default: continue;
                    }

                    AStarResult solWithout = LevelSolverAStar.FindShortestSolution(
                        level, shortestLen, testAnchorBudget, Math.Min(rem, 450),
                        forbiddenKinds.Count > 0 ? forbiddenKinds : null,
                        null, forbidPlayerMerge, forbidCounterCurrent, nodeLimit: 25000);
                    if (solWithout.TimedOut) { res.TimedOut = true; return res; }
                    if (solWithout.Solvable && solWithout.ShortestLen <= shortestLen)
                    {
                        res.IntroMechanicUsed = false;
                        res.MissingIntroMechanics.Add(mech);
                    }
                }
            }

            return res;
        }
    }
}
