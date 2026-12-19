// Algorithm 4.2: Simulated annealing (ủ mô phỏng) combined with 4.1 Random SAW path generation
// and 4.3-4.8 Validation pipeline.
// Uses Metropolis acceptance criterion exp(-deltaE / T) with cooling schedule T *= saCoolingRate.
// Supports stepwise execution via ChapterGenerationSession so Unity EditorApplication.update never freezes.
// Zero UnityEngine / UnityEditor dependencies.

using System;
using System.Collections.Generic;
using System.IO;
using GheGame.Core;

namespace GheGame.Editor.LevelGen
{
    public sealed class SimulatedAnnealingLevelGenerator
    {
        public static PersistedLevelResult GenerateSingleLevel(
            LevelSlotSpec spec,
            ChapterGenSettings settings,
            int levelIndex,
            int salt = 0,
            double? prevDifficulty = null)
        {
            int seed = DeterministicSeed.DeriveLevelSeed(settings.baseSeed, levelIndex, salt);
            var session = new ChapterGenerationSession(
                settings,
                new List<(int index, LevelSlotSpec spec, int salt)> { (levelIndex, spec, salt) },
                prevDifficulty);
            while (!session.IsDone)
            {
                session.Step();
            }
            PersistedLevelResult res = session.Results[0];
            res.derivedSeed = seed;
            res.seedSalt = salt;
            return res;
        }

        /// <summary>
        /// Saves ONLY levels whose validation report passed == true.
        /// Creates a timestamped backup folder before overwriting any existing JSON files.
        /// </summary>
        public static SaveSummary SavePassingLevels(
            string levelsDir,
            string backupRootDir,
            IReadOnlyList<PersistedLevelResult> results)
        {
            var summary = new SaveSummary();
            if (results == null || results.Count == 0) return summary;

            Directory.CreateDirectory(levelsDir);

            // Create backup folder if at least one passing level will overwrite an existing file
            bool anyOverwrite = false;
            for (int i = 0; i < results.Count; i++)
            {
                PersistedLevelResult r = results[i];
                if (r != null && r.hasData && r.report != null && r.report.passed && !string.IsNullOrEmpty(r.levelJson))
                {
                    if (File.Exists(Path.Combine(levelsDir, r.levelId + ".json")))
                    {
                        anyOverwrite = true;
                        break;
                    }
                }
            }

            if (anyOverwrite && !string.IsNullOrEmpty(backupRootDir))
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string backupDir = Path.Combine(backupRootDir, "Levels_" + stamp);
                Directory.CreateDirectory(backupDir);
                summary.BackupDirectory = backupDir;
            }

            for (int i = 0; i < results.Count; i++)
            {
                PersistedLevelResult r = results[i];
                if (r == null || !r.hasData || r.report == null || !r.report.passed || string.IsNullOrEmpty(r.levelJson))
                {
                    if (r != null && !string.IsNullOrEmpty(r.levelId)) summary.SkippedIds.Add(r.levelId);
                    continue;
                }

                string targetPath = Path.Combine(levelsDir, r.levelId + ".json");
                if (File.Exists(targetPath) && !string.IsNullOrEmpty(summary.BackupDirectory))
                {
                    File.Copy(targetPath, Path.Combine(summary.BackupDirectory, r.levelId + ".json"), overwrite: true);
                }

                File.WriteAllText(targetPath, r.levelJson);
                summary.WrittenIds.Add(r.levelId);
            }

            return summary;
        }
    }

    internal struct CandidateBlueprint
    {
        public int W;
        public int H;
        public int DockY;
        public List<(int x, int y, Dir dir)> Boats;
        public Dictionary<Cell, char> Overlays;
        public List<MergeDef> Merges;
        public List<BellDef> Bells;
        public List<GateDef> Gates;
        public List<CulvertDef> Culverts;
        public int PieceBudget;
        public int AnchorBudget;

        public CandidateBlueprint DeepClone()
        {
            return new CandidateBlueprint
            {
                W = W,
                H = H,
                DockY = DockY,
                Boats = new List<(int, int, Dir)>(Boats),
                Overlays = new Dictionary<Cell, char>(Overlays),
                Merges = new List<MergeDef>(Merges),
                Bells = new List<BellDef>(Bells),
                Gates = new List<GateDef>(Gates),
                Culverts = new List<CulvertDef>(Culverts),
                PieceBudget = PieceBudget,
                AnchorBudget = AnchorBudget
            };
        }

        public Level ToLevel(LevelSlotSpec spec)
        {
            return LevelCloning.BuildOpenGridLevel(
                spec.levelId, spec.levelName, spec.tutorialTags,
                W, H, DockY, Overlays, Boats,
                PieceBudget, AnchorBudget, spec.maxTicks,
                Merges, Bells, Gates, Culverts);
        }
    }

    /// <summary>
    /// Stepwise asynchronous session executing 4.1 SAW + 4.2 Simulated Annealing + 4.3-4.8 Validate
    /// one tiny step per Step() call so Unity Editor remains responsive with progress bar &amp; Cancel button.
    /// </summary>
    public sealed class ChapterGenerationSession
    {
        private readonly ChapterGenSettings _settings;
        private readonly List<(int index, LevelSlotSpec spec, int salt)> _queue;
        private readonly bool _validateOnlyMode;
        private readonly List<Level> _validateOnlyLevels;

        public readonly List<PersistedLevelResult> Results = new List<PersistedLevelResult>();
        public bool IsDone { get; private set; }
        public bool IsCancelled { get; private set; }
        public float Progress01 { get; private set; }
        public string StatusText { get; private set; } = "Sẵn sàng";

        private int _qIdx;
        private double? _prevDiff;

        // Per-level SA state
        private bool _levelInitDone;
        private Random _rng;
        private int _derivedSeed;
        private int _restart;
        private int _saStep;
        private double _temp;
        private CandidateBlueprint _curBp;
        private double _curEnergy;
        private CandidateBlueprint _bestBp;
        private Level _bestLevel;
        private double _bestEnergy;
        private bool _foundEarlyPass;

        public ChapterGenerationSession(
            ChapterGenSettings settings,
            List<(int index, LevelSlotSpec spec, int salt)> targets,
            double? initialPrevDifficulty = null)
        {
            _settings = settings;
            _queue = targets;
            _prevDiff = initialPrevDifficulty;
            _validateOnlyMode = false;
            if (_queue == null || _queue.Count == 0) IsDone = true;
        }

        public ChapterGenerationSession(
            ChapterGenSettings settings,
            List<(int index, LevelSlotSpec spec, int salt)> targets,
            List<Level> existingLevels,
            double? initialPrevDifficulty = null)
        {
            _settings = settings;
            _queue = targets;
            _validateOnlyLevels = existingLevels;
            _validateOnlyMode = true;
            _prevDiff = initialPrevDifficulty;
            if (_queue == null || _queue.Count == 0) IsDone = true;
        }

        public void Cancel()
        {
            IsCancelled = true;
            IsDone = true;
            StatusText = "Đã hủy";
        }

        /// <summary>Executes one small unit of work (1 SA step or 1 level validation).</summary>
        public void Step()
        {
            if (IsDone || IsCancelled) return;
            if (_qIdx >= _queue.Count)
            {
                IsDone = true;
                Progress01 = 1f;
                StatusText = "Hoàn tất";
                return;
            }

            var entry = _queue[_qIdx];
            LevelSlotSpec spec = entry.spec;

            if (_validateOnlyMode)
            {
                StatusText = $"Validate {spec.levelId} ({_qIdx + 1}/{_queue.Count})...";
                Level lv = _validateOnlyLevels[_qIdx];
                LevelValidationReport rep = DifficultyScorer.Validate(lv, spec, _settings, _prevDiff);
                Results.Add(new PersistedLevelResult
                {
                    levelId = spec.levelId,
                    derivedSeed = DeterministicSeed.DeriveLevelSeed(_settings.baseSeed, entry.index, entry.salt),
                    seedSalt = entry.salt,
                    levelJson = LevelJsonSerializer.ToJson(lv),
                    report = rep,
                    hasData = true
                });
                if (rep.solvable && !rep.timedOut) _prevDiff = rep.difficultyScore;
                _qIdx++;
                Progress01 = (float)_qIdx / _queue.Count;
                if (_qIdx >= _queue.Count) { IsDone = true; StatusText = "Hoàn tất validate"; }
                return;
            }

            if (!_levelInitDone)
            {
                _derivedSeed = DeterministicSeed.DeriveLevelSeed(_settings.baseSeed, entry.index, entry.salt);
                _rng = new Random(_derivedSeed);
                _restart = 0;
                _saStep = 0;
                _temp = Math.Max(0.5, _settings.saInitialTemp);
                _foundEarlyPass = false;
                _bestEnergy = double.PositiveInfinity;
                _curBp = BuildInitialBlueprint(spec, _settings, _rng, _restart);
                _curEnergy = EvaluateEnergy(_curBp, spec, _settings, _prevDiff, out Level initLv, out bool initPassed);
                _bestBp = _curBp.DeepClone();
                _bestLevel = initLv;
                _bestEnergy = _curEnergy;
                if (initPassed) _foundEarlyPass = true;
                _levelInitDone = true;
                StatusText = $"Generate {spec.levelId} (seed {_derivedSeed})...";
                return;
            }

            // Perform 1 Simulated Annealing iteration (skip straight to final validate if early-passed)
            if (!_foundEarlyPass && _restart < Math.Max(1, _settings.saRestarts))
            {
                if (_saStep < Math.Max(5, _settings.saMaxSteps))
                {
                    CandidateBlueprint neighbor = MutateBlueprint(_curBp, spec, _rng);
                    double nextEnergy = EvaluateEnergy(neighbor, spec, _settings, _prevDiff, out Level nLv, out bool nPassed);
                    double deltaE = nextEnergy - _curEnergy;

                    // Metropolis acceptance rule: always accept improvements; accept worse with exp(-deltaE / T)
                    bool accept = deltaE <= 0.0 || _rng.NextDouble() < Math.Exp(-deltaE / Math.Max(0.05, _temp));
                    if (accept)
                    {
                        _curBp = neighbor;
                        _curEnergy = nextEnergy;
                    }
                    if (nextEnergy < _bestEnergy)
                    {
                        _bestEnergy = nextEnergy;
                        _bestBp = neighbor.DeepClone();
                        _bestLevel = nLv;
                    }
                    if (nPassed)
                    {
                        _foundEarlyPass = true;
                    }

                    _temp *= _settings.saCoolingRate;
                    _saStep++;

                    float levelSub = ((_restart * Math.Max(5, _settings.saMaxSteps)) + _saStep) /
                                     (float)(Math.Max(1, _settings.saRestarts) * Math.Max(5, _settings.saMaxSteps));
                    Progress01 = (_qIdx + Math.Min(0.95f, levelSub)) / _queue.Count;
                    StatusText = $"SA {spec.levelId} [R{_restart + 1} bước {_saStep}] T={_temp:F2}";
                    return;
                }

                // Start next restart with a fresh random SAW seed layout
                _restart++;
                _saStep = 0;
                _temp = Math.Max(0.5, _settings.saInitialTemp);
                if (_restart < Math.Max(1, _settings.saRestarts))
                {
                    _curBp = BuildInitialBlueprint(spec, _settings, _rng, _restart);
                    _curEnergy = EvaluateEnergy(_curBp, spec, _settings, _prevDiff, out Level rLv, out bool rPassed);
                    if (_curEnergy < _bestEnergy)
                    {
                        _bestEnergy = _curEnergy;
                        _bestBp = _curBp.DeepClone();
                        _bestLevel = rLv;
                    }
                    if (rPassed) _foundEarlyPass = true;
                    return;
                }
            }

            // Final authoritative full validation (4.3-4.8 with full validationTimeoutMs)
            Level finalLv = _bestBp.ToLevel(spec);
            LevelValidationReport finalReport = DifficultyScorer.Validate(finalLv, spec, _settings, _prevDiff);
            if (!finalReport.solvable && _bestLevel != null)
            {
                finalLv = _bestLevel;
            }

            Results.Add(new PersistedLevelResult
            {
                levelId = spec.levelId,
                derivedSeed = _derivedSeed,
                seedSalt = entry.salt,
                levelJson = LevelJsonSerializer.ToJson(finalLv),
                report = finalReport,
                hasData = true
            });

            if (finalReport.solvable && !finalReport.timedOut) _prevDiff = finalReport.difficultyScore;
            _qIdx++;
            _levelInitDone = false;
            Progress01 = (float)_qIdx / _queue.Count;
            if (_qIdx >= _queue.Count)
            {
                IsDone = true;
                StatusText = "Hoàn tất generate";
            }
        }

        private static double EvaluateEnergy(
            CandidateBlueprint bp,
            LevelSlotSpec spec,
            ChapterGenSettings settings,
            double? prevDiff,
            out Level evaluatedLevel,
            out bool passed)
        {
            evaluatedLevel = bp.ToLevel(spec);
            // Fast timeout inside SA inner loop; final candidate receives full timeout
            int innerMs = Math.Min(350, Math.Max(150, settings.validationTimeoutMs / 5));
            LevelValidationReport r = DifficultyScorer.Validate(evaluatedLevel, spec, settings, prevDiff, timeoutOverrideMs: innerMs, skipAblation: false);

            passed = r.passed;
            if (r.timedOut) return 5000.0;
            if (!r.solvable) return 2000.0 + r.failReasons.Count * 100.0;

            double penalty = 0.0;
            if (!r.greedyFailed) penalty += 220.0;
            if (!r.noRedundant) penalty += 140.0 + r.redundantSuggestions.Count * 35.0;
            if (!r.introMechanicUsed) penalty += 260.0;
            if (r.shortestLen < spec.minShortestLen) penalty += (spec.minShortestLen - r.shortestLen) * 50.0;
            if (r.drawnPct < spec.minDrawnPct) penalty += (spec.minDrawnPct - r.drawnPct) * 4.0;
            if (r.statesExplored < spec.minStatesExplored) penalty += (spec.minStatesExplored - r.statesExplored) * 2.0;
            if (r.solutionsCounted > spec.maxSolutions) penalty += (r.solutionsCounted - spec.maxSolutions) * 20.0;
            if (r.difficultyScore < spec.minDifficulty) penalty += (spec.minDifficulty - r.difficultyScore) * 8.0;
            if (r.difficultyScore > spec.maxDifficulty) penalty += (r.difficultyScore - spec.maxDifficulty) * 4.0;
            if (prevDiff.HasValue && r.difficultyScore + spec.allowedDropFromPrev < prevDiff.Value)
                penalty += (prevDiff.Value - spec.allowedDropFromPrev - r.difficultyScore) * 10.0;

            // Energy = -difficulty + hard-constraint penalties
            return -r.difficultyScore + penalty;
        }

        private static CandidateBlueprint BuildInitialBlueprint(LevelSlotSpec spec, ChapterGenSettings settings, Random rng, int restart)
        {
            int w = spec.width;
            int h = spec.height;
            int boats = Math.Max(1, Math.Min(CoreConstants.MaxBoats, spec.boatCount));
            int dockY = Math.Max(1, Math.Min(h - 2, boats == 1 ? (rng.Next(0, 2) == 0 ? 1 : 2) : (h - 1) / 2));
            int entryX = Math.Max(4, w - 2 - boats); // First cell strictly west of dock slots

            var bp = new CandidateBlueprint
            {
                W = w,
                H = h,
                DockY = dockY,
                Boats = new List<(int x, int y, Dir dir)>(),
                Overlays = new Dictionary<Cell, char>(),
                Merges = new List<MergeDef>(),
                Bells = new List<BellDef>(),
                Gates = new List<GateDef>(),
                Culverts = new List<CulvertDef>(),
                PieceBudget = Math.Min(16, spec.minShortestLen + 5 + (boats == 3 ? 2 : 0)),
                AnchorBudget = spec.anchorBudget
            };

            // Sample initial boat starts using 4.1 Random SAW generator
            var sawPaths = RandomSawPathGenerator.GenerateMultiBoatPaths(w, h, dockY, boats, settings, rng);
            bool has = false;
            bool HasMech(string m) => spec.allowedMechanics.Contains(m) || spec.introMechanics.Contains(m);

            // Ch.1 level 1..2: pure fixed constraints ('|' / '-') with zero mechanics
            if (!HasMech("merge") && !HasMech("culvert") && !HasMech("hyacinth") && !HasMech("current") && !HasMech("bell"))
            {
                int sy = dockY <= 2 ? Math.Min(h - 2, h - 2) : 1;
                bp.Boats.Add((1, sy, Dir.E));
                int cx = Math.Max(4, entryX - 2);
                int cy = Math.Max(1, Math.Min(h - 2, (dockY + sy) / 2));
                bp.Overlays[new Cell(cx, cy)] = '|';
                if (spec.levelId == "w1-02" || restart % 2 == 1)
                {
                    int mx = Math.Min(entryX - 1, cx + 1);
                    if (mx != cx) bp.Overlays[new Cell(mx, dockY)] = '-';
                }
                bp.PieceBudget = 9;
                return bp;
            }

            // Place deterministic order-inverted boat formations compatible with allowed mechanics
            bool useCounter = HasMech("counter_current");
            bool useCurrent = HasMech("current");
            bool useHyacinth = HasMech("hyacinth");
            bool useFixedMerge = HasMech("fixed_merge");
            bool useBellGate = HasMech("bell") && HasMech("gate");
            bool useCulvert = HasMech("culvert");

            if (boats == 1)
            {
                // 1B Culvert intro
                if (useCulvert)
                {
                    bp.DockY = 1;
                    bp.Boats.Add((1, 2, Dir.E));
                    int inX = Math.Max(4, Math.Min(w - 4, 5 + (restart % 2)));
                    int inY = Math.Max(4, h - 2);
                    int outX = w - 3;
                    bp.Overlays[new Cell(inX, inY)] = 'O';
                    bp.Overlays[new Cell(outX, bp.DockY)] = 'O';
                    bp.Culverts.Add(new CulvertDef(new Cell(inX, inY), Dir.W, 0));
                    bp.Culverts.Add(new CulvertDef(new Cell(outX, bp.DockY), Dir.E, 0));
                    bp.PieceBudget = 9;
                    return bp;
                }
                bp.Boats.Add((sawPaths[0].x, sawPaths[0].y, sawPaths[0].dir));
                return bp;
            }

            // Multi-boat (2 or 3 boats): build clean lanes with dist >= 2 from boat starts
            int topY = Math.Max(1, dockY - 2);
            int botY = Math.Min(h - 2, dockY + 2);
            int bot2Y = Math.Min(h - 2, botY + 1);

            if (useBellGate && useCulvert && useCurrent && useHyacinth && useFixedMerge && boats == 3)
            {
                // Finale template: Current -> Bell0 -> Culvert0 -> FixedMerge -> Hyacinth -> Gate1 (unbypassable)
                bp.Boats.Add((1, topY, Dir.E));
                bp.Boats.Add((1, botY, Dir.E));
                bp.Boats.Add((1, bot2Y, Dir.E));
                int d1X = entryX;
                int hX = d1X - 1;
                int mX = hX - 1;
                bp.Overlays[new Cell(mX, dockY)] = '┬';
                bp.Merges.Add(new MergeDef(new Cell(mX, dockY), Dir.E));
                bp.Overlays[new Cell(hX, dockY)] = 'h';
                bp.Overlays[new Cell(d1X, dockY)] = 'd';
                bp.Gates.Add(new GateDef(new Cell(d1X, dockY), 1, false));
                bp.Overlays[new Cell(4, topY)] = '>';
                bp.Overlays[new Cell(5, topY)] = 'p';
                bp.Bells.Add(new BellDef(new Cell(5, topY), 0));
                bp.Overlays[new Cell(6, topY)] = 'O';
                bp.Overlays[new Cell(4, dockY)] = 'O';
                bp.Culverts.Add(new CulvertDef(new Cell(6, topY), Dir.W, 0));
                bp.Culverts.Add(new CulvertDef(new Cell(4, dockY), Dir.E, 0));
                bp.Overlays[new Cell(4, botY)] = 'd';
                bp.Gates.Add(new GateDef(new Cell(4, botY), 0, false));
                bp.Overlays[new Cell(5, botY)] = 'p';
                bp.Bells.Add(new BellDef(new Cell(5, botY), 1));
                bp.PieceBudget = 15;
                return bp;
            }

            if (useBellGate && useCulvert && boats == 3)
            {
                bp.Boats.Add((1, topY, Dir.E));
                bp.Boats.Add((1, botY, Dir.E));
                bp.Boats.Add((2, bot2Y, Dir.E));
                int g1X = entryX;
                bp.Overlays[new Cell(3, topY)] = 'p';
                bp.Bells.Add(new BellDef(new Cell(3, topY), 0));
                bp.Overlays[new Cell(5, topY)] = 'O';
                bp.Overlays[new Cell(g1X - 1, dockY)] = 'O';
                bp.Culverts.Add(new CulvertDef(new Cell(5, topY), Dir.W, 0));
                bp.Culverts.Add(new CulvertDef(new Cell(g1X - 1, dockY), Dir.E, 0));
                bp.Overlays[new Cell(g1X, dockY)] = 'd';
                bp.Gates.Add(new GateDef(new Cell(g1X, dockY), 1, false));
                bp.Overlays[new Cell(4, botY)] = 'd';
                bp.Gates.Add(new GateDef(new Cell(4, botY), 0, false));
                bp.Overlays[new Cell(5, botY)] = 'p';
                bp.Bells.Add(new BellDef(new Cell(5, botY), 1));
                bp.PieceBudget = 15;
                return bp;
            }

            if (useBellGate)
            {
                if (spec.levelId == "w2-03" && w >= 12)
                {
                    bp.Boats.Add((1, 2, Dir.E));
                    bp.Boats.Add((1, 4, Dir.E));
                    bp.DockY = 2;
                    bp.Overlays[new Cell(3, 2)] = 'p';
                    bp.Overlays[new Cell(8, 2)] = 'd';
                    bp.Overlays[new Cell(4, 4)] = 'd';
                    bp.Overlays[new Cell(6, 4)] = 'p';
                    bp.Bells.Add(new BellDef(new Cell(3, 2), 0));
                    bp.Bells.Add(new BellDef(new Cell(6, 4), 1));
                    bp.Gates.Add(new GateDef(new Cell(8, 2), 1, false));
                    bp.Gates.Add(new GateDef(new Cell(4, 4), 0, false));
                    bp.PieceBudget = 11;
                    return bp;
                }

                if (spec.levelId == "w2-02" && w >= 11)
                {
                    bp.Boats.Add((1, topY, Dir.E));
                    bp.Boats.Add((4, botY, Dir.E));
                    bp.Overlays[new Cell(3, topY)] = 'p';
                    bp.Overlays[new Cell(5, topY)] = 'p';
                    bp.Overlays[new Cell(entryX, dockY)] = 'd';
                    bp.Bells.Add(new BellDef(new Cell(3, topY), 0));
                    bp.Bells.Add(new BellDef(new Cell(5, topY), 0));
                    bp.Gates.Add(new GateDef(new Cell(entryX, dockY), 0, true));
                    bp.PieceBudget = 10;
                    return bp;
                }

                bp.Boats.Add((1, topY, Dir.E));
                if (boats == 3) bp.Boats.Add((1, dockY, Dir.E));
                bp.Boats.Add((boats == 2 ? 2 + (restart % 2) : 2, botY, Dir.E));

                int gX = entryX;
                bp.Overlays[new Cell(gX, dockY)] = 'd';
                bp.Gates.Add(new GateDef(new Cell(gX, dockY), 0, false));
                if (useCurrent) bp.Overlays[new Cell(3, topY)] = '>';
                int bellX = useCurrent ? 5 : 4;
                bp.Overlays[new Cell(bellX, topY)] = 'p';
                bp.Bells.Add(new BellDef(new Cell(bellX, topY), 0));
                if (useCulvert && gX >= 5)
                {
                    bp.Overlays[new Cell(3, topY)] = 'O';
                    bp.Overlays[new Cell(3, dockY)] = 'O';
                    bp.Culverts.Add(new CulvertDef(new Cell(3, topY), Dir.W, 0));
                    bp.Culverts.Add(new CulvertDef(new Cell(3, dockY), Dir.E, 0));
                }
                bp.PieceBudget = boats == 3 ? 14 : 11;
                return bp;
            }

            if (useCulvert)
            {
                bp.Boats.Add((1, topY, Dir.E));
                bp.Boats.Add((Math.Min(4, 2 + (restart % 2)), botY, Dir.E));
                if (boats == 3) bp.Boats.Add((1, bot2Y, Dir.E));
                if (useCurrent) bp.Overlays[new Cell(3, topY)] = '>';
                int hX = useHyacinth ? entryX : entryX + 1;
                int cOutX = Math.Max(4, useHyacinth ? hX - 2 : entryX - 1);
                int cInX = Math.Max(useCurrent ? 4 : 3, Math.Min(cOutX, useCurrent ? 4 + (restart % 2) : 5));
                bp.Overlays[new Cell(cInX, topY)] = 'O';
                bp.Overlays[new Cell(cOutX, dockY)] = 'O';
                bp.Culverts.Add(new CulvertDef(new Cell(cInX, topY), Dir.W, 0));
                bp.Culverts.Add(new CulvertDef(new Cell(cOutX, dockY), Dir.E, 0));
                if (useHyacinth && !bp.Overlays.ContainsKey(new Cell(hX, dockY)))
                    bp.Overlays[new Cell(hX, dockY)] = 'h';
                bp.PieceBudget = boats == 3 ? 13 : 10;
                return bp;
            }

            // Chapter 1 multi-boat templates
            if (useCounter)
            {
                bp.Boats.Add((1, dockY + (boats == 2 ? 1 : -2), Dir.E));
                if (boats == 2)
                {
                    bp.Boats.Add((Math.Min(w - 3, entryX), topY, Dir.W));
                    bp.Overlays[new Cell(Math.Max(3, entryX - 2), topY)] = '<';
                }
                else
                {
                    bp.Boats.Add((3, dockY, Dir.E));
                    bp.Boats.Add((Math.Min(w - 3, 7), botY, Dir.W));
                    bp.Overlays[new Cell(3, topY)] = '>';
                    bp.Overlays[new Cell(5, botY)] = '<';
                    if (useHyacinth) bp.Overlays[new Cell(entryX, dockY)] = 'h';
                }
                bp.PieceBudget = boats == 3 ? 13 : 11;
                return bp;
            }

            // Standard order-inverted multi-boat placement (distinct lanes for 2B & 3B)
            if (boats == 3)
            {
                if (w <= 9)
                {
                    bp.Boats.Add((1, 1, Dir.E));
                    bp.Boats.Add((2, 3, Dir.E));
                    bp.Boats.Add((3, 5, Dir.E));
                }
                else
                {
                    bp.Boats.Add((1, topY, Dir.E));
                    bp.Boats.Add((3, dockY, Dir.E));
                    bp.Boats.Add((3, botY, Dir.E));
                }
            }
            else
            {
                bp.Boats.Add((1, useCurrent ? topY : dockY, Dir.E));
                bp.Boats.Add((useCurrent ? 3 : Math.Min(4, 2 + (restart % 2)), useCurrent ? botY : topY, Dir.E));
            }

            if (useCurrent) bp.Overlays[new Cell(3, topY)] = '>';
            if (useFixedMerge)
            {
                int mx = entryX;
                bp.Overlays[new Cell(mx, dockY)] = '┴';
                bp.Merges.Add(new MergeDef(new Cell(mx, dockY), Dir.E));
                if (useHyacinth && !bp.Overlays.ContainsKey(new Cell(mx - 1, dockY)))
                    bp.Overlays[new Cell(mx - 1, dockY)] = 'h';
                has = true;
            }
            else if (useHyacinth)
            {
                if (bp.AnchorBudget > 0 || boats == 3)
                    bp.Overlays[new Cell(entryX, dockY)] = 'h';
                else
                    bp.Overlays[new Cell(Math.Min(entryX - 1, 5), dockY - 1)] = 'H';
                has = true;
            }
            if (!has && bp.Boats.Count == 2 && restart > 0)
            {
                bp.Boats[1] = (Math.Min(entryX - 2, 3 + (restart % 2)), botY, Dir.E);
            }
            bp.PieceBudget = boats == 3 ? Math.Max(12, spec.minShortestLen + 5) : (useCurrent ? 11 : 10);
            return bp;
        }

        private static CandidateBlueprint MutateBlueprint(CandidateBlueprint src, LevelSlotSpec spec, Random rng)
        {
            var bp = src.DeepClone();
            int op = rng.Next(0, 3);
            int entryX = Math.Max(4, bp.W - 2 - bp.Boats.Count);

            if (op == 0 && bp.Boats.Count > 0)
            {
                // Shift one boat start ±1 in X or Y staying dist >= 2 from mechanics
                int bi = rng.Next(0, bp.Boats.Count);
                var b = bp.Boats[bi];
                int dx = rng.Next(-1, 2);
                int dy = rng.Next(-1, 2);
                if (dx == 0 && dy == 0) dx = 1;
                int nx = Math.Max(1, Math.Min(entryX - 1, b.x + dx));
                int ny = Math.Max(1, Math.Min(bp.H - 2, b.y + dy));
                if (!bp.Overlays.ContainsKey(new Cell(nx, ny)) && !BoatAt(bp, nx, ny, bi))
                {
                    if (DistOk(bp, nx, ny)) bp.Boats[bi] = (nx, ny, b.dir);
                }
            }
            else if (op == 1 && bp.Overlays.Count > 0)
            {
                // Move one non-linked standalone obstacle ±1
                var candidates = new List<Cell>();
                foreach (var kv in bp.Overlays)
                {
                    if (kv.Value == '|' || kv.Value == '-' || kv.Value == 'h' || kv.Value == 'H' || kv.Value == '>' || kv.Value == '<')
                        candidates.Add(kv.Key);
                }
                if (candidates.Count > 0)
                {
                    Cell oldC = candidates[rng.Next(0, candidates.Count)];
                    char ch = bp.Overlays[oldC];
                    int nx = Math.Max(1, Math.Min(entryX - 1, oldC.X + rng.Next(-1, 2)));
                    int ny = Math.Max(1, Math.Min(bp.H - 2, oldC.Y + rng.Next(-1, 2)));
                    var newC = new Cell(nx, ny);
                    if (!bp.Overlays.ContainsKey(newC) && !BoatAt(bp, nx, ny, -1))
                    {
                        bool distOk = true;
                        for (int i = 0; i < bp.Boats.Count; i++)
                        {
                            if (Math.Abs(nx - bp.Boats[i].x) + Math.Abs(ny - bp.Boats[i].y) < 2)
                            { distOk = false; break; }
                        }
                        if (distOk)
                        {
                            bp.Overlays.Remove(oldC);
                            bp.Overlays[newC] = ch;
                        }
                    }
                }
            }
            else
            {
                // Slight piece budget adjustment (±1) to tighten/open search without starving solvable layouts
                int delta = rng.Next(0, 2) == 0 ? 1 : -1;
                bp.PieceBudget = Math.Max(spec.minShortestLen + 2, Math.Min(18, bp.PieceBudget + delta));
            }

            return bp;
        }

        private static bool BoatAt(CandidateBlueprint bp, int x, int y, int excludeIdx)
        {
            for (int i = 0; i < bp.Boats.Count; i++)
            {
                if (i != excludeIdx && bp.Boats[i].x == x && bp.Boats[i].y == y) return true;
            }
            return false;
        }

        private static bool DistOk(CandidateBlueprint bp, int bx, int by)
        {
            foreach (var kv in bp.Overlays)
            {
                if (kv.Value == '|' || kv.Value == '-') continue;
                if (Math.Abs(bx - kv.Key.X) + Math.Abs(by - kv.Key.Y) < 2) return false;
            }
            return true;
        }
    }
}
