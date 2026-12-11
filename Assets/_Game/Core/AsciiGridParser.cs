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
                case 's': return new Tile(TileKind.Shoal, new[] { Dir.W, Dir.E }, isFixed: true);
                case 'S': return new Tile(TileKind.Shoal, new[] { Dir.N, Dir.S }, isFixed: true);
                case 'b': return new Tile(TileKind.Bridge, new[] { Dir.W, Dir.E }, isFixed: true);
                case 'B': return new Tile(TileKind.Bridge, new[] { Dir.N, Dir.S }, isFixed: true);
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
