using System;
using System.Collections.Generic;

namespace GheGame.Core
{
    /// <summary>
    /// Deterministic tick-by-tick simulation engine for Float Market.
    /// Executes 2-sub-step runs (Sub-step A regular movement + Sub-step B Swift Current boost)
    /// supporting Hyacinth, Current, Bell &amp; Gate (with sub-step snapshots), and Culvert tunnels.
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
            public Cell? MidPos;
            public bool JustClearedHyacinth;
            public bool InTunnel;

            // Per-sub-step temporary movement state
            public bool IsMoving;
            public Cell Dest;
            public Dir NextHeading;
            public bool NextInTunnel;
            public bool IsTunnelEmerge;

            public BoatFrame ToFrame() => new BoatFrame(N, Pos, Heading, Wait, Docked, MidPos, JustClearedHyacinth, InTunnel);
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

            var clearedHyacinths = new HashSet<Cell>();
            var clearedHyacinthList = new List<Cell>();
            var rungBells = new List<Cell>(4);

            // Initialize Bell & Gate channel states and Culvert tunnel pair map
            bool[] gateOpen = new bool[CoreConstants.MaxGateChannels];
            bool[] gateSnap = new bool[CoreConstants.MaxGateChannels];
            var culvertByPair = new Dictionary<int, List<Cell>>();
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Tile t = grid[x, y];
                    if (t.Kind == TileKind.Gate && t.ChannelId >= 0 && t.ChannelId < gateOpen.Length)
                    {
                        gateOpen[t.ChannelId] = t.InitialOpen;
                    }
                    else if (t.Kind == TileKind.Culvert)
                    {
                        if (!culvertByPair.TryGetValue(t.PairId, out List<Cell> list))
                        {
                            list = new List<Cell>(2);
                            culvertByPair[t.PairId] = list;
                        }
                        list.Add(new Cell(x, y));
                    }
                }
            }

            var culvertPartner = new Dictionary<Cell, Cell>();
            foreach (KeyValuePair<int, List<Cell>> kv in culvertByPair)
            {
                if (kv.Value.Count == 2)
                {
                    culvertPartner[kv.Value[0]] = kv.Value[1];
                    culvertPartner[kv.Value[1]] = kv.Value[0];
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
                    Docked = false,
                    InTunnel = false
                });
            }
            boats.Sort((a, b) => a.N.CompareTo(b.N));

            bool[] movedInSubA = new bool[boats.Count];
            Dir[] subAHeadings = new Dir[boats.Count];
            bool[] subAInTunnel = new bool[boats.Count];
            result.Frames.Add(CaptureFrame(0, boats, clearedHyacinthList, gateOpen, rungBells));

            // 3. Execute tick-by-tick simulation loop
            for (int nextTick = 1; nextTick <= level.MaxTicks; nextTick++)
            {
                rungBells.Clear();

                for (int i = 0; i < boats.Count; i++)
                {
                    BoatState b = boats[i];
                    b.MidPos = null;
                    b.JustClearedHyacinth = false;
                    b.NextInTunnel = false;
                    b.IsTunnelEmerge = false;

                    if (b.Docked)
                    {
                        b.IsMoving = false;
                    }
                    else if (b.InTunnel)
                    {
                        b.IsMoving = true;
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

                // --- Sub-step A: Snapshot gates, validate movement/Current/Gate/Culvert, collisions ---
                Array.Copy(gateOpen, gateSnap, gateOpen.Length);
                if (!TryValidateSubStepMoves(level, grid, boats, gateSnap, culvertPartner, out FailReason reasonA, out int failBoatA, out Cell failCellA))
                {
                    return Fail(result, reasonA, nextTick, failBoatA, failCellA);
                }

                if (!TryValidateSubStepCollisions(boats, culvertPartner, out failBoatA, out failCellA))
                {
                    return Fail(result, FailReason.Collision, nextTick, failBoatA, failCellA);
                }

                for (int i = 0; i < boats.Count; i++)
                {
                    movedInSubA[i] = boats[i].IsMoving;
                }

                ApplySubStepMovementAndOnEnter(grid, boats, anchors, clearedHyacinths, clearedHyacinthList, gateOpen, rungBells);

                if (!TryProcessDocking(level, boats, inferredDockInDir, out reasonA, out failBoatA, out failCellA))
                {
                    return Fail(result, reasonA, nextTick, failBoatA, failCellA);
                }

                // --- Sub-step B: Boats that moved onto a Swift Current slide +1 tile (hard cap 2 tiles/tick) ---
                bool anyCurrentBoost = false;
                for (int i = 0; i < boats.Count; i++)
                {
                    BoatState b = boats[i];
                    bool boost = CoreConstants.CurrentMaxExtraSteps > 0
                        && movedInSubA[i]
                        && !b.Docked
                        && !b.InTunnel
                        && b.Wait == 0
                        && grid[b.Pos.X, b.Pos.Y].Kind == TileKind.Current;

                    b.IsMoving = boost;
                    b.NextInTunnel = false;
                    b.IsTunnelEmerge = false;
                    if (boost)
                    {
                        b.MidPos = b.Pos;
                        subAHeadings[i] = b.Heading;
                        subAInTunnel[i] = b.InTunnel;
                        anyCurrentBoost = true;
                    }
                }

                if (anyCurrentBoost)
                {
                    Array.Copy(gateOpen, gateSnap, gateOpen.Length);
                    if (!TryValidateSubStepMoves(level, grid, boats, gateSnap, culvertPartner, out FailReason reasonB, out int failBoatB, out Cell failCellB))
                    {
                        ClearMidPositions(boats);
                        result.Frames.Add(CaptureFrame(nextTick, boats, clearedHyacinthList, gateOpen, rungBells));
                        return Fail(result, reasonB, nextTick, failBoatB, failCellB);
                    }

                    if (!TryValidateSubStepCollisions(boats, culvertPartner, out failBoatB, out failCellB))
                    {
                        ClearMidPositions(boats);
                        result.Frames.Add(CaptureFrame(nextTick, boats, clearedHyacinthList, gateOpen, rungBells));
                        return Fail(result, FailReason.Collision, nextTick, failBoatB, failCellB);
                    }

                    ApplySubStepMovementAndOnEnter(grid, boats, anchors, clearedHyacinths, clearedHyacinthList, gateOpen, rungBells);

                    if (!TryProcessDocking(level, boats, inferredDockInDir, out reasonB, out failBoatB, out failCellB))
                    {
                        for (int i = 0; i < boats.Count; i++)
                        {
                            if (boats[i].IsMoving && boats[i].MidPos.HasValue)
                            {
                                boats[i].Pos = boats[i].MidPos.Value;
                                boats[i].Heading = subAHeadings[i];
                                boats[i].InTunnel = subAInTunnel[i];
                                boats[i].MidPos = null;
                            }
                        }
                        result.Frames.Add(CaptureFrame(nextTick, boats, clearedHyacinthList, gateOpen, rungBells));
                        return Fail(result, reasonB, nextTick, failBoatB, failCellB);
                    }
                }

                // Record Frame snapshot after tick t+1
                result.Frames.Add(CaptureFrame(nextTick, boats, clearedHyacinthList, gateOpen, rungBells));

                // --- Check Victory condition ---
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

        private static bool TryValidateSubStepMoves(
            Level level,
            Tile[,] grid,
            List<BoatState> boats,
            bool[] gateSnap,
            Dictionary<Cell, Cell> culvertPartner,
            out FailReason reason,
            out int failBoatN,
            out Cell failCell)
        {
            for (int i = 0; i < boats.Count; i++)
            {
                BoatState b = boats[i];
                if (!b.IsMoving) continue;

                b.NextInTunnel = false;
                b.IsTunnelEmerge = false;

                if (b.InTunnel)
                {
                    if (!culvertPartner.TryGetValue(b.Pos, out Cell exitDoor) || !grid[exitDoor.X, exitDoor.Y].OpenSide.HasValue)
                    {
                        reason = FailReason.BrokenChannel;
                        failBoatN = b.N;
                        failCell = b.Pos;
                        return false;
                    }
                    b.Dest = exitDoor;
                    b.NextHeading = grid[exitDoor.X, exitDoor.Y].OpenSide.Value;
                    b.IsTunnelEmerge = true;
                    continue;
                }

                b.Dest = b.Pos + b.Heading.Delta();
                if (!level.InBounds(b.Dest))
                {
                    reason = FailReason.BrokenChannel;
                    failBoatN = b.N;
                    failCell = b.Dest;
                    return false;
                }

                Tile destTile = grid[b.Dest.X, b.Dest.Y];
                if (destTile.Kind == TileKind.Bank || destTile.Kind == TileKind.Empty || destTile.Kind == TileKind.Mother)
                {
                    reason = FailReason.BrokenChannel;
                    failBoatN = b.N;
                    failCell = b.Dest;
                    return false;
                }

                Dir inSide = b.Heading.Opp();
                if (destTile.Kind == TileKind.Current)
                {
                    if (!destTile.FlowDir.HasValue || inSide != destTile.FlowDir.Value.Opp())
                    {
                        reason = FailReason.AgainstCurrent;
                        failBoatN = b.N;
                        failCell = b.Dest;
                        return false;
                    }
                    b.NextHeading = destTile.FlowDir.Value;
                }
                else if (destTile.Kind == TileKind.Gate)
                {
                    if (destTile.Sides.Length != 2 || !destTile.HasSide(inSide))
                    {
                        reason = FailReason.WrongSide;
                        failBoatN = b.N;
                        failCell = b.Dest;
                        return false;
                    }
                    if (destTile.ChannelId < 0 || destTile.ChannelId >= gateSnap.Length || !gateSnap[destTile.ChannelId])
                    {
                        reason = FailReason.HitClosedGate;
                        failBoatN = b.N;
                        failCell = b.Dest;
                        return false;
                    }
                    b.NextHeading = destTile.Sides[0] == inSide ? destTile.Sides[1] : destTile.Sides[0];
                }
                else if (destTile.Kind == TileKind.Culvert)
                {
                    if (!destTile.OpenSide.HasValue || inSide != destTile.OpenSide.Value)
                    {
                        reason = FailReason.WrongSide;
                        failBoatN = b.N;
                        failCell = b.Dest;
                        return false;
                    }
                    b.NextHeading = b.Heading;
                    b.NextInTunnel = true;
                }
                else if (destTile.Kind == TileKind.Merge)
                {
                    if (!destTile.MergeOut.HasValue || !destTile.HasSide(inSide))
                    {
                        reason = FailReason.WrongSide;
                        failBoatN = b.N;
                        failCell = b.Dest;
                        return false;
                    }

                    if (inSide == destTile.MergeOut.Value)
                    {
                        if (destTile.SwitchOut.HasValue)
                            b.NextHeading = destTile.SwitchOut.Value;
                        else
                        {
                            reason = FailReason.WrongSide;
                            failBoatN = b.N;
                            failCell = b.Dest;
                            return false;
                        }
                    }
                    else
                    {
                        b.NextHeading = destTile.MergeOut.Value;
                    }
                }
                else
                {
                    // Standard Channel, Hyacinth, or Bell (2-way straight/curve connection)
                    if (destTile.Sides.Length != 2 || !destTile.HasSide(inSide))
                    {
                        reason = FailReason.WrongSide;
                        failBoatN = b.N;
                        failCell = b.Dest;
                        return false;
                    }
                    b.NextHeading = destTile.Sides[0] == inSide ? destTile.Sides[1] : destTile.Sides[0];
                }
            }

            reason = FailReason.None;
            failBoatN = 0;
            failCell = default;
            return true;
        }

        private static bool TryValidateSubStepCollisions(
            List<BoatState> boats,
            Dictionary<Cell, Cell> culvertPartner,
            out int failBoatN,
            out Cell failCell)
        {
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
                        if (a.Dest == other.Pos)
                        {
                            failBoatN = a.N;
                            failCell = a.Dest;
                            return false;
                        }
                    }
                    else
                    {
                        if (a.Dest == other.Dest)
                        {
                            failBoatN = Math.Min(a.N, other.N);
                            failCell = a.Dest;
                            return false;
                        }

                        if (!a.IsTunnelEmerge && !other.IsTunnelEmerge && a.Dest == other.Pos && other.Dest == a.Pos)
                        {
                            failBoatN = Math.Min(a.N, other.N);
                            failCell = a.N <= other.N ? a.Dest : other.Dest;
                            return false;
                        }

                        // Head-on inside a Culvert tunnel pair
                        if (a.NextInTunnel && other.NextInTunnel &&
                            culvertPartner.TryGetValue(a.Dest, out Cell partner) && partner == other.Dest)
                        {
                            failBoatN = Math.Min(a.N, other.N);
                            failCell = a.N <= other.N ? a.Dest : other.Dest;
                            return false;
                        }
                    }
                }
            }

            failBoatN = 0;
            failCell = default;
            return true;
        }

        private static void ApplySubStepMovementAndOnEnter(
            Tile[,] grid,
            List<BoatState> boats,
            HashSet<Cell> anchors,
            HashSet<Cell> clearedHyacinths,
            List<Cell> clearedHyacinthList,
            bool[] gateOpen,
            List<Cell> rungBells)
        {
            for (int i = 0; i < boats.Count; i++)
            {
                BoatState b = boats[i];
                if (!b.IsMoving) continue;

                b.Pos = b.Dest;
                b.Heading = b.NextHeading;

                if (b.IsTunnelEmerge)
                {
                    b.InTunnel = false;
                    continue;
                }

                if (b.NextInTunnel)
                {
                    b.InTunnel = true;
                    continue;
                }

                Tile tile = grid[b.Pos.X, b.Pos.Y];
                if (anchors.Contains(b.Pos))
                {
                    b.Wait = CoreConstants.AnchorWaitTicks;
                }
                else if (tile.Kind == TileKind.Hyacinth && clearedHyacinths.Add(b.Pos))
                {
                    clearedHyacinthList.Add(b.Pos);
                    b.Wait = CoreConstants.HyacinthSlowTicks;
                    b.JustClearedHyacinth = true;
                }
                else if (tile.Kind == TileKind.Bell && tile.ChannelId >= 0 && tile.ChannelId < gateOpen.Length)
                {
                    gateOpen[tile.ChannelId] = !gateOpen[tile.ChannelId];
                    rungBells.Add(b.Pos);
                }
            }
        }

        private static bool TryProcessDocking(
            Level level,
            List<BoatState> boats,
            Dir? inferredDockInDir,
            out FailReason reason,
            out int failBoatN,
            out Cell failCell)
        {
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
                        prevAllDocked = false;
                        continue;
                    }

                    Dir? requiredDir = slot.InDir ?? inferredDockInDir;
                    if (requiredDir.HasValue && occupant.Heading != requiredDir.Value)
                    {
                        reason = FailReason.WrongSide;
                        failBoatN = occupant.N;
                        failCell = slot.Pos;
                        return false;
                    }

                    if (occupant.N != requiredOrder)
                    {
                        reason = FailReason.WrongOrder;
                        failBoatN = occupant.N;
                        failCell = slot.Pos;
                        return false;
                    }

                    occupant.Docked = true;
                    occupant.Wait = 0;
                }
            }

            reason = FailReason.None;
            failBoatN = 0;
            failCell = default;
            return true;
        }

        private static void ClearMidPositions(List<BoatState> boats)
        {
            for (int i = 0; i < boats.Count; i++)
            {
                boats[i].MidPos = null;
            }
        }

        private static BoatState FindBoatAt(List<BoatState> boats, Cell pos)
        {
            for (int i = 0; i < boats.Count; i++)
            {
                if (!boats[i].InTunnel && boats[i].Pos == pos) return boats[i];
            }
            return null;
        }

        private static Frame CaptureFrame(
            int tick,
            List<BoatState> boats,
            List<Cell> clearedHyacinthList,
            bool[] gateOpen,
            List<Cell> rungBells)
        {
            var snapshots = new BoatFrame[boats.Count];
            for (int i = 0; i < boats.Count; i++)
            {
                snapshots[i] = boats[i].ToFrame();
            }
            Cell[] clearedSnapshot = clearedHyacinthList.Count > 0 ? clearedHyacinthList.ToArray() : Array.Empty<Cell>();
            bool[] gateSnapshot = gateOpen != null ? (bool[])gateOpen.Clone() : null;
            Cell[] bellSnapshot = rungBells != null && rungBells.Count > 0 ? rungBells.ToArray() : Array.Empty<Cell>();
            return new Frame(tick, snapshots, clearedSnapshot, gateSnapshot, bellSnapshot);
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