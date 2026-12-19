using System;
using System.Collections.Generic;

namespace GheGame.Core
{
    /// <summary>
    /// Validates Level definitions and player Placements without mutating state.
    /// </summary>
    public static class Validator
    {
        public static List<string> ValidateLevel(Level level)
        {
            var errors = new List<string>();
            if (level == null)
            {
                errors.Add("Level is null.");
                return errors;
            }

            if (level.Grid == null || level.Width == 0 || level.Height == 0)
            {
                errors.Add("Grid is empty.");
                return errors;
            }

            // Verify a single Mother boat 'G' matching Level.Mother
            int motherCount = 0;
            Cell? foundMother = null;
            var gateInitByChannel = new Dictionary<int, bool>();
            var culvertCountByPair = new Dictionary<int, int>();

            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    Tile t = level.Grid[x, y];
                    if (t == null)
                    {
                        errors.Add($"Cell ({x},{y}) is null.");
                        continue;
                    }

                    if (t.Kind == TileKind.Mother)
                    {
                        motherCount++;
                        foundMother = new Cell(x, y);
                    }
                    else if (t.Kind == TileKind.Merge)
                    {
                        if (t.Sides.Length != 3 || !t.MergeOut.HasValue || !t.HasSide(t.MergeOut.Value))
                        {
                            errors.Add($"Merge tile at ({x},{y}) is missing a valid MergeOut side.");
                        }
                    }
                    else if (t.Kind == TileKind.Hyacinth)
                    {
                        if (t.Sides.Length != 2 || t.Sides[0] != t.Sides[1].Opp())
                        {
                            errors.Add($"Hyacinth tile at ({x},{y}) must be a straight 2-way channel.");
                        }
                    }
                    else if (t.Kind == TileKind.Current)
                    {
                        if (!t.FlowDir.HasValue || t.Sides.Length != 2 || !t.HasSide(t.FlowDir.Value) || !t.HasSide(t.FlowDir.Value.Opp()))
                        {
                            errors.Add($"Current tile at ({x},{y}) has invalid FlowDir or sides.");
                        }
                    }
                    else if (t.Kind == TileKind.Bell)
                    {
                        if (t.ChannelId < 0 || t.ChannelId >= CoreConstants.MaxGateChannels)
                        {
                            errors.Add($"Bell tile at ({x},{y}) has invalid ChannelId {t.ChannelId}.");
                        }
                        if (t.Sides.Length != 2 || t.Sides[0] != t.Sides[1].Opp())
                        {
                            errors.Add($"Bell tile at ({x},{y}) must be a straight 2-way channel.");
                        }
                    }
                    else if (t.Kind == TileKind.Gate)
                    {
                        if (t.ChannelId < 0 || t.ChannelId >= CoreConstants.MaxGateChannels)
                        {
                            errors.Add($"Gate tile at ({x},{y}) has invalid ChannelId {t.ChannelId}.");
                        }
                        else if (gateInitByChannel.TryGetValue(t.ChannelId, out bool prevInit) && prevInit != t.InitialOpen)
                        {
                            errors.Add($"Gate tiles on channel {t.ChannelId} disagree on InitialOpen.");
                        }
                        else
                        {
                            gateInitByChannel[t.ChannelId] = t.InitialOpen;
                        }
                        if (t.Sides.Length != 2 || t.Sides[0] != t.Sides[1].Opp())
                        {
                            errors.Add($"Gate tile at ({x},{y}) must be a straight 2-way channel.");
                        }
                    }
                    else if (t.Kind == TileKind.Culvert)
                    {
                        if (t.PairId < 0 || t.PairId >= 2)
                        {
                            errors.Add($"Culvert tile at ({x},{y}) has invalid PairId {t.PairId}.");
                        }
                        if (!t.OpenSide.HasValue || t.Sides.Length != 1 || t.Sides[0] != t.OpenSide.Value)
                        {
                            errors.Add($"Culvert tile at ({x},{y}) must have exactly 1 side matching OpenSide.");
                        }
                        culvertCountByPair.TryGetValue(t.PairId, out int count);
                        culvertCountByPair[t.PairId] = count + 1;
                    }
                }
            }

            foreach (KeyValuePair<int, int> kv in culvertCountByPair)
            {
                if (kv.Value != 2)
                {
                    errors.Add($"Culvert PairId {kv.Key} must appear on exactly 2 doors, found {kv.Value}.");
                }
            }

            if (motherCount != 1)
            {
                errors.Add($"Grid must contain exactly 1 Mother ('G') tile, found {motherCount}.");
            }
            else if (!level.Mother.HasValue || level.Mother.Value != foundMother.Value)
            {
                errors.Add("Level.Mother does not match 'G' position in grid.");
            }
            else
            {
                Cell mother = level.Mother.Value;
                for (int y = 0; y < level.Height; y++)
                {
                    for (int x = 0; x < level.Width; x++)
                    {
                        Tile t = level.Grid[x, y];
                        if (t != null && t.Kind == TileKind.Current && Math.Abs(x - mother.X) + Math.Abs(y - mother.Y) == 1)
                        {
                            errors.Add($"Current tile at ({x},{y}) cannot be placed adjacent to Mother at {mother}.");
                        }
                    }
                }
            }

            // Validate maxTicks
            if (level.MaxTicks < 1)
            {
                errors.Add("MaxTicks must be >= 1.");
            }

            // Validate boat list (1..MaxBoats, contiguous boat indices starting at 1)
            if (level.Boats == null || level.Boats.Count == 0 || level.Boats.Count > CoreConstants.MaxBoats)
            {
                errors.Add($"Boat count must be between 1 and {CoreConstants.MaxBoats}.");
            }
            else
            {
                var seenN = new HashSet<int>();
                var slotPositions = new HashSet<Cell>();
                if (level.Slots != null)
                {
                    for (int i = 0; i < level.Slots.Count; i++)
                    {
                        slotPositions.Add(level.Slots[i].Pos);
                    }
                }

                for (int i = 0; i < level.Boats.Count; i++)
                {
                    BoatDef b = level.Boats[i];
                    if (b.N < 1 || b.N > level.Boats.Count || !seenN.Add(b.N))
                    {
                        errors.Add($"Invalid or duplicate boat N: {b.N}.");
                    }

                    if (!level.InBounds(b.Start))
                    {
                        errors.Add($"Boat {b.N} start {b.Start} is out of bounds.");
                    }
                    else
                    {
                        Tile startTile = level.Grid[b.Start.X, b.Start.Y];
                        if (startTile.Kind != TileKind.Channel || !startTile.IsFixed)
                        {
                            errors.Add($"Boat {b.N} start {b.Start} must be a fixed Channel tile.");
                        }
                        else if (!startTile.HasSide(b.Heading))
                        {
                            errors.Add($"Boat {b.N} heading {b.Heading} does not match start tile sides at {b.Start}.");
                        }

                        if (slotPositions.Contains(b.Start))
                        {
                            errors.Add($"Boat {b.N} cannot start on a dock slot {b.Start}.");
                        }
                    }
                }
            }

            // Validate dock slots: straight line, contiguous into Mother, slot count >= boat count
            if (level.Slots == null || (level.Boats != null && level.Slots.Count < level.Boats.Count))
            {
                errors.Add("Dock slots count must be >= boats count.");
            }
            else if (level.Slots.Count > 0 && level.Mother.HasValue)
            {
                Cell mother = level.Mother.Value;
                Cell s1 = level.Slots[0].Pos;
                Dir? dockDir = InferCardinalDir(s1, mother);
                if (!dockDir.HasValue)
                {
                    errors.Add($"First dock slot s1 at {s1} must be directly adjacent to Mother at {mother}.");
                }
                else
                {
                    Dir expectedInDir = dockDir.Value;
                    for (int i = 0; i < level.Slots.Count; i++)
                    {
                        DockSlot slot = level.Slots[i];
                        Cell expectedPos = new Cell(
                            mother.X - expectedInDir.Delta().X * (i + 1),
                            mother.Y - expectedInDir.Delta().Y * (i + 1));

                        if (slot.Pos != expectedPos)
                        {
                            errors.Add($"Dock slot s{i + 1} expected at {expectedPos}, got {slot.Pos}.");
                        }
                        else if (!level.InBounds(slot.Pos))
                        {
                            errors.Add($"Dock slot s{i + 1} at {slot.Pos} is out of bounds.");
                        }
                        else
                        {
                            Tile slotTile = level.Grid[slot.Pos.X, slot.Pos.Y];
                            bool isStraightAligned = slotTile.Kind == TileKind.Channel
                                && slotTile.IsFixed
                                && slotTile.Sides.Length == 2
                                && slotTile.HasSide(expectedInDir)
                                && slotTile.HasSide(expectedInDir.Opp());
                            if (!isStraightAligned)
                            {
                                errors.Add($"Dock slot s{i + 1} at {slot.Pos} must be a fixed straight channel aligned toward Mother.");
                            }
                        }

                        if (slot.InDir.HasValue && slot.InDir.Value != expectedInDir)
                        {
                            errors.Add($"Dock slot s{i + 1} inDir {slot.InDir.Value} must point toward Mother ({expectedInDir}).");
                        }
                    }
                }
            }

            // Validate reference Solution if provided
            if (level.Solution != null)
            {
                List<string> placementErrors = ValidatePlacement(level, level.Solution);
                errors.AddRange(placementErrors);

                if (placementErrors.Count == 0)
                {
                    RunResult sim = Simulation.Run(level, level.Solution);
                    if (sim.Outcome != Outcome.Won)
                    {
                        errors.Add($"Level solution failed simulation: {sim.Reason} at tick {sim.FailTick} (boat {sim.FailBoatN}, cell {sim.FailCell}).");
                    }
                }
            }

            return errors;
        }

        public static List<string> ValidatePlacement(Level level, Placement placement)
        {
            var errors = new List<string>();
            if (level == null)
            {
                errors.Add("Level is null.");
                return errors;
            }
            if (placement == null)
            {
                return errors;
            }

            int totalPieces = 0;
            var placedMap = new Dictionary<Cell, PlacedPiece>();

            if (placement.Pieces != null)
            {
                for (int i = 0; i < placement.Pieces.Count; i++)
                {
                    PlacedPiece p = placement.Pieces[i];
                    if (!level.InBounds(p.Pos))
                    {
                        errors.Add($"Placed piece at {p.Pos} is out of bounds.");
                        continue;
                    }

                    Tile baseTile = level.Grid[p.Pos.X, p.Pos.Y];
                    if (baseTile.Kind != TileKind.Empty || baseTile.IsFixed)
                    {
                        errors.Add($"Cannot place piece on non-empty tile at {p.Pos}.");
                    }

                    if (!placedMap.TryAdd(p.Pos, p))
                    {
                        errors.Add($"Duplicate placed piece at {p.Pos}.");
                    }

                    if (p.Sides == null || (p.Sides.Length != 2 && p.Sides.Length != 3))
                    {
                        errors.Add($"Invalid sides for piece at {p.Pos}.");
                    }
                    else if (HasDuplicateDirs(p.Sides))
                    {
                        errors.Add($"Duplicate side directions for piece at {p.Pos}.");
                    }
                    else if (p.Sides.Length == 2)
                    {
                        bool actuallyCurve = p.Sides[0] != p.Sides[1].Opp();
                        if (actuallyCurve != p.IsCurve)
                        {
                            errors.Add($"Piece at {p.Pos} IsCurve flag mismatches its sides.");
                        }
                    }
                    else
                    {
                        // 3-way Merge piece: if MergeOut is set, it must belong to Sides
                        if (p.MergeOut.HasValue && !ArrayContainsDir(p.Sides, p.MergeOut.Value))
                        {
                            errors.Add($"Merge piece at {p.Pos} MergeOut {p.MergeOut.Value} is not in Sides.");
                        }
                    }

                    totalPieces++;
                }
            }

            Budget budget = level.Budget ?? new Budget();
            int totalBudget = budget.Straight + budget.Curve;
            if (totalPieces > totalBudget)
            {
                errors.Add($"Placed pieces ({totalPieces}) exceed total budget ({totalBudget}).");
            }

            if (placement.Anchors != null)
            {
                if (placement.Anchors.Count > budget.Anchor)
                {
                    errors.Add($"Anchors ({placement.Anchors.Count}) exceed budget ({budget.Anchor}).");
                }

                var startSet = new HashSet<Cell>();
                if (level.Boats != null)
                {
                    for (int i = 0; i < level.Boats.Count; i++) startSet.Add(level.Boats[i].Start);
                }

                var slotSet = new HashSet<Cell>();
                if (level.Slots != null)
                {
                    for (int i = 0; i < level.Slots.Count; i++) slotSet.Add(level.Slots[i].Pos);
                }

                var seenAnchors = new HashSet<Cell>();
                for (int i = 0; i < placement.Anchors.Count; i++)
                {
                    Cell a = placement.Anchors[i];
                    if (!seenAnchors.Add(a))
                    {
                        errors.Add($"Duplicate anchor at {a}.");
                        continue;
                    }

                    if (!level.InBounds(a))
                    {
                        errors.Add($"Anchor at {a} is out of bounds.");
                        continue;
                    }

                    if (startSet.Contains(a) || slotSet.Contains(a))
                    {
                        errors.Add($"Anchor cannot be placed on start or dock slot at {a}.");
                        continue;
                    }

                    Tile effectiveTile = placedMap.TryGetValue(a, out PlacedPiece piece)
                        ? new Tile(TileKind.Channel, piece.Sides, isFixed: false)
                        : level.Grid[a.X, a.Y];

                    bool isStraightChannel = effectiveTile.Kind == TileKind.Channel
                        && effectiveTile.Sides.Length == 2
                        && effectiveTile.Sides[0] == effectiveTile.Sides[1].Opp();

                    if (!isStraightChannel)
                    {
                        errors.Add($"Anchor at {a} must be placed on a straight channel.");
                    }
                }
            }

            return errors;
        }

        internal static Dir? InferCardinalDir(Cell from, Cell to)
        {
            int dx = to.X - from.X;
            int dy = to.Y - from.Y;
            if (dx == 1 && dy == 0) return Dir.E;
            if (dx == -1 && dy == 0) return Dir.W;
            if (dx == 0 && dy == 1) return Dir.S;
            if (dx == 0 && dy == -1) return Dir.N;
            return null;
        }

        private static bool HasDuplicateDirs(Dir[] dirs)
        {
            for (int i = 0; i < dirs.Length; i++)
            {
                for (int j = i + 1; j < dirs.Length; j++)
                {
                    if (dirs[i] == dirs[j]) return true;
                }
            }
            return false;
        }

        private static bool ArrayContainsDir(Dir[] dirs, Dir target)
        {
            for (int i = 0; i < dirs.Length; i++)
            {
                if (dirs[i] == target) return true;
            }
            return false;
        }
    }
}
