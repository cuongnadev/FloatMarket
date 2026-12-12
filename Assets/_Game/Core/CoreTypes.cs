using System;
using System.Collections.Generic;

namespace GheGame.Core
{
    /// <summary>Movement direction on the 2D grid (X increases East, Y increases South).</summary>
    public enum Dir { N, E, S, W }

    /// <summary>Grid cell tile kind.</summary>
    public enum TileKind { Bank, Empty, Channel, Shoal, Bridge, Merge, Mother }

    /// <summary>Failure reason returned by a simulation run.</summary>
    public enum FailReason { None, BrokenChannel, WrongSide, RanAground, HitBridge, Collision, WrongOrder, Timeout }

    /// <summary>Overall outcome of a simulation run.</summary>
    public enum Outcome { Won, Failed }

    public static class DirExtensions
    {
        /// <summary>Returns the opposite direction: Opp(N)=S, Opp(E)=W.</summary>
        public static Dir Opp(this Dir dir)
        {
            switch (dir)
            {
                case Dir.N: return Dir.S;
                case Dir.E: return Dir.W;
                case Dir.S: return Dir.N;
                case Dir.W: return Dir.E;
                default: throw new ArgumentOutOfRangeException(nameof(dir), dir, null);
            }
        }

        /// <summary>Returns the 2D grid step delta (dx, dy).</summary>
        public static Cell Delta(this Dir dir)
        {
            switch (dir)
            {
                case Dir.N: return new Cell(0, -1);
                case Dir.E: return new Cell(1, 0);
                case Dir.S: return new Cell(0, 1);
                case Dir.W: return new Cell(-1, 0);
                default: throw new ArgumentOutOfRangeException(nameof(dir), dir, null);
            }
        }

        /// <summary>Parses 'N', 'E', 'S', or 'W' into a Dir enum.</summary>
        public static Dir Parse(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length != 1)
            {
                throw new ArgumentException("Invalid direction string: " + s);
            }

            switch (char.ToUpperInvariant(s[0]))
            {
                case 'N': return Dir.N;
                case 'E': return Dir.E;
                case 'S': return Dir.S;
                case 'W': return Dir.W;
                default: throw new ArgumentException("Invalid direction char: " + s);
            }
        }
    }

    /// <summary>Integer grid coordinates (X, Y) of a cell.</summary>
    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int X;
        public readonly int Y;

        public Cell(int x, int y)
        {
            X = x;
            Y = y;
        }

        public static Cell operator +(Cell a, Cell b) => new Cell(a.X + b.X, a.Y + b.Y);
        public static Cell operator -(Cell a, Cell b) => new Cell(a.X - b.X, a.Y - b.Y);
        public static bool operator ==(Cell a, Cell b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(Cell a, Cell b) => !(a == b);

        public bool Equals(Cell other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is Cell other && Equals(other);

        public override int GetHashCode()
        {
            unchecked { return (X * 397) ^ Y; }
        }

        public override string ToString() => $"({X}, {Y})";
    }

    /// <summary>Definition of a single grid tile.</summary>
    public sealed class Tile
    {
        public TileKind Kind;
        public Dir[] Sides;
        public Dir? MergeOut;
        public Dir? SwitchOut;
        public bool IsFixed;

        public Tile(TileKind kind, Dir[] sides, bool isFixed, Dir? mergeOut = null, Dir? switchOut = null)
        {
            Kind = kind;
            Sides = sides ?? Array.Empty<Dir>();
            IsFixed = isFixed;
            MergeOut = mergeOut;
            SwitchOut = switchOut;
        }

        public bool HasSide(Dir dir)
        {
            for (int i = 0; i < Sides.Length; i++)
            {
                if (Sides[i] == dir) return true;
            }
            return false;
        }

        public Tile Clone()
        {
            var sidesCopy = new Dir[Sides.Length];
            Array.Copy(Sides, sidesCopy, Sides.Length);
            return new Tile(Kind, sidesCopy, IsFixed, MergeOut, SwitchOut);
        }
    }

    /// <summary>Dock slot definition with required entry heading toward the Mother Boat (v2).</summary>
    public sealed class DockSlot
    {
        public Cell Pos;
        public Dir? InDir;

        public DockSlot(Cell pos, Dir? inDir = null)
        {
            Pos = pos;
            InDir = inDir;
        }
    }

    /// <summary>Initial spawn configuration for a small boat.</summary>
    public sealed class BoatDef
    {
        public int N;
        public Cell Start;
        public Dir Heading;
        public string Goods;

        public BoatDef(int n, Cell start, Dir heading, string goods = "watermelon")
        {
            N = n;
            Start = start;
            Heading = heading;
            Goods = goods;
        }
    }

    /// <summary>Maximum tile and anchor budget allocated for a level.</summary>
    public sealed class Budget
    {
        public int Straight;
        public int Curve;
        public int Anchor;

        public Budget(int straight = 0, int curve = 0, int anchor = 0)
        {
            Straight = straight;
            Curve = curve;
            Anchor = anchor;
        }
    }

    /// <summary>Player-placed waterway tile (2-way straight/curve or 3-way Switch/Merge) on an Empty cell.</summary>
    public sealed class PlacedPiece
    {
        public Cell Pos;
        public bool IsCurve;
        public Dir[] Sides;
        public Dir? MergeOut;
        public Dir? SwitchOut;

        public PlacedPiece(Cell pos, bool isCurve, Dir[] sides, Dir? mergeOut = null, Dir? switchOut = null)
        {
            Pos = pos;
            IsCurve = isCurve;
            Sides = sides;
            MergeOut = mergeOut;
            SwitchOut = switchOut;
        }
    }

    /// <summary>Complete player solution containing placed pieces and anchors.</summary>
    public sealed class Placement
    {
        public List<PlacedPiece> Pieces = new List<PlacedPiece>();
        public List<Cell> Anchors = new List<Cell>();
    }

    /// <summary>Definition of the outgoing trunk side for a fixed merge tile.</summary>
    public sealed class MergeDef
    {
        public Cell Pos;
        public Dir Out;

        public MergeDef(Cell pos, Dir outDir)
        {
            Pos = pos;
            Out = outDir;
        }
    }

    /// <summary>Complete runtime data structure representing a level.</summary>
    public sealed class Level
    {
        public string Id;
        public string Name;
        public Tile[,] Grid;
        public List<BoatDef> Boats = new List<BoatDef>();
        public Cell? Mother;
        public List<DockSlot> Slots = new List<DockSlot>();
        public int TidePeriod = CoreConstants.DefaultTidePeriod;
        public int TideHigh = CoreConstants.DefaultTideHigh;
        public Budget Budget = new Budget();
        public int MaxTicks = CoreConstants.DefaultMaxTicks;
        public Placement Solution;
        public List<string> Mechanics = new List<string>();

        public int Width => Grid != null ? Grid.GetLength(0) : 0;
        public int Height => Grid != null ? Grid.GetLength(1) : 0;

        public bool InBounds(Cell c)
        {
            return Grid != null && c.X >= 0 && c.X < Width && c.Y >= 0 && c.Y < Height;
        }
    }

    /// <summary>Snapshot of a single boat's state at a given tick (for view playback).</summary>
    public sealed class BoatFrame
    {
        public int N;
        public Cell Pos;
        public Dir Heading;
        public int Wait;
        public bool Docked;

        public BoatFrame(int n, Cell pos, Dir heading, int wait, bool docked)
        {
            N = n;
            Pos = pos;
            Heading = heading;
            Wait = wait;
            Docked = docked;
        }
    }

    /// <summary>Snapshot of the full simulation state at a given tick.</summary>
    public sealed class Frame
    {
        public int Tick;
        public bool HighTide;
        public BoatFrame[] Boats;

        public Frame(int tick, bool highTide, BoatFrame[] boats)
        {
            Tick = tick;
            HighTide = highTide;
            Boats = boats;
        }
    }

    /// <summary>Complete simulation result returned by Simulation.Run.</summary>
    public sealed class RunResult
    {
        public List<Frame> Frames = new List<Frame>();
        public Outcome Outcome;
        public FailReason Reason;
        public int FailTick;
        public int FailBoatN;
        public Cell FailCell;
    }
}