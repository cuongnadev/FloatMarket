using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using GheGame.Core;
using GheGame.Game.Tutorial;
using NUnit.Framework;

namespace GheGame.CoreTests
{
    [TestFixture]
    public class TutorialSystemTests
    {
        private sealed class InMemoryTutorialStorage : ITutorialStorage
        {
            private readonly Dictionary<string, string> _map = new Dictionary<string, string>();
            public string LoadString(string key) => _map.TryGetValue(key, out string v) ? v : string.Empty;
            public void SaveString(string key, string value) => _map[key] = value ?? string.Empty;
            public void DeleteKey(string key) => _map.Remove(key);
        }

        private sealed class JsonLevelDto
        {
            [JsonPropertyName("id")] public string Id { get; set; }
            [JsonPropertyName("name")] public string Name { get; set; }
            [JsonPropertyName("grid")] public List<string> Grid { get; set; }
            [JsonPropertyName("boats")] public List<JsonBoatDto> Boats { get; set; }
            [JsonPropertyName("dock")] public JsonDockDto Dock { get; set; }
            [JsonPropertyName("merges")] public List<JsonMergeDto> Merges { get; set; }
            [JsonPropertyName("bells")] public List<JsonBellDto> Bells { get; set; }
            [JsonPropertyName("gates")] public List<JsonGateDto> Gates { get; set; }
            [JsonPropertyName("culverts")] public List<JsonCulvertDto> Culverts { get; set; }
            [JsonPropertyName("budget")] public JsonBudgetDto Budget { get; set; }
            [JsonPropertyName("maxTicks")] public int MaxTicks { get; set; }
            [JsonPropertyName("solution")] public JsonSolutionDto Solution { get; set; }
            [JsonPropertyName("mechanics")] public List<string> Mechanics { get; set; }
        }

        private sealed class JsonCellDto { [JsonPropertyName("x")] public int X { get; set; } [JsonPropertyName("y")] public int Y { get; set; } }
        private sealed class JsonBoatDto { [JsonPropertyName("n")] public int N { get; set; } [JsonPropertyName("x")] public int X { get; set; } [JsonPropertyName("y")] public int Y { get; set; } [JsonPropertyName("dir")] public string Dir { get; set; } [JsonPropertyName("goods")] public string Goods { get; set; } }
        private sealed class JsonDockSlotDto { [JsonPropertyName("x")] public int X { get; set; } [JsonPropertyName("y")] public int Y { get; set; } [JsonPropertyName("inDir")] public string InDir { get; set; } }
        private sealed class JsonDockDto { [JsonPropertyName("mother")] public JsonCellDto Mother { get; set; } [JsonPropertyName("slots")] public List<JsonDockSlotDto> Slots { get; set; } }
        private sealed class JsonMergeDto { [JsonPropertyName("x")] public int X { get; set; } [JsonPropertyName("y")] public int Y { get; set; } [JsonPropertyName("out")] public string Out { get; set; } }
        private sealed class JsonBellDto { [JsonPropertyName("x")] public int X { get; set; } [JsonPropertyName("y")] public int Y { get; set; } [JsonPropertyName("channel")] public int Channel { get; set; } }
        private sealed class JsonGateDto { [JsonPropertyName("x")] public int X { get; set; } [JsonPropertyName("y")] public int Y { get; set; } [JsonPropertyName("channel")] public int Channel { get; set; } [JsonPropertyName("initialOpen")] public bool InitialOpen { get; set; } }
        private sealed class JsonCulvertDto { [JsonPropertyName("x")] public int X { get; set; } [JsonPropertyName("y")] public int Y { get; set; } [JsonPropertyName("openSide")] public string OpenSide { get; set; } [JsonPropertyName("pairId")] public int PairId { get; set; } }
        private sealed class JsonBudgetDto { [JsonPropertyName("straight")] public int Straight { get; set; } [JsonPropertyName("curve")] public int Curve { get; set; } [JsonPropertyName("anchor")] public int Anchor { get; set; } }
        private sealed class JsonPieceDto { [JsonPropertyName("x")] public int X { get; set; } [JsonPropertyName("y")] public int Y { get; set; } [JsonPropertyName("type")] public string Type { get; set; } [JsonPropertyName("sides")] public string Sides { get; set; } [JsonPropertyName("mergeOut")] public string MergeOut { get; set; } }
        private sealed class JsonSolutionDto { [JsonPropertyName("pieces")] public List<JsonPieceDto> Pieces { get; set; } [JsonPropertyName("anchors")] public List<JsonCellDto> Anchors { get; set; } }

        private sealed class CustomRockRule : IMechanicRule
        {
            public void CollectTags(Level level, int levelNumber1Based, ISet<string> tags)
            {
                if (levelNumber1Based >= 31) tags.Add("new_whirlpool");
            }
        }

        private static string FindRepoRoot()
        {
            string dir = TestContext.CurrentContext.TestDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                if (File.Exists(Path.Combine(dir, "Assets", "_Game", "Resources", "Tutorials", "tutorial_config.json")))
                {
                    return dir;
                }
                dir = Directory.GetParent(dir)?.FullName;
            }
            Assert.Fail("Could not locate Float Market repository root.");
            return null;
        }

        private static TutorialConfigDto LoadRealConfig()
        {
            string path = Path.Combine(FindRepoRoot(), "Assets", "_Game", "Resources", "Tutorials", "tutorial_config.json");
            return TutorialConfigLoader.ParseJson(File.ReadAllText(path));
        }

        private static Level LoadRealLevel(string id)
        {
            string path = Path.Combine(FindRepoRoot(), "Assets", "_Game", "Resources", "Levels", id + ".json");
            JsonLevelDto dto = JsonSerializer.Deserialize<JsonLevelDto>(File.ReadAllText(path));
            var merges = (dto.Merges ?? new List<JsonMergeDto>())
                .Select(m => new MergeDef(new Cell(m.X, m.Y), DirExtensions.Parse(m.Out)))
                .ToList();
            var bells = (dto.Bells ?? new List<JsonBellDto>())
                .Select(b => new BellDef(new Cell(b.X, b.Y), b.Channel))
                .ToList();
            var gates = (dto.Gates ?? new List<JsonGateDto>())
                .Select(g => new GateDef(new Cell(g.X, g.Y), g.Channel, g.InitialOpen))
                .ToList();
            var culverts = (dto.Culverts ?? new List<JsonCulvertDto>())
                .Select(c => new CulvertDef(new Cell(c.X, c.Y), DirExtensions.Parse(c.OpenSide), c.PairId))
                .ToList();
            Tile[,] grid = AsciiGridParser.ParseGrid(dto.Grid, merges, bells, gates, culverts, out Cell? motherFromGrid);

            var level = new Level
            {
                Id = dto.Id,
                Name = dto.Name,
                Grid = grid,
                Mother = motherFromGrid,
                Budget = new Budget(dto.Budget?.Straight ?? 0, dto.Budget?.Curve ?? 0, dto.Budget?.Anchor ?? 0),
                Solution = new Placement()
            };

            if (dto.Boats != null)
            {
                foreach (JsonBoatDto b in dto.Boats)
                    level.Boats.Add(new BoatDef(b.N, new Cell(b.X, b.Y), DirExtensions.Parse(b.Dir), b.Goods ?? "watermelon"));
            }

            if (dto.Solution?.Pieces != null)
            {
                foreach (JsonPieceDto p in dto.Solution.Pieces)
                {
                    Dir[] sides = p.Sides.Length == 2
                        ? AsciiGridParser.ParseSides(p.Sides)
                        : p.Sides.Select(c => DirExtensions.Parse(c.ToString())).ToArray();
                    level.Solution.Pieces.Add(new PlacedPiece(new Cell(p.X, p.Y), p.Type == "curve", sides));
                }
            }

            if (dto.Mechanics != null) level.Mechanics.AddRange(dto.Mechanics);
            return level;
        }

        private static Dictionary<string, string> ParseLocalizationTable(string tableName)
        {
            string repo = FindRepoRoot();
            string keysPath = Path.Combine(repo, "Assets", "_Game", "Runtime", "Contracts", "Localization", "LocalizationKeys.cs");
            string utilsPath = Path.Combine(repo, "Assets", "_Game", "Runtime", "Features", "Localization", "Logic", "LocalizationUtils.cs");

            var keyMap = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(File.ReadAllText(keysPath), @"public const string (\w+)\s*=\s*""([^""]+)"";"))
            {
                keyMap[m.Groups[1].Value] = m.Groups[2].Value;
            }

            string utilsTxt = File.ReadAllText(utilsPath);
            Match tableMatch = Regex.Match(utilsTxt, $@"{tableName}\s*=\s*new Dictionary<string,\s*string>\s*\{{([\s\S]*?)\n\s*\}};");
            Assert.IsTrue(tableMatch.Success, $"Could not find {tableName} in LocalizationUtils.cs");

            var result = new Dictionary<string, string>();
            foreach (Match entry in Regex.Matches(tableMatch.Groups[1].Value, @"\[LocKey\.(\w+)\]\s*=\s*""((?:\\.|[^""])*)"""))
            {
                if (keyMap.TryGetValue(entry.Groups[1].Value, out string resolvedKey))
                {
                    result[resolvedKey] = Regex.Unescape(entry.Groups[2].Value);
                }
            }
            return result;
        }

        [Test]
        public void TutorialConfig_ContainsAll9CompleteChains_ZeroDesignScaffolds()
        {
            TutorialConfigDto cfg = LoadRealConfig();
            Assert.IsNotNull(cfg);
            Assert.IsNotNull(cfg.chains);
            Assert.AreEqual(9, cfg.chains.Count);

            foreach (TutorialChainDto chain in cfg.chains)
            {
                Assert.IsFalse(chain.IsDesignScaffold(), $"Chain {chain.id} still contains TODO_design placeholders.");
                Assert.Greater(chain.steps.Count, 0);

                foreach (TutorialStepDto step in chain.steps)
                {
                    Assert.IsNotEmpty(step.id);
                    Assert.IsNotEmpty(step.text_key);

                    if (step.StepKind == TutorialStepKind.Info)
                    {
                        Assert.IsTrue(step.next_button, $"INFO step {step.id} requires next_button = true.");
                        Assert.IsEmpty(step.allowed ?? new List<string>(), $"INFO step {step.id} should lock interactive controls.");
                    }
                    else
                    {
                        Assert.IsFalse(step.next_button, $"Interactive step {step.id} must not require Next button.");
                        Assert.IsTrue(step.HasCompletion, $"Interactive step {step.id} missing completion event.");
                        Assert.AreEqual(20f, step.hint_after_seconds, 0.01f);
                    }
                }
            }

            TutorialChainDto anchor = cfg.chains.FirstOrDefault(c => c.id == "anchor");
            Assert.IsNotNull(anchor);
            Assert.AreEqual(3, anchor.steps.Count);
            Assert.AreEqual("anchor_slot_ready", anchor.steps[0].complete.@event);
            Assert.AreEqual("mode_selected", anchor.steps[1].complete.@event);
            Assert.AreEqual("Anchor", anchor.steps[1].complete.mode);
            Assert.AreEqual("anchor_placed", anchor.steps[2].complete.@event);
        }

        [Test]
        public void Localization_CoversAll9Chains_WithMax12WordsVietnamese()
        {
            TutorialConfigDto cfg = LoadRealConfig();
            Dictionary<string, string> viTable = ParseLocalizationTable("ViTable");
            Dictionary<string, string> enTable = ParseLocalizationTable("EnTable");

            foreach (TutorialChainDto chain in cfg.chains)
            {
                foreach (TutorialStepDto step in chain.steps)
                {
                    Assert.IsTrue(viTable.ContainsKey(step.text_key), $"Missing Vietnamese key '{step.text_key}' for {step.id}");
                    Assert.IsTrue(enTable.ContainsKey(step.text_key), $"Missing English key '{step.text_key}' for {step.id}");

                    string vi = viTable[step.text_key];
                    int viWords = vi.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
                    Assert.LessOrEqual(viWords, 12, $"Vietnamese copy for '{step.text_key}' exceeds 12 words ({viWords}): '{vi}'");
                }
            }

            Assert.AreEqual("Bỏ qua", viTable["tut_skip_short"]);
            Assert.AreEqual("Bước {0}/{1}", viTable["tut_step_counter"]);
            Assert.AreEqual("Tiếp", viTable["tut_next"]);
        }

        [Test]
        public void MechanicDetector_TriggersOncePerFirstEncounterAcrossAll30Levels()
        {
            TutorialConfigDto cfg = LoadRealConfig();
            var store = new TutorialProgressStore(new InMemoryTutorialStorage());
            var triggered = new Dictionary<string, string>();

            var allIds = new List<string>(30);
            for (int n = 1; n <= 18; n++) allIds.Add($"w1-{n:D2}");
            for (int n = 1; n <= 12; n++) allIds.Add($"w2-{n:D2}");

            foreach (string id in allIds)
            {
                Level lvl = LoadRealLevel(id);
                TutorialChainDto chain = TutorialMechanicDetector.SelectActiveChain(cfg, lvl, store);
                if (chain != null)
                {
                    triggered[id] = chain.id;
                    store.MarkChainCompleted(chain.id);
                }
            }

            Assert.AreEqual("basic", triggered["w1-01"]);
            Assert.AreEqual("merge", triggered["w1-03"]);
            Assert.AreEqual("multi_boat", triggered["w1-05"]);
            Assert.AreEqual("hyacinth", triggered["w1-06"]);
            Assert.AreEqual("anchor", triggered["w1-08"]);
            Assert.AreEqual("fixed_merge", triggered["w1-09"]);
            Assert.AreEqual("current", triggered["w1-10"]);
            Assert.AreEqual("gate_bell", triggered["w2-01"]);
            Assert.AreEqual("culvert", triggered["w2-05"]);
            Assert.AreEqual(9, triggered.Count, "No duplicate mechanic tutorials should re-fire on later stages.");

            // Fresh store on w2-01 must NEVER trigger basic tutorial
            var freshStore = new TutorialProgressStore(new InMemoryTutorialStorage());
            TutorialChainDto w201 = TutorialMechanicDetector.SelectActiveChain(cfg, LoadRealLevel("w2-01"), freshStore);
            Assert.AreEqual("gate_bell", w201?.id);
        }

        [Test]
        public void MechanicDetector_DirectJumpToLevel8RunsAnchorFirst()
        {
            TutorialConfigDto cfg = LoadRealConfig();
            var freshStore = new TutorialProgressStore(new InMemoryTutorialStorage());

            // Player opens Stage 8 directly before playing Stages 6 or 7
            TutorialChainDto chosen = TutorialMechanicDetector.SelectActiveChain(cfg, LoadRealLevel("w1-08"), freshStore);
            Assert.AreEqual("anchor", chosen?.id);
        }

        [Test]
        public void MechanicDetector_CustomIMechanicRuleTriggersFutureLevel()
        {
            TutorialConfigDto cfg = LoadRealConfig();
            cfg.chains.Add(new TutorialChainDto
            {
                id = "new_whirlpool",
                priority = 20,
                trigger = new TutorialTriggerDto { tag = "new_whirlpool" },
                steps = new List<TutorialStepDto>
                {
                    new TutorialStepDto { id = "whirl_1_info", type = "info", text_key = "tut_whirl_1", next_button = true }
                }
            });

            TutorialMechanicDetector.RegisterRule(new CustomRockRule());
            var store = new TutorialProgressStore(new InMemoryTutorialStorage());
            var lvl31 = new Level
            {
                Id = "w3-01",
                Grid = AsciiGridParser.ParseGrid(new[] { "....", "-.-G" }, new List<MergeDef>(), out _)
            };

            TutorialChainDto picked = TutorialMechanicDetector.SelectActiveChain(cfg, lvl31, store, 31);
            Assert.AreEqual("new_whirlpool", picked?.id);
        }

        [Test]
        public void ProgressStore_ResumesStepAndIsolatesSkippedChains()
        {
            var storage = new InMemoryTutorialStorage();
            var store = new TutorialProgressStore(storage);
            TutorialConfigDto cfg = LoadRealConfig();

            store.SetActiveStep("anchor", 1);
            var reloaded = new TutorialProgressStore(storage);
            Assert.AreEqual(1, reloaded.GetResumeStepIndex("anchor", 3));

            reloaded.MarkChainSkipped("basic");
            var afterSkip = new TutorialProgressStore(storage);
            Assert.IsNull(TutorialMechanicDetector.SelectActiveChain(cfg, LoadRealLevel("w1-01"), afterSkip));
            Assert.AreEqual("hyacinth", TutorialMechanicDetector.SelectActiveChain(cfg, LoadRealLevel("w1-06"), afterSkip)?.id);
            Assert.AreEqual("anchor", TutorialMechanicDetector.SelectActiveChain(cfg, LoadRealLevel("w1-08"), afterSkip)?.id);
        }

        [Test]
        public void AnalyticsLogger_RecordsAllB11Events()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), $"fm_tut_v4_{Guid.NewGuid():N}.json");
            try
            {
                var logger = new TutorialAnalyticsLogger(tempFile);
                logger.RecordChainStarted("anchor", "w1-08", 0);
                logger.RecordStepEnter("anchor", "anchor_2_select_mode", "w1-08");
                logger.RecordLockedTap("anchor", "anchor_2_select_mode", "w1-08", "btn_play");
                logger.RecordHintReplay20s("anchor", "anchor_2_select_mode", "w1-08", 20.1f);
                logger.RecordHintBulb40s("anchor", "anchor_2_select_mode", "w1-08", 40.2f);
                logger.RecordHintBulbUsed("anchor", "anchor_2_select_mode", "w1-08");
                logger.RecordStepComplete("anchor", "anchor_2_select_mode", "w1-08", 42.0f);

                logger.RecordChainStarted("hyacinth", "w1-06", 0);
                logger.RecordSkip("hyacinth", "hyacinth_1_obstacle", "w1-06", 1.5f);

                string[] recordedTypes = logger.Data.recentEvents.Select(e => e.eventType).ToArray();
                Assert.Contains("step_enter", recordedTypes);
                Assert.Contains("step_complete", recordedTypes);
                Assert.Contains("hint_replay_20s", recordedTypes);
                Assert.Contains("hint_bulb_40s", recordedTypes);
                Assert.Contains("hint_bulb_used", recordedTypes);
                Assert.Contains("skip", recordedTypes);
                Assert.Contains("locked_tap", recordedTypes);
                Assert.AreEqual(0.5f, logger.GetSkipRate(), 0.01f);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }
    }
}
