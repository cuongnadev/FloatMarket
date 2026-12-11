using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using GheGame.Core;
using NUnit.Framework;

namespace GheGame.CoreTests
{
    [TestFixture]
    public class LevelSuiteValidationTests
    {
        private sealed class JsonLevelDto
        {
            [JsonPropertyName("id")] public string Id { get; set; }
            [JsonPropertyName("name")] public string Name { get; set; }
            [JsonPropertyName("grid")] public List<string> Grid { get; set; }
            [JsonPropertyName("boats")] public List<JsonBoatDto> Boats { get; set; }
            [JsonPropertyName("dock")] public JsonDockDto Dock { get; set; }
            [JsonPropertyName("merges")] public List<JsonMergeDto> Merges { get; set; }
            [JsonPropertyName("tide")] public JsonTideDto Tide { get; set; }
            [JsonPropertyName("budget")] public JsonBudgetDto Budget { get; set; }
            [JsonPropertyName("maxTicks")] public int MaxTicks { get; set; }
            [JsonPropertyName("solution")] public JsonSolutionDto Solution { get; set; }
        }

        private sealed class JsonCellDto
        {
            [JsonPropertyName("x")] public int X { get; set; }
            [JsonPropertyName("y")] public int Y { get; set; }
        }

        private sealed class JsonBoatDto
        {
            [JsonPropertyName("n")] public int N { get; set; }
            [JsonPropertyName("x")] public int X { get; set; }
            [JsonPropertyName("y")] public int Y { get; set; }
            [JsonPropertyName("dir")] public string Dir { get; set; }
            [JsonPropertyName("goods")] public string Goods { get; set; }
        }

        private sealed class JsonDockSlotDto
        {
            [JsonPropertyName("x")] public int X { get; set; }
            [JsonPropertyName("y")] public int Y { get; set; }
            [JsonPropertyName("inDir")] public string InDir { get; set; }
        }

        private sealed class JsonDockDto
        {
            [JsonPropertyName("mother")] public JsonCellDto Mother { get; set; }
            [JsonPropertyName("slots")] public List<JsonDockSlotDto> Slots { get; set; }
        }

        private sealed class JsonMergeDto
        {
            [JsonPropertyName("x")] public int X { get; set; }
            [JsonPropertyName("y")] public int Y { get; set; }
            [JsonPropertyName("out")] public string Out { get; set; }
        }

        private sealed class JsonTideDto
        {
            [JsonPropertyName("period")] public int Period { get; set; }
            [JsonPropertyName("high")] public int High { get; set; }
        }

        private sealed class JsonBudgetDto
        {
            [JsonPropertyName("straight")] public int Straight { get; set; }
            [JsonPropertyName("curve")] public int Curve { get; set; }
            [JsonPropertyName("anchor")] public int Anchor { get; set; }
        }

        private sealed class JsonPieceDto
        {
            [JsonPropertyName("x")] public int X { get; set; }
            [JsonPropertyName("y")] public int Y { get; set; }
            [JsonPropertyName("type")] public string Type { get; set; }
            [JsonPropertyName("sides")] public string Sides { get; set; }
            [JsonPropertyName("mergeOut")] public string MergeOut { get; set; }
            [JsonPropertyName("switchOut")] public string SwitchOut { get; set; }
        }

        private sealed class JsonSolutionDto
        {
            [JsonPropertyName("pieces")] public List<JsonPieceDto> Pieces { get; set; }
            [JsonPropertyName("anchors")] public List<JsonCellDto> Anchors { get; set; }
        }

        private static string FindLevelsDirectory()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, "Assets", "_Game", "Resources", "Levels");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
                dir = Directory.GetParent(dir)?.FullName;
            }
            Assert.Fail("Could not locate Assets/_Game/Resources/Levels directory.");
            return null;
        }

        private static Level LoadLevel(string jsonPath)
        {
            string raw = File.ReadAllText(jsonPath);
            JsonLevelDto dto = JsonSerializer.Deserialize<JsonLevelDto>(raw);
            Assert.IsNotNull(dto, $"Failed to deserialize {jsonPath}");

            var merges = new List<MergeDef>();
            if (dto.Merges != null)
            {
                for (int i = 0; i < dto.Merges.Count; i++)
                {
                    JsonMergeDto m = dto.Merges[i];
                    merges.Add(new MergeDef(new Cell(m.X, m.Y), DirExtensions.Parse(m.Out)));
                }
            }

            Tile[,] grid = AsciiGridParser.ParseGrid(dto.Grid, merges, out Cell? motherFromGrid);
            var level = new Level
            {
                Id = dto.Id,
                Name = dto.Name,
                Grid = grid,
                Mother = motherFromGrid ?? (dto.Dock?.Mother != null ? new Cell(dto.Dock.Mother.X, dto.Dock.Mother.Y) : (Cell?)null),
                TidePeriod = dto.Tide != null && dto.Tide.Period > 0 ? dto.Tide.Period : CoreConstants.DefaultTidePeriod,
                TideHigh = dto.Tide != null ? dto.Tide.High : CoreConstants.DefaultTideHigh,
                MaxTicks = dto.MaxTicks > 0 ? dto.MaxTicks : CoreConstants.DefaultMaxTicks,
                Budget = dto.Budget != null
                    ? new Budget(dto.Budget.Straight, dto.Budget.Curve, dto.Budget.Anchor)
                    : new Budget()
            };

            if (dto.Boats != null)
            {
                for (int i = 0; i < dto.Boats.Count; i++)
                {
                    JsonBoatDto b = dto.Boats[i];
                    string goods = string.IsNullOrEmpty(b.Goods) ? "watermelon" : b.Goods;
                    level.Boats.Add(new BoatDef(b.N, new Cell(b.X, b.Y), DirExtensions.Parse(b.Dir), goods));
                }
            }

            if (dto.Dock?.Slots != null)
            {
                for (int i = 0; i < dto.Dock.Slots.Count; i++)
                {
                    JsonDockSlotDto s = dto.Dock.Slots[i];
                    Dir? inDir = string.IsNullOrEmpty(s.InDir) ? (Dir?)null : DirExtensions.Parse(s.InDir);
                    level.Slots.Add(new DockSlot(new Cell(s.X, s.Y), inDir));
                }
            }

            if (dto.Solution != null)
            {
                var sol = new Placement();
                if (dto.Solution.Pieces != null)
                {
                    for (int i = 0; i < dto.Solution.Pieces.Count; i++)
                    {
                        JsonPieceDto p = dto.Solution.Pieces[i];
                        Dir[] sides = ParseSides(p.Sides);
                        bool isCurve = string.Equals(p.Type, "curve", StringComparison.OrdinalIgnoreCase);
                        Dir? mergeOut = string.IsNullOrEmpty(p.MergeOut) ? (Dir?)null : DirExtensions.Parse(p.MergeOut);
                        Dir? switchOut = string.IsNullOrEmpty(p.SwitchOut) ? (Dir?)null : DirExtensions.Parse(p.SwitchOut);
                        sol.Pieces.Add(new PlacedPiece(new Cell(p.X, p.Y), isCurve, sides, mergeOut, switchOut));
                    }
                }
                if (dto.Solution.Anchors != null)
                {
                    for (int i = 0; i < dto.Solution.Anchors.Count; i++)
                    {
                        JsonCellDto a = dto.Solution.Anchors[i];
                        sol.Anchors.Add(new Cell(a.X, a.Y));
                    }
                }
                level.Solution = sol;
            }

            return level;
        }

        private static Dir[] ParseSides(string sides)
        {
            string trimmed = sides.Trim();
            if (trimmed.Length == 2) return AsciiGridParser.ParseSides(trimmed);
            var dirs = new Dir[trimmed.Length];
            for (int i = 0; i < trimmed.Length; i++)
            {
                dirs[i] = DirExtensions.Parse(trimmed[i].ToString());
            }
            return dirs;
        }

        private static bool ContainsDir(Dir[] dirs, Dir target)
        {
            for (int i = 0; i < dirs.Length; i++)
            {
                if (dirs[i] == target) return true;
            }
            return false;
        }

        [Test]
        public void All18Levels_PassStrictValidatorAndSimulationInvariants()
        {
            string levelsDir = FindLevelsDirectory();
            string[] files = Directory.GetFiles(levelsDir, "w1-*.json");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            Assert.AreEqual(18, files.Length, "Expected exactly 18 Chapter 1 level JSON files (w1-01..w1-18).");

            for (int idx = 0; idx < 18; idx++)
            {
                string expectedId = $"w1-{(idx + 1):D2}";
                string path = Path.Combine(levelsDir, expectedId + ".json");
                Assert.IsTrue(File.Exists(path), $"Missing level file {expectedId}.json");

                Level level = LoadLevel(path);
                Assert.AreEqual(expectedId, level.Id);

                // 1. Validator passes cleanly (includes Simulation.Run == Won on Solution)
                List<string> errors = Validator.ValidateLevel(level);
                Assert.IsEmpty(errors, $"{expectedId} failed Validator: {string.Join("; ", errors)}");

                // 2. Portrait North-exit invariant: Mother at x == Width - 1 and dock slots face E
                Assert.IsTrue(level.Mother.HasValue, $"{expectedId} missing Mother");
                Assert.AreEqual(level.Width - 1, level.Mother.Value.X, $"{expectedId}: Mother must sit on right edge x=Width-1 for Portrait North departure.");
                for (int s = 0; s < level.Slots.Count; s++)
                {
                    Assert.AreEqual(Dir.E, level.Slots[s].InDir, $"{expectedId}: slot {s + 1} must require Dir.E");
                }

                // 3. Exact tight budget
                int totalBudget = level.Budget.Straight + level.Budget.Curve;
                Assert.AreEqual(totalBudget, level.Solution.Pieces.Count, $"{expectedId}: piece budget should equal solution piece count.");
                Assert.AreEqual(level.Budget.Anchor, level.Solution.Anchors.Count, $"{expectedId}: anchor budget should equal solution anchor count.");

                // 4. Straight-trunk invariant for all fixed and placed 3-way Merge tiles
                for (int y = 0; y < level.Height; y++)
                {
                    for (int x = 0; x < level.Width; x++)
                    {
                        Tile t = level.Grid[x, y];
                        if (t.Kind == TileKind.Merge)
                        {
                            Assert.IsTrue(t.MergeOut.HasValue && ContainsDir(t.Sides, t.MergeOut.Value.Opp()),
                                $"{expectedId}: fixed Merge at ({x},{y}) must have straight trunk containing MergeOut.Opp().");
                        }
                    }
                }
                for (int p = 0; p < level.Solution.Pieces.Count; p++)
                {
                    PlacedPiece piece = level.Solution.Pieces[p];
                    if (piece.Sides.Length == 3)
                    {
                        Assert.IsTrue(piece.MergeOut.HasValue && ContainsDir(piece.Sides, piece.MergeOut.Value.Opp()),
                            $"{expectedId}: solution Merge at {piece.Pos} must have straight trunk containing MergeOut.Opp().");
                    }
                }

                // 5. Run simulation and verify every placed piece and hazard tile is actually traversed
                RunResult winRun = Simulation.Run(level, level.Solution);
                Assert.AreEqual(Outcome.Won, winRun.Outcome, $"{expectedId} failed: {winRun.Reason}");

                var visited = new HashSet<Cell>();
                for (int f = 0; f < winRun.Frames.Count; f++)
                {
                    BoatFrame[] boats = winRun.Frames[f].Boats;
                    for (int b = 0; b < boats.Length; b++)
                    {
                        visited.Add(boats[b].Pos);
                    }
                }

                for (int p = 0; p < level.Solution.Pieces.Count; p++)
                {
                    Cell c = level.Solution.Pieces[p].Pos;
                    Assert.IsTrue(visited.Contains(c), $"{expectedId}: solution piece at {c} was never visited.");
                }

                for (int y = 0; y < level.Height; y++)
                {
                    for (int x = 0; x < level.Width; x++)
                    {
                        TileKind k = level.Grid[x, y].Kind;
                        if (k == TileKind.Shoal || k == TileKind.Bridge)
                        {
                            Assert.IsTrue(visited.Contains(new Cell(x, y)), $"{expectedId}: {k} at ({x},{y}) was never traversed.");
                        }
                    }
                }

                // 6. Every anchor must be strictly necessary (removing any single anchor must fail)
                for (int a = 0; a < level.Solution.Anchors.Count; a++)
                {
                    var reduced = new Placement();
                    reduced.Pieces.AddRange(level.Solution.Pieces);
                    for (int j = 0; j < level.Solution.Anchors.Count; j++)
                    {
                        if (j != a) reduced.Anchors.Add(level.Solution.Anchors[j]);
                    }
                    RunResult withoutOne = Simulation.Run(level, reduced);
                    Assert.AreEqual(Outcome.Failed, withoutOne.Outcome,
                        $"{expectedId}: Anchor at {level.Solution.Anchors[a]} is redundant (removing it still won!).");
                }
            }
        }

        [Test]
        public void TutorialMilestoneLevels_InteractiveEngineSwipeAndAnchor_SolveCleanly()
        {
            string levelsDir = FindLevelsDirectory();

            // w1-01 straight drag
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w1-01.json")),
                new[] { new[] { new Cell(0, 1), new Cell(1, 1), new Cell(2, 1), new Cell(3, 1), new Cell(4, 1) } },
                null);

            // w1-02 S-curve drag around palm islands
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w1-02.json")),
                new[] { new[]
                {
                    new Cell(0, 1), new Cell(1, 1), new Cell(2, 1), new Cell(2, 2), new Cell(2, 3),
                    new Cell(3, 3), new Cell(4, 3), new Cell(4, 2), new Cell(4, 1), new Cell(5, 1)
                } },
                null);

            // w1-03 2-boat T-junction merge
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w1-03.json")),
                new[]
                {
                    new[] { new Cell(0, 1), new Cell(1, 1), new Cell(2, 1), new Cell(3, 1), new Cell(4, 1) },
                    new[] { new Cell(0, 4), new Cell(1, 4), new Cell(2, 4), new Cell(3, 4), new Cell(3, 3), new Cell(3, 2), new Cell(3, 1) }
                },
                null);

            // w1-08 anchor tutorial
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w1-08.json")),
                new[]
                {
                    new[] { new Cell(0, 2), new Cell(1, 2), new Cell(2, 2) },
                    new[] { new Cell(3, 2), new Cell(4, 2) }
                },
                new[] { new Cell(2, 2) });
        }

        private static void VerifyEngineDrag(Level level, Cell[][] strokes, Cell[] anchors)
        {
            var engine = new PathBoardEngine();
            engine.ResetForLevel(level);
            var stepBuffer = new List<Cell>(16);

            for (int s = 0; s < strokes.Length; s++)
            {
                Cell[] cells = strokes[s];
                engine.BeginStroke(cells[0], isErase: false);
                Cell cur = cells[0];
                for (int i = 1; i < cells.Length; i++)
                {
                    if (engine.BuildWalkableSteps(cur, cells[i], isErase: false, preferredHeading: null, stepBuffer))
                    {
                        for (int k = 0; k < stepBuffer.Count; k++)
                        {
                            PathEditDiff diff = engine.StepPlace(cur, stepBuffer[k]);
                            if (diff.Moved) cur = stepBuffer[k];
                        }
                    }
                }
                engine.EndStroke();
            }

            if (anchors != null)
            {
                Assert.IsTrue(engine.SetMode(EditToolMode.Anchor));
                for (int i = 0; i < anchors.Length; i++)
                {
                    PathEditDiff diff = engine.ToggleAnchorAt(anchors[i]);
                    Assert.IsTrue(diff.AnchorDropped, $"{level.Id}: failed to drop anchor at {anchors[i]}");
                }
            }

            RunResult sim = Simulation.Run(level, engine.BuildPlacement());
            Assert.AreEqual(Outcome.Won, sim.Outcome, $"{level.Id} interactive PathBoardEngine test failed: {sim.Reason}");
        }
    }
}
