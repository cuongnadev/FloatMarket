using System.Collections.Generic;
using GheGame.Core;
using NUnit.Framework;

namespace GheGame.Tests.EditMode
{
    [TestFixture]
    public class SimulationTests
    {
        private static Level BuildLevel(
            string[] rows,
            BoatDef[] boats,
            Cell[] slotCells,
            MergeDef[] merges,
            Cell[] anchors,
            int maxTicks,
            out Placement placement)
        {
            Tile[,] grid = AsciiGridParser.ParseGrid(rows, merges, out Cell? mother);
            var level = new Level
            {
                Id = "test",
                Grid = grid,
                Mother = mother,
                TidePeriod = CoreConstants.DefaultTidePeriod,
                TideHigh = CoreConstants.DefaultTideHigh,
                MaxTicks = maxTicks,
                Budget = new Budget(99, 99, 99)
            };

            if (boats != null)
            {
                level.Boats.AddRange(boats);
            }

            if (slotCells != null)
            {
                for (int i = 0; i < slotCells.Length; i++)
                {
                    level.Slots.Add(new DockSlot(slotCells[i]));
                }
            }

            placement = new Placement();
            if (anchors != null)
            {
                placement.Anchors.AddRange(anchors);
            }

            return level;
        }

        private static int LastTick(RunResult res) => res.Frames[res.Frames.Count - 1].Tick;

        [Test]
        public void T01_SingleBoatWins()
        {
            Level lvl = BuildLevel(
                new[] { "---G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(2, 0), new Cell(1, 0) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(2, LastTick(res));
        }

        [Test]
        public void T02_TwoBoatsCorrectOrder()
        {
            Level lvl = BuildLevel(
                new[] { "-----G" },
                new[]
                {
                    new BoatDef(1, new Cell(1, 0), Dir.E),
                    new BoatDef(2, new Cell(0, 0), Dir.E)
                },
                new[] { new Cell(4, 0), new Cell(3, 0) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(3, LastTick(res));
        }

        [Test]
        public void T03_TwoBoatsWrongOrder()
        {
            Level lvl = BuildLevel(
                new[] { "-----G" },
                new[]
                {
                    new BoatDef(2, new Cell(1, 0), Dir.E),
                    new BoatDef(1, new Cell(0, 0), Dir.E)
                },
                new[] { new Cell(4, 0), new Cell(3, 0) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.WrongOrder, res.Reason);
            Assert.AreEqual(3, res.FailTick);
        }

        [Test]
        public void T04_HeadOnCollision()
        {
            Level lvl = BuildLevel(
                new[] { "---" },
                new[]
                {
                    new BoatDef(1, new Cell(0, 0), Dir.E),
                    new BoatDef(2, new Cell(2, 0), Dir.W)
                },
                null, null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.Collision, res.Reason);
            Assert.AreEqual(1, res.FailTick);
        }

        [Test]
        public void T05_SwapCollision()
        {
            Level lvl = BuildLevel(
                new[] { "--" },
                new[]
                {
                    new BoatDef(1, new Cell(0, 0), Dir.E),
                    new BoatDef(2, new Cell(1, 0), Dir.W)
                },
                null, null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.Collision, res.Reason);
            Assert.AreEqual(1, res.FailTick);
        }

        [Test]
        public void T06_BrokenChannel()
        {
            Level lvl = BuildLevel(
                new[] { "-." },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                null, null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.BrokenChannel, res.Reason);
            Assert.AreEqual(1, res.FailTick);
        }

        [Test]
        public void T07_WrongSide()
        {
            Level lvl = BuildLevel(
                new[] { "-|" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                null, null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.WrongSide, res.Reason);
            Assert.AreEqual(1, res.FailTick);
        }

        [Test]
        public void T08_CurveChannel()
        {
            Level lvl = BuildLevel(
                new[]
                {
                    "--┐",
                    "..|",
                    "..G"
                },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(2, 1) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(3, LastTick(res));
        }

        [Test]
        public void T09_InfiniteLoopTimeout()
        {
            Level lvl = BuildLevel(
                new[]
                {
                    "┌┐",
                    "└┘"
                },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                null, null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.Timeout, res.Reason);
            Assert.AreEqual(65, res.FailTick);
        }

        [Test]
        public void T10_AnchorSlowsBoatByTwoTicks()
        {
            Level lvl = BuildLevel(
                new[] { "----G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(3, 0) },
                null,
                new[] { new Cell(1, 0) },
                64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(5, LastTick(res));
        }

        [Test]
        public void T11_CollideWithAnchoredBoat()
        {
            Level lvl = BuildLevel(
                new[] { "-----G" },
                new[]
                {
                    new BoatDef(1, new Cell(1, 0), Dir.E),
                    new BoatDef(2, new Cell(0, 0), Dir.E)
                },
                new[] { new Cell(4, 0), new Cell(3, 0) },
                null,
                new[] { new Cell(2, 0) },
                64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.Collision, res.Reason);
            Assert.AreEqual(2, res.FailTick);
        }

        [Test]
        public void T12_ShoalTideCheck()
        {
            Level failLvl = BuildLevel(
                new[] { "--s-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(3, 0) },
                null, null, 64, out Placement p1);

            RunResult failRes = Simulation.Run(failLvl, p1);
            Assert.AreEqual(Outcome.Failed, failRes.Outcome);
            Assert.AreEqual(FailReason.RanAground, failRes.Reason);
            Assert.AreEqual(2, failRes.FailTick);

            Level winLvl = BuildLevel(
                new[] { "-s-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(2, 0) },
                null, null, 64, out Placement p2);

            RunResult winRes = Simulation.Run(winLvl, p2);
            Assert.AreEqual(Outcome.Won, winRes.Outcome);
            Assert.AreEqual(2, LastTick(winRes));
        }

        [Test]
        public void T13_BridgeTideCheck()
        {
            Level failLvl = BuildLevel(
                new[] { "-b-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(2, 0) },
                null, null, 64, out Placement p1);

            RunResult failRes = Simulation.Run(failLvl, p1);
            Assert.AreEqual(Outcome.Failed, failRes.Outcome);
            Assert.AreEqual(FailReason.HitBridge, failRes.Reason);
            Assert.AreEqual(1, failRes.FailTick);

            Level winLvl = BuildLevel(
                new[] { "--b-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(3, 0) },
                null, null, 64, out Placement p2);

            RunResult winRes = Simulation.Run(winLvl, p2);
            Assert.AreEqual(Outcome.Won, winRes.Outcome);
            Assert.AreEqual(3, LastTick(winRes));
        }

        [Test]
        public void T14_AnchorSavesBoatCrossingShoal()
        {
            Level noAnchor = BuildLevel(
                new[] { "---s-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(4, 0) },
                null, null, 64, out Placement pNo);

            RunResult failRes = Simulation.Run(noAnchor, pNo);
            Assert.AreEqual(Outcome.Failed, failRes.Outcome);
            Assert.AreEqual(FailReason.RanAground, failRes.Reason);
            Assert.AreEqual(3, failRes.FailTick);

            Level withAnchor = BuildLevel(
                new[] { "---s-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(4, 0) },
                null,
                new[] { new Cell(1, 0) },
                64, out Placement pYes);

            RunResult winRes = Simulation.Run(withAnchor, pYes);
            Assert.AreEqual(Outcome.Won, winRes.Outcome);
            Assert.AreEqual(6, LastTick(winRes));
        }

        [Test]
        public void T15_MergeCorrectOrder()
        {
            Level lvl = BuildLevel(
                new[]
                {
                    "#|###",
                    "#|###",
                    "-┴--G"
                },
                new[]
                {
                    new BoatDef(1, new Cell(0, 2), Dir.E),
                    new BoatDef(2, new Cell(1, 0), Dir.S)
                },
                new[] { new Cell(3, 2), new Cell(2, 2) },
                new[] { new MergeDef(new Cell(1, 2), Dir.E) },
                null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(3, LastTick(res));
        }

        [Test]
        public void T16_MergeWrongOrder()
        {
            Level lvl = BuildLevel(
                new[]
                {
                    "#|###",
                    "#|###",
                    "-┴--G"
                },
                new[]
                {
                    new BoatDef(2, new Cell(0, 2), Dir.E),
                    new BoatDef(1, new Cell(1, 0), Dir.S)
                },
                new[] { new Cell(3, 2), new Cell(2, 2) },
                new[] { new MergeDef(new Cell(1, 2), Dir.E) },
                null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.WrongOrder, res.Reason);
            Assert.AreEqual(3, res.FailTick);
        }

        [Test]
        public void T17_MergeSameTickCollision()
        {
            Level lvl = BuildLevel(
                new[]
                {
                    "#|###",
                    "#|###",
                    "-┴--G"
                },
                new[]
                {
                    new BoatDef(1, new Cell(0, 2), Dir.E),
                    new BoatDef(2, new Cell(1, 1), Dir.S)
                },
                new[] { new Cell(3, 2), new Cell(2, 2) },
                new[] { new MergeDef(new Cell(1, 2), Dir.E) },
                null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.Collision, res.Reason);
            Assert.AreEqual(1, res.FailTick);
        }

        [Test]
        public void T18_EnterMergeFromOutSide()
        {
            Level lvl = BuildLevel(
                new[] { "-┴-" },
                new[] { new BoatDef(1, new Cell(2, 0), Dir.W) },
                null,
                new[] { new MergeDef(new Cell(1, 0), Dir.E) },
                null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.WrongSide, res.Reason);
            Assert.AreEqual(1, res.FailTick);
        }

        [Test]
        public void T19_DockSlotDirectionValidation()
        {
            Level lvl = BuildLevel(
                new[] { "---G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                null, null, null, 64, out Placement p);

            // Intentionally configure inDir opposite to Mother Boat (W instead of E)
            lvl.Slots.Add(new DockSlot(new Cell(2, 0), Dir.W));
            lvl.Slots.Add(new DockSlot(new Cell(1, 0), Dir.W));

            List<string> validationErrors = Validator.ValidateLevel(lvl);
            Assert.IsNotEmpty(validationErrors);

            // During simulation, boat enters s1 heading E while slot requires W -> WrongSide
            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.WrongSide, res.Reason);
            Assert.AreEqual(2, res.FailTick);
        }

        [Test]
        public void T20_TwoBoatsPassSameAnchorSafely()
        {
            Level lvl = BuildLevel(
                new[] { "--------G" },
                new[]
                {
                    new BoatDef(1, new Cell(3, 0), Dir.E),
                    new BoatDef(2, new Cell(0, 0), Dir.E)
                },
                new[] { new Cell(7, 0), new Cell(6, 0) },
                null,
                new[] { new Cell(4, 0) },
                64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(8, LastTick(res));
        }

        [Test]
        public void Validator_ValidLevelWithSolution_Passes()
        {
            Level lvl = BuildLevel(
                new[] { "-..G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                null, null, null, 64, out _);

            // Update grid so cell (2,0) is a fixed '-' channel acting as the dock slot
            lvl.Grid = AsciiGridParser.ParseGrid(new[] { "-.-G" }, null, out Cell? mother);
            lvl.Mother = mother;
            lvl.Slots.Add(new DockSlot(new Cell(2, 0), Dir.E));
            lvl.Budget = new Budget(1, 0, 0);
            lvl.Solution = new Placement
            {
                Pieces = { new PlacedPiece(new Cell(1, 0), false, new[] { Dir.W, Dir.E }) }
            };

            List<string> errors = Validator.ValidateLevel(lvl);
            Assert.IsEmpty(errors);
        }

        [Test]
        public void Validator_OverBudgetAnchorOnShoal_Fails()
        {
            Level lvl = BuildLevel(
                new[] { "-s-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(2, 0) },
                null, null, 64, out _);
            lvl.Budget = new Budget(0, 0, 0);

            var badPlacement = new Placement
            {
                Anchors = { new Cell(1, 0) }
            };

            List<string> errors = Validator.ValidatePlacement(lvl, badPlacement);
            Assert.GreaterOrEqual(errors.Count, 2); // Over anchor budget + anchor placed on shoal
        }

        [Test]
        public void Validator_MergePieceAndTotalBudget_Passes()
        {
            Level lvl = BuildLevel(
                new[]
                {
                    "-..",
                    "-.G"
                },
                new[]
                {
                    new BoatDef(1, new Cell(0, 0), Dir.E),
                    new BoatDef(2, new Cell(0, 1), Dir.E)
                },
                null, null, null, 64, out _);

            lvl.Grid = AsciiGridParser.ParseGrid(new[] { "-.-", "..G" }, null, out Cell? mother);
            lvl.Mother = mother;
            // Verify combined piece budget (Straight=1, Curve=2 => total 3) using a 3-way merge piece
            lvl.Budget = new Budget(1, 2, 0);
            var placement = new Placement
            {
                Pieces =
                {
                    new PlacedPiece(new Cell(1, 0), false, new[] { Dir.W, Dir.E }),
                    new PlacedPiece(new Cell(1, 1), false, new[] { Dir.W, Dir.E, Dir.N }, Dir.E, Dir.E),
                    new PlacedPiece(new Cell(0, 1), false, new[] { Dir.W, Dir.E })
                }
            };
            // Turn (0,1) into fixed '-' channel so placement only occupies Empty cells
            lvl.Grid = AsciiGridParser.ParseGrid(new[] { "-.-", "-.G" }, null, out mother);
            lvl.Mother = mother;
            placement.Pieces.RemoveAt(2);

            List<string> errors = Validator.ValidatePlacement(lvl, placement);
            Assert.IsEmpty(errors);
        }

        [Test]
        public void Validator_OverTotalBudget_Fails()
        {
            Level lvl = BuildLevel(
                new[] { "-..G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                null, null, null, 64, out _);
            lvl.Grid = AsciiGridParser.ParseGrid(new[] { "-.-G" }, null, out Cell? mother);
            lvl.Mother = mother;
            lvl.Budget = new Budget(0, 0, 0);

            var placement = new Placement
            {
                Pieces = { new PlacedPiece(new Cell(1, 0), false, new[] { Dir.W, Dir.E }) }
            };

            List<string> errors = Validator.ValidatePlacement(lvl, placement);
            Assert.IsNotEmpty(errors);
        }
    }
}
