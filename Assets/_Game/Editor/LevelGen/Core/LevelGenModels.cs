// LevelGenModels.cs — Shared data models, deterministic seed mixer, open-grid builder,
// cloning utilities, pure-C# JSON serializer/deserializer, and ChapterConfig defaults.
// Zero UnityEngine / UnityEditor references (compatible with Unity 2022.3 C# 9.0 / .NET Standard 2.1 & CoreTests net10.0).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GheGame.Core;

namespace GheGame.Editor.LevelGen
{
    [Serializable]
    public class DifficultyWeights
    {
        public float w1 = 1.5f; // Weight for shortest solution length
        public float w2 = 3.0f; // Weight for concurrent distinct mechanics used
        public float w3 = 2.0f; // Weight for log(states explored before first solution)
        public float w4 = 0.5f; // Penalty per counted shortest solution
    }

    [Serializable]
    public class LevelSlotSpec
    {
        public string levelId;
        public string levelName;
        public int width = 10;
        public int height = 7;
        public int boatCount = 2;
        public int maxTicks = 40;
        public List<string> allowedMechanics = new List<string>();
        public List<string> introMechanics = new List<string>();
        public List<string> tutorialTags = new List<string>();
        public int anchorBudget = 0;
        public int minShortestLen = 6;
        public float minDrawnPct = 60f;
        public int minStatesExplored = 10;
        public int maxSolutions = 10;
        public float minDifficulty = 8f;
        public float maxDifficulty = 60f;
        public float allowedDropFromPrev = 1.5f;
        public string progressionNote = string.Empty;
    }

    [Serializable]
    public class ChapterGenSettings
    {
        public int chapterNumber = 1;
        public string chapterName = "Chợ Nổi";
        public int baseSeed = 20261219;
        public int validationTimeoutMs = 2000;

        // 4.1 Random self-avoiding walk (randomized DFS)
        public int sawMinLength = 5;
        public int sawMaxLength = 14;
        public float sawTurnProbability = 0.35f;
        public int sawMaxBacktracks = 120;

        // 4.2 Simulated annealing
        public float saInitialTemp = 12f;
        public float saCoolingRate = 0.995f;
        public int saMaxSteps = 70;
        public int saRestarts = 3;

        // 4.4 Branch and bound max solution count
        public int maxSolutionCount = 10;

        // 4.7 Difficulty weights
        public DifficultyWeights weights = new DifficultyWeights();

        public List<LevelSlotSpec> levels = new List<LevelSlotSpec>();
    }

    [Serializable]
    public class LevelValidationReport
    {
        public bool passed;
        public bool timedOut;
        public bool solvable;
        public int shortestLen;
        public float drawnPct;
        public int solutionsCounted;
        public int statesExplored;
        public bool greedyFailed;
        public string greedyBotThatWon = string.Empty;
        public bool noRedundant;
        public bool introMechanicUsed;
        public int concurrentMechanics;
        public float difficultyScore;
        public long elapsedMs;
        public List<string> usedMechanics = new List<string>();
        public List<string> failReasons = new List<string>();
        public List<string> redundantSuggestions = new List<string>();
    }

    [Serializable]
    public class PersistedLevelResult
    {
        public string levelId;
        public int derivedSeed;
        public int seedSalt;
        public string levelJson;
        public LevelValidationReport report = new LevelValidationReport();
        public bool hasData;
    }

    public sealed class SaveSummary
    {
        public List<string> WrittenIds = new List<string>();
        public List<string> SkippedIds = new List<string>();
        public string BackupDirectory;
    }

    public static class DeterministicSeed
    {
        /// <summary>Derives a deterministic non-zero 32-bit seed per level from baseSeed, level index, and salt.</summary>
        public static int DeriveLevelSeed(int baseSeed, int levelIndex, int salt = 0)
        {
            unchecked
            {
                uint h = 2166136261u;
                h = (h ^ (uint)baseSeed) * 16777619u;
                h = (h ^ (uint)(levelIndex + 1)) * 16777619u;
                h = (h ^ (uint)salt) * 16777619u;
                h ^= h >> 16;
                h *= 0x85ebca6bu;
                h ^= h >> 13;
                h *= 0xc2b2ae35u;
                h ^= h >> 16;
                int result = (int)(h & 0x7FFFFFFFu);
                return result == 0 ? 1 : result;
            }
        }
    }

    public static class LevelCloning
    {
        public static Level CloneLevel(Level src)
        {
            if (src == null) return null;
            int w = src.Width;
            int h = src.Height;
            var grid = new Tile[w, h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    grid[x, y] = src.Grid[x, y].Clone();
                }
            }

            var dst = new Level
            {
                Id = src.Id,
                Name = src.Name,
                Grid = grid,
                Mother = src.Mother,
                Budget = new Budget(src.Budget.Straight, src.Budget.Curve, src.Budget.Anchor),
                MaxTicks = src.MaxTicks,
                Solution = ClonePlacement(src.Solution),
                Mechanics = src.Mechanics != null ? new List<string>(src.Mechanics) : new List<string>()
            };

            for (int i = 0; i < src.Boats.Count; i++)
            {
                BoatDef b = src.Boats[i];
                dst.Boats.Add(new BoatDef(b.N, b.Start, b.Heading, b.Goods));
            }
            for (int i = 0; i < src.Slots.Count; i++)
            {
                DockSlot s = src.Slots[i];
                dst.Slots.Add(new DockSlot(s.Pos, s.InDir));
            }
            return dst;
        }

        public static Placement ClonePlacement(Placement src)
        {
            if (src == null) return new Placement();
            var dst = new Placement();
            for (int i = 0; i < src.Pieces.Count; i++)
            {
                PlacedPiece p = src.Pieces[i];
                var sidesCopy = new Dir[p.Sides.Length];
                Array.Copy(p.Sides, sidesCopy, p.Sides.Length);
                dst.Pieces.Add(new PlacedPiece(p.Pos, p.IsCurve, sidesCopy, p.MergeOut, p.SwitchOut));
            }
            for (int i = 0; i < src.Anchors.Count; i++)
            {
                dst.Anchors.Add(src.Anchors[i]);
            }
            return dst;
        }

        public static PlacedPiece ClonePiece(PlacedPiece p)
        {
            var sidesCopy = new Dir[p.Sides.Length];
            Array.Copy(p.Sides, sidesCopy, p.Sides.Length);
            return new PlacedPiece(p.Pos, p.IsCurve, sidesCopy, p.MergeOut, p.SwitchOut);
        }

        public static bool IsCurveSides(Dir[] sides)
        {
            if (sides == null || sides.Length != 2) return false;
            return sides[0] != sides[1].Opp();
        }

        public static string SidesToString(Dir[] sides)
        {
            if (sides == null || sides.Length == 0) return string.Empty;
            var arr = new char[sides.Length];
            for (int i = 0; i < sides.Length; i++)
            {
                arr[i] = DirToChar(sides[i]);
            }
            Array.Sort(arr);
            return new string(arr);
        }

        public static char DirToChar(Dir d)
        {
            switch (d)
            {
                case Dir.N: return 'N';
                case Dir.E: return 'E';
                case Dir.S: return 'S';
                case Dir.W: return 'W';
                default: return 'E';
            }
        }

        public static string TileToAsciiChar(Tile t)
        {
            if (t == null) return ".";
            switch (t.Kind)
            {
                case TileKind.Bank: return "#";
                case TileKind.Empty: return ".";
                case TileKind.Mother: return "G";
                case TileKind.Hyacinth:
                    return t.HasSide(Dir.N) ? "H" : "h";
                case TileKind.Current:
                    switch (t.FlowDir ?? Dir.E)
                    {
                        case Dir.E: return ">";
                        case Dir.W: return "<";
                        case Dir.N: return "^";
                        case Dir.S: return "v";
                        default: return ">";
                    }
                case TileKind.Bell:
                    return t.HasSide(Dir.N) ? "P" : "p";
                case TileKind.Gate:
                    return t.HasSide(Dir.N) ? "D" : "d";
                case TileKind.Culvert:
                    return "O";
                case TileKind.Merge:
                    string ms = SidesToString(t.Sides);
                    if (ms == "ENS") return "├";
                    if (ms == "NSW") return "┤";
                    if (ms == "ESW") return "┬";
                    if (ms == "ENW") return "┴";
                    return "┴";
                case TileKind.Channel:
                    string cs = SidesToString(t.Sides);
                    if (cs == "EW") return "-";
                    if (cs == "NS") return "|";
                    if (cs == "ES") return "┌";
                    if (cs == "SW") return "┐";
                    if (cs == "EN") return "└";
                    if (cs == "NW") return "┘";
                    return "-";
                default:
                    return ".";
            }
        }

        public static Level BuildOpenGridLevel(
            string id,
            string name,
            List<string> mechanics,
            int w,
            int h,
            int dockY,
            Dictionary<Cell, char> overlays,
            List<(int x, int y, Dir dir)> boats,
            int pieceBudget,
            int anchorBudget,
            int maxTicks,
            List<MergeDef> merges = null,
            List<BellDef> bells = null,
            List<GateDef> gates = null,
            List<CulvertDef> culverts = null)
        {
            string[] goodsCycle = { "watermelon", "pineapple", "watermelon" };
            var ov = overlays != null ? new Dictionary<Cell, char>(overlays) : new Dictionary<Cell, char>();

            foreach (var b in boats)
            {
                ov[new Cell(b.x, b.y)] = (b.dir == Dir.E || b.dir == Dir.W) ? '-' : '|';
            }

            var slots = new List<DockSlot>(boats.Count);
            for (int i = 0; i < boats.Count; i++)
            {
                int sx = w - 2 - i;
                ov[new Cell(sx, dockY)] = '-';
                slots.Add(new DockSlot(new Cell(sx, dockY), Dir.E));
            }

            var rows = new List<string>(h);
            for (int y = 0; y < h; y++)
            {
                var sb = new StringBuilder(w);
                for (int x = 0; x < w; x++)
                {
                    if (x == w - 1 && y == dockY) sb.Append('G');
                    else if (x == 0 || x == w - 1 || y == 0 || y == h - 1) sb.Append('#');
                    else sb.Append(ov.TryGetValue(new Cell(x, y), out char c) ? c : '.');
                }
                rows.Add(sb.ToString());
            }

            Tile[,] grid = AsciiGridParser.ParseGrid(
                rows,
                merges ?? new List<MergeDef>(),
                bells ?? new List<BellDef>(),
                gates ?? new List<GateDef>(),
                culverts ?? new List<CulvertDef>(),
                out Cell? mother);

            var level = new Level
            {
                Id = id,
                Name = name,
                Grid = grid,
                Mother = mother ?? new Cell(w - 1, dockY),
                Slots = slots,
                Budget = new Budget(pieceBudget, 0, anchorBudget),
                MaxTicks = maxTicks,
                Mechanics = mechanics != null ? new List<string>(mechanics) : new List<string>(),
                Solution = new Placement()
            };

            for (int i = 0; i < boats.Count; i++)
            {
                var b = boats[i];
                level.Boats.Add(new BoatDef(i + 1, new Cell(b.x, b.y), b.dir, goodsCycle[i % goodsCycle.Length]));
            }
            return level;
        }
    }

    public static class LevelJsonSerializer
    {
        public static string ToJson(Level lv)
        {
            var sb = new StringBuilder(1024);
            sb.Append("{\n");
            AppendProp(sb, "id", lv.Id ?? string.Empty, 1, true);
            AppendProp(sb, "name", lv.Name ?? string.Empty, 1, true);

            // mechanics
            Indent(sb, 1).Append("\"mechanics\": [");
            if (lv.Mechanics != null && lv.Mechanics.Count > 0)
            {
                sb.Append('\n');
                for (int i = 0; i < lv.Mechanics.Count; i++)
                {
                    Indent(sb, 2).Append('"').Append(Escape(lv.Mechanics[i])).Append('"');
                    sb.Append(i < lv.Mechanics.Count - 1 ? ",\n" : "\n");
                }
                Indent(sb, 1);
            }
            sb.Append("],\n");

            // grid
            Indent(sb, 1).Append("\"grid\": [\n");
            for (int y = 0; y < lv.Height; y++)
            {
                Indent(sb, 2).Append('"');
                for (int x = 0; x < lv.Width; x++)
                {
                    sb.Append(LevelCloning.TileToAsciiChar(lv.Grid[x, y]));
                }
                sb.Append('"');
                sb.Append(y < lv.Height - 1 ? ",\n" : "\n");
            }
            Indent(sb, 1).Append("],\n");

            // boats
            Indent(sb, 1).Append("\"boats\": [\n");
            for (int i = 0; i < lv.Boats.Count; i++)
            {
                BoatDef b = lv.Boats[i];
                Indent(sb, 2).Append("{\n");
                Indent(sb, 3).Append($"\"n\": {b.N},\n");
                Indent(sb, 3).Append($"\"x\": {b.Start.X},\n");
                Indent(sb, 3).Append($"\"y\": {b.Start.Y},\n");
                Indent(sb, 3).Append($"\"dir\": \"{LevelCloning.DirToChar(b.Heading)}\",\n");
                Indent(sb, 3).Append($"\"goods\": \"{Escape(b.Goods ?? "watermelon")}\"\n");
                Indent(sb, 2).Append(i < lv.Boats.Count - 1 ? "},\n" : "}\n");
            }
            Indent(sb, 1).Append("],\n");

            // dock
            Cell mother = lv.Mother ?? new Cell(lv.Width - 1, lv.Height / 2);
            Indent(sb, 1).Append("\"dock\": {\n");
            Indent(sb, 2).Append("\"mother\": {\n");
            Indent(sb, 3).Append($"\"x\": {mother.X},\n");
            Indent(sb, 3).Append($"\"y\": {mother.Y}\n");
            Indent(sb, 2).Append("},\n");
            Indent(sb, 2).Append("\"slots\": [\n");
            for (int i = 0; i < lv.Slots.Count; i++)
            {
                DockSlot s = lv.Slots[i];
                Indent(sb, 3).Append("{\n");
                Indent(sb, 4).Append($"\"x\": {s.Pos.X},\n");
                Indent(sb, 4).Append($"\"y\": {s.Pos.Y},\n");
                Indent(sb, 4).Append($"\"inDir\": \"{LevelCloning.DirToChar(s.InDir ?? Dir.E)}\"\n");
                Indent(sb, 3).Append(i < lv.Slots.Count - 1 ? "},\n" : "}\n");
            }
            Indent(sb, 2).Append("]\n");
            Indent(sb, 1).Append("},\n");

            // Collect metadata arrays from grid
            var merges = new List<Cell>();
            var bells = new List<Cell>();
            var gates = new List<Cell>();
            var culverts = new List<Cell>();
            for (int y = 0; y < lv.Height; y++)
            {
                for (int x = 0; x < lv.Width; x++)
                {
                    TileKind k = lv.Grid[x, y].Kind;
                    if (k == TileKind.Merge) merges.Add(new Cell(x, y));
                    else if (k == TileKind.Bell) bells.Add(new Cell(x, y));
                    else if (k == TileKind.Gate) gates.Add(new Cell(x, y));
                    else if (k == TileKind.Culvert) culverts.Add(new Cell(x, y));
                }
            }

            WriteArray(sb, "merges", merges, (c, s) =>
            {
                Tile t = lv.Grid[c.X, c.Y];
                s.Append($"\"x\": {c.X}, \"y\": {c.Y}, \"out\": \"{LevelCloning.DirToChar(t.MergeOut ?? Dir.E)}\"");
            });
            WriteArray(sb, "bells", bells, (c, s) =>
            {
                Tile t = lv.Grid[c.X, c.Y];
                s.Append($"\"x\": {c.X}, \"y\": {c.Y}, \"channel\": {t.ChannelId}");
            });
            WriteArray(sb, "gates", gates, (c, s) =>
            {
                Tile t = lv.Grid[c.X, c.Y];
                s.Append($"\"x\": {c.X}, \"y\": {c.Y}, \"channel\": {t.ChannelId}, \"initialOpen\": {(t.InitialOpen ? "true" : "false")}");
            });
            WriteArray(sb, "culverts", culverts, (c, s) =>
            {
                Tile t = lv.Grid[c.X, c.Y];
                s.Append($"\"x\": {c.X}, \"y\": {c.Y}, \"openSide\": \"{LevelCloning.DirToChar(t.OpenSide ?? Dir.E)}\", \"pairId\": {t.PairId}");
            });

            // budget
            Indent(sb, 1).Append("\"budget\": {\n");
            Indent(sb, 2).Append($"\"straight\": {lv.Budget.Straight},\n");
            Indent(sb, 2).Append($"\"curve\": {lv.Budget.Curve},\n");
            Indent(sb, 2).Append($"\"anchor\": {lv.Budget.Anchor}\n");
            Indent(sb, 1).Append("},\n");
            Indent(sb, 1).Append($"\"maxTicks\": {lv.MaxTicks},\n");

            // solution
            var sol = lv.Solution ?? new Placement();
            var sortedPieces = new List<PlacedPiece>(sol.Pieces);
            sortedPieces.Sort((a, b) => a.Pos.Y != b.Pos.Y ? a.Pos.Y.CompareTo(b.Pos.Y) : a.Pos.X.CompareTo(b.Pos.X));
            var sortedAnchors = new List<Cell>(sol.Anchors);
            sortedAnchors.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));

            Indent(sb, 1).Append("\"solution\": {\n");
            Indent(sb, 2).Append("\"pieces\": [");
            if (sortedPieces.Count > 0)
            {
                sb.Append('\n');
                for (int i = 0; i < sortedPieces.Count; i++)
                {
                    PlacedPiece p = sortedPieces[i];
                    string typeStr = p.IsCurve ? "curve" : "straight";
                    string sidesStr = LevelCloning.SidesToString(p.Sides);
                    Indent(sb, 3).Append("{\n");
                    Indent(sb, 4).Append($"\"x\": {p.Pos.X},\n");
                    Indent(sb, 4).Append($"\"y\": {p.Pos.Y},\n");
                    Indent(sb, 4).Append($"\"type\": \"{typeStr}\",\n");
                    if (p.MergeOut.HasValue)
                    {
                        Indent(sb, 4).Append($"\"sides\": \"{sidesStr}\",\n");
                        Indent(sb, 4).Append($"\"mergeOut\": \"{LevelCloning.DirToChar(p.MergeOut.Value)}\"\n");
                    }
                    else
                    {
                        Indent(sb, 4).Append($"\"sides\": \"{sidesStr}\"\n");
                    }
                    Indent(sb, 3).Append(i < sortedPieces.Count - 1 ? "},\n" : "}\n");
                }
                Indent(sb, 2);
            }
            sb.Append("],\n");

            Indent(sb, 2).Append("\"anchors\": [");
            if (sortedAnchors.Count > 0)
            {
                sb.Append('\n');
                for (int i = 0; i < sortedAnchors.Count; i++)
                {
                    Cell a = sortedAnchors[i];
                    Indent(sb, 3).Append($"{{ \"x\": {a.X}, \"y\": {a.Y} }}");
                    sb.Append(i < sortedAnchors.Count - 1 ? ",\n" : "\n");
                }
                Indent(sb, 2);
            }
            sb.Append("]\n");
            Indent(sb, 1).Append("}\n");
            sb.Append("}\n");
            return sb.ToString();
        }

        private static void WriteArray(StringBuilder sb, string key, List<Cell> items, Action<Cell, StringBuilder> writer)
        {
            Indent(sb, 1).Append('"').Append(key).Append("\": [");
            if (items.Count > 0)
            {
                sb.Append('\n');
                for (int i = 0; i < items.Count; i++)
                {
                    Indent(sb, 2).Append("{ ");
                    writer(items[i], sb);
                    sb.Append(i < items.Count - 1 ? " },\n" : " }\n");
                }
                Indent(sb, 1);
            }
            sb.Append("],\n");
        }

        private static void AppendProp(StringBuilder sb, string key, string value, int indent, bool comma)
        {
            Indent(sb, indent).Append('"').Append(key).Append("\": \"").Append(Escape(value)).Append('"');
            sb.Append(comma ? ",\n" : "\n");
        }

        private static StringBuilder Indent(StringBuilder sb, int count)
        {
            for (int i = 0; i < count; i++) sb.Append("  ");
            return sb;
        }

        private static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new StringBuilder(s.Length + 4);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }
    }

    /// <summary>Minimal zero-dependency JSON parser for Level files (works in Unity Editor &amp; CoreTests).</summary>
    public static class LevelJsonDeserializer
    {
        public static Level FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("Level JSON is empty.");

            var parser = new MiniJson(json);
            var root = parser.ParseObject();

            string id = GetString(root, "id");
            string name = GetString(root, "name");
            int maxTicks = GetInt(root, "maxTicks", CoreConstants.DefaultMaxTicks);

            var gridRows = new List<string>();
            if (TryGetList(root, "grid", out var gridList))
            {
                foreach (var row in gridList) gridRows.Add(row as string ?? string.Empty);
            }

            var merges = new List<MergeDef>();
            if (TryGetList(root, "merges", out var mergesList))
            {
                foreach (var item in mergesList)
                {
                    var d = (Dictionary<string, object>)item;
                    merges.Add(new MergeDef(new Cell(GetInt(d, "x"), GetInt(d, "y")), DirExtensions.Parse(GetString(d, "out"))));
                }
            }

            var bells = new List<BellDef>();
            if (TryGetList(root, "bells", out var bellsList))
            {
                foreach (var item in bellsList)
                {
                    var d = (Dictionary<string, object>)item;
                    bells.Add(new BellDef(new Cell(GetInt(d, "x"), GetInt(d, "y")), GetInt(d, "channel")));
                }
            }

            var gates = new List<GateDef>();
            if (TryGetList(root, "gates", out var gatesList))
            {
                foreach (var item in gatesList)
                {
                    var d = (Dictionary<string, object>)item;
                    gates.Add(new GateDef(new Cell(GetInt(d, "x"), GetInt(d, "y")), GetInt(d, "channel"), GetBool(d, "initialOpen")));
                }
            }

            var culverts = new List<CulvertDef>();
            if (TryGetList(root, "culverts", out var culvList))
            {
                foreach (var item in culvList)
                {
                    var d = (Dictionary<string, object>)item;
                    culverts.Add(new CulvertDef(new Cell(GetInt(d, "x"), GetInt(d, "y")), DirExtensions.Parse(GetString(d, "openSide")), GetInt(d, "pairId")));
                }
            }

            Tile[,] grid = AsciiGridParser.ParseGrid(gridRows, merges, bells, gates, culverts, out Cell? mother);

            var level = new Level
            {
                Id = id,
                Name = name,
                Grid = grid,
                Mother = mother,
                MaxTicks = maxTicks > 0 ? maxTicks : CoreConstants.DefaultMaxTicks,
                Budget = new Budget(),
                Solution = new Placement()
            };

            if (TryGetDict(root, "dock", out var dock))
            {
                if (!level.Mother.HasValue && TryGetDict(dock, "mother", out var m))
                    level.Mother = new Cell(GetInt(m, "x"), GetInt(m, "y"));

                if (TryGetList(dock, "slots", out var slotList))
                {
                    foreach (var item in slotList)
                    {
                        var sd = (Dictionary<string, object>)item;
                        string inDirStr = GetString(sd, "inDir");
                        Dir? inDir = string.IsNullOrEmpty(inDirStr) ? (Dir?)null : DirExtensions.Parse(inDirStr);
                        level.Slots.Add(new DockSlot(new Cell(GetInt(sd, "x"), GetInt(sd, "y")), inDir));
                    }
                }
            }

            if (TryGetList(root, "boats", out var boatList))
            {
                foreach (var item in boatList)
                {
                    var bd = (Dictionary<string, object>)item;
                    string goods = GetString(bd, "goods");
                    level.Boats.Add(new BoatDef(
                        GetInt(bd, "n"),
                        new Cell(GetInt(bd, "x"), GetInt(bd, "y")),
                        DirExtensions.Parse(GetString(bd, "dir")),
                        string.IsNullOrEmpty(goods) ? "watermelon" : goods));
                }
            }

            if (TryGetDict(root, "budget", out var bud))
            {
                level.Budget = new Budget(GetInt(bud, "straight"), GetInt(bud, "curve"), GetInt(bud, "anchor"));
            }

            if (TryGetList(root, "mechanics", out var mechList))
            {
                foreach (var item in mechList)
                {
                    if (item is string s && !string.IsNullOrWhiteSpace(s))
                        level.Mechanics.Add(s.Trim());
                }
            }

            if (TryGetDict(root, "solution", out var solDict))
            {
                if (TryGetList(solDict, "pieces", out var pList))
                {
                    foreach (var item in pList)
                    {
                        var pd = (Dictionary<string, object>)item;
                        string sidesStr = GetString(pd, "sides");
                        Dir[] sides = new Dir[sidesStr.Length];
                        for (int i = 0; i < sidesStr.Length; i++)
                            sides[i] = DirExtensions.Parse(sidesStr[i].ToString());
                        bool isCurve = string.Equals(GetString(pd, "type"), "curve", StringComparison.OrdinalIgnoreCase);
                        string mo = GetString(pd, "mergeOut");
                        string so = GetString(pd, "switchOut");
                        level.Solution.Pieces.Add(new PlacedPiece(
                            new Cell(GetInt(pd, "x"), GetInt(pd, "y")),
                            isCurve,
                            sides,
                            string.IsNullOrEmpty(mo) ? (Dir?)null : DirExtensions.Parse(mo),
                            string.IsNullOrEmpty(so) ? (Dir?)null : DirExtensions.Parse(so)));
                    }
                }
                if (TryGetList(solDict, "anchors", out var aList))
                {
                    foreach (var item in aList)
                    {
                        var ad = (Dictionary<string, object>)item;
                        level.Solution.Anchors.Add(new Cell(GetInt(ad, "x"), GetInt(ad, "y")));
                    }
                }
            }

            return level;
        }

        private static bool TryGetDict(Dictionary<string, object> d, string key, out Dictionary<string, object> val)
        {
            if (d != null && d.TryGetValue(key, out object o) && o is Dictionary<string, object> dict)
            {
                val = dict;
                return true;
            }
            val = null;
            return false;
        }

        private static bool TryGetList(Dictionary<string, object> d, string key, out List<object> val)
        {
            if (d != null && d.TryGetValue(key, out object o) && o is List<object> list)
            {
                val = list;
                return true;
            }
            val = null;
            return false;
        }

        private static string GetString(Dictionary<string, object> d, string key)
        {
            return (d != null && d.TryGetValue(key, out object o) && o is string s) ? s : string.Empty;
        }

        private static int GetInt(Dictionary<string, object> d, string key, int def = 0)
        {
            if (d != null && d.TryGetValue(key, out object o) && o is double num) return (int)Math.Round(num);
            return def;
        }

        private static bool GetBool(Dictionary<string, object> d, string key, bool def = false)
        {
            if (d != null && d.TryGetValue(key, out object o) && o is bool b) return b;
            return def;
        }

        private sealed class MiniJson
        {
            private readonly string _s;
            private int _i;

            public MiniJson(string s) { _s = s; }

            private void SkipWs()
            {
                while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++;
            }

            private object ParseValue()
            {
                SkipWs();
                if (_i >= _s.Length) throw new FormatException("Unexpected end of JSON.");
                char c = _s[_i];
                if (c == '{') return ParseObject();
                if (c == '[') return ParseArray();
                if (c == '"') return ParseString();
                if (c == 't') { _i += 4; return true; }
                if (c == 'f') { _i += 5; return false; }
                if (c == 'n') { _i += 4; return null; }
                return ParseNumber();
            }

            public Dictionary<string, object> ParseObject()
            {
                var d = new Dictionary<string, object>();
                SkipWs();
                if (_s[_i] != '{') throw new FormatException("Expected '{' at " + _i);
                _i++;
                SkipWs();
                if (_i < _s.Length && _s[_i] == '}') { _i++; return d; }
                while (_i < _s.Length)
                {
                    string key = ParseString();
                    SkipWs();
                    if (_s[_i] != ':') throw new FormatException("Expected ':' at " + _i);
                    _i++;
                    d[key] = ParseValue();
                    SkipWs();
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == '}') { _i++; break; }
                    throw new FormatException("Expected ',' or '}' at " + _i);
                }
                return d;
            }

            private List<object> ParseArray()
            {
                var list = new List<object>();
                _i++;
                SkipWs();
                if (_i < _s.Length && _s[_i] == ']') { _i++; return list; }
                while (_i < _s.Length)
                {
                    list.Add(ParseValue());
                    SkipWs();
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == ']') { _i++; break; }
                    throw new FormatException("Expected ',' or ']' at " + _i);
                }
                return list;
            }

            private string ParseString()
            {
                SkipWs();
                if (_s[_i] != '"') throw new FormatException("Expected '\"' at " + _i);
                _i++;
                var sb = new StringBuilder();
                while (_i < _s.Length)
                {
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\' && _i < _s.Length)
                    {
                        char e = _s[_i++];
                        switch (e)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                string hex = _s.Substring(_i, 4);
                                _i += 4;
                                sb.Append((char)Convert.ToInt32(hex, 16));
                                break;
                            default: sb.Append(e); break;
                        }
                    }
                    else sb.Append(c);
                }
                throw new FormatException("Unterminated string.");
            }

            private double ParseNumber()
            {
                int start = _i;
                while (_i < _s.Length && "-+0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
                return double.Parse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }
        }
    }

    public static class ChapterDefaultsFactory
    {
        public static ChapterGenSettings CreateChapter1Defaults()
        {
            var cfg = new ChapterGenSettings
            {
                chapterNumber = 1,
                chapterName = "Chợ Nổi",
                baseSeed = 20261219,
                validationTimeoutMs = 2000,
                sawMinLength = 5,
                sawMaxLength = 14,
                sawTurnProbability = 0.35f,
                sawMaxBacktracks = 120,
                saInitialTemp = 12f,
                saCoolingRate = 0.995f,
                saMaxSteps = 70,
                saRestarts = 3,
                maxSolutionCount = 10,
                weights = new DifficultyWeights()
            };

            cfg.levels.Add(Spec("w1-01", "Chuyến Ghe Đầu Tiên", 10, 7, 1, 24, new[] { "fixed" }, new string[0], new[] { "tutorial_basic" }, 0, 5, 60f, 10, 10, 5f, 25f, 2f, "Màn 1 không cơ chế, 1 mảnh ràng buộc (|) tạo quyết định rẽ"));
            cfg.levels.Add(Spec("w1-02", "Khúc Cua Đôi Nhịp", 9, 7, 1, 28, new[] { "fixed" }, new string[0], new string[0], 0, 5, 60f, 10, 10, 5f, 28f, 2f, "Hai mảnh cố định rời nhau tạo đường vòng"));
            cfg.levels.Add(Spec("w1-03", "Ngã Ba Nhường Lối", 9, 7, 2, 36, new[] { "merge" }, new[] { "merge" }, new[] { "merge" }, 0, 6, 60f, 20, 10, 10f, 40f, 2f, "Giới thiệu hợp lưu 2 ghe đảo ngược thứ tự"));
            cfg.levels.Add(Spec("w1-04", "Vòng Khúc Đón Bến", 9, 7, 2, 36, new[] { "merge" }, new[] { "merge" }, new string[0], 0, 6, 60f, 25, 10, 10f, 42f, 2f, "Tăng chiều sâu đảo thứ tự 2 ghe"));
            cfg.levels.Add(Spec("w1-05", "Đoàn Ghe Ba Chiếc", 9, 7, 3, 40, new[] { "merge" }, new[] { "merge" }, new[] { "multi_boat" }, 0, 7, 60f, 30, 10, 14f, 50f, 2f, "Giới thiệu 3 ghe phối hợp không dùng Neo"));
            cfg.levels.Add(Spec("w1-06", "Đám Bèo Chặn Bến", 10, 7, 2, 36, new[] { "merge", "hyacinth" }, new[] { "hyacinth" }, new[] { "hyacinth" }, 0, 6, 60f, 25, 10, 12f, 48f, 3f, "Giới thiệu Bèo Lục Bình làm chậm ghe đầu 1 nhịp"));
            cfg.levels.Add(Spec("w1-07", "Vượt Bãi Bèo Đôi", 11, 7, 2, 40, new[] { "merge", "hyacinth" }, new[] { "hyacinth" }, new string[0], 0, 6, 60f, 30, 10, 13f, 50f, 2f, "Kết hợp hai cụm bèo h/H"));
            cfg.levels.Add(Spec("w1-08", "Mỏ Neo Nhường Bèo", 10, 7, 2, 40, new[] { "merge", "hyacinth", "anchor" }, new[] { "anchor", "hyacinth" }, new[] { "anchor" }, 1, 6, 60f, 25, 10, 14f, 52f, 2f, "Giới thiệu Mỏ Neo chờ 2 nhịp trước đám bèo"));
            cfg.levels.Add(Spec("w1-09", "Ngã Ba Cố Định", 10, 7, 2, 40, new[] { "merge", "fixed_merge", "anchor" }, new[] { "fixed_merge", "anchor" }, new[] { "fixed_merge" }, 1, 6, 60f, 25, 10, 14f, 52f, 2f, "Giới thiệu Ngã 3 cố định (┴) ở cổ chai bến"));
            cfg.levels.Add(Spec("w1-10", "Dòng Nước Xiết", 10, 7, 2, 40, new[] { "merge", "current" }, new[] { "current" }, new[] { "current" }, 0, 7, 60f, 40, 10, 15f, 55f, 3f, "Giới thiệu Dòng Chảy Xiết (>) đẩy +1 ô sub-step B"));
            cfg.levels.Add(Spec("w1-11", "Vòng Dòng Hồi Lưu", 11, 7, 2, 44, new[] { "merge", "current", "counter_current", "anchor" }, new[] { "counter_current", "anchor" }, new string[0], 1, 7, 60f, 45, 10, 17f, 58f, 2f, "Cưỡi dòng hồi lưu (<) hướng Tây đảo thứ tự"));
            cfg.levels.Add(Spec("w1-12", "Hợp Lưu Nước Xiết", 11, 8, 3, 44, new[] { "merge", "current", "fixed_merge", "anchor" }, new[] { "current", "fixed_merge", "anchor" }, new string[0], 1, 7, 60f, 50, 10, 20f, 65f, 2f, "3 ghe với Dòng xiết + Ngã 3 cố định + Neo"));
            cfg.levels.Add(Spec("w1-13", "Thác Đôi Rẽ Sóng", 10, 7, 2, 40, new[] { "merge", "current", "anchor" }, new[] { "current", "anchor" }, new string[0], 1, 7, 60f, 50, 10, 18f, 62f, 4f, "Hai dòng xiết tách rời + 1 Neo"));
            cfg.levels.Add(Spec("w1-14", "Ngược Gió Băng Bèo", 10, 7, 3, 44, new[] { "merge", "current", "hyacinth" }, new[] { "current", "hyacinth" }, new string[0], 0, 7, 60f, 50, 10, 18f, 62f, 2f, "Dòng xiết dọc (^) + Bèo H + 3 ghe"));
            cfg.levels.Add(Spec("w1-15", "Bèo Đôi & Dòng Hồi Lưu", 11, 7, 3, 48, new[] { "merge", "current", "counter_current", "hyacinth", "anchor" }, new[] { "counter_current", "hyacinth", "anchor" }, new string[0], 1, 7, 60f, 60, 10, 22f, 68f, 2f, "Tổng hợp dòng hồi lưu (<) + bèo + Neo"));
            cfg.levels.Add(Spec("w1-16", "Khúc Quanh Bến Lớn", 11, 8, 3, 48, new[] { "merge", "current", "hyacinth", "fixed_merge", "anchor" }, new[] { "current", "hyacinth", "fixed_merge", "anchor" }, new string[0], 1, 7, 60f, 60, 10, 23f, 70f, 2f, "3 ghe kết hợp 4 cơ chế"));
            cfg.levels.Add(Spec("w1-17", "Song Neo Vượt Bèo", 11, 8, 3, 48, new[] { "merge", "current", "hyacinth", "anchor" }, new[] { "current", "hyacinth", "anchor" }, new string[0], 2, 7, 60f, 60, 10, 22f, 70f, 3f, "Hai Mỏ Neo phối hợp qua bèo & dòng xiết"));
            cfg.levels.Add(Spec("w1-18", "Chung Kết Chợ Nổi", 12, 8, 3, 52, new[] { "merge", "current", "hyacinth", "fixed_merge", "anchor" }, new[] { "current", "hyacinth", "fixed_merge", "anchor" }, new string[0], 2, 7, 60f, 60, 10, 24f, 75f, 2f, "Chung kết Chương 1 — tổng hợp mọi cơ chế Chợ Nổi"));
            return cfg;
        }

        public static ChapterGenSettings CreateChapter2Defaults()
        {
            var cfg = new ChapterGenSettings
            {
                chapterNumber = 2,
                chapterName = "Rừng Dừa",
                baseSeed = 20261229,
                validationTimeoutMs = 2000,
                sawMinLength = 5,
                sawMaxLength = 16,
                sawTurnProbability = 0.35f,
                sawMaxBacktracks = 140,
                saInitialTemp = 14f,
                saCoolingRate = 0.995f,
                saMaxSteps = 75,
                saRestarts = 3,
                maxSolutionCount = 10,
                weights = new DifficultyWeights()
            };

            cfg.levels.Add(Spec("w2-01", "Phao Chuông Mở Lối", 10, 7, 2, 44, new[] { "merge", "bell", "gate" }, new[] { "bell", "gate" }, new[] { "gate_bell" }, 0, 7, 60f, 40, 10, 16f, 58f, 3f, "Giới thiệu Chuông & Cổng 2 cánh"));
            cfg.levels.Add(Spec("w2-02", "Hai Nhịp Chuông Đồng", 11, 7, 2, 44, new[] { "merge", "bell", "gate", "anchor" }, new[] { "bell", "gate", "anchor" }, new string[0], 1, 7, 60f, 50, 10, 19f, 62f, 2f, "Cổng mở sẵn + 2 chuông đảo trạng thái + Neo"));
            cfg.levels.Add(Spec("w2-03", "Song Kênh Cam Tím", 12, 7, 2, 48, new[] { "merge", "bell", "gate" }, new[] { "bell", "gate" }, new string[0], 0, 7, 60f, 60, 10, 19f, 62f, 3f, "Mở khóa chéo 2 kênh màu Cam/Tím"));
            cfg.levels.Add(Spec("w2-04", "Chuông Reo Nước Xiết", 12, 8, 3, 52, new[] { "merge", "current", "bell", "gate", "anchor" }, new[] { "current", "bell", "gate", "anchor" }, new string[0], 1, 7, 60f, 60, 10, 22f, 70f, 2f, "3 ghe kết hợp Dòng xiết + Chuông/Cổng + Neo"));
            cfg.levels.Add(Spec("w2-05", "Cống Chui Rừng Dừa", 11, 8, 1, 40, new[] { "culvert" }, new[] { "culvert" }, new[] { "culvert" }, 0, 5, 60f, 10, 10, 8f, 35f, 25f, "Màn 1-ghe giới thiệu Cống Chui (hạ nhịp có chủ đích sau w2-04)"));
            cfg.levels.Add(Spec("w2-06", "Chung Một Cửa Cống", 11, 7, 2, 36, new[] { "merge", "culvert" }, new[] { "culvert" }, new string[0], 0, 6, 60f, 40, 10, 15f, 55f, 2f, "Hai ghe dùng chung cặp cống"));
            cfg.levels.Add(Spec("w2-07", "Song Cống Rẽ Bèo", 12, 8, 2, 48, new[] { "merge", "culvert", "hyacinth" }, new[] { "culvert", "hyacinth" }, new string[0], 0, 6, 60f, 45, 10, 17f, 60f, 2f, "Hai cặp cống nối tiếp trước đám bèo"));
            cfg.levels.Add(Spec("w2-08", "Lướt Xiết Chui Cống", 11, 7, 2, 40, new[] { "merge", "current", "culvert" }, new[] { "current", "culvert" }, new string[0], 0, 6, 60f, 45, 10, 17f, 60f, 2f, "Dòng xiết lao thẳng vào cửa cống"));
            cfg.levels.Add(Spec("w2-09", "Trồi Cống Rung Chuông", 11, 7, 2, 44, new[] { "merge", "culvert", "bell", "gate", "anchor" }, new[] { "culvert", "bell", "gate", "anchor" }, new string[0], 1, 7, 60f, 60, 10, 22f, 68f, 2f, "Cống + Chuông/Cổng + Neo"));
            cfg.levels.Add(Spec("w2-10", "Ba Ghe Xuyên Rừng Dừa", 11, 8, 3, 48, new[] { "merge", "current", "culvert", "hyacinth" }, new[] { "current", "culvert", "hyacinth" }, new string[0], 0, 7, 60f, 60, 10, 21f, 68f, 3f, "3 ghe vượt dòng xiết, cống & bèo"));
            cfg.levels.Add(Spec("w2-11", "Bến Đò Chuông Cống", 12, 8, 3, 52, new[] { "merge", "culvert", "bell", "gate" }, new[] { "culvert", "bell", "gate" }, new string[0], 0, 8, 60f, 80, 10, 24f, 75f, 2f, "3 ghe qua 2 kênh Chuông/Cổng & Cống (0 Neo)"));
            cfg.levels.Add(Spec("w2-12", "Huyền Thoại Rừng Dừa", 13, 8, 3, 60, new[] { "merge", "current", "culvert", "bell", "gate", "hyacinth", "fixed_merge" }, new[] { "current", "culvert", "bell", "gate", "hyacinth", "fixed_merge" }, new string[0], 0, 8, 60f, 80, 10, 28f, 85f, 2f, "Chung kết Chương 2 — tổng hợp 6 cơ chế (0 Neo)"));
            return cfg;
        }

        private static LevelSlotSpec Spec(
            string id, string name, int w, int h, int boats, int maxTicks,
            string[] allowed, string[] intro, string[] tags, int anchors,
            int minLen, float minDrawn, int minStates, int maxSol,
            float minDiff, float maxDiff, float drop, string note)
        {
            return new LevelSlotSpec
            {
                levelId = id,
                levelName = name,
                width = w,
                height = h,
                boatCount = boats,
                maxTicks = maxTicks,
                allowedMechanics = new List<string>(allowed),
                introMechanics = new List<string>(intro),
                tutorialTags = new List<string>(tags),
                anchorBudget = anchors,
                minShortestLen = minLen,
                minDrawnPct = minDrawn,
                minStatesExplored = minStates,
                maxSolutions = maxSol,
                minDifficulty = minDiff,
                maxDifficulty = maxDiff,
                allowedDropFromPrev = drop,
                progressionNote = note
            };
        }
    }
}
