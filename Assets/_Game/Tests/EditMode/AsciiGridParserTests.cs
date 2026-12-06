using System;
using GheGame.Core;
using NUnit.Framework;

namespace GheGame.Tests.EditMode
{
    [TestFixture]
    public class AsciiGridParserTests
    {
        [Test]
        public void ParseGrid_AllSymbols_ParsedCorrectly()
        {
            string[] rows = new[]
            {
                "#.-|",
                "┌┐└┘",
                "sSbB",
                "├┤┬┴",
                "G..."
            };
            var merges = new[]
            {
                new MergeDef(new Cell(0, 3), Dir.E),
                new MergeDef(new Cell(1, 3), Dir.W),
                new MergeDef(new Cell(2, 3), Dir.S),
                new MergeDef(new Cell(3, 3), Dir.N)
            };

            Tile[,] grid = AsciiGridParser.ParseGrid(rows, merges, out Cell? mother);

            Assert.AreEqual(4, grid.GetLength(0));
            Assert.AreEqual(5, grid.GetLength(1));
            Assert.AreEqual(new Cell(0, 4), mother);

            Assert.AreEqual(TileKind.Bank, grid[0, 0].Kind);
            Assert.IsTrue(grid[0, 0].IsFixed);

            Assert.AreEqual(TileKind.Empty, grid[1, 0].Kind);
            Assert.IsFalse(grid[1, 0].IsFixed);

            Assert.AreEqual(TileKind.Channel, grid[2, 0].Kind);
            Assert.IsTrue(grid[2, 0].HasSide(Dir.W) && grid[2, 0].HasSide(Dir.E));

            Assert.AreEqual(TileKind.Channel, grid[0, 1].Kind);
            Assert.IsTrue(grid[0, 1].HasSide(Dir.E) && grid[0, 1].HasSide(Dir.S));

            Assert.AreEqual(TileKind.Shoal, grid[0, 2].Kind);
            Assert.IsTrue(grid[0, 2].HasSide(Dir.W) && grid[0, 2].HasSide(Dir.E));

            Assert.AreEqual(TileKind.Bridge, grid[3, 2].Kind);
            Assert.IsTrue(grid[3, 2].HasSide(Dir.N) && grid[3, 2].HasSide(Dir.S));

            Assert.AreEqual(TileKind.Merge, grid[3, 3].Kind);
            Assert.AreEqual(Dir.N, grid[3, 3].MergeOut);
        }

        [Test]
        public void ParseGrid_InconsistentRowLength_Throws()
        {
            Assert.Throws<ArgumentException>(() =>
                AsciiGridParser.ParseGrid(new[] { "---", "--" }, null, out _));
        }

        [Test]
        public void ParseSides_ValidStrings_ReturnExpectedDirs()
        {
            Dir[] we = AsciiGridParser.ParseSides("WE");
            Assert.AreEqual(new[] { Dir.W, Dir.E }, we);

            Dir[] ws = AsciiGridParser.ParseSides("WS");
            Assert.AreEqual(new[] { Dir.W, Dir.S }, ws);
        }
    }
}
