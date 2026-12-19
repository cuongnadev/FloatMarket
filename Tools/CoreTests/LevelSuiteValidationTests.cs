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
            [JsonPropertyName("bells")] public List<JsonBellDto> Bells { get; set; }
            [JsonPropertyName("gates")] public List<JsonGateDto> Gates { get; set; }
            [JsonPropertyName("culverts")] public List<JsonCulvertDto> Culverts { get; set; }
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

        private sealed class JsonBellDto
        {
            [JsonPropertyName("x")] public int X { get; set; }
            [JsonPropertyName("y")] public int Y { get; set; }
            [JsonPropertyName("channel")] public int Channel { get; set; }
        }

        private sealed class JsonGateDto
        {
            [JsonPropertyName("x")] public int X { get; set; }
            [JsonPropertyName("y")] public int Y { get; set; }
            [JsonPropertyName("channel")] public int Channel { get; set; }
            [JsonPropertyName("initialOpen")] public bool InitialOpen { get; set; }
        }

        private sealed class JsonCulvertDto
        {
            [JsonPropertyName("x")] public int X { get; set; }
            [JsonPropertyName("y")] public int Y { get; set; }
            [JsonPropertyName("openSide")] public string OpenSide { get; set; }
            [JsonPropertyName("pairId")] public int PairId { get; set; }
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

            var bells = new List<BellDef>();
            if (dto.Bells != null)
            {
                for (int i = 0; i < dto.Bells.Count; i++)
                {
                    JsonBellDto b = dto.Bells[i];
                    bells.Add(new BellDef(new Cell(b.X, b.Y), b.Channel));
                }
            }

            var gates = new List<GateDef>();
            if (dto.Gates != null)
            {
                for (int i = 0; i < dto.Gates.Count; i++)
                {
                    JsonGateDto g = dto.Gates[i];
                    gates.Add(new GateDef(new Cell(g.X, g.Y), g.Channel, g.InitialOpen));
                }
            }

            var culverts = new List<CulvertDef>();
            if (dto.Culverts != null)
            {
                for (int i = 0; i < dto.Culverts.Count; i++)
                {
                    JsonCulvertDto c = dto.Culverts[i];
                    culverts.Add(new CulvertDef(new Cell(c.X, c.Y), DirExtensions.Parse(c.OpenSide), c.PairId));
                }
            }

            Tile[,] grid = AsciiGridParser.ParseGrid(dto.Grid, merges, bells, gates, culverts, out Cell? motherFromGrid);
            var level = new Level
            {
                Id = dto.Id,
                Name = dto.Name,
                Grid = grid,
                Mother = motherFromGrid ?? (dto.Dock?.Mother != null ? new Cell(dto.Dock.Mother.X, dto.Dock.Mother.Y) : (Cell?)null),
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
        public void All30Levels_PassStrictValidatorAndSimulationInvariants()
        {
            string levelsDir = FindLevelsDirectory();
            string[] w1Files = Directory.GetFiles(levelsDir, "w1-*.json");
            string[] w2Files = Directory.GetFiles(levelsDir, "w2-*.json");
            Assert.AreEqual(18, w1Files.Length, "Expected exactly 18 Chapter 1 level JSON files (w1-01..w1-18).");
            Assert.AreEqual(12, w2Files.Length, "Expected exactly 12 Chapter 2 level JSON files (w2-01..w2-12).");

            var expectedIds = new List<string>(30);
            for (int i = 1; i <= 18; i++) expectedIds.Add($"w1-{i:D2}");
            for (int i = 1; i <= 12; i++) expectedIds.Add($"w2-{i:D2}");

            foreach (string expectedId in expectedIds)
            {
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

                // 2b. Open-grid invariant: '#' Bank land ONLY on outer perimeter border, never inside playfield
                for (int y = 1; y < level.Height - 1; y++)
                {
                    for (int x = 1; x < level.Width - 1; x++)
                    {
                        Assert.AreNotEqual(TileKind.Bank, level.Grid[x, y].Kind,
                            $"{expectedId}: interior cell ({x},{y}) must not be Bank '#' in open-grid layout.");
                    }
                }

                // 2c. Intro pacing & mechanic spacing invariants
                bool isIntroNoObstacle = expectedId == "w1-01" || expectedId == "w1-02";
                for (int y = 0; y < level.Height; y++)
                {
                    for (int x = 0; x < level.Width; x++)
                    {
                        TileKind kind = level.Grid[x, y].Kind;
                        bool isObstacle = kind == TileKind.Hyacinth || kind == TileKind.Current ||
                                          kind == TileKind.Bell || kind == TileKind.Gate || kind == TileKind.Culvert;
                        if (isIntroNoObstacle)
                        {
                            Assert.IsFalse(isObstacle || kind == TileKind.Merge,
                                $"{expectedId}: intro level must not contain mechanic tile {kind} at ({x},{y}).");
                        }
                        if (isObstacle)
                        {
                            for (int b = 0; b < level.Boats.Count; b++)
                            {
                                int dist = Math.Abs(x - level.Boats[b].Start.X) + Math.Abs(y - level.Boats[b].Start.Y);
                                Assert.GreaterOrEqual(dist, 2,
                                    $"{expectedId}: mechanic {kind} at ({x},{y}) is too close (dist={dist}) to Boat {level.Boats[b].N}.");
                            }
                        }
                    }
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

                // 5. Run simulation and verify every placed piece and mechanic tile is actually traversed
                RunResult winRun = Simulation.Run(level, level.Solution);
                Assert.AreEqual(Outcome.Won, winRun.Outcome, $"{expectedId} failed: {winRun.Reason}");

                var visited = new HashSet<Cell>();
                var clearedHyacinths = new HashSet<Cell>();
                var rungBells = new HashSet<Cell>();
                bool anyCurrentBoost = false;
                for (int f = 0; f < winRun.Frames.Count; f++)
                {
                    BoatFrame[] boats = winRun.Frames[f].Boats;
                    for (int b = 0; b < boats.Length; b++)
                    {
                        visited.Add(boats[b].Pos);
                        if (boats[b].MidPos.HasValue)
                        {
                            visited.Add(boats[b].MidPos.Value);
                            anyCurrentBoost = true;
                        }
                    }

                    if (winRun.Frames[f].ClearedHyacinths != null)
                    {
                        for (int h = 0; h < winRun.Frames[f].ClearedHyacinths.Length; h++)
                        {
                            clearedHyacinths.Add(winRun.Frames[f].ClearedHyacinths[h]);
                        }
                    }

                    if (winRun.Frames[f].RungBells != null)
                    {
                        for (int r = 0; r < winRun.Frames[f].RungBells.Length; r++)
                        {
                            rungBells.Add(winRun.Frames[f].RungBells[r]);
                        }
                    }
                }

                for (int p = 0; p < level.Solution.Pieces.Count; p++)
                {
                    Cell c = level.Solution.Pieces[p].Pos;
                    Assert.IsTrue(visited.Contains(c), $"{expectedId}: solution piece at {c} was never visited.");
                }

                bool hasCurrentTile = false;
                for (int y = 0; y < level.Height; y++)
                {
                    for (int x = 0; x < level.Width; x++)
                    {
                        Tile tile = level.Grid[x, y];
                        var cell = new Cell(x, y);
                        if (tile.Kind == TileKind.Hyacinth)
                        {
                            Assert.IsTrue(visited.Contains(cell), $"{expectedId}: Hyacinth at {cell} was never traversed.");
                            Assert.IsTrue(clearedHyacinths.Contains(cell), $"{expectedId}: Hyacinth at {cell} was never cleared.");
                        }
                        else if (tile.Kind == TileKind.Current)
                        {
                            hasCurrentTile = true;
                            if ((expectedId == "w1-11" || expectedId == "w1-15") && tile.FlowDir == Dir.W)
                            {
                                Assert.IsTrue(visited.Contains(cell), $"{expectedId}: counter-current '<' at {cell} must be actively ridden in solution.");
                            }
                        }
                        else if (tile.Kind == TileKind.Bell)
                        {
                            Assert.IsTrue(rungBells.Contains(cell), $"{expectedId}: Bell at {cell} was never rung.");
                        }
                        else if (tile.Kind == TileKind.Gate)
                        {
                            Assert.IsTrue(visited.Contains(cell), $"{expectedId}: Gate at {cell} was never traversed.");
                        }
                        else if (tile.Kind == TileKind.Culvert)
                        {
                            Assert.IsTrue(visited.Contains(cell), $"{expectedId}: Culvert at {cell} was never traversed.");
                        }
                    }
                }
                if (hasCurrentTile)
                {
                    Assert.IsTrue(anyCurrentBoost, $"{expectedId}: contains Current tile(s) but solution never triggered a Sub-step B Current boost.");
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

            // w1-01 detour through fixed '|' at (6,3)
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w1-01.json")),
                new[] { new[]
                {
                    new Cell(1, 5), new Cell(2, 5), new Cell(3, 5), new Cell(4, 5), new Cell(5, 5),
                    new Cell(6, 5), new Cell(6, 4), new Cell(6, 3), new Cell(6, 2), new Cell(7, 2), new Cell(8, 2)
                } },
                null);

            // w1-02 detour through fixed '|' at (4,3) and '-' at (5,1)
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w1-02.json")),
                new[] { new[]
                {
                    new Cell(1, 5), new Cell(2, 5), new Cell(3, 5), new Cell(4, 5), new Cell(4, 4),
                    new Cell(4, 3), new Cell(4, 2), new Cell(4, 1), new Cell(5, 1), new Cell(6, 1), new Cell(7, 1)
                } },
                null);

            // w1-03 2-boat order inversion merge
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w1-03.json")),
                new[]
                {
                    new[] { new Cell(1, 2), new Cell(2, 2), new Cell(3, 2), new Cell(4, 2), new Cell(5, 2), new Cell(6, 2) },
                    new[] { new Cell(4, 5), new Cell(5, 5), new Cell(5, 4), new Cell(5, 3), new Cell(4, 3), new Cell(4, 2) }
                },
                null);

            // w1-06 vertical Water Hyacinth H(5,2) tutorial
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w1-06.json")),
                new[]
                {
                    new[] { new Cell(1, 3), new Cell(2, 3), new Cell(3, 3), new Cell(4, 3), new Cell(5, 3), new Cell(6, 3), new Cell(7, 3) },
                    new[] { new Cell(3, 1), new Cell(4, 1), new Cell(5, 1), new Cell(5, 2), new Cell(5, 3) }
                },
                null);

            // w1-08 Anchor + Hyacinth h(6,3) tutorial (main trunk first, then north feeder merge)
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w1-08.json")),
                new[]
                {
                    new[] { new Cell(1, 3), new Cell(2, 3), new Cell(3, 3), new Cell(4, 3), new Cell(5, 3), new Cell(6, 3), new Cell(7, 3) },
                    new[] { new Cell(3, 1), new Cell(4, 1), new Cell(4, 2), new Cell(4, 3) }
                },
                new[] { new Cell(4, 2) });

            // w1-10 Swift Current '>'(3,1) tutorial
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w1-10.json")),
                new[]
                {
                    new[] { new Cell(1, 1), new Cell(2, 1), new Cell(3, 1), new Cell(4, 1), new Cell(4, 2), new Cell(5, 2), new Cell(6, 2), new Cell(6, 3), new Cell(7, 3) },
                    new[] { new Cell(3, 5), new Cell(4, 5), new Cell(5, 5), new Cell(5, 4), new Cell(5, 3), new Cell(5, 2) }
                },
                null);

            // w1-11 active counter-current '<'(6,1) ride + anchor (5,2)
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w1-11.json")),
                new[]
                {
                    new[] { new Cell(1, 4), new Cell(2, 4), new Cell(3, 4), new Cell(4, 4), new Cell(4, 3), new Cell(5, 3), new Cell(6, 3), new Cell(7, 3), new Cell(8, 3) },
                    new[] { new Cell(8, 1), new Cell(7, 1), new Cell(6, 1), new Cell(5, 1), new Cell(5, 2), new Cell(5, 3) }
                },
                new[] { new Cell(5, 2) });

            // w1-15 active counter-current '<'(5,5) + current '>'(3,1) + hyacinth h(6,3) + anchor (4,2)
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w1-15.json")),
                new[]
                {
                    new[] { new Cell(1, 1), new Cell(2, 1), new Cell(3, 1), new Cell(4, 1), new Cell(5, 1), new Cell(5, 2), new Cell(5, 3), new Cell(6, 3), new Cell(7, 3) },
                    new[] { new Cell(7, 5), new Cell(6, 5), new Cell(5, 5), new Cell(4, 5), new Cell(4, 4), new Cell(4, 3), new Cell(4, 2), new Cell(4, 1) },
                    new[] { new Cell(3, 3), new Cell(4, 3), new Cell(4, 2) }
                },
                new[] { new Cell(4, 2) });

            // w2-01 Bell p(4,1) & Gate d(6,3) tutorial
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w2-01.json")),
                new[]
                {
                    new[] { new Cell(2, 1), new Cell(3, 1), new Cell(4, 1), new Cell(5, 1), new Cell(5, 2), new Cell(5, 3), new Cell(6, 3), new Cell(7, 3) },
                    new[] { new Cell(2, 5), new Cell(3, 5), new Cell(4, 5), new Cell(4, 4), new Cell(4, 3), new Cell(4, 2), new Cell(5, 2) }
                },
                null);

            // w2-05 Culvert (5,6)W -> (8,1)E tutorial
            VerifyEngineDrag(LoadLevel(Path.Combine(levelsDir, "w2-05.json")),
                new[]
                {
                    new[] { new Cell(1, 2), new Cell(2, 2), new Cell(3, 2), new Cell(4, 2), new Cell(4, 3), new Cell(4, 4), new Cell(4, 5), new Cell(4, 6), new Cell(5, 6) }
                },
                null);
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
