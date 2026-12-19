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
                "hH><",
                "^v..",
                "├┤┬┴",
                "G..."
            };
            var merges = new[]
            {
                new MergeDef(new Cell(0, 4), Dir.E),
                new MergeDef(new Cell(1, 4), Dir.W),
                new MergeDef(new Cell(2, 4), Dir.S),
                new MergeDef(new Cell(3, 4), Dir.N)
            };

            Tile[,] grid = AsciiGridParser.ParseGrid(rows, merges, out Cell? mother);

            Assert.AreEqual(4, grid.GetLength(0));
            Assert.AreEqual(6, grid.GetLength(1));
            Assert.AreEqual(new Cell(0, 5), mother);

            Assert.AreEqual(TileKind.Bank, grid[0, 0].Kind);
            Assert.IsTrue(grid[0, 0].IsFixed);

            Assert.AreEqual(TileKind.Empty, grid[1, 0].Kind);
            Assert.IsFalse(grid[1, 0].IsFixed);

            Assert.AreEqual(TileKind.Channel, grid[2, 0].Kind);
            Assert.IsTrue(grid[2, 0].HasSide(Dir.W) && grid[2, 0].HasSide(Dir.E));

            Assert.AreEqual(TileKind.Channel, grid[0, 1].Kind);
            Assert.IsTrue(grid[0, 1].HasSide(Dir.E) && grid[0, 1].HasSide(Dir.S));

            Assert.AreEqual(TileKind.Hyacinth, grid[0, 2].Kind);
            Assert.IsTrue(grid[0, 2].HasSide(Dir.W) && grid[0, 2].HasSide(Dir.E));
            Assert.IsTrue(grid[0, 2].IsFixed);

            Assert.AreEqual(TileKind.Hyacinth, grid[1, 2].Kind);
            Assert.IsTrue(grid[1, 2].HasSide(Dir.N) && grid[1, 2].HasSide(Dir.S));
            Assert.IsTrue(grid[1, 2].IsFixed);

            Assert.AreEqual(TileKind.Current, grid[2, 2].Kind);
            Assert.AreEqual(Dir.E, grid[2, 2].FlowDir);
            Assert.IsTrue(grid[2, 2].HasSide(Dir.W) && grid[2, 2].HasSide(Dir.E));

            Assert.AreEqual(TileKind.Current, grid[3, 2].Kind);
            Assert.AreEqual(Dir.W, grid[3, 2].FlowDir);
            Assert.IsTrue(grid[3, 2].HasSide(Dir.E) && grid[3, 2].HasSide(Dir.W));

            Assert.AreEqual(TileKind.Current, grid[0, 3].Kind);
            Assert.AreEqual(Dir.N, grid[0, 3].FlowDir);
            Assert.IsTrue(grid[0, 3].HasSide(Dir.S) && grid[0, 3].HasSide(Dir.N));

            Assert.AreEqual(TileKind.Current, grid[1, 3].Kind);
            Assert.AreEqual(Dir.S, grid[1, 3].FlowDir);
            Assert.IsTrue(grid[1, 3].HasSide(Dir.N) && grid[1, 3].HasSide(Dir.S));

            Assert.AreEqual(TileKind.Merge, grid[3, 4].Kind);
            Assert.AreEqual(Dir.N, grid[3, 4].MergeOut);
        }

        [Test]
        public void ParseGrid_RemovedLegacyTideSymbols_ThrowArgumentException()
        {
            Assert.Throws<ArgumentException>(() => AsciiGridParser.ParseChar('s'));
            Assert.Throws<ArgumentException>(() => AsciiGridParser.ParseChar('S'));
            Assert.Throws<ArgumentException>(() => AsciiGridParser.ParseChar('b'));
            Assert.Throws<ArgumentException>(() => AsciiGridParser.ParseChar('B'));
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

        [Test]
        public void ParseGrid_Milestone2BellGateCulvertSymbols_ParsedCorrectly()
        {
            string[] rows = new[]
            {
                "-p-d-O",
                "#P#D#O",
                "#####G"
            };
            var bells = new[]
            {
                new BellDef(new Cell(1, 0), 0),
                new BellDef(new Cell(1, 1), 1)
            };
            var gates = new[]
            {
                new GateDef(new Cell(3, 0), 0, false),
                new GateDef(new Cell(3, 1), 1, true)
            };
            var culverts = new[]
            {
                new CulvertDef(new Cell(5, 0), Dir.W, 0),
                new CulvertDef(new Cell(5, 1), Dir.N, 0)
            };

            Tile[,] grid = AsciiGridParser.ParseGrid(rows, null, bells, gates, culverts, out Cell? mother);

            Assert.AreEqual(new Cell(5, 2), mother);
            Assert.AreEqual(TileKind.Bell, grid[1, 0].Kind);
            Assert.AreEqual(0, grid[1, 0].ChannelId);
            Assert.IsTrue(grid[1, 0].HasSide(Dir.W) && grid[1, 0].HasSide(Dir.E));

            Assert.AreEqual(TileKind.Bell, grid[1, 1].Kind);
            Assert.AreEqual(1, grid[1, 1].ChannelId);
            Assert.IsTrue(grid[1, 1].HasSide(Dir.N) && grid[1, 1].HasSide(Dir.S));

            Assert.AreEqual(TileKind.Gate, grid[3, 0].Kind);
            Assert.AreEqual(0, grid[3, 0].ChannelId);
            Assert.IsFalse(grid[3, 0].InitialOpen);

            Assert.AreEqual(TileKind.Gate, grid[3, 1].Kind);
            Assert.AreEqual(1, grid[3, 1].ChannelId);
            Assert.IsTrue(grid[3, 1].InitialOpen);

            Assert.AreEqual(TileKind.Culvert, grid[5, 0].Kind);
            Assert.AreEqual(0, grid[5, 0].PairId);
            Assert.AreEqual(Dir.W, grid[5, 0].OpenSide);
            Assert.AreEqual(new[] { Dir.W }, grid[5, 0].Sides);

            Assert.AreEqual(TileKind.Culvert, grid[5, 1].Kind);
            Assert.AreEqual(Dir.N, grid[5, 1].OpenSide);
            Assert.AreEqual(new[] { Dir.N }, grid[5, 1].Sides);
        }

        [Test]
        public void ParseGrid_Milestone2MissingMetadata_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() =>
                AsciiGridParser.ParseGrid(new[] { "-p-G" }, null, null, null, null, out _));
            Assert.Throws<ArgumentException>(() =>
                AsciiGridParser.ParseGrid(new[] { "-d-G" }, null, null, null, null, out _));
            Assert.Throws<ArgumentException>(() =>
                AsciiGridParser.ParseGrid(new[] { "-O-G" }, null, null, null, null, out _));
        }
    }
}
