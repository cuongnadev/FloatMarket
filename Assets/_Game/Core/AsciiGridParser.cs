using System;
using System.Collections.Generic;

namespace GheGame.Core
{
    /// <summary>
    /// Converts an ASCII symbol grid into a 2D Tile[,] array for a Level.
    /// </summary>
    public static class AsciiGridParser
    {
        public static Tile[,] ParseGrid(IReadOnlyList<string> rows, IReadOnlyList<MergeDef> merges, out Cell? motherCell)
        {
            return ParseGrid(rows, merges, null, null, null, out motherCell);
        }

        public static Tile[,] ParseGrid(
            IReadOnlyList<string> rows,
            IReadOnlyList<MergeDef> merges,
            IReadOnlyList<BellDef> bells,
            IReadOnlyList<GateDef> gates,
            IReadOnlyList<CulvertDef> culverts,
            out Cell? motherCell)
        {
            if (rows == null || rows.Count == 0)
            {
                throw new ArgumentException("Grid rows cannot be null or empty.");
            }

            int height = rows.Count;
            int width = rows[0].Length;
            if (width == 0)
            {
                throw new ArgumentException("Grid row width cannot be zero.");
            }

            var grid = new Tile[width, height];
            motherCell = null;

            for (int y = 0; y < height; y++)
            {
                string row = rows[y];
                if (row == null || row.Length != width)
                {
                    throw new ArgumentException($"Grid row {y} has inconsistent length.");
                }

                for (int x = 0; x < width; x++)
                {
                    char ch = row[x];
                    Tile tile = ParseChar(ch);
                    if (tile.Kind == TileKind.Mother)
                    {
                        if (motherCell.HasValue)
                        {
                            throw new ArgumentException("Grid contains more than one Mother ('G') tile.");
                        }
                        motherCell = new Cell(x, y);
                    }
                    grid[x, y] = tile;
                }
            }

            if (merges != null)
            {
                for (int i = 0; i < merges.Count; i++)
                {
                    MergeDef m = merges[i];
                    if (m.Pos.X < 0 || m.Pos.X >= width || m.Pos.Y < 0 || m.Pos.Y >= height)
                    {
                        throw new ArgumentException($"Merge definition at {m.Pos} is out of grid bounds.");
                    }

                    Tile t = grid[m.Pos.X, m.Pos.Y];
                    if (t.Kind != TileKind.Merge)
                    {
                        throw new ArgumentException($"Tile at {m.Pos} is {t.Kind}, expected Merge.");
                    }

                    t.MergeOut = m.Out;
                }
            }

            var assignedBells = new HashSet<Cell>();
            if (bells != null)
            {
                for (int i = 0; i < bells.Count; i++)
                {
                    BellDef b = bells[i];
                    if (b.Pos.X < 0 || b.Pos.X >= width || b.Pos.Y < 0 || b.Pos.Y >= height)
                    {
                        throw new ArgumentException($"Bell definition at {b.Pos} is out of grid bounds.");
                    }
                    Tile t = grid[b.Pos.X, b.Pos.Y];
                    if (t.Kind != TileKind.Bell)
                    {
                        throw new ArgumentException($"Tile at {b.Pos} is {t.Kind}, expected Bell.");
                    }
                    t.ChannelId = b.ChannelId;
                    assignedBells.Add(b.Pos);
                }
            }

            var assignedGates = new HashSet<Cell>();
            if (gates != null)
            {
                for (int i = 0; i < gates.Count; i++)
                {
                    GateDef g = gates[i];
                    if (g.Pos.X < 0 || g.Pos.X >= width || g.Pos.Y < 0 || g.Pos.Y >= height)
                    {
                        throw new ArgumentException($"Gate definition at {g.Pos} is out of grid bounds.");
                    }
                    Tile t = grid[g.Pos.X, g.Pos.Y];
                    if (t.Kind != TileKind.Gate)
                    {
                        throw new ArgumentException($"Tile at {g.Pos} is {t.Kind}, expected Gate.");
                    }
                    t.ChannelId = g.ChannelId;
                    t.InitialOpen = g.InitialOpen;
                    assignedGates.Add(g.Pos);
                }
            }

            var assignedCulverts = new HashSet<Cell>();
            if (culverts != null)
            {
                for (int i = 0; i < culverts.Count; i++)
                {
                    CulvertDef c = culverts[i];
                    if (c.Pos.X < 0 || c.Pos.X >= width || c.Pos.Y < 0 || c.Pos.Y >= height)
                    {
                        throw new ArgumentException($"Culvert definition at {c.Pos} is out of grid bounds.");
                    }
                    Tile t = grid[c.Pos.X, c.Pos.Y];
                    if (t.Kind != TileKind.Culvert)
                    {
                        throw new ArgumentException($"Tile at {c.Pos} is {t.Kind}, expected Culvert.");
                    }
                    t.OpenSide = c.OpenSide;
                    t.PairId = c.PairId;
                    t.Sides = new[] { c.OpenSide };
                    assignedCulverts.Add(c.Pos);
                }
            }

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Cell cell = new Cell(x, y);
                    Tile t = grid[x, y];
                    if (t.Kind == TileKind.Bell && !assignedBells.Contains(cell))
                    {
                        throw new ArgumentException($"Bell tile at {cell} is missing metadata definition.");
                    }
                    if (t.Kind == TileKind.Gate && !assignedGates.Contains(cell))
                    {
                        throw new ArgumentException($"Gate tile at {cell} is missing metadata definition.");
                    }
                    if (t.Kind == TileKind.Culvert && !assignedCulverts.Contains(cell))
                    {
                        throw new ArgumentException($"Culvert tile at {cell} is missing metadata definition.");
                    }
                }
            }

            return grid;
        }

        public static Tile ParseChar(char ch)
        {
            switch (ch)
            {
                case '#': return new Tile(TileKind.Bank, Array.Empty<Dir>(), isFixed: true);
                case '.': return new Tile(TileKind.Empty, Array.Empty<Dir>(), isFixed: false);
                case '-': return new Tile(TileKind.Channel, new[] { Dir.W, Dir.E }, isFixed: true);
                case '|': return new Tile(TileKind.Channel, new[] { Dir.N, Dir.S }, isFixed: true);
                case '┌': return new Tile(TileKind.Channel, new[] { Dir.E, Dir.S }, isFixed: true);
                case '┐': return new Tile(TileKind.Channel, new[] { Dir.W, Dir.S }, isFixed: true);
                case '└': return new Tile(TileKind.Channel, new[] { Dir.N, Dir.E }, isFixed: true);
                case '┘': return new Tile(TileKind.Channel, new[] { Dir.N, Dir.W }, isFixed: true);
                case 'h': return new Tile(TileKind.Hyacinth, new[] { Dir.W, Dir.E }, isFixed: true);
                case 'H': return new Tile(TileKind.Hyacinth, new[] { Dir.N, Dir.S }, isFixed: true);
                case '>': return new Tile(TileKind.Current, new[] { Dir.W, Dir.E }, isFixed: true, flowDir: Dir.E);
                case '<': return new Tile(TileKind.Current, new[] { Dir.E, Dir.W }, isFixed: true, flowDir: Dir.W);
                case '^': return new Tile(TileKind.Current, new[] { Dir.S, Dir.N }, isFixed: true, flowDir: Dir.N);
                case 'v': return new Tile(TileKind.Current, new[] { Dir.N, Dir.S }, isFixed: true, flowDir: Dir.S);
                case 'p': return new Tile(TileKind.Bell, new[] { Dir.W, Dir.E }, isFixed: true);
                case 'P': return new Tile(TileKind.Bell, new[] { Dir.N, Dir.S }, isFixed: true);
                case 'd': return new Tile(TileKind.Gate, new[] { Dir.W, Dir.E }, isFixed: true);
                case 'D': return new Tile(TileKind.Gate, new[] { Dir.N, Dir.S }, isFixed: true);
                case 'O': return new Tile(TileKind.Culvert, Array.Empty<Dir>(), isFixed: true);
                case '├': return new Tile(TileKind.Merge, new[] { Dir.N, Dir.S, Dir.E }, isFixed: true);
                case '┤': return new Tile(TileKind.Merge, new[] { Dir.N, Dir.S, Dir.W }, isFixed: true);
                case '┬': return new Tile(TileKind.Merge, new[] { Dir.W, Dir.E, Dir.S }, isFixed: true);
                case '┴': return new Tile(TileKind.Merge, new[] { Dir.W, Dir.E, Dir.N }, isFixed: true);
                case 'G': return new Tile(TileKind.Mother, Array.Empty<Dir>(), isFixed: true);
                default:
                    throw new ArgumentException($"Unknown grid symbol: '{ch}'");
            }
        }

        /// <summary>Parses a 2-character side string (e.g. "WE", "WS") into a Dir[2] array.</summary>
        public static Dir[] ParseSides(string sides)
        {
            if (string.IsNullOrEmpty(sides) || sides.Length != 2)
            {
                throw new ArgumentException("Piece sides must be exactly 2 characters, got: " + sides);
            }

            Dir a = DirExtensions.Parse(sides.Substring(0, 1));
            Dir b = DirExtensions.Parse(sides.Substring(1, 1));
            if (a == b)
            {
                throw new ArgumentException("Piece sides cannot have duplicate directions: " + sides);
            }

            return new[] { a, b };
        }
    }
}
