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

            // Vẽ 4 ô liên tiếp rồi kéo ngược luôn 3 ô trong cùng 1 nét (lỗi cũ kẹt ở bước 2)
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

            // Chạm lại đầu mút (3,1) sau khi đã nhấc tay -> kéo lùi 2 ô rồi bẻ xuống (2,2) trong cùng nét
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

            // Vẽ nhánh cụt tới (3,1) (chưa chạm tới bến cố định (5,1))
            DragPath(engine, new Cell(0, 1), new Cell(1, 1), new Cell(2, 1), new Cell(3, 1));
            Assert.AreEqual(3, engine.TotalUsed);

            // Đặt tay tại (2,1) ở giữa nhánh cụt và bẻ xuống (2,2) -> (2,1) thành cua W-S, gọt sạch ô thừa (3,1)
            engine.BeginStroke(new Cell(2, 1), isErase: false);
            PathEditDiff turn = engine.StepPlace(new Cell(2, 1), new Cell(2, 2));
            engine.EndStroke();

            Assert.IsTrue(turn.Moved);
            Assert.IsTrue(engine.TryGetPlacedPiece(new Cell(2, 1), out PlacedPiece p21));
            Assert.AreEqual(2, p21.Sides.Length, "Màn 1 ghe không được đẻ Ngã 3 nhầm.");
            Assert.IsFalse(engine.TryGetPlacedPiece(new Cell(3, 1), out _), "Đuôi thừa (3,1) phải được gọt tự động.");
        }

        [Test]
        public void BuildWalkableSteps_DodgesBankIslandAndPerpendicularBridge()
        {
            // Đường nước vòng phía trên quanh đảo cát '#' ở (3,2) và cầu dọc 'B' ở (4,2)
            Level lvl = BuildSimpleLevel(
                new[]
                {
                    "#.....#",
                    "#....-G",
                    "-..#B.#",
                    "#######"
                },
                new[] { new BoatDef(1, new Cell(0, 2), Dir.E) });

            var engine = new PathBoardEngine();
            engine.ResetForLevel(lvl);

            var steps = new List<Cell>();
            bool ok = engine.BuildWalkableSteps(new Cell(1, 2), new Cell(4, 1), isErase: false, Dir.E, steps);
            Assert.IsTrue(ok);
            foreach (Cell c in steps)
            {
                Assert.AreNotEqual(TileKind.Bank, lvl.Grid[c.X, c.Y].Kind, "Không được bước lên đảo cát Bank.");
                Assert.AreNotEqual(new Cell(4, 2), c, "Không được chui ngang qua cầu dọc 'B' từ hướng W/E.");
            }
            Assert.AreEqual(new Cell(4, 1), steps[steps.Count - 1]);
        }

        [Test]
        public void AutoSnapTip_LevelW102_BendsIntoDockChannelBeforeNorthernBank()
        {
            // Màn w1-02 style: Bank ở hàng 0 phía trên (4,1), DockSlot cố định ở (5,1)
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
            Assert.AreEqual(Outcome.Won, sim.Outcome, "Kéo tới (4,1) sát bờ cát trên phải tự uốn S-E vào bến (5,1).");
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

            // Tuyến Ghe 1 nối tới bến
            DragPath(engine, new Cell(0, 1), new Cell(1, 1), new Cell(2, 1), new Cell(3, 1));

            // Tuyến Ghe 2 kéo lên (2,1) tạo Ngã 3, rồi kéo thử lố sang (3,1) và rút lại (2,2) trong cùng nét
            engine.BeginStroke(new Cell(0, 4), isErase: false);
            Assert.IsTrue(engine.StepPlace(new Cell(0, 4), new Cell(1, 4)).Moved);
            Assert.IsTrue(engine.StepPlace(new Cell(1, 4), new Cell(2, 4)).Moved);
            Assert.IsTrue(engine.StepPlace(new Cell(2, 4), new Cell(2, 3)).Moved);
            Assert.IsTrue(engine.StepPlace(new Cell(2, 3), new Cell(2, 2)).Moved);
            Assert.IsTrue(engine.StepPlace(new Cell(2, 2), new Cell(2, 1)).Moved);

            Assert.IsTrue(engine.TryGetPlacedPiece(new Cell(2, 1), out PlacedPiece merge));
            Assert.AreEqual(3, merge.Sides.Length);
            Assert.AreEqual(Dir.E, merge.MergeOut);

            // Lố 1 ô sang (3,1) rồi kéo ngược lại (2,2) -> (3,1) của Ghe 1 vẫn phải còn nguyên và (2,1) phục hồi về 2 cạnh!
            Assert.IsTrue(engine.StepPlace(new Cell(2, 1), new Cell(3, 1)).Moved);
            Assert.IsTrue(engine.StepPlace(new Cell(3, 1), new Cell(2, 1)).IsBacktrack);
            Assert.IsTrue(engine.TryGetPlacedPiece(new Cell(3, 1), out _), "Đoạn (3,1) đã tồn tại của Ghe 1 không được bị xóa khi lướt lố rồi rút.");

            Assert.IsTrue(engine.StepPlace(new Cell(2, 1), new Cell(2, 2)).IsBacktrack);
            Assert.IsTrue(engine.TryGetPlacedPiece(new Cell(2, 1), out PlacedPiece restored21));
            Assert.AreEqual(2, restored21.Sides.Length, "Khi rút nhánh hợp lưu khỏi Ngã 3 mới tạo, (2,1) phải trở về 2 cạnh sạch sẽ.");

            // Nối lại vào (2,1) lần cuối để mô phỏng thắng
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

            // 1 lần Undo trả toàn bộ 4 ô của cả nét vẽ vừa rồi
            PathEditDiff undo1 = engine.Undo();
            Assert.IsTrue(undo1.Modified);
            Assert.AreEqual(0, engine.TotalUsed);
            Assert.AreEqual(4, undo1.RemovedPieces.Count);

            // Redo khôi phục cả 4 ô và không làm mất EntryDirs
            PathEditDiff redo1 = engine.Redo();
            Assert.IsTrue(redo1.Modified);
            Assert.AreEqual(4, engine.TotalUsed);
            Assert.AreEqual(4, redo1.AddedOrUpdatedPieces.Count);

            // Tap vào 1 mảnh 2 cạnh -> xóa nhanh ngay trong chế độ Place
            PathEditDiff tapErase = engine.TapPlace(new Cell(4, 1));
            Assert.IsTrue(tapErase.Modified);
            Assert.AreEqual(3, engine.TotalUsed);
            Assert.IsFalse(engine.TryGetPlacedPiece(new Cell(4, 1), out _));

            // Thả Neo lên mảnh thẳng (2,1), sau đó Tap xóa (2,1) -> tự thu hồi luôn Neo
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
            // Bắt đầu kéo trực tiếp từ ô trống (1,2) ngay trước mũi Ghe (0,2), kéo lên trên dù phía dưới (1,3) là nước trống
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
    }
}
