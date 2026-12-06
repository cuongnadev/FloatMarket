using System;
using System.Collections.Generic;

namespace GheGame.Core
{
    /// <summary>
    /// Bộ máy mô phỏng tất định (deterministic) từng tick cho Float Market.
    /// Chạy trọn vẹn một lượt và trả về toàn bộ danh sách Frame để View phát lại.
    /// </summary>
    public static class Simulation
    {
        private sealed class BoatState
        {
            public int N;
            public Cell Pos;
            public Dir Heading;
            public int Wait;
            public bool Docked;

            // Trạng thái tạm cho 1 tick
            public bool IsMoving;
            public Cell Dest;
            public Dir NextHeading;

            public BoatFrame ToFrame() => new BoatFrame(N, Pos, Heading, Wait, Docked);
        }

        public static bool IsHighTide(int tick, int period, int high)
        {
            if (period <= 0) return true;
            return (tick % period) < high;
        }

        public static RunResult Run(Level level, Placement placement)
        {
            if (level == null || level.Grid == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            var result = new RunResult();
            int width = level.Width;
            int height = level.Height;

            // 1. Tạo lưới hiệu lực bằng cách ghép các mảnh người chơi đặt lên ô Empty
            var grid = new Tile[width, height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    grid[x, y] = level.Grid[x, y].Clone();
                }
            }

            if (placement != null && placement.Pieces != null)
            {
                for (int i = 0; i < placement.Pieces.Count; i++)
                {
                    PlacedPiece p = placement.Pieces[i];
                    if (level.InBounds(p.Pos) && grid[p.Pos.X, p.Pos.Y].Kind == TileKind.Empty)
                    {
                        if (p.Sides != null && p.Sides.Length == 3 && p.MergeOut.HasValue)
                        {
                            grid[p.Pos.X, p.Pos.Y] = new Tile(TileKind.Merge, p.Sides, isFixed: false, p.MergeOut, p.SwitchOut);
                        }
                        else
                        {
                            grid[p.Pos.X, p.Pos.Y] = new Tile(TileKind.Channel, p.Sides, isFixed: false);
                        }
                    }
                }
            }

            var anchors = new HashSet<Cell>();
            if (placement != null && placement.Anchors != null)
            {
                for (int i = 0; i < placement.Anchors.Count; i++)
                {
                    anchors.Add(placement.Anchors[i]);
                }
            }

            // Suy ra hướng mặc định của bến ghép nếu slot chưa gán cứng InDir (giữ tương thích T1..T18)
            Dir? inferredDockInDir = null;
            if (level.Mother.HasValue && level.Slots != null && level.Slots.Count > 0)
            {
                inferredDockInDir = Validator.InferCardinalDir(level.Slots[0].Pos, level.Mother.Value);
            }

            // 2. Khởi tạo các ghe tại Tick 0 (sắp xếp tăng dần theo N để đảm bảo quy tắc phân xử)
            var boats = new List<BoatState>(level.Boats.Count);
            for (int i = 0; i < level.Boats.Count; i++)
            {
                BoatDef def = level.Boats[i];
                boats.Add(new BoatState
                {
                    N = def.N,
                    Pos = def.Start,
                    Heading = def.Heading,
                    Wait = 0,
                    Docked = false
                });
            }
            boats.Sort((a, b) => a.N.CompareTo(b.N));

            result.Frames.Add(CaptureFrame(0, IsHighTide(0, level.TidePeriod, level.TideHigh), boats));

            // 3. Chạy vòng lặp mô phỏng từng tick
            for (int nextTick = 1; nextTick <= level.MaxTicks; nextTick++)
            {
                // --- Bước 1: Trạng thái chờ & Ghe đã ghép ---
                for (int i = 0; i < boats.Count; i++)
                {
                    BoatState b = boats[i];
                    if (b.Docked)
                    {
                        b.IsMoving = false;
                    }
                    else if (b.Wait > 0)
                    {
                        b.Wait--;
                        b.IsMoving = false;
                    }
                    else
                    {
                        b.IsMoving = true;
                    }
                }

                // --- Bước 2: Ý định di chuyển & Kiểm tra kết nối kênh ---
                for (int i = 0; i < boats.Count; i++)
                {
                    BoatState b = boats[i];
                    if (!b.IsMoving) continue;

                    b.Dest = b.Pos + b.Heading.Delta();
                    if (!level.InBounds(b.Dest))
                    {
                        return Fail(result, FailReason.BrokenChannel, nextTick, b.N, b.Dest);
                    }

                    Tile destTile = grid[b.Dest.X, b.Dest.Y];
                    if (destTile.Kind == TileKind.Bank || destTile.Kind == TileKind.Empty || destTile.Kind == TileKind.Mother)
                    {
                        return Fail(result, FailReason.BrokenChannel, nextTick, b.N, b.Dest);
                    }

                    Dir inSide = b.Heading.Opp();
                    if (destTile.Kind == TileKind.Merge)
                    {
                        if (!destTile.MergeOut.HasValue || !destTile.HasSide(inSide))
                        {
                            return Fail(result, FailReason.WrongSide, nextTick, b.N, b.Dest);
                        }

                        if (inSide == destTile.MergeOut.Value)
                        {
                            // Đi từ đầu chung vào ngã 3: nếu có SwitchOut -> rẽ theo SwitchOut; nếu Merge cố định 1 chiều -> WrongSide
                            if (destTile.SwitchOut.HasValue)
                                b.NextHeading = destTile.SwitchOut.Value;
                            else
                                return Fail(result, FailReason.WrongSide, nextTick, b.N, b.Dest);
                        }
                        else
                        {
                            // Đi từ 1 trong 2 nhánh phụ -> hợp lưu chảy ra đầu chung MergeOut
                            b.NextHeading = destTile.MergeOut.Value;
                        }
                    }
                    else
                    {
                        // Kênh thường / Bãi nông / Gầm cầu (2 kết nối)
                        if (destTile.Sides.Length != 2 || !destTile.HasSide(inSide))
                        {
                            return Fail(result, FailReason.WrongSide, nextTick, b.N, b.Dest);
                        }
                        b.NextHeading = destTile.Sides[0] == inSide ? destTile.Sides[1] : destTile.Sides[0];
                    }
                }

                // --- Bước 3: Kiểm tra Con nước tại tick t+1 ---
                bool nextHighTide = IsHighTide(nextTick, level.TidePeriod, level.TideHigh);
                for (int i = 0; i < boats.Count; i++)
                {
                    BoatState b = boats[i];
                    if (!b.IsMoving) continue;

                    Tile destTile = grid[b.Dest.X, b.Dest.Y];
                    if (destTile.Kind == TileKind.Shoal && !nextHighTide)
                    {
                        return Fail(result, FailReason.RanAground, nextTick, b.N, b.Dest);
                    }
                    if (destTile.Kind == TileKind.Bridge && nextHighTide)
                    {
                        return Fail(result, FailReason.HitBridge, nextTick, b.N, b.Dest);
                    }
                }

                // --- Bước 4: Kiểm tra va chạm (trước khi áp dụng di chuyển) ---
                for (int i = 0; i < boats.Count; i++)
                {
                    BoatState a = boats[i];
                    if (!a.IsMoving) continue;

                    for (int j = 0; j < boats.Count; j++)
                    {
                        if (i == j) continue;
                        BoatState other = boats[j];

                        if (!other.IsMoving)
                        {
                            // Đâm vào ghe đang đứng yên (đang neo chờ hoặc đã ghép bến)
                            if (a.Dest == other.Pos)
                            {
                                return Fail(result, FailReason.Collision, nextTick, a.N, a.Dest);
                            }
                        }
                        else
                        {
                            // Hai ghe chọn cùng một ô đích
                            if (a.Dest == other.Dest)
                            {
                                int minN = Math.Min(a.N, other.N);
                                return Fail(result, FailReason.Collision, nextTick, minN, a.Dest);
                            }

                            // Hai ghe đổi chỗ trực diện cho nhau
                            if (a.Dest == other.Pos && other.Dest == a.Pos)
                            {
                                int minN = Math.Min(a.N, other.N);
                                Cell reportCell = a.N <= other.N ? a.Dest : other.Dest;
                                return Fail(result, FailReason.Collision, nextTick, minN, reportCell);
                            }
                        }
                    }
                }

                // --- Bước 5: Áp dụng di chuyển & Kích hoạt Neo (onEnter) ---
                for (int i = 0; i < boats.Count; i++)
                {
                    BoatState b = boats[i];
                    if (!b.IsMoving) continue;

                    b.Pos = b.Dest;
                    b.Heading = b.NextHeading;
                    if (anchors.Contains(b.Pos))
                    {
                        b.Wait = CoreConstants.AnchorWaitTicks;
                    }
                }

                // --- Bước 6: Ghép bến và Kiểm tra Đơn hàng (s1 -> s2 -> s3) ---
                if (level.Slots != null && level.Slots.Count > 0)
                {
                    bool prevAllDocked = true;
                    for (int sIdx = 0; sIdx < level.Slots.Count; sIdx++)
                    {
                        DockSlot slot = level.Slots[sIdx];
                        int requiredOrder = sIdx + 1;
                        BoatState occupant = FindBoatAt(boats, slot.Pos);

                        if (occupant == null)
                        {
                            prevAllDocked = false;
                            continue;
                        }

                        if (occupant.Docked)
                        {
                            continue;
                        }

                        if (!prevAllDocked)
                        {
                            // Ô trước chưa ghép -> ghe này chưa được ghép, tick sau đi tiếp
                            prevAllDocked = false;
                            continue;
                        }

                        // Kiểm tra hướng vào bến (v2)
                        Dir? requiredDir = slot.InDir ?? inferredDockInDir;
                        if (requiredDir.HasValue && occupant.Heading != requiredDir.Value)
                        {
                            return Fail(result, FailReason.WrongSide, nextTick, occupant.N, slot.Pos);
                        }

                        // Kiểm tra thứ tự đơn hàng
                        if (occupant.N != requiredOrder)
                        {
                            return Fail(result, FailReason.WrongOrder, nextTick, occupant.N, slot.Pos);
                        }

                        occupant.Docked = true;
                        occupant.Wait = 0;
                    }
                }

                // Lưu Frame sau tick t+1
                result.Frames.Add(CaptureFrame(nextTick, nextHighTide, boats));

                // --- Bước 7: Kiểm tra điều kiện Thắng ---
                bool allDocked = true;
                for (int i = 0; i < boats.Count; i++)
                {
                    if (!boats[i].Docked)
                    {
                        allDocked = false;
                        break;
                    }
                }

                if (allDocked)
                {
                    result.Outcome = Outcome.Won;
                    result.Reason = FailReason.None;
                    return result;
                }
            }

            // Vượt quá MaxTicks mà chưa thắng => Timeout tại tick MaxTicks + 1
            BoatState firstUndocked = null;
            for (int i = 0; i < boats.Count; i++)
            {
                if (!boats[i].Docked)
                {
                    firstUndocked = boats[i];
                    break;
                }
            }

            return Fail(
                result,
                FailReason.Timeout,
                level.MaxTicks + 1,
                firstUndocked != null ? firstUndocked.N : 0,
                firstUndocked != null ? firstUndocked.Pos : new Cell(0, 0));
        }

        private static BoatState FindBoatAt(List<BoatState> boats, Cell pos)
        {
            for (int i = 0; i < boats.Count; i++)
            {
                if (boats[i].Pos == pos) return boats[i];
            }
            return null;
        }

        private static Frame CaptureFrame(int tick, bool highTide, List<BoatState> boats)
        {
            var snapshots = new BoatFrame[boats.Count];
            for (int i = 0; i < boats.Count; i++)
            {
                snapshots[i] = boats[i].ToFrame();
            }
            return new Frame(tick, highTide, snapshots);
        }

        private static RunResult Fail(RunResult result, FailReason reason, int tick, int boatN, Cell cell)
        {
            result.Outcome = Outcome.Failed;
            result.Reason = reason;
            result.FailTick = tick;
            result.FailBoatN = boatN;
            result.FailCell = cell;
            return result;
        }
    }
}