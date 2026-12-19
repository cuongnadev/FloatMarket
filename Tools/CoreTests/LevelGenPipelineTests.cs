using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GheGame.Core;
using GheGame.Editor.LevelGen;
using NUnit.Framework;

namespace GheGame.CoreTests
{
    [TestFixture]
    public class LevelGenPipelineTests
    {
        private static string FindLevelsDir()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, "Assets", "_Game", "Resources", "Levels");
                if (Directory.Exists(candidate)) return candidate;
                dir = Directory.GetParent(dir)?.FullName;
            }
            Assert.Fail("Could not locate Assets/_Game/Resources/Levels.");
            return null;
        }

        [Test]
        public void AStarAndBranchAndBound_ValidateRepresentativeLiveLevels()
        {
            string levelsDir = FindLevelsDir();
            ChapterGenSettings ch1 = ChapterDefaultsFactory.CreateChapter1Defaults();
            ChapterGenSettings ch2 = ChapterDefaultsFactory.CreateChapter2Defaults();
            string[] checkIds = { "w1-01", "w1-06", "w1-08", "w1-10", "w2-01", "w2-05" };

            foreach (string id in checkIds)
            {
                string path = Path.Combine(levelsDir, id + ".json");
                Level lv = LevelJsonDeserializer.FromJson(File.ReadAllText(path));
                ChapterGenSettings cfg = id.StartsWith("w1-") ? ch1 : ch2;
                LevelSlotSpec spec = cfg.levels.First(s => s.levelId == id);

                LevelValidationReport rep = DifficultyScorer.Validate(lv, spec, cfg, timeoutOverrideMs: 4000);
                TestContext.WriteLine(
                    $"{id}: passed={rep.passed} timeout={rep.timedOut} sol={rep.solvable} len={rep.shortestLen} " +
                    $"drawn={rep.drawnPct:F1}% sols={rep.solutionsCounted} states={rep.statesExplored} " +
                    $"greedyFail={rep.greedyFailed}({rep.greedyBotThatWon}) noRed={rep.noRedundant} intro={rep.introMechanicUsed} " +
                    $"diff={rep.difficultyScore:F1} ms={rep.elapsedMs} fails=[{string.Join("; ", rep.failReasons)}] red=[{string.Join("; ", rep.redundantSuggestions)}]");

                Assert.IsFalse(rep.timedOut, $"{id} timed out unexpectedly.");
                Assert.IsTrue(rep.solvable, $"{id} must be solvable by A*.");
                Assert.IsTrue(rep.greedyFailed, $"{id} must defeat greedy baseline.");
                Assert.IsTrue(rep.noRedundant, $"{id} must have no redundant tiles: {string.Join("; ", rep.redundantSuggestions)}");
                Assert.IsTrue(rep.introMechanicUsed, $"{id} must enforce intro mechanic.");
                Assert.AreEqual(Outcome.Won, Simulation.Run(lv, lv.Solution).Outcome, $"{id} A* solution must win Simulation.Run.");
            }
        }

        [Test]
        public void Generator_SameSeedAndConfig_ProducesIdenticalOutput()
        {
            ChapterGenSettings cfg = ChapterDefaultsFactory.CreateChapter1Defaults();
            cfg.baseSeed = 424242;
            cfg.saMaxSteps = 12;
            cfg.saRestarts = 1;
            LevelSlotSpec spec = cfg.levels[0];

            PersistedLevelResult runA = SimulatedAnnealingLevelGenerator.GenerateSingleLevel(spec, cfg, 0, salt: 0);
            PersistedLevelResult runB = SimulatedAnnealingLevelGenerator.GenerateSingleLevel(spec, cfg, 0, salt: 0);

            Assert.AreEqual(runA.derivedSeed, runB.derivedSeed);
            Assert.AreEqual(runA.levelJson, runB.levelJson);
            Assert.AreEqual(runA.report.passed, runB.report.passed);
            Assert.AreEqual(runA.report.shortestLen, runB.report.shortestLen);
            Assert.AreEqual(runA.report.difficultyScore, runB.report.difficultyScore, 0.0001f);
        }

        [Test]
        public void Generator_Chapter1AndChapter2_DryRunAndReportStats()
        {
            var chapters = new[]
            {
                ChapterDefaultsFactory.CreateChapter1Defaults(),
                ChapterDefaultsFactory.CreateChapter2Defaults()
            };

            foreach (ChapterGenSettings cfg in chapters)
            {
                // Match ChapterConfig timeout while keeping test runtime reasonable
                cfg.saMaxSteps = 15;
                cfg.saRestarts = 2;
                cfg.validationTimeoutMs = 2000;

                var targets = new List<(int, LevelSlotSpec, int)>();
                for (int i = 0; i < cfg.levels.Count; i++) targets.Add((i, cfg.levels[i], 0));

                var session = new ChapterGenerationSession(cfg, targets);
                int safety = 0;
                while (!session.IsDone && safety++ < 2000)
                {
                    session.Step();
                }

                Assert.IsTrue(session.IsDone, $"Ch.{cfg.chapterNumber} session should finish cleanly.");
                int passCnt = 0;
                var reasonCounts = new Dictionary<string, int>();

                foreach (PersistedLevelResult r in session.Results)
                {
                    if (r.report.passed)
                    {
                        passCnt++;
                        Level roundTripped = LevelJsonDeserializer.FromJson(r.levelJson);
                        Assert.IsEmpty(Validator.ValidateLevel(roundTripped), $"{r.levelId} failed Validator after JSON round-trip.");
                        Assert.AreEqual(Outcome.Won, Simulation.Run(roundTripped, roundTripped.Solution).Outcome, $"{r.levelId} failed Simulation.Run.");
                    }
                    else
                    {
                        foreach (string reason in r.report.failReasons)
                        {
                            string bucket = reason.Split('(')[0].Trim();
                            reasonCounts[bucket] = reasonCounts.TryGetValue(bucket, out int c) ? c + 1 : 1;
                        }
                    }

                    TestContext.WriteLine(
                        $"[Ch.{cfg.chapterNumber} DryRun] {r.levelId}: {(r.report.passed ? "PASS" : (r.report.timedOut ? "TIMEOUT" : "FAIL"))} " +
                        $"len={r.report.shortestLen} drawn={r.report.drawnPct:F1}% sols={r.report.solutionsCounted} st={r.report.statesExplored} " +
                        $"diff={r.report.difficultyScore:F1} ms={r.report.elapsedMs} fails=[{string.Join("; ", r.report.failReasons)}]");
                }

                string topReasons = string.Join(", ", reasonCounts.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}:{kv.Value}"));
                TestContext.WriteLine($"=== Ch.{cfg.chapterNumber} Summary: {passCnt}/{session.Results.Count} passed | Fail buckets: {topReasons} ===");
            }
        }

        [Test]
        public void Generator_SavePassingOnly_CreatesBackupAndSkipsFailed()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "fm_levelgen_save_" + Guid.NewGuid().ToString("N"));
            string levelsDir = Path.Combine(tempRoot, "Levels");
            string backupsDir = Path.Combine(tempRoot, "Backups");
            try
            {
                Directory.CreateDirectory(levelsDir);
                string livePathPass = Path.Combine(levelsDir, "w1-01.json");
                string livePathFail = Path.Combine(levelsDir, "w1-02.json");
                File.WriteAllText(livePathPass, "{\"old\":\"pass\"}");
                File.WriteAllText(livePathFail, "{\"old\":\"keep_me\"}");

                ChapterGenSettings cfg = ChapterDefaultsFactory.CreateChapter1Defaults();
                Level sample = LevelJsonDeserializer.FromJson(File.ReadAllText(Path.Combine(FindLevelsDir(), "w1-01.json")));
                string validJson = LevelJsonSerializer.ToJson(sample);

                var batch = new List<PersistedLevelResult>
                {
                    new PersistedLevelResult { levelId = "w1-01", hasData = true, levelJson = validJson, report = new LevelValidationReport { passed = true } },
                    new PersistedLevelResult { levelId = "w1-02", hasData = true, levelJson = "{\"new\":\"bad\"}", report = new LevelValidationReport { passed = false } }
                };

                SaveSummary sum = SimulatedAnnealingLevelGenerator.SavePassingLevels(levelsDir, backupsDir, batch);

                CollectionAssert.AreEqual(new[] { "w1-01" }, sum.WrittenIds);
                CollectionAssert.AreEqual(new[] { "w1-02" }, sum.SkippedIds);
                Assert.IsTrue(!string.IsNullOrEmpty(sum.BackupDirectory) && Directory.Exists(sum.BackupDirectory));
                Assert.AreEqual("{\"old\":\"pass\"}", File.ReadAllText(Path.Combine(sum.BackupDirectory, "w1-01.json")));
                Assert.AreEqual("{\"old\":\"keep_me\"}", File.ReadAllText(livePathFail), "Failed level must NOT overwrite live JSON.");

                Level reloaded = LevelJsonDeserializer.FromJson(File.ReadAllText(livePathPass));
                Assert.AreEqual(Outcome.Won, Simulation.Run(reloaded, reloaded.Solution).Outcome);
            }
            finally
            {
                if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
            }
        }

        [Test]
        public void Generator_CancelMidRun_DoesNotCorruptExistingData()
        {
            ChapterGenSettings cfg = ChapterDefaultsFactory.CreateChapter1Defaults();
            var targets = new List<(int, LevelSlotSpec, int)>();
            for (int i = 0; i < cfg.levels.Count; i++) targets.Add((i, cfg.levels[i], 0));

            var session = new ChapterGenerationSession(cfg, targets);
            session.Step(); // Init level 0 without finalizing
            session.Cancel();

            Assert.IsTrue(session.IsCancelled);
            Assert.IsTrue(session.IsDone);
            Assert.AreEqual(0, session.Results.Count, "Cancelling mid-level must not emit corrupt partial results.");
        }

        [Test]
        public void Validator_TimeoutLimit_StopsPromptlyAndMarksNotPassed()
        {
            ChapterGenSettings ch2 = ChapterDefaultsFactory.CreateChapter2Defaults();
            Level w212 = LevelJsonDeserializer.FromJson(File.ReadAllText(Path.Combine(FindLevelsDir(), "w2-12.json")));
            LevelSlotSpec spec = ch2.levels.First(s => s.levelId == "w2-12");

            LevelValidationReport rep = DifficultyScorer.Validate(w212, spec, ch2, timeoutOverrideMs: 1);
            Assert.IsTrue(rep.timedOut, "Tiny 1ms timeout on complex w2-12 must trigger TimedOut.");
            Assert.IsFalse(rep.passed, "Timed out validation must never count as passed.");
            Assert.Less(rep.elapsedMs, 1000, "Timeout must return promptly without freezing.");
        }

        [Test]
        public void AblationAndGreedy_RejectTrivialAndRedundantLevels()
        {
            // 1. Trivial straight level -> Greedy MUST win (so greedyFailed == false)
            Level trivial = LevelCloning.BuildOpenGridLevel(
                "t-01", "Trivial", new List<string>(), 8, 5, 2,
                new Dictionary<Cell, char>(), new List<(int, int, Dir)> { (1, 2, Dir.E) }, 5, 0, 20);
            GreedyCheckResult g = GreedyBaselineChecker.EvaluateGreedy(trivial);
            Assert.IsFalse(g.GreedyFailed, "Trivial straight line should be solved by greedy baseline.");

            // 2. Redundant off-path fixed tile -> Ablation MUST flag it & suggest removing/moving
            Level redundant = LevelCloning.BuildOpenGridLevel(
                "t-02", "Redundant", new List<string>(), 9, 6, 2,
                new Dictionary<Cell, char> { { new Cell(4, 4), 'h' } },
                new List<(int, int, Dir)> { (1, 2, Dir.E) }, 6, 0, 20);
            var sol = new Placement();
            for (int x = 2; x <= 6; x++) sol.Pieces.Add(new PlacedPiece(new Cell(x, 2), false, new[] { Dir.W, Dir.E }));
            AblationResult abl = AblationTester.RunAblation(redundant, sol, sol.Pieces.Count, new List<string> { "hyacinth" }, 2000);
            Assert.IsFalse(abl.NoRedundant, "Off-path Hyacinth must be flagged redundant.");
            Assert.IsNotEmpty(abl.RedundantSuggestions);

            // 3. Bypassed intro mechanic -> Ablation MUST flag intro mechanic not used
            Level bypass = LevelCloning.BuildOpenGridLevel(
                "t-03", "Bypass", new List<string>(), 9, 6, 2,
                new Dictionary<Cell, char> { { new Cell(4, 4), 'h' } },
                new List<(int, int, Dir)> { (1, 2, Dir.E) }, 6, 0, 20);
            Assert.IsFalse(abl.IntroMechanicUsed, "Bypassed intro hyacinth must fail intro check.");
        }
    }
}
