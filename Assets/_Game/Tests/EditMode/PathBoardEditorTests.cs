using System.Collections.Generic;
using GheGame.Core;
using NUnit.Framework;

namespace GheGame.Tests.EditMode
{
    [TestFixture]
    public class PathBoardEditorTests
    {
        private static Level BuildSimpleLevel(
            string[] rows,
            BoatDef[] boats,
            int straightBudget = 10,
            int curveBudget = 5,
            int anchorBudget = 0)
        {
            Tile[,] grid = AsciiGridParser.ParseGrid(rows, null, out Cell? mother);
            var lvl = new Level
            {
                Id = "test",
                Name = "Test",
                Grid = grid,
                Mother = mother,
                Budget = new Budget(straightBudget, curveBudget, anchorBudget),
                MaxTicks = 64
            };

            if (boats != null)
            {
                lvl.Boats.AddRange(boats);
            }

            if (mother.HasValue)
            {
                Cell m = mother.Value;
                int count = boats != null ? boats.Length : 1;
                for (int i = 0; i < count; i++)
                {
                    lvl.Slots.Add(new DockSlot(new Cell(m.X - 1 - i, m.Y), Dir.E));
                }
            }
            return lvl;
        }

        private static void DragPath(PathBoardEngine engine, params Cell[] cells)
        {
            Assert.GreaterOrEqual(cells.Length, 2);
            engine.BeginStroke(cells[0], isErase: false);
            Cell cur = cells[0];
            var buf = new List<Cell>();
            for (int i = 1; i < cells.Length; i++)
            {
                if (engine.BuildWalkableSteps(cur, cells[i], isErase: false, preferredHeading: null, buf))
                {
                    for (int s = 0; s < buf.Count; s++)
                    {
                        PathEditDiff diff = engine.StepPlace(cur, buf[s]);
                        if (diff.Moved) cur = buf[s];
                    }
                }
            }
            engine.EndStroke();
        }

        [Test]
        public void BacktrackPeel_ContinuousMultiCell_ErasesAllPeeledCells()
        {
            Level lvl = BuildSimpleLevel(
                new[]
                {
                    "##....#",
                    "-....-G",
                    "#.....#"
                },
                new[] { new BoatDef(1, new Cell(0, 1), Dir.E) });

            var engine = new PathBoardEngine();
            engine.ResetForLevel(lvl);

            // Draw 4 contiguous cells then drag back 3 cells in the same stroke (regression check for step-2 stall)
            engine.BeginStroke(new Cell(0, 1), isErase: false);
            Assert.IsTrue(engine.StepPlace(new Cell(0, 1), new Cell(1, 1)).Moved);
            Assert.IsTrue(engine.StepPlace(new Cell(1, 1), new Cell(2, 1)).Moved);
            Assert.IsTrue(engine.StepPlace(new Cell(2, 1), new Cell(3, 1)).Moved);
            Assert.IsTrue(engine.StepPlace(new Cell(3, 1), new Cell(4, 1)).Moved);
            Assert.AreEqual(4, engine.TotalUsed);

            PathEditDiff d1 = engine.StepPlace(new Cell(4, 1), new Cell(3, 1));
            Assert.IsTrue(d1.Moved && d1.IsBacktrack);
            Assert.AreEqual(3, engine.TotalUsed);

            PathEditDiff d2 = engine.StepPlace(new Cell(3, 1), new Cell(2, 1));
            Assert.IsTrue(d2.Moved && d2.IsBacktrack);
            Assert.AreEqual(2, engine.TotalUsed);

            PathEditDiff d3 = engine.StepPlace(new Cell(2, 1), new Cell(1, 1));
            Assert.IsTrue(d3.Moved && d3.IsBacktrack);
            Assert.AreEqual(1, engine.TotalUsed);

            PathEditDiff d4 = engine.StepPlace(new Cell(1, 1), new Cell(0, 1));
            Assert.IsTrue(d4.Moved && d4.IsBacktrack);
            Assert.AreEqual(0, engine.TotalUsed);
            engine.EndStroke();
        }

        [Test]
        public void BacktrackPeel_ResumeFromTipAfterLift_RewindsCleanlyAndRebranches()
        {
            Level lvl = BuildSimpleLevel(
                new[]
                {
                    "##....#",
                    "-....-G",
                    "#.....#"
                },
                new[] { new BoatDef(1, new Cell(0, 1), Dir.E) });

            var engine = new PathBoardEngine();
            engine.ResetForLevel(lvl);

            DragPath(engine, new Cell(0, 1), new Cell(1, 1), new Cell(2, 1), new Cell(3, 1));
            Assert.AreEqual(3, engine.TotalUsed);

            // Re-grab tip (3,1) after finger lift -> drag back 2 cells then bend down to (1,2) in the same stroke
            engine.BeginStroke(new Cell(3, 1), isErase: false);
            Assert.IsTrue(engine.StepPlace(new Cell(3, 1), new Cell(2, 1)).IsBacktrack);
            Assert.IsTrue(engine.StepPlace(new Cell(2, 1), new Cell(1, 1)).IsBacktrack);
            Assert.AreEqual(1, engine.TotalUsed);

            Assert.IsTrue(engine.StepPlace(new Cell(1, 1), new Cell(1, 2)).Moved);
            engine.EndStroke();

            Assert.IsTrue(engine.TryGetPlacedPiece(new Cell(1, 1), out PlacedPiece corner));
            Assert.AreEqual(2, corner.Sides.Length);
            Assert.IsTrue(corner.IsCurve);
            Assert.IsFalse(engine.TryGetPlacedPiece(new Cell(2, 1), out _));
            Assert.IsFalse(engine.TryGetPlacedPiece(new Cell(3, 1), out _));
        }

        [Test]
        public void MidPathReroute_SingleBoat_TrimsDeadEndTailAndNeverCreatesThreeWay()
        {
            Level lvl = BuildSimpleLevel(
                new[]
                {
                    "##....#",
                    "-....-G",
                    "#.....#"
                },
                new[] { new BoatDef(1, new Cell(0, 1), Dir.E) });

            var engine = new PathBoardEngine();
            engine.ResetForLevel(lvl);

            // Draw a dead-end branch to (3,1) (not yet touching fixed dock (5,1))
            DragPath(engine, new Cell(0, 1), new Cell(1, 1), new Cell(2, 1), new Cell(3, 1));
            Assert.AreEqual(3, engine.TotalUsed);

            // Start from mid-branch (2,1) and turn down to (2,2) -> (2,1) becomes W-S curve and trims dead-end tail (3,1)
            engine.BeginStroke(new Cell(2, 1), isErase: false);
            PathEditDiff turn = engine.StepPlace(new Cell(2, 1), new Cell(2, 2));
            engine.EndStroke();

            Assert.IsTrue(turn.Moved);
            Assert.IsTrue(engine.TryGetPlacedPiece(new Cell(2, 1), out PlacedPiece p21));
            Assert.AreEqual(2, p21.Sides.Length, "Single-boat level must not spawn an unintended 3-way merge.");
            Assert.IsFalse(engine.TryGetPlacedPiece(new Cell(3, 1), out _), "Dead-end tail (3,1) must be trimmed automatically.");
        }

        [Test]
        public void BuildWalkableSteps_DodgesBankIslandAndPerpendicularCurrentAndHyacinth()
        {
            // Detour northern waterway around Bank island '#' at (3,2), vertical Current '^' at (4,2), and vertical Hyacinth 'H' at (4,1)
            Level lvl = BuildSimpleLevel(
                new[]
                {
                    "#......#",
                    "#...H.-G",
                    "-..#^..#",
                    "########"
                },
                new[] { new BoatDef(1, new Cell(0, 2), Dir.E) });

            var engine = new PathBoardEngine();
            engine.ResetForLevel(lvl);

            var steps = new List<Cell>();
            bool ok = engine.BuildWalkableSteps(new Cell(1, 2), new Cell(5, 1), isErase: false, Dir.E, steps);
            Assert.IsTrue(ok);
            foreach (Cell c in steps)
            {
                Assert.AreNotEqual(TileKind.Bank, lvl.Grid[c.X, c.Y].Kind, "Path must not step onto Bank island.");
                Assert.AreNotEqual(new Cell(4, 2), c, "Path must not cross vertical current '^' sideways from W/E.");
                Assert.AreNotEqual(new Cell(4, 1), c, "Path must not cross vertical hyacinth 'H' sideways from W/E.");
            }
            Assert.AreEqual(new Cell(5, 1), steps[steps.Count - 1]);
        }

        [Test]
        public void CanPlaceAnchorAt_RejectsHyacinthAndCurrent()
        {
            Level lvl = BuildSimpleLevel(
                new[] { "-h>.-G" },
                new[] { new BoatDef(1, new Cell(0, 0), Dir.E) },
                straightBudget: 2,
                curveBudget: 0,
                anchorBudget: 2);

            var engine = new PathBoardEngine();
            engine.ResetForLevel(lvl);

            Assert.IsFalse(engine.CanPlaceAnchorAt(new Cell(1, 0)), "Anchor cannot be placed on Hyacinth.");
            Assert.IsFalse(engine.CanPlaceAnchorAt(new Cell(2, 0)), "Anchor cannot be placed on Current.");

            engine.BeginStroke(new Cell(2, 0), isErase: false);
            Assert.IsTrue(engine.StepPlace(new Cell(2, 0), new Cell(3, 0)).Moved);
            engine.EndStroke();

            Assert.IsTrue(engine.CanPlaceAnchorAt(new Cell(3, 0)), "Anchor can be placed on straight player channel.");
            Assert.IsTrue(engine.SetMode(EditToolMode.Anchor));
            Assert.IsFalse(engine.ToggleAnchorAt(new Cell(1, 0)).AnchorDropped);
            Assert.IsFalse(engine.ToggleAnchorAt(new Cell(2, 0)).AnchorDropped);
            Assert.IsTrue(engine.ToggleAnchorAt(new Cell(3, 0)).AnchorDropped);
        }

        [Test]
        public void AutoSnapTip_LevelW102_BendsIntoDockChannelBeforeNorthernBank()
        {
            // Level w1-02 style: Bank along row 0 above (4,1), fixed DockSlot at (5,1)
            Level lvl = BuildSimpleLevel(
                new[]
                {
                    "##....#",
                    "##...-G",
                    "#..#...",
                    "...#...",
                    "-.....#",
                    "##...##"
                },
                new[] { new BoatDef(1, new Cell(0, 4), Dir.E) });

            var engine = new PathBoardEngine();
            engine.ResetForLevel(lvl);

            DragPath(
                engine,
                new Cell(0, 4),
                new Cell(1, 4),
                new Cell(2, 4),
                new Cell(3, 4),
                new Cell(4, 4),
                new Cell(4, 3),
                new Cell(4, 2),
                new Cell(4, 1));

            RunResult sim = Simulation.Run(lvl, engine.BuildPlacement());
            Assert.AreEqual(Outcome.Won, sim.Outcome, "Dragging to (4,1) against the top Bank must auto-curve S-E into dock (5,1).");
        }

        [Test]
        public void MultiBoatMerge_CreateMergeTowardsMother_AndPeelRestoresTwoWay()
        {
            Level lvl = BuildSimpleLevel(
                new[]
                {
                    "##....#",
                    "-...--G",
                    "#.....#",
                    "#.....#",
                    "-....##",
                    "##...##"
                },
                new[]
                {
                    new BoatDef(1, new Cell(0, 1), Dir.E),
                    new BoatDef(2, new Cell(0, 4), Dir.E)
                });

            var engine = new PathBoardEngine();
            engine.ResetForLevel(lvl);

            // Connect Boat 1 toward dock
            DragPath(engine, new Cell(0, 1), new Cell(1, 1), new Cell(2, 1), new Cell(3, 1));

            // Drag Boat 2 up into (2,1) creating a 3-way merge, overshoot to (3,1), then peel back to (2,2) in one stroke
            engine.BeginStroke(new Cell(0, 4), isErase: false);
            Assert.IsTrue(engine.StepPlace(new Cell(0, 4), new Cell(1, 4)).Moved);
            Assert.IsTrue(engine.StepPlace(new Cell(1, 4), new Cell(2, 4)).Moved);
            Assert.IsTrue(engine.StepPlace(new Cell(2, 4), new Cell(2, 3)).Moved);
            Assert.IsTrue(engine.StepPlace(new Cell(2, 3), new Cell(2, 2)).Moved);
            Assert.IsTrue(engine.StepPlace(new Cell(2, 2), new Cell(2, 1)).Moved);

            Assert.IsTrue(engine.TryGetPlacedPiece(new Cell(2, 1), out PlacedPiece merge));
            Assert.AreEqual(3, merge.Sides.Length);
            Assert.AreEqual(Dir.E, merge.MergeOut);

            // Overshoot 1 cell onto (3,1) and drag back to (2,2) -> Boat 1's (3,1) must stay intact and (2,1) collapses to 2-way!
            Assert.IsTrue(engine.StepPlace(new Cell(2, 1), new Cell(3, 1)).Moved);
            Assert.IsTrue(engine.StepPlace(new Cell(3, 1), new Cell(2, 1)).IsBacktrack);
            Assert.IsTrue(engine.TryGetPlacedPiece(new Cell(3, 1), out _), "Existing segment (3,1) on Boat 1 must survive overshoot & backtrack.");

            Assert.IsTrue(engine.StepPlace(new Cell(2, 1), new Cell(2, 2)).IsBacktrack);
            Assert.IsTrue(engine.TryGetPlacedPiece(new Cell(2, 1), out PlacedPiece restored21));
            Assert.AreEqual(2, restored21.Sides.Length, "Backtracking a newly merged feeder out of (2,1) must restore a clean 2-way tile.");

            // Reconnect into (2,1) and confirm win
            Assert.IsTrue(engine.StepPlace(new Cell(2, 2), new Cell(2, 1)).Moved);
            engine.EndStroke();

            RunResult sim = Simulation.Run(lvl, engine.BuildPlacement());
            Assert.AreEqual(Outcome.Won, sim.Outcome);
        }

        [Test]
        public void PerStrokeUndoRedo_UndoesEntireSwipeAndRestoresAnchors()
        {
            Level lvl = BuildSimpleLevel(
                new[]
                {
                    "##....#",
                    "-....-G",
                    "#.....#"
                },
                new[] { new BoatDef(1, new Cell(0, 1), Dir.E) },
                straightBudget: 6,
                curveBudget: 2,
                anchorBudget: 1);

            var engine = new PathBoardEngine();
            engine.ResetForLevel(lvl);

            DragPath(engine, new Cell(0, 1), new Cell(1, 1), new Cell(2, 1), new Cell(3, 1), new Cell(4, 1));
            Assert.AreEqual(4, engine.TotalUsed);
            Assert.IsTrue(engine.CanUndo);

            // Single Undo reverts all 4 cells of the last stroke
            PathEditDiff undo1 = engine.Undo();
            Assert.IsTrue(undo1.Modified);
            Assert.AreEqual(0, engine.TotalUsed);
            Assert.AreEqual(4, undo1.RemovedPieces.Count);

            // Redo restores all 4 cells along with EntryDirs
            PathEditDiff redo1 = engine.Redo();
            Assert.IsTrue(redo1.Modified);
            Assert.AreEqual(4, engine.TotalUsed);
            Assert.AreEqual(4, redo1.AddedOrUpdatedPieces.Count);

            // Tap a 2-way piece -> quick erase while staying in Place mode
            PathEditDiff tapErase = engine.TapPlace(new Cell(4, 1));
            Assert.IsTrue(tapErase.Modified);
            Assert.AreEqual(3, engine.TotalUsed);
            Assert.IsFalse(engine.TryGetPlacedPiece(new Cell(4, 1), out _));

            // Drop Anchor on straight tile (2,1), then tap-erase (2,1) -> automatically refunds Anchor too
            PathEditDiff dropAnchor = engine.ToggleAnchorAt(new Cell(2, 1));
            Assert.IsTrue(dropAnchor.AnchorDropped);
            Assert.AreEqual(1, engine.AnchorsUsed);

            PathEditDiff erasePieceWithAnchor = engine.TapPlace(new Cell(2, 1));
            Assert.IsTrue(erasePieceWithAnchor.AnchorRemoved);
            Assert.AreEqual(0, engine.AnchorsUsed);
            Assert.AreEqual(2, engine.TotalUsed);
        }

        [Test]
        public void FreshStartNextToBoat_DragPerpendicular_ConnectsOutOfBoatBow()
        {
            // Begin dragging directly from empty cell (1,2) in front of boat bow (0,2), going North even though (1,3) below is empty water
            Level lvl = BuildSimpleLevel(
                new[]
                {
                    "##....#",
                    "##...-G",
                    "-......",
                    "#......"
                },
                new[] { new BoatDef(1, new Cell(0, 2), Dir.E) });

            var engine = new PathBoardEngine();
            engine.ResetForLevel(lvl);

            DragPath(engine, new Cell(1, 2), new Cell(1, 1), new Cell(2, 1), new Cell(3, 1), new Cell(4, 1));
            RunResult sim = Simulation.Run(lvl, engine.BuildPlacement());
            Assert.AreEqual(Outcome.Won, sim.Outcome);
        }

        [Test]
        public void MultiBoatTurn_NextToOpposingCurrent_BendsCleanlyWithoutTJunction()
        {
            Level lvl = BuildSimpleLevel(
                new[]
                {
                    "##....#",
                    "-..<.-G",
                    "#.....#",
                    "-.....#"
                },
                new[]
                {
                    new BoatDef(1, new Cell(0, 1), Dir.E),
                    new BoatDef(2, new Cell(0, 3), Dir.E)
                });

            var engine = new PathBoardEngine();
            engine.ResetForLevel(lvl);

            // Drag East straight toward opposing '<' at (3,1), then turn South onto (2,2)
            DragPath(engine, new Cell(0, 1), new Cell(1, 1), new Cell(2, 1), new Cell(2, 2));

            Assert.IsTrue(engine.TryGetPlacedPiece(new Cell(2, 1), out PlacedPiece turn));
            Assert.AreEqual(2, turn.Sides.Length, "Turning next to an opposing '<' current must bend into a 2-way curve, not a 3-way T-junction.");
            Assert.IsTrue(HasDir(turn.Sides, Dir.W) && HasDir(turn.Sides, Dir.S));
        }

        [Test]
        public void MultiBoatTurn_NewlyPlacedTileNextToFixedChannel_BendsCleanlyWithoutTJunction()
        {
            Level lvl = BuildSimpleLevel(
                new[]
                {
                    "##....#",
                    "-..---G",
                    "#.....#",
                    "-.....#"
                },
                new[]
                {
                    new BoatDef(1, new Cell(0, 1), Dir.E),
                    new BoatDef(2, new Cell(0, 3), Dir.E)
                });

            var engine = new PathBoardEngine();
            engine.ResetForLevel(lvl);

            // Drag East up to (2,1) adjacent to fixed '-' at (3,1), then bend South in the same stroke
            DragPath(engine, new Cell(0, 1), new Cell(1, 1), new Cell(2, 1), new Cell(2, 2));

            Assert.IsTrue(engine.TryGetPlacedPiece(new Cell(2, 1), out PlacedPiece turn));
            Assert.AreEqual(2, turn.Sides.Length, "Turning a newly placed tile next to fixed '-' in one continuous stroke must stay a 2-way curve.");
            Assert.IsTrue(HasDir(turn.Sides, Dir.W) && HasDir(turn.Sides, Dir.S));
        }

        private static bool HasDir(Dir[] sides, Dir target)
        {
            for (int i = 0; i < sides.Length; i++)
            {
                if (sides[i] == target) return true;
            }
            return false;
        }
    }
}
