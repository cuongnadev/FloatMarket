using System;
using System.Collections.Generic;

namespace GheGame.Core
{
    /// <summary>
    /// Deterministic tick-by-tick simulation engine for Float Market.
    /// Executes an entire run and returns all captured Frames for view playback.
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

            // Per-tick temporary movement state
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

            // 1. Build effective grid by overlaying player-placed pieces onto Empty cells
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

            // Infer default dock slot direction if a slot does not explicitly specify InDir (backward compatibility)
            Dir? inferredDockInDir = null;
            if (level.Mother.HasValue && level.Slots != null && level.Slots.Count > 0)
            {
                inferredDockInDir = Validator.InferCardinalDir(level.Slots[0].Pos, level.Mother.Value);
            }

            // 2. Initialize boats at Tick 0 (sorted ascending by N for deterministic tie-breaking)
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

            // 3. Execute tick-by-tick simulation loop
            for (int nextTick = 1; nextTick <= level.MaxTicks; nextTick++)
            {
                // --- Step 1: Anchor wait state & docked boats ---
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

                // --- Step 2: Movement intent & channel connectivity check ---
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
                            // Entering from trunk side of a 3-way tile: branch along SwitchOut if configured, otherwise WrongSide
                            if (destTile.SwitchOut.HasValue)
                                b.NextHeading = destTile.SwitchOut.Value;
                            else
                                return Fail(result, FailReason.WrongSide, nextTick, b.N, b.Dest);
                        }
                        else
                        {
                            // Entering from either feeder branch -> merge out through MergeOut
                            b.NextHeading = destTile.MergeOut.Value;
                        }
                    }
                    else
                    {
                        // Standard channel / Shoal / Bridge (2-way connection)
                        if (destTile.Sides.Length != 2 || !destTile.HasSide(inSide))
                        {
                            return Fail(result, FailReason.WrongSide, nextTick, b.N, b.Dest);
                        }
                        b.NextHeading = destTile.Sides[0] == inSide ? destTile.Sides[1] : destTile.Sides[0];
                    }
                }

                // --- Step 3: Check tide obstacles at tick t+1 ---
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

                // --- Step 4: Check collisions before applying movement ---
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
                            // Hit a stationary boat (anchored or already docked)
                            if (a.Dest == other.Pos)
                            {
                                return Fail(result, FailReason.Collision, nextTick, a.N, a.Dest);
                            }
                        }
                        else
                        {
                            // Two boats targeting the same cell
                            if (a.Dest == other.Dest)
                            {
                                int minN = Math.Min(a.N, other.N);
                                return Fail(result, FailReason.Collision, nextTick, minN, a.Dest);
                            }

                            // Two boats swapping positions head-on
                            if (a.Dest == other.Pos && other.Dest == a.Pos)
                            {
                                int minN = Math.Min(a.N, other.N);
                                Cell reportCell = a.N <= other.N ? a.Dest : other.Dest;
                                return Fail(result, FailReason.Collision, nextTick, minN, reportCell);
                            }
                        }
                    }
                }

                // --- Step 5: Apply movement & trigger Anchor (onEnter) ---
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

                // --- Step 6: Dock slots & delivery order validation (s1 -> s2 -> s3) ---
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
                            // Preceding slot is not yet docked -> this boat cannot dock yet, continues next tick
                            prevAllDocked = false;
                            continue;
                        }

                        // Validate dock entry direction (v2)
                        Dir? requiredDir = slot.InDir ?? inferredDockInDir;
                        if (requiredDir.HasValue && occupant.Heading != requiredDir.Value)
                        {
                            return Fail(result, FailReason.WrongSide, nextTick, occupant.N, slot.Pos);
                        }

                        // Validate boat order matching slot index
                        if (occupant.N != requiredOrder)
                        {
                            return Fail(result, FailReason.WrongOrder, nextTick, occupant.N, slot.Pos);
                        }

                        occupant.Docked = true;
                        occupant.Wait = 0;
                    }
                }

                // Record Frame snapshot after tick t+1
                result.Frames.Add(CaptureFrame(nextTick, nextHighTide, boats));

                // --- Step 7: Check Victory condition ---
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

            // Exceeded MaxTicks without winning => Timeout at tick MaxTicks + 1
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