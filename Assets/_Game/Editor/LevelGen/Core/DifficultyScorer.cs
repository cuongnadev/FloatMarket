// Algorithms 4.7 & 4.8: Weighted Difficulty Score & Full Level Acceptance Validator.
// Orchestrates structural invariants -> 4.3 A* -> 4.4 Branch & Bound -> 4.5 Greedy baseline
// -> 4.6 Ablation test -> 4.7 Difficulty score -> 4.8 Pass/Fail criteria under strict timeoutMs.
// Zero UnityEngine / UnityEditor dependencies.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using GheGame.Core;

namespace GheGame.Editor.LevelGen
{
    public static class DifficultyScorer
    {
        /// <summary>
        /// 4.7: difficulty = w1 * shortestLen + w2 * concurrentMechanics + w3 * log(statesExplored) - w4 * solutionsCounted
        /// </summary>
        public static float ComputeDifficulty(
            int shortestLen,
            int concurrentMechanics,
            int statesExplored,
            int solutionsCounted,
            DifficultyWeights w)
        {
            DifficultyWeights weights = w ?? new DifficultyWeights();
            double logStates = Math.Log(Math.Max(1, statesExplored));
            return (float)(
                weights.w1 * shortestLen +
                weights.w2 * concurrentMechanics +
                weights.w3 * logStates -
                weights.w4 * solutionsCounted);
        }

        public static LevelValidationReport Validate(
            Level level,
            LevelSlotSpec spec,
            ChapterGenSettings settings,
            double? prevLevelDifficulty = null,
            int? timeoutOverrideMs = null,
            bool skipAblation = false)
        {
            var report = new LevelValidationReport();
            var sw = Stopwatch.StartNew();
            int totalTimeoutMs = timeoutOverrideMs ?? Math.Max(200, settings != null ? settings.validationTimeoutMs : 2000);
            int RemainingMs() => Math.Max(0, totalTimeoutMs - (int)sw.ElapsedMilliseconds);

            // 1. Structural & design invariants
            List<string> structErrors = CheckStructuralInvariants(level, spec);
            if (structErrors.Count > 0)
            {
                report.failReasons.AddRange(structErrors);
                report.elapsedMs = sw.ElapsedMilliseconds;
                return report;
            }

            // 2. Determine search budget ceiling
            int maxPieceBudget = level.Budget.Straight + level.Budget.Curve;
            if (maxPieceBudget <= 0)
            {
                maxPieceBudget = Math.Max(spec.minShortestLen + 6, Math.Min(18, level.Width + level.Height));
            }
            int maxAnchorBudget = level.Budget.Anchor;

            // 3. Algorithm 4.3: A* for shortest valid solution
            int aStarBudgetMs = Math.Max(1, Math.Min(RemainingMs(), (int)(totalTimeoutMs * 0.45f)));
            AStarResult astar = LevelSolverAStar.FindShortestSolution(level, maxPieceBudget, maxAnchorBudget, aStarBudgetMs);
            if (astar.TimedOut || sw.ElapsedMilliseconds >= totalTimeoutMs)
            {
                report.timedOut = true;
                report.statesExplored = astar.StatesExplored;
                report.failReasons.Add($"Timeout ở bước A* ({sw.ElapsedMilliseconds}ms >= {totalTimeoutMs}ms).");
                report.elapsedMs = sw.ElapsedMilliseconds;
                return report;
            }

            if (!astar.Solvable || astar.BestSolution == null)
            {
                report.solvable = false;
                report.statesExplored = astar.StatesExplored;
                report.failReasons.Add($"Không tìm được lời giải trong budget <= {maxPieceBudget} ô.");
                report.elapsedMs = sw.ElapsedMilliseconds;
                return report;
            }

            report.solvable = true;
            report.shortestLen = astar.ShortestLen;
            ApplyTightSolutionToLevel(level, astar.BestSolution);

            // Compute drawn % on interior traversed tiles (excluding boat start pads & dock slots)
            RunResult sim = Simulation.Run(level, astar.BestSolution);
            report.drawnPct = ComputeDrawnPct(level, sim, astar.BestSolution);

            var usedMechList = new List<string>(astar.UsedMechanics);
            usedMechList.Sort(StringComparer.Ordinal);
            report.usedMechanics = usedMechList;
            report.concurrentMechanics = usedMechList.Count;

            // 4. Algorithm 4.4: Branch-and-Bound DFS to count up to K shortest solutions & states before first
            int maxK = Math.Max(1, spec != null && spec.maxSolutions > 0 ? spec.maxSolutions : (settings != null ? settings.maxSolutionCount : 10));
            int bnbTimeoutMs = Math.Max(1, Math.Min(RemainingMs(), (int)(totalTimeoutMs * 0.30f)));
            BranchAndBoundResult bnb = BranchAndBoundCounter.CountSolutionsAndStates(level, astar.ShortestLen, maxAnchorBudget, maxK, bnbTimeoutMs);
            if (bnb.TimedOut || sw.ElapsedMilliseconds >= totalTimeoutMs)
            {
                report.timedOut = true;
                report.solutionsCounted = bnb.SolutionsCounted;
                report.statesExplored = Math.Max(astar.StatesExplored, bnb.StatesExploredBeforeFirstSolution);
                report.failReasons.Add($"Timeout ở bước Branch & Bound ({sw.ElapsedMilliseconds}ms >= {totalTimeoutMs}ms).");
                report.elapsedMs = sw.ElapsedMilliseconds;
                return report;
            }

            report.solutionsCounted = Math.Max(1, bnb.SolutionsCounted);
            report.statesExplored = Math.Max(astar.StatesExplored, bnb.StatesExploredBeforeFirstSolution);

            // 5. Algorithm 4.5: Greedy baseline
            GreedyCheckResult greedy = GreedyBaselineChecker.EvaluateGreedy(level);
            report.greedyFailed = greedy.GreedyFailed;
            report.greedyBotThatWon = greedy.BotThatWon;

            // 6. Algorithm 4.6: Ablation test (redundant tiles & intro mechanic necessity)
            if (!skipAblation)
            {
                int ablTimeoutMs = RemainingMs();
                if (ablTimeoutMs <= 0)
                {
                    report.timedOut = true;
                    report.failReasons.Add($"Timeout trước bước Ablation ({sw.ElapsedMilliseconds}ms >= {totalTimeoutMs}ms).");
                    report.elapsedMs = sw.ElapsedMilliseconds;
                    return report;
                }

                AblationResult abl = AblationTester.RunAblation(
                    level, astar.BestSolution, astar.ShortestLen,
                    spec != null ? spec.introMechanics : null, ablTimeoutMs);

                if (abl.TimedOut || sw.ElapsedMilliseconds >= totalTimeoutMs)
                {
                    report.timedOut = true;
                    report.noRedundant = abl.NoRedundant;
                    report.introMechanicUsed = abl.IntroMechanicUsed;
                    report.redundantSuggestions.AddRange(abl.RedundantSuggestions);
                    report.failReasons.Add($"Timeout ở bước Ablation ({sw.ElapsedMilliseconds}ms >= {totalTimeoutMs}ms).");
                    report.elapsedMs = sw.ElapsedMilliseconds;
                    return report;
                }

                report.noRedundant = abl.NoRedundant;
                report.introMechanicUsed = abl.IntroMechanicUsed;
                report.redundantSuggestions.AddRange(abl.RedundantSuggestions);
                if (!abl.IntroMechanicUsed)
                {
                    report.failReasons.Add($"Cơ chế mới chưa bắt buộc trong lời giải ngắn nhất: {string.Join(", ", abl.MissingIntroMechanics)}");
                }
            }
            else
            {
                report.noRedundant = true;
                report.introMechanicUsed = true;
            }

            // 7. Algorithm 4.7: Weighted difficulty score
            report.difficultyScore = ComputeDifficulty(
                report.shortestLen,
                report.concurrentMechanics,
                report.statesExplored,
                report.solutionsCounted,
                settings != null ? settings.weights : null);

            // 8. Algorithm 4.8: Acceptance criteria checks
            if (spec != null)
            {
                if (report.shortestLen < spec.minShortestLen)
                    report.failReasons.Add($"Lời giải quá ngắn ({report.shortestLen} < {spec.minShortestLen}).");
                if (report.drawnPct < spec.minDrawnPct)
                    report.failReasons.Add($"Ô tự vẽ quá thấp ({report.drawnPct:F1}% < {spec.minDrawnPct:F0}%).");
                if (!report.greedyFailed)
                    report.failReasons.Add($"Greedy giải được ({report.greedyBotThatWon}).");
                if (!report.noRedundant)
                    report.failReasons.Add($"Có mảnh/cơ chế thừa ({report.redundantSuggestions.Count} gợi ý).");
                if (report.statesExplored < spec.minStatesExplored)
                    report.failReasons.Add($"Trạng thái duyệt thấp ({report.statesExplored} < {spec.minStatesExplored}).");
                if (report.solutionsCounted > spec.maxSolutions)
                    report.failReasons.Add($"Quá nhiều lời giải ({report.solutionsCounted} > {spec.maxSolutions}).");
                if (report.difficultyScore < spec.minDifficulty || report.difficultyScore > spec.maxDifficulty)
                    report.failReasons.Add($"Điểm độ khó ngoài ngưỡng ({report.difficultyScore:F1} not in [{spec.minDifficulty:F1}, {spec.maxDifficulty:F1}]).");
                if (prevLevelDifficulty.HasValue && report.difficultyScore + spec.allowedDropFromPrev < prevLevelDifficulty.Value)
                    report.failReasons.Add($"Độ khó giảm quá ngưỡng so với màn trước ({report.difficultyScore:F1} < {prevLevelDifficulty.Value - spec.allowedDropFromPrev:F1}).");
            }

            report.passed = !report.timedOut && report.solvable && report.failReasons.Count == 0;
            report.elapsedMs = sw.ElapsedMilliseconds;
            return report;
        }

        private static List<string> CheckStructuralInvariants(Level level, LevelSlotSpec spec)
        {
            var errs = new List<string>();
            if (level == null || level.Grid == null)
            {
                errs.Add("Level hoặc Grid bị null.");
                return errs;
            }

            // Open-grid check: '#' ONLY on perimeter border
            for (int y = 1; y < level.Height - 1; y++)
            {
                for (int x = 1; x < level.Width - 1; x++)
                {
                    if (level.Grid[x, y].Kind == TileKind.Bank)
                        errs.Add($"Không được đặt đất liền '#' ở nội lưới ({x},{y}).");
                }
            }

            // Ch.1 level 1 must have no mechanics
            bool isFirstTutorial = spec != null && spec.levelId == "w1-01";
            var boatStarts = new HashSet<Cell>();
            for (int i = 0; i < level.Boats.Count; i++) boatStarts.Add(level.Boats[i].Start);
            var slotCells = new HashSet<Cell>();
            for (int i = 0; i < level.Slots.Count; i++) slotCells.Add(level.Slots[i].Pos);

            for (int y = 1; y < level.Height - 1; y++)
            {
                for (int x = 1; x < level.Width - 1; x++)
                {
                    Tile t = level.Grid[x, y];
                    bool isMech = t.Kind == TileKind.Hyacinth || t.Kind == TileKind.Current ||
                                  t.Kind == TileKind.Bell || t.Kind == TileKind.Gate || t.Kind == TileKind.Culvert;
                    if (isFirstTutorial && (isMech || t.Kind == TileKind.Merge))
                    {
                        errs.Add($"Màn 1-1 không được chứa cơ chế {t.Kind} tại ({x},{y}).");
                    }
                    if (isMech)
                    {
                        for (int b = 0; b < level.Boats.Count; b++)
                        {
                            int d = Math.Abs(x - level.Boats[b].Start.X) + Math.Abs(y - level.Boats[b].Start.Y);
                            if (d < 2)
                                errs.Add($"Cơ chế {t.Kind} tại ({x},{y}) quá sát Ghe {level.Boats[b].N} (dist={d} < 2).");
                        }
                    }

                    // No chained fixed '-' / '|' guide tiles in interior
                    var c = new Cell(x, y);
                    if (t.Kind == TileKind.Channel && !boatStarts.Contains(c) && !slotCells.Contains(c))
                    {
                        var dirs = new[] { Dir.N, Dir.E, Dir.S, Dir.W };
                        for (int di = 0; di < 4; di++)
                        {
                            Cell nb = c + dirs[di].Delta();
                            if (nb.X <= 0 || nb.X >= level.Width - 1 || nb.Y <= 0 || nb.Y >= level.Height - 1) continue;
                            if (boatStarts.Contains(nb) || slotCells.Contains(nb)) continue;
                            if (level.Grid[nb.X, nb.Y].Kind == TileKind.Channel)
                            {
                                errs.Add($"Hai mảnh cố định nối liền tại ({x},{y})-({nb.X},{nb.Y}).");
                            }
                        }
                    }
                }
            }

            // Verify Culvert pairs have exactly 2 doors
            var culvCounts = new Dictionary<int, int>();
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    if (level.Grid[x, y].Kind == TileKind.Culvert)
                    {
                        int pid = level.Grid[x, y].PairId;
                        culvCounts[pid] = culvCounts.TryGetValue(pid, out int cnt) ? cnt + 1 : 1;
                    }
                }
            }
            foreach (var kv in culvCounts)
            {
                if (kv.Value != 2) errs.Add($"Cặp cống pairId={kv.Key} phải có đúng 2 cửa (hiện có {kv.Value}).");
            }

            return errs;
        }

        private static float ComputeDrawnPct(Level level, RunResult sim, Placement solution)
        {
            var boatStarts = new HashSet<Cell>();
            for (int i = 0; i < level.Boats.Count; i++) boatStarts.Add(level.Boats[i].Start);
            var slotCells = new HashSet<Cell>();
            for (int i = 0; i < level.Slots.Count; i++) slotCells.Add(level.Slots[i].Pos);

            var fixedVisited = new HashSet<Cell>();
            for (int f = 0; f < sim.Frames.Count; f++)
            {
                var fr = sim.Frames[f];
                for (int b = 0; b < fr.Boats.Length; b++)
                {
                    AddIfFixedInterior(level, fr.Boats[b].Pos, boatStarts, slotCells, fixedVisited);
                    if (fr.Boats[b].MidPos.HasValue)
                        AddIfFixedInterior(level, fr.Boats[b].MidPos.Value, boatStarts, slotCells, fixedVisited);
                }
            }

            int drawn = solution.Pieces.Count;
            int denom = drawn + fixedVisited.Count;
            return denom > 0 ? (drawn * 100f) / denom : 0f;
        }

        private static void AddIfFixedInterior(Level level, Cell c, HashSet<Cell> starts, HashSet<Cell> slots, HashSet<Cell> outSet)
        {
            if (starts.Contains(c) || slots.Contains(c)) return;
            if (!level.InBounds(c)) return;
            TileKind k = level.Grid[c.X, c.Y].Kind;
            if (k != TileKind.Empty && k != TileKind.Bank && k != TileKind.Mother)
            {
                outSet.Add(c);
            }
        }

        private static void ApplyTightSolutionToLevel(Level level, Placement sol)
        {
            int straight = 0;
            int curve = 0;
            for (int i = 0; i < sol.Pieces.Count; i++)
            {
                if (sol.Pieces[i].IsCurve) curve++;
                else straight++;
            }
            level.Budget = new Budget(straight, curve, sol.Anchors.Count);
            level.Solution = LevelCloning.ClonePlacement(sol);
        }
    }
}
