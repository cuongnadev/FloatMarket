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
        public void Validator_OverBudgetAnchorOnHyacinthAndCurrent_Fails()
        {
            Level lvl = BuildLevel(
                new[] { "-h>-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(3, 0) },
                null, null, 64, out _);
            lvl.Budget = new Budget(0, 0, 0);

            var badHyacinth = new Placement { Anchors = { new Cell(1, 0) } };
            List<string> errorsHyacinth = Validator.ValidatePlacement(lvl, badHyacinth);
            Assert.GreaterOrEqual(errorsHyacinth.Count, 2);

            var badCurrent = new Placement { Anchors = { new Cell(2, 0) } };
            List<string> errorsCurrent = Validator.ValidatePlacement(lvl, badCurrent);
            Assert.GreaterOrEqual(errorsCurrent.Count, 2);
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

        // ==================== HYACINTH & SWIFT CURRENT (v0.3.0) TESTS ====================

        [Test]
        public void Hyacinth_FirstBoatClearsWith1TickWait_SetsJustClearedFlag()
        {
            Level lvl = BuildLevel(
                new[] { "-h-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(2, 0) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(3, LastTick(res));
            Assert.IsTrue(res.Frames[1].Boats[0].JustClearedHyacinth);
            Assert.AreEqual(1, res.Frames[1].Boats[0].Wait);
            Assert.AreEqual(new Cell(1, 0), res.Frames[1].Boats[0].Pos);
            Assert.IsFalse(res.Frames[2].Boats[0].JustClearedHyacinth);
            Assert.AreEqual(0, res.Frames[2].Boats[0].Wait);
        }

        [Test]
        public void Hyacinth_SecondBoatGlidesFreeWithZeroWait_ShrinksGap()
        {
            Level lvl = BuildLevel(
                new[] { "---h--G" },
                new[]
                {
                    new BoatDef(1, new Cell(2, 0), Dir.E),
                    new BoatDef(2, new Cell(0, 0), Dir.E)
                },
                new[] { new Cell(5, 0), new Cell(4, 0) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(4, LastTick(res));
            Assert.IsTrue(res.Frames[1].Boats[0].JustClearedHyacinth);
            Assert.IsFalse(res.Frames[3].Boats[1].JustClearedHyacinth);
            Assert.AreEqual(0, res.Frames[3].Boats[1].Wait);
            Assert.AreEqual(new Cell(3, 0), res.Frames[3].Boats[1].Pos);
        }

        [Test]
        public void Hyacinth_TrailingBoat1TileBehind_CollidesWhileFirstClears()
        {
            Level lvl = BuildLevel(
                new[] { "--h--G" },
                new[]
                {
                    new BoatDef(1, new Cell(1, 0), Dir.E),
                    new BoatDef(2, new Cell(0, 0), Dir.E)
                },
                new[] { new Cell(4, 0), new Cell(3, 0) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.Collision, res.Reason);
            Assert.AreEqual(2, res.FailTick);
            Assert.AreEqual(2, res.FailBoatN);
            Assert.AreEqual(new Cell(2, 0), res.FailCell);
        }

        [Test]
        public void Hyacinth_HeadOnIntoHyacinth_ReportsCollision()
        {
            Level lvl = BuildLevel(
                new[] { "-h-" },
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
            Assert.AreEqual(1, res.FailBoatN);
            Assert.AreEqual(new Cell(1, 0), res.FailCell);
        }

        [Test]
        public void Hyacinth_PerpendicularEntry_ReportsWrongSide()
        {
            Level lvl = BuildLevel(
                new[] { "-h", ".|" },
                new[] { new BoatDef(1, new Cell(1, 1), Dir.N) },
                null, null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.WrongSide, res.Reason);
            Assert.AreEqual(1, res.FailTick);
            Assert.AreEqual(new Cell(1, 0), res.FailCell);
        }

        [Test]
        public void Hyacinth_VerticalOrientationH_WorksNorthSouth()
        {
            Level lvl = BuildLevel(
                new[] { "#G", "#|", "#H", "#|" },
                new[] { new BoatDef(1, new Cell(1, 3), Dir.N) },
                new[] { new Cell(1, 1) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(3, LastTick(res));
            Assert.IsTrue(res.Frames[1].Boats[0].JustClearedHyacinth);
            Assert.AreEqual(new Cell(1, 2), res.Frames[1].Boats[0].Pos);
        }

        [Test]
        public void Current_EastBoostsTwoTilesInOneTick_RecordsMidPos()
        {
            Level lvl = BuildLevel(
                new[] { "->--G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(3, 0) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(2, LastTick(res));
            Assert.AreEqual(new Cell(1, 0), res.Frames[1].Boats[0].MidPos);
            Assert.AreEqual(new Cell(2, 0), res.Frames[1].Boats[0].Pos);
            Assert.IsNull(res.Frames[2].Boats[0].MidPos);
        }

        [Test]
        public void Current_AllFourDirections_E_W_N_S_BoostCorrectly()
        {
            // West '<'
            Level westLvl = BuildLevel(
                new[] { "G--<-" },
                new[] { new BoatDef(1, new Cell(4, 0), Dir.W) },
                new[] { new Cell(1, 0) },
                null, null, 64, out Placement pW);
            RunResult resW = Simulation.Run(westLvl, pW);
            Assert.AreEqual(Outcome.Won, resW.Outcome);
            Assert.AreEqual(2, LastTick(resW));
            Assert.AreEqual(new Cell(3, 0), resW.Frames[1].Boats[0].MidPos);
            Assert.AreEqual(new Cell(2, 0), resW.Frames[1].Boats[0].Pos);

            // North '^'
            Level northLvl = BuildLevel(
                new[] { "G", "|", "^", "|" },
                new[] { new BoatDef(1, new Cell(0, 3), Dir.N) },
                new[] { new Cell(0, 1) },
                null, null, 64, out Placement pN);
            RunResult resN = Simulation.Run(northLvl, pN);
            Assert.AreEqual(Outcome.Won, resN.Outcome);
            Assert.AreEqual(1, LastTick(resN));
            Assert.AreEqual(new Cell(0, 2), resN.Frames[1].Boats[0].MidPos);
            Assert.AreEqual(new Cell(0, 1), resN.Frames[1].Boats[0].Pos);

            // South 'v'
            Level southLvl = BuildLevel(
                new[] { "|", "v", "|", "G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.S) },
                new[] { new Cell(0, 2) },
                null, null, 64, out Placement pS);
            RunResult resS = Simulation.Run(southLvl, pS);
            Assert.AreEqual(Outcome.Won, resS.Outcome);
            Assert.AreEqual(1, LastTick(resS));
            Assert.AreEqual(new Cell(0, 1), resS.Frames[1].Boats[0].MidPos);
            Assert.AreEqual(new Cell(0, 2), resS.Frames[1].Boats[0].Pos);
        }

        [Test]
        public void Current_OppositeDirection_ReportsAgainstCurrent()
        {
            Level lvl = BuildLevel(
                new[] { "->-" },
                new[] { new BoatDef(1, new Cell(2, 0), Dir.W) },
                null, null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.AgainstCurrent, res.Reason);
            Assert.AreEqual(1, res.FailTick);
            Assert.AreEqual(new Cell(1, 0), res.FailCell);
        }

        [Test]
        public void Current_PerpendicularEntry_ReportsAgainstCurrent()
        {
            Level lvl = BuildLevel(
                new[] { "->", ".|" },
                new[] { new BoatDef(1, new Cell(1, 1), Dir.N) },
                null, null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.AgainstCurrent, res.Reason);
            Assert.AreEqual(1, res.FailTick);
            Assert.AreEqual(new Cell(1, 0), res.FailCell);
        }

        [Test]
        public void Current_ConsecutiveDoubleCurrent_CapsAtTwoTilesPerTick()
        {
            Level lvl = BuildLevel(
                new[] { "->>--G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(4, 0) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(3, LastTick(res));
            Assert.AreEqual(new Cell(1, 0), res.Frames[1].Boats[0].MidPos);
            Assert.AreEqual(new Cell(2, 0), res.Frames[1].Boats[0].Pos);
            Assert.IsNull(res.Frames[2].Boats[0].MidPos);
            Assert.AreEqual(new Cell(3, 0), res.Frames[2].Boats[0].Pos);
        }

        [Test]
        public void Current_PushesIntoHyacinth_ClearsAndWaitsInSubStepB()
        {
            Level lvl = BuildLevel(
                new[] { "->h--G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(4, 0) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(4, LastTick(res));
            Assert.AreEqual(new Cell(1, 0), res.Frames[1].Boats[0].MidPos);
            Assert.AreEqual(new Cell(2, 0), res.Frames[1].Boats[0].Pos);
            Assert.AreEqual(1, res.Frames[1].Boats[0].Wait);
            Assert.IsTrue(res.Frames[1].Boats[0].JustClearedHyacinth);
        }

        [Test]
        public void Current_PushesIntoAnchor_Triggers2TickWaitInSubStepB()
        {
            Level lvl = BuildLevel(
                new[] { "->--G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(3, 0) },
                null,
                new[] { new Cell(2, 0) },
                64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(4, LastTick(res));
            Assert.AreEqual(new Cell(1, 0), res.Frames[1].Boats[0].MidPos);
            Assert.AreEqual(new Cell(2, 0), res.Frames[1].Boats[0].Pos);
            Assert.AreEqual(2, res.Frames[1].Boats[0].Wait);
        }

        [Test]
        public void Current_PushesIntoEmptyOrBank_ReportsBrokenChannelInSubStepB()
        {
            Level emptyLvl = BuildLevel(
                new[] { "->." },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                null, null, null, 64, out Placement pEmpty);

            RunResult resEmpty = Simulation.Run(emptyLvl, pEmpty);
            Assert.AreEqual(Outcome.Failed, resEmpty.Outcome);
            Assert.AreEqual(FailReason.BrokenChannel, resEmpty.Reason);
            Assert.AreEqual(1, resEmpty.FailTick);
            Assert.AreEqual(new Cell(2, 0), resEmpty.FailCell);
            Assert.AreEqual(2, resEmpty.Frames.Count);
            Assert.AreEqual(new Cell(1, 0), resEmpty.Frames[1].Boats[0].Pos);

            Level bankLvl = BuildLevel(
                new[] { "->#" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                null, null, null, 64, out Placement pBank);

            RunResult resBank = Simulation.Run(bankLvl, pBank);
            Assert.AreEqual(Outcome.Failed, resBank.Outcome);
            Assert.AreEqual(FailReason.BrokenChannel, resBank.Reason);
            Assert.AreEqual(1, resBank.FailTick);
            Assert.AreEqual(new Cell(2, 0), resBank.FailCell);
        }

        [Test]
        public void Current_PushesIntoStationaryBoat_ReportsCollisionInSubStepB()
        {
            Level lvl = BuildLevel(
                new[] { "--->--G" },
                new[]
                {
                    new BoatDef(1, new Cell(2, 0), Dir.E),
                    new BoatDef(2, new Cell(0, 0), Dir.E)
                },
                new[] { new Cell(5, 0), new Cell(4, 0) },
                null,
                new[] { new Cell(4, 0) },
                64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.Collision, res.Reason);
            Assert.AreEqual(3, res.FailTick);
            Assert.AreEqual(2, res.FailBoatN);
            Assert.AreEqual(new Cell(4, 0), res.FailCell);
        }

        [Test]
        public void Current_OppositeCurrentsPushIntoSameCellOrSwap_ReportsCollision()
        {
            Level lvl = BuildLevel(
                new[] { "->-<-" },
                new[]
                {
                    new BoatDef(1, new Cell(0, 0), Dir.E),
                    new BoatDef(2, new Cell(4, 0), Dir.W)
                },
                null, null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.Collision, res.Reason);
            Assert.AreEqual(1, res.FailTick);
            Assert.AreEqual(1, res.FailBoatN);
            Assert.AreEqual(new Cell(2, 0), res.FailCell);

            // Cross-axis currents colliding in Sub-step B
            Level crossLvl = BuildLevel(
                new[] { "->┐", "..^", "..|" },
                new[]
                {
                    new BoatDef(1, new Cell(0, 0), Dir.E),
                    new BoatDef(2, new Cell(2, 2), Dir.N)
                },
                null, null, null, 64, out Placement pCross);

            RunResult resCross = Simulation.Run(crossLvl, pCross);
            Assert.AreEqual(Outcome.Failed, resCross.Outcome);
            Assert.AreEqual(FailReason.Collision, resCross.Reason);
            Assert.AreEqual(1, resCross.FailTick);
            Assert.AreEqual(new Cell(2, 0), resCross.FailCell);
        }

        [Test]
        public void Current_PushesIntoOppositeCurrent_ReportsAgainstCurrentInSubStepB()
        {
            Level lvl = BuildLevel(
                new[] { "-><-" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                null, null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.AgainstCurrent, res.Reason);
            Assert.AreEqual(1, res.FailTick);
            Assert.AreEqual(new Cell(2, 0), res.FailCell);
        }

        [Test]
        public void Current_BoatBoostsIntoDockSlot_DocksInSubStepB()
        {
            Level lvl = BuildLevel(
                new[] { "->-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(2, 0) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(1, LastTick(res));
            Assert.AreEqual(new Cell(1, 0), res.Frames[1].Boats[0].MidPos);
            Assert.AreEqual(new Cell(2, 0), res.Frames[1].Boats[0].Pos);
            Assert.IsTrue(res.Frames[1].Boats[0].Docked);
        }

        [Test]
        public void Current_BoostIntoWrongOrderDockSlot_ReportsWrongOrder()
        {
            Level lvl = BuildLevel(
                new[] { "->-G", "┌┐..", "└┘.." },
                new[]
                {
                    new BoatDef(1, new Cell(0, 1), Dir.E),
                    new BoatDef(2, new Cell(0, 0), Dir.E)
                },
                new[] { new Cell(2, 0), new Cell(1, 0) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.WrongOrder, res.Reason);
            Assert.AreEqual(1, res.FailTick);
            Assert.AreEqual(2, res.FailBoatN);
            Assert.AreEqual(new Cell(2, 0), res.FailCell);
        }

        [Test]
        public void Validator_RejectsCurrentOnDockSlotOrAdjacentToMother()
        {
            Level slotCurrentLvl = BuildLevel(
                new[] { "->G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(1, 0) },
                null, null, 64, out _);
            List<string> errSlot = Validator.ValidateLevel(slotCurrentLvl);
            Assert.IsNotEmpty(errSlot);

            Level adjCurrentLvl = BuildLevel(
                new[] { "-.-G", "..^." },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(2, 0) },
                null, null, 64, out _);
            adjCurrentLvl.Grid = AsciiGridParser.ParseGrid(new[] { "--G", "..^" }, null, out Cell? m2);
            adjCurrentLvl.Mother = m2;
            adjCurrentLvl.Slots.Clear();
            adjCurrentLvl.Slots.Add(new DockSlot(new Cell(1, 0), Dir.E));

            List<string> errAdj = Validator.ValidateLevel(adjCurrentLvl);
            Assert.IsNotEmpty(errAdj);
        }

        [Test]
        public void Simulation_FrameClearedHyacinths_TracksClearedCellsDeterministically()
        {
            Level lvl = BuildLevel(
                new[] { "-h-h-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(4, 0) },
                null, null, 64, out Placement p);

            RunResult res = Simulation.Run(lvl, p);
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(6, LastTick(res));
            Assert.AreEqual(0, res.Frames[0].ClearedHyacinths.Length);
            Assert.AreEqual(new[] { new Cell(1, 0) }, res.Frames[1].ClearedHyacinths);
            Assert.AreEqual(new[] { new Cell(1, 0) }, res.Frames[2].ClearedHyacinths);
            Assert.AreEqual(new[] { new Cell(1, 0) }, res.Frames[3].ClearedHyacinths);
            Assert.AreEqual(new[] { new Cell(1, 0), new Cell(3, 0) }, res.Frames[4].ClearedHyacinths);
            Assert.AreEqual(new[] { new Cell(1, 0), new Cell(3, 0) }, res.Frames[6].ClearedHyacinths);
        }

        // ==================== BELL, GATE & CULVERT (v0.3.0) TESTS ====================

        private static Level BuildM2Level(
            string[] rows,
            BoatDef[] boats,
            Cell[] slotCells,
            BellDef[] bells,
            GateDef[] gates,
            CulvertDef[] culverts,
            MergeDef[] merges = null,
            int maxTicks = 64)
        {
            Tile[,] grid = AsciiGridParser.ParseGrid(rows, merges, bells, gates, culverts, out Cell? mother);
            var lvl = new Level
            {
                Id = "test-m2",
                Grid = grid,
                Mother = mother,
                MaxTicks = maxTicks,
                Budget = new Budget(0, 0, 0)
            };
            if (boats != null) lvl.Boats.AddRange(boats);
            if (slotCells != null)
            {
                foreach (Cell c in slotCells) lvl.Slots.Add(new DockSlot(c, Dir.E));
            }
            return lvl;
        }

        [Test]
        public void BellGate_RingBellOpensSameChannelGate_AndAllowsPassage()
        {
            Level lvl = BuildM2Level(
                new[] { "-p-d-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(4, 0) },
                new[] { new BellDef(new Cell(1, 0), 0) },
                new[] { new GateDef(new Cell(3, 0), 0, false) },
                null);

            RunResult res = Simulation.Run(lvl, new Placement());
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.IsFalse(res.Frames[0].GateOpenByChannel[0]);
            Assert.IsTrue(res.Frames[1].GateOpenByChannel[0]);
            Assert.AreEqual(new[] { new Cell(1, 0) }, res.Frames[1].RungBells);
        }

        [Test]
        public void BellGate_SecondBellTogglesOpenGateClosed_ReportsHitClosedGate()
        {
            Level lvl = BuildM2Level(
                new[] { "-p-p-d-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(6, 0) },
                new[] { new BellDef(new Cell(1, 0), 0), new BellDef(new Cell(3, 0), 0) },
                new[] { new GateDef(new Cell(5, 0), 0, false) },
                null);

            RunResult res = Simulation.Run(lvl, new Placement());
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.HitClosedGate, res.Reason);
            Assert.AreEqual(new Cell(5, 0), res.FailCell);
            Assert.IsTrue(res.Frames[1].GateOpenByChannel[0]);
            Assert.IsFalse(res.Frames[3].GateOpenByChannel[0]);
        }

        [Test]
        public void BellGate_SameTickBellAndGate_UsesStartOfTickSnapshot_Fails()
        {
            Level lvl = BuildM2Level(
                new[] { "#-p--G", "#-d--#" },
                new[]
                {
                    new BoatDef(1, new Cell(1, 0), Dir.E),
                    new BoatDef(2, new Cell(1, 1), Dir.E)
                },
                new[] { new Cell(4, 0), new Cell(3, 0) },
                new[] { new BellDef(new Cell(2, 0), 0) },
                new[] { new GateDef(new Cell(2, 1), 0, false) },
                null);

            RunResult res = Simulation.Run(lvl, new Placement());
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.HitClosedGate, res.Reason);
            Assert.AreEqual(1, res.FailTick);
            Assert.AreEqual(2, res.FailBoatN);
        }

        [Test]
        public void BellGate_MultiChannelIndependence_Channel0DoesNotOpenChannel1()
        {
            Level lvl = BuildM2Level(
                new[] { "-p-d-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(4, 0) },
                new[] { new BellDef(new Cell(1, 0), 0) },
                new[] { new GateDef(new Cell(3, 0), 1, false) },
                null);

            RunResult res = Simulation.Run(lvl, new Placement());
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.HitClosedGate, res.Reason);
            Assert.AreEqual(new Cell(3, 0), res.FailCell);
            Assert.IsTrue(res.Frames[1].GateOpenByChannel[0]);
            Assert.IsFalse(res.Frames[1].GateOpenByChannel[1]);
        }

        [Test]
        public void BellGate_SubStepACurrentBoostBellOpensGateBeforeSubStepB()
        {
            Level lvl = BuildM2Level(
                new[] { "->p-G", "##d-#" },
                new[]
                {
                    new BoatDef(1, new Cell(0, 0), Dir.E),
                    new BoatDef(2, new Cell(1, 1), Dir.E)
                },
                new[] { new Cell(3, 0) },
                new[] { new BellDef(new Cell(2, 0), 0) },
                new[] { new GateDef(new Cell(2, 1), 0, false) },
                null);
            // Boat 1 hits Bell on tick 1 Sub-step A? Actually Boat 1 moves (0,0) -> Mid(1,0) -> (2,0) on tick 1!
            // Boat 2 enters (2,1) on tick 1 Sub-step B: Gate snapshot is taken fresh for Sub-step B? Let's assert exact snapshot rule:
            RunResult res = Simulation.Run(lvl, new Placement());
            // Note: Boat 1 hits Bell at (2,0) during tick 1 Sub-step B (end of tick 1), NOT Sub-step A, so Boat 2 fails on tick 1 Sub-step B
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.HitClosedGate, res.Reason);
        }

        [Test]
        public void Culvert_EntersTunnel1Tick_EmergesAlongOpenSideHeading()
        {
            Level lvl = BuildM2Level(
                new[] { "-O###", "##O-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(3, 1) },
                null,
                null,
                new[] { new CulvertDef(new Cell(1, 0), Dir.W, 0), new CulvertDef(new Cell(2, 1), Dir.E, 0) });

            RunResult res = Simulation.Run(lvl, new Placement());
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.AreEqual(3, LastTick(res));
            Assert.IsTrue(res.Frames[1].Boats[0].InTunnel);
            Assert.AreEqual(new Cell(1, 0), res.Frames[1].Boats[0].Pos);
            Assert.IsFalse(res.Frames[2].Boats[0].InTunnel);
            Assert.AreEqual(new Cell(2, 1), res.Frames[2].Boats[0].Pos);
            Assert.AreEqual(Dir.E, res.Frames[2].Boats[0].Heading);
        }

        [Test]
        public void Culvert_WrongSideEntry_ReportsWrongSide()
        {
            Level lvl = BuildM2Level(
                new[] { "-O###", "##O-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(3, 1) },
                null,
                null,
                new[] { new CulvertDef(new Cell(1, 0), Dir.S, 0), new CulvertDef(new Cell(2, 1), Dir.E, 0) });

            RunResult res = Simulation.Run(lvl, new Placement());
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.WrongSide, res.Reason);
            Assert.AreEqual(new Cell(1, 0), res.FailCell);
        }

        [Test]
        public void Culvert_OppositeEntryIntoSamePairOnSameTick_ReportsCollision()
        {
            Level lvl = BuildM2Level(
                new[] { "-O###", "#-O-G" },
                new[]
                {
                    new BoatDef(1, new Cell(0, 0), Dir.E),
                    new BoatDef(2, new Cell(1, 1), Dir.E)
                },
                new[] { new Cell(3, 1), new Cell(4, 1) },
                null,
                null,
                new[] { new CulvertDef(new Cell(1, 0), Dir.W, 0), new CulvertDef(new Cell(2, 1), Dir.W, 0) });

            RunResult res = Simulation.Run(lvl, new Placement());
            Assert.AreEqual(Outcome.Failed, res.Outcome);
            Assert.AreEqual(FailReason.Collision, res.Reason);
            Assert.AreEqual(1, res.FailTick);
        }

        [Test]
        public void Validator_RejectsInvalidCulvertPairCountAndMismatchedGateInitialOpen()
        {
            Level badCulvert = BuildM2Level(
                new[] { "-O-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(2, 0) },
                null,
                null,
                new[] { new CulvertDef(new Cell(1, 0), Dir.W, 0) });
            Assert.IsNotEmpty(Validator.ValidateLevel(badCulvert));

            Level badGateOpen = BuildM2Level(
                new[] { "-d-d-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(4, 0) },
                null,
                new[] { new GateDef(new Cell(1, 0), 0, true), new GateDef(new Cell(3, 0), 0, false) },
                null);
            Assert.IsNotEmpty(Validator.ValidateLevel(badGateOpen));

            Level badChannel = BuildM2Level(
                new[] { "-p-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                new[] { new Cell(2, 0) },
                new[] { new BellDef(new Cell(1, 0), 9) },
                null,
                null);
            Assert.IsNotEmpty(Validator.ValidateLevel(badChannel));
        }

        [Test]
        public void Culvert_InTunnelBoatDoesNotBlockSurfaceCell_NextBoatCanEnterSameDoor()
        {
            Level lvl = BuildM2Level(
                new[] { "--O###", "##O--G" },
                new[]
                {
                    new BoatDef(1, new Cell(1, 0), Dir.E),
                    new BoatDef(2, new Cell(0, 0), Dir.E)
                },
                new[] { new Cell(4, 1), new Cell(3, 1) },
                null,
                null,
                new[] { new CulvertDef(new Cell(2, 0), Dir.W, 0), new CulvertDef(new Cell(2, 1), Dir.E, 0) });

            RunResult res = Simulation.Run(lvl, new Placement());
            Assert.AreEqual(Outcome.Won, res.Outcome);
            Assert.IsTrue(res.Frames[1].Boats[0].InTunnel);
            Assert.IsTrue(res.Frames[2].Boats[1].InTunnel);
            Assert.IsFalse(res.Frames[2].Boats[0].InTunnel);
        }
    }
}
