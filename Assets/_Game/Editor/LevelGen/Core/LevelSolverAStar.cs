// Algorithm 4.3: A* (tìm lời giải ngắn nhất với heuristic 0-1 BFS chấp nhận được).
// Uses exact simultaneous tick semantics matching GheGame.Core.Simulation (2 sub-steps:
// Sub-step A regular move + Sub-step B Swift Current boost, Gate snapshots, Bell toggles,
// one-shot Hyacinth clear, Anchor wait=2, paired Culvert 1-tick tunnel, sequential docking).
// Zero UnityEngine / UnityEditor dependencies (C# 9.0 / .NET Standard 2.1).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using GheGame.Core;

namespace GheGame.Editor.LevelGen
{
    public sealed class AStarResult
    {
        public bool Solvable;
        public bool TimedOut;
        public int ShortestLen;
        public int StatesExplored;
        public Placement BestSolution;
        public HashSet<string> UsedMechanics = new HashSet<string>();
    }

    internal struct BoatSimState
    {
        public int N;
        public Cell Pos;
        public Dir Heading;
        public int Wait;
        public bool Docked;
        public bool InTunnel;
    }

    internal sealed class PrecomputedLevel
    {
        public readonly Level Level;
        public readonly int Width;
        public readonly int Height;
        public readonly int CellCount;
        public readonly Cell[] SlotCells;
        public readonly Dir[] SlotInDirs;
        public readonly Dictionary<Cell, Cell> CulvertPartner = new Dictionary<Cell, Cell>();
        public readonly Dictionary<Cell, int> HyacinthIndex = new Dictionary<Cell, int>();
        public readonly int HyacinthCount;
        public readonly HashSet<Cell> NoAnchorCells = new HashSet<Cell>();
        public readonly int[] GateInitialBits = new int[CoreConstants.MaxGateChannels];
        public readonly int InitialGateMask;
        public readonly BoatSimState[] InitialBoats;
        public readonly int[] BfsDist;
        public readonly int[] BfsDeque;
        public readonly StringBuilder SigBuilder = new StringBuilder(128);

        public PrecomputedLevel(Level level)
        {
            Level = level;
            Width = level.Width;
            Height = level.Height;
            CellCount = Width * Height;
            BfsDist = new int[CellCount];
            BfsDeque = new int[CellCount * 2 + 8];

            int slotCount = level.Slots != null ? level.Slots.Count : 0;
            SlotCells = new Cell[slotCount];
            SlotInDirs = new Dir[slotCount];
            Dir inferred = Dir.E;
            if (level.Mother.HasValue && slotCount > 0)
            {
                inferred = InferCardinalDir(level.Slots[0].Pos, level.Mother.Value) ?? Dir.E;
            }
            for (int i = 0; i < slotCount; i++)
            {
                SlotCells[i] = level.Slots[i].Pos;
                SlotInDirs[i] = level.Slots[i].InDir ?? inferred;
                NoAnchorCells.Add(SlotCells[i]);
            }

            var culvByPair = new Dictionary<int, List<Cell>>();
            int gateMask = 0;
            int hIdx = 0;
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    Tile t = level.Grid[x, y];
                    var c = new Cell(x, y);
                    if (t.Kind == TileKind.Gate && t.ChannelId >= 0 && t.ChannelId < CoreConstants.MaxGateChannels)
                    {
                        if (t.InitialOpen) gateMask |= (1 << t.ChannelId);
                    }
                    else if (t.Kind == TileKind.Culvert)
                    {
                        if (!culvByPair.TryGetValue(t.PairId, out var list))
                        {
                            list = new List<Cell>(2);
                            culvByPair[t.PairId] = list;
                        }
                        list.Add(c);
                    }
                    else if (t.Kind == TileKind.Hyacinth)
                    {
                        HyacinthIndex[c] = hIdx++;
                    }
                }
            }
            HyacinthCount = hIdx;
            InitialGateMask = gateMask;

            foreach (var kv in culvByPair)
            {
                if (kv.Value.Count == 2)
                {
                    CulvertPartner[kv.Value[0]] = kv.Value[1];
                    CulvertPartner[kv.Value[1]] = kv.Value[0];
                }
            }

            var boats = new List<BoatSimState>(level.Boats.Count);
            for (int i = 0; i < level.Boats.Count; i++)
            {
                BoatDef b = level.Boats[i];
                NoAnchorCells.Add(b.Start);
                boats.Add(new BoatSimState
                {
                    N = b.N,
                    Pos = b.Start,
                    Heading = b.Heading,
                    Wait = 0,
                    Docked = false,
                    InTunnel = false
                });
            }
            boats.Sort((a, b) => a.N.CompareTo(b.N));
            InitialBoats = boats.ToArray();
        }

        public static Dir? InferCardinalDir(Cell from, Cell to)
        {
            int dx = to.X - from.X;
            int dy = to.Y - from.Y;
            if (dx == 1 && dy == 0) return Dir.E;
            if (dx == -1 && dy == 0) return Dir.W;
            if (dx == 0 && dy == 1) return Dir.S;
            if (dx == 0 && dy == -1) return Dir.N;
            return null;
        }
    }

    internal readonly struct SearchNode
    {
        public readonly int Tick;
        public readonly BoatSimState[] Boats;
        public readonly int ClearedHyacinthMask;
        public readonly int GateMask;
        public readonly Dictionary<Cell, PlacedPiece> Placed;
        public readonly HashSet<Cell> Anchors;
        public readonly int Heuristic;

        public SearchNode(
            int tick,
            BoatSimState[] boats,
            int clearedMask,
            int gateMask,
            Dictionary<Cell, PlacedPiece> placed,
            HashSet<Cell> anchors,
            int heuristic)
        {
            Tick = tick;
            Boats = boats;
            ClearedHyacinthMask = clearedMask;
            GateMask = gateMask;
            Placed = placed;
            Anchors = anchors;
            Heuristic = heuristic;
        }
    }

    internal sealed class BinaryMinHeap<T>
    {
        private readonly List<(long priority, int tie, T item)> _data = new List<(long, int, T)>();
        private int _counter;

        public int Count => _data.Count;

        public void Push(long priority, T item)
        {
            _data.Add((priority, _counter++, item));
            int i = _data.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (Compare(_data[i], _data[p]) >= 0) break;
                var tmp = _data[i]; _data[i] = _data[p]; _data[p] = tmp;
                i = p;
            }
        }

        public T Pop()
        {
            T top = _data[0].item;
            int last = _data.Count - 1;
            _data[0] = _data[last];
            _data.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int l = (i << 1) + 1;
                int r = l + 1;
                int smallest = i;
                if (l < _data.Count && Compare(_data[l], _data[smallest]) < 0) smallest = l;
                if (r < _data.Count && Compare(_data[r], _data[smallest]) < 0) smallest = r;
                if (smallest == i) break;
                var tmp = _data[i]; _data[i] = _data[smallest]; _data[smallest] = tmp;
                i = smallest;
            }
            return top;
        }

        private static int Compare((long priority, int tie, T item) a, (long priority, int tie, T item) b)
        {
            int c = a.priority.CompareTo(b.priority);
            return c != 0 ? c : a.tie.CompareTo(b.tie);
        }
    }

    public static class LevelSolverAStar
    {
        private static readonly Dir[] AllDirs = { Dir.N, Dir.E, Dir.S, Dir.W };
        private const int Inf = 1_000_000;

        /// <summary>
        /// Runs A* to find the shortest valid solution within maxPieceBudget, maxAnchorBudget, and timeoutMs.
        /// </summary>
        public static AStarResult FindShortestSolution(
            Level level,
            int maxPieceBudget,
            int maxAnchorBudget,
            int timeoutMs,
            HashSet<TileKind> forbiddenMechanics = null,
            HashSet<Cell> forbiddenCells = null,
            bool forbidPlayerMerge = false,
            bool forbidCounterCurrent = false,
            int nodeLimit = 60000)
        {
            var result = new AStarResult();
            if (level == null || level.Grid == null) return result;

            var sw = Stopwatch.StartNew();
            var pre = new PrecomputedLevel(level);
            var initPlaced = new Dictionary<Cell, PlacedPiece>();
            var initAnchors = new HashSet<Cell>();

            int initH = ComputeAdmissibleHeuristic(pre, initPlaced, pre.InitialBoats, forbiddenMechanics, forbiddenCells, forbidCounterCurrent);
            if (initH >= Inf || initH > maxPieceBudget)
            {
                return result;
            }

            var initNode = new SearchNode(0, pre.InitialBoats, 0, pre.InitialGateMask, initPlaced, initAnchors, initH);
            var heap = new BinaryMinHeap<SearchNode>();
            heap.Push(Priority(0, initH, 0), initNode);

            var visited = new HashSet<string>();
            int pops = 0;

            while (heap.Count > 0)
            {
                if ((pops & 31) == 0 && (sw.ElapsedMilliseconds >= timeoutMs || pops >= nodeLimit))
                {
                    result.TimedOut = sw.ElapsedMilliseconds >= timeoutMs;
                    result.StatesExplored = pops;
                    return result;
                }

                SearchNode node = heap.Pop();
                pops++;

                if (node.Placed.Count + node.Heuristic > maxPieceBudget) continue;

                string sig = BuildStateSignature(pre, node);
                if (!visited.Add(sig)) continue;

                if (AllDocked(node.Boats))
                {
                    Placement placement = ToPlacement(node.Placed, node.Anchors);
                    RunResult verify = Simulation.Run(level, placement);
                    if (verify.Outcome == Outcome.Won && PlacementObeysRestrictions(level, verify, placement, forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent))
                    {
                        result.Solvable = true;
                        result.ShortestLen = placement.Pieces.Count;
                        result.StatesExplored = pops;
                        result.BestSolution = placement;
                        CollectUsedMechanics(level, verify, placement, result.UsedMechanics);
                        return result;
                    }
                    continue;
                }

                if (node.Tick >= level.MaxTicks) continue;

                List<SearchNode> children = ExpandOneTick(
                    pre, node, maxPieceBudget, maxAnchorBudget,
                    forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent);

                for (int i = 0; i < children.Count; i++)
                {
                    SearchNode ch = children[i];
                    int g = ch.Placed.Count;
                    if (g + ch.Heuristic > maxPieceBudget) continue;
                    heap.Push(Priority(g, ch.Heuristic, ch.Tick), ch);
                }
            }

            result.StatesExplored = pops;
            return result;
        }

        private static long Priority(int g, int h, int tick)
        {
            // Strict A* ordering on f = g + h; slight tie-break favors deeper tick & smaller h
            long f = g + h;
            return (f << 20) | ((long)Math.Min(h, 511) << 10) | (long)Math.Min(tick, 1023);
        }

        /// <summary>
        /// Computes a strictly admissible heuristic via 0-1 BFS (cost 1 only on unplaced Empty cells;
        /// cost 0 on fixed walkable tiles, already-placed tiles, relaxed Gates, Currents, and Culvert teleports).
        /// Returns max over undocked boats of minimum remaining unplaced Empty cells to reach its dock slot.
        /// </summary>
        internal static int ComputeAdmissibleHeuristic(
            PrecomputedLevel pre,
            Dictionary<Cell, PlacedPiece> placed,
            BoatSimState[] boats,
            HashSet<TileKind> forbiddenMechanics = null,
            HashSet<Cell> forbiddenCells = null,
            bool forbidCounterCurrent = false)
        {
            int w = pre.Width;
            int h = pre.Height;
            int total = pre.CellCount;
            int maxDist = 0;

            int[] dist = pre.BfsDist;
            int[] deque = pre.BfsDeque;

            for (int bi = 0; bi < boats.Length; bi++)
            {
                if (boats[bi].Docked) continue;
                int slotIdx = Math.Max(0, Math.Min(pre.SlotCells.Length - 1, boats[bi].N - 1));
                Cell target = pre.SlotCells[slotIdx];

                Cell start = boats[bi].Pos;
                if (boats[bi].InTunnel && pre.CulvertPartner.TryGetValue(start, out Cell exitDoor))
                {
                    start = exitDoor;
                }
                if (start == target) continue;

                for (int k = 0; k < total; k++) dist[k] = Inf;
                int head = total;
                int tail = total;
                int tIdx = target.Y * w + target.X;
                dist[tIdx] = 0;
                deque[tail++] = tIdx;

                while (head < tail)
                {
                    int curIdx = deque[head++];
                    int cx = curIdx % w;
                    int cy = curIdx / w;
                    int cd = dist[curIdx];
                    var curCell = new Cell(cx, cy);

                    // Culvert partner jump (cost 0 because both doors are fixed tiles)
                    if (pre.CulvertPartner.TryGetValue(curCell, out Cell partner))
                    {
                        bool culvForbidden = (forbiddenMechanics != null && forbiddenMechanics.Contains(TileKind.Culvert)) ||
                                             (forbiddenCells != null && (forbiddenCells.Contains(curCell) || forbiddenCells.Contains(partner)));
                        if (!culvForbidden)
                        {
                            int pIdx = partner.Y * w + partner.X;
                            if (cd < dist[pIdx])
                            {
                                dist[pIdx] = cd;
                                deque[--head] = pIdx;
                            }
                        }
                    }

                    for (int d = 0; d < 4; d++)
                    {
                        Cell prev = curCell + AllDirs[d].Delta();
                        if (prev.X <= 0 || prev.X >= w - 1 || prev.Y <= 0 || prev.Y >= h - 1) continue;
                        if (forbiddenCells != null && forbiddenCells.Contains(prev)) continue;

                        Tile pt = pre.Level.Grid[prev.X, prev.Y];
                        if (pt.Kind == TileKind.Bank || pt.Kind == TileKind.Mother) continue;
                        if (forbiddenMechanics != null && forbiddenMechanics.Contains(pt.Kind)) continue;
                        if (forbidCounterCurrent && pt.Kind == TileKind.Current && pt.FlowDir == Dir.W) continue;

                        // Step cost is 1 ONLY if cell is an unplaced Empty tile (except start itself is never newly placed)
                        int stepCost = (pt.Kind == TileKind.Empty && !placed.ContainsKey(prev) && prev != start) ? 1 : 0;
                        int nIdx = prev.Y * w + prev.X;
                        int nd = cd + stepCost;
                        if (nd < dist[nIdx])
                        {
                            dist[nIdx] = nd;
                            if (stepCost == 0) deque[--head] = nIdx;
                            else deque[tail++] = nIdx;
                        }
                    }
                }

                int sDist = dist[start.Y * w + start.X];
                if (sDist >= Inf) return Inf;
                if (sDist > maxDist) maxDist = sDist;
            }

            return maxDist;
        }

        internal static List<SearchNode> ExpandOneTick(
            PrecomputedLevel pre,
            SearchNode node,
            int maxPieceBudget,
            int maxAnchorBudget,
            HashSet<TileKind> forbiddenMechanics,
            HashSet<Cell> forbiddenCells,
            bool forbidPlayerMerge,
            bool forbidCounterCurrent)
        {
            var results = new List<SearchNode>();
            var placed = new Dictionary<Cell, PlacedPiece>(node.Placed);
            var anchors = new HashSet<Cell>(node.Anchors);
            var movingBoats = new List<int>(node.Boats.Length);
            var nextBoats = (BoatSimState[])node.Boats.Clone();

            for (int i = 0; i < nextBoats.Length; i++)
            {
                if (nextBoats[i].Docked) continue;
                if (nextBoats[i].InTunnel)
                {
                    movingBoats.Add(i);
                }
                else if (nextBoats[i].Wait > 0)
                {
                    nextBoats[i].Wait--;
                }
                else
                {
                    movingBoats.Add(i);
                }
            }

            // Recursively branch piece placement choices ONLY for boats stepping onto unplaced/mergeable Empty cells
            BranchSubStepA(
                pre, node.Tick + 1, node.ClearedHyacinthMask, node.GateMask,
                nextBoats, movingBoats, 0, placed, anchors,
                maxPieceBudget, maxAnchorBudget,
                forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent,
                new Cell[nextBoats.Length], new Dir[nextBoats.Length], new bool[nextBoats.Length], new bool[nextBoats.Length],
                results);

            return results;
        }

        private static void BranchSubStepA(
            PrecomputedLevel pre,
            int nextTick,
            int clearedMask,
            int gateMask,
            BoatSimState[] boats,
            List<int> movingBoats,
            int mIdx,
            Dictionary<Cell, PlacedPiece> placed,
            HashSet<Cell> anchors,
            int maxPieceBudget,
            int maxAnchorBudget,
            HashSet<TileKind> forbiddenMechanics,
            HashSet<Cell> forbiddenCells,
            bool forbidPlayerMerge,
            bool forbidCounterCurrent,
            Cell[] dests,
            Dir[] nextHeadings,
            bool[] nextInTunnel,
            bool[] isEmerge,
            List<SearchNode> results)
        {
            if (mIdx >= movingBoats.Count)
            {
                // Validate collisions for Sub-step A
                if (!ValidateSubStepCollisions(pre, boats, movingBoats, dests, nextInTunnel, isEmerge))
                    return;

                // Apply Sub-step A moves + OnEnter (Hyacinth, Bell, Anchor options)
                var nextBoats = (BoatSimState[])boats.Clone();
                int nextCleared = clearedMask;
                int nextGate = gateMask;
                var anchorChoiceCells = new List<int>();

                for (int k = 0; k < movingBoats.Count; k++)
                {
                    int bi = movingBoats[k];
                    nextBoats[bi].Pos = dests[bi];
                    nextBoats[bi].Heading = nextHeadings[bi];
                    if (isEmerge[bi])
                    {
                        nextBoats[bi].InTunnel = false;
                        continue;
                    }
                    if (nextInTunnel[bi])
                    {
                        nextBoats[bi].InTunnel = true;
                        continue;
                    }

                    Cell pos = nextBoats[bi].Pos;
                    Tile baseTile = pre.Level.Grid[pos.X, pos.Y];
                    if (anchors.Contains(pos))
                    {
                        nextBoats[bi].Wait = CoreConstants.AnchorWaitTicks;
                    }
                    else if (baseTile.Kind == TileKind.Hyacinth)
                    {
                        if (pre.HyacinthIndex.TryGetValue(pos, out int hIdx))
                        {
                            int bit = 1 << hIdx;
                            if ((nextCleared & bit) == 0)
                            {
                                nextCleared |= bit;
                                nextBoats[bi].Wait = CoreConstants.HyacinthSlowTicks;
                            }
                        }
                    }
                    else if (baseTile.Kind == TileKind.Bell && baseTile.ChannelId >= 0 && baseTile.ChannelId < CoreConstants.MaxGateChannels)
                    {
                        nextGate ^= (1 << baseTile.ChannelId);
                    }
                    else if (anchors.Count < maxAnchorBudget && CanAnchorAt(pre, placed, pos))
                    {
                        anchorChoiceCells.Add(bi);
                    }
                }

                // Branch optionally dropping an anchor on eligible newly-entered straight cells
                BranchAnchorsAndSubStepB(
                    pre, nextTick, nextCleared, nextGate, nextBoats, movingBoats,
                    anchorChoiceCells, 0, placed, anchors,
                    maxPieceBudget, maxAnchorBudget,
                    forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent,
                    results);
                return;
            }

            int biCur = movingBoats[mIdx];
            BoatSimState b = boats[biCur];

            if (b.InTunnel)
            {
                if (!pre.CulvertPartner.TryGetValue(b.Pos, out Cell exitDoor) || !pre.Level.Grid[exitDoor.X, exitDoor.Y].OpenSide.HasValue)
                    return;
                if (forbiddenMechanics != null && forbiddenMechanics.Contains(TileKind.Culvert)) return;
                if (forbiddenCells != null && (forbiddenCells.Contains(b.Pos) || forbiddenCells.Contains(exitDoor))) return;

                dests[biCur] = exitDoor;
                nextHeadings[biCur] = pre.Level.Grid[exitDoor.X, exitDoor.Y].OpenSide.Value;
                nextInTunnel[biCur] = false;
                isEmerge[biCur] = true;
                BranchSubStepA(pre, nextTick, clearedMask, gateMask, boats, movingBoats, mIdx + 1, placed, anchors, maxPieceBudget, maxAnchorBudget, forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent, dests, nextHeadings, nextInTunnel, isEmerge, results);
                return;
            }

            Cell dest = b.Pos + b.Heading.Delta();
            if (!pre.Level.InBounds(dest)) return;
            if (forbiddenCells != null && forbiddenCells.Contains(dest)) return;

            Dir inSide = b.Heading.Opp();
            Tile baseT = pre.Level.Grid[dest.X, dest.Y];
            if (baseT.Kind == TileKind.Bank || baseT.Kind == TileKind.Mother) return;
            if (forbiddenMechanics != null && forbiddenMechanics.Contains(baseT.Kind)) return;

            // Fixed non-empty cell
            if (baseT.Kind != TileKind.Empty)
            {
                if (!TryFollowFixedTile(baseT, inSide, gateMask, forbidCounterCurrent, out Dir outDir, out bool enterTunnel))
                    return;
                dests[biCur] = dest;
                nextHeadings[biCur] = outDir;
                nextInTunnel[biCur] = enterTunnel;
                isEmerge[biCur] = false;
                BranchSubStepA(pre, nextTick, clearedMask, gateMask, boats, movingBoats, mIdx + 1, placed, anchors, maxPieceBudget, maxAnchorBudget, forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent, dests, nextHeadings, nextInTunnel, isEmerge, results);
                return;
            }

            // Empty cell: already has a player-placed piece
            if (placed.TryGetValue(dest, out PlacedPiece existing))
            {
                if (existing.Sides.Length == 2)
                {
                    if (existing.Sides[0] == inSide || existing.Sides[1] == inSide)
                    {
                        dests[biCur] = dest;
                        nextHeadings[biCur] = existing.Sides[0] == inSide ? existing.Sides[1] : existing.Sides[0];
                        nextInTunnel[biCur] = false;
                        isEmerge[biCur] = false;
                        BranchSubStepA(pre, nextTick, clearedMask, gateMask, boats, movingBoats, mIdx + 1, placed, anchors, maxPieceBudget, maxAnchorBudget, forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent, dests, nextHeadings, nextInTunnel, isEmerge, results);
                        return;
                    }

                    // Upgrade straight 2-way piece into a straight-trunk 3-way Merge!
                    if (forbidPlayerMerge) return;
                    if (existing.Sides[0] != existing.Sides[1].Opp()) return; // Trunk must be straight
                    var sides3 = new[] { existing.Sides[0], existing.Sides[1], inSide };
                    for (int opt = 0; opt < 2; opt++)
                    {
                        Dir mergeOut = existing.Sides[opt];
                        Cell outNeighbor = dest + mergeOut.Delta();
                        if (!IsViableNeighbor(pre, outNeighbor, mergeOut.Opp())) continue;

                        var copyPlaced = new Dictionary<Cell, PlacedPiece>(placed);
                        copyPlaced[dest] = new PlacedPiece(dest, isCurve: false, sides3, mergeOut);
                        dests[biCur] = dest;
                        nextHeadings[biCur] = mergeOut;
                        nextInTunnel[biCur] = false;
                        isEmerge[biCur] = false;
                        BranchSubStepA(pre, nextTick, clearedMask, gateMask, boats, movingBoats, mIdx + 1, copyPlaced, anchors, maxPieceBudget, maxAnchorBudget, forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent, dests, nextHeadings, nextInTunnel, isEmerge, results);
                    }
                }
                else if (existing.Sides.Length == 3 && existing.MergeOut.HasValue)
                {
                    if (!ContainsDir(existing.Sides, inSide) || inSide == existing.MergeOut.Value) return;
                    dests[biCur] = dest;
                    nextHeadings[biCur] = existing.MergeOut.Value;
                    nextInTunnel[biCur] = false;
                    isEmerge[biCur] = false;
                    BranchSubStepA(pre, nextTick, clearedMask, gateMask, boats, movingBoats, mIdx + 1, placed, anchors, maxPieceBudget, maxAnchorBudget, forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent, dests, nextHeadings, nextInTunnel, isEmerge, results);
                }
                return;
            }

            // Empty cell with no piece yet: place a new piece if budget allows
            if (placed.Count >= maxPieceBudget) return;

            for (int d = 0; d < 4; d++)
            {
                Dir outDir = AllDirs[d];
                if (outDir == inSide) continue;
                Cell outNeighbor = dest + outDir.Delta();
                if (!IsViableNeighbor(pre, outNeighbor, outDir.Opp())) continue;
                if (forbiddenCells != null && forbiddenCells.Contains(outNeighbor)) continue;

                var sides = new[] { inSide, outDir };
                bool isCurve = inSide != outDir.Opp();
                var copyPlaced = new Dictionary<Cell, PlacedPiece>(placed);
                copyPlaced[dest] = new PlacedPiece(dest, isCurve, sides);

                dests[biCur] = dest;
                nextHeadings[biCur] = outDir;
                nextInTunnel[biCur] = false;
                isEmerge[biCur] = false;
                BranchSubStepA(pre, nextTick, clearedMask, gateMask, boats, movingBoats, mIdx + 1, copyPlaced, anchors, maxPieceBudget, maxAnchorBudget, forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent, dests, nextHeadings, nextInTunnel, isEmerge, results);
            }
        }

        private static void BranchAnchorsAndSubStepB(
            PrecomputedLevel pre,
            int nextTick,
            int clearedMask,
            int gateMask,
            BoatSimState[] boats,
            List<int> movingSubA,
            List<int> anchorCandidates,
            int aIdx,
            Dictionary<Cell, PlacedPiece> placed,
            HashSet<Cell> anchors,
            int maxPieceBudget,
            int maxAnchorBudget,
            HashSet<TileKind> forbiddenMechanics,
            HashSet<Cell> forbiddenCells,
            bool forbidPlayerMerge,
            bool forbidCounterCurrent,
            List<SearchNode> results)
        {
            if (aIdx >= anchorCandidates.Count)
            {
                if (!TryProcessDocking(pre, boats)) return;

                // Sub-step B: boats that moved onto a Current with Wait==0 slide +1 tile
                var boostBoats = new List<int>(movingSubA.Count);
                for (int k = 0; k < movingSubA.Count; k++)
                {
                    int bi = movingSubA[k];
                    BoatSimState b = boats[bi];
                    if (CoreConstants.CurrentMaxExtraSteps > 0 && !b.Docked && !b.InTunnel && b.Wait == 0 &&
                        pre.Level.Grid[b.Pos.X, b.Pos.Y].Kind == TileKind.Current)
                    {
                        boostBoats.Add(bi);
                    }
                }

                if (boostBoats.Count == 0)
                {
                    int h = ComputeAdmissibleHeuristic(pre, placed, boats, forbiddenMechanics, forbiddenCells, forbidCounterCurrent);
                    if (h < Inf && placed.Count + h <= maxPieceBudget)
                    {
                        results.Add(new SearchNode(nextTick, boats, clearedMask, gateMask, placed, anchors, h));
                    }
                    return;
                }

                BranchSubStepB(
                    pre, nextTick, clearedMask, gateMask, boats, boostBoats, 0,
                    placed, anchors, maxPieceBudget, maxAnchorBudget,
                    forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent,
                    new Cell[boats.Length], new Dir[boats.Length], new bool[boats.Length], new bool[boats.Length],
                    results);
                return;
            }

            int biCand = anchorCandidates[aIdx];
            // Option 1: no anchor
            BranchAnchorsAndSubStepB(pre, nextTick, clearedMask, gateMask, boats, movingSubA, anchorCandidates, aIdx + 1, placed, anchors, maxPieceBudget, maxAnchorBudget, forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent, results);

            // Option 2: drop anchor (only if allowed)
            if (anchors.Count < maxAnchorBudget && (forbiddenMechanics == null || !forbiddenMechanics.Contains(TileKind.Empty)))
            {
                Cell apos = boats[biCand].Pos;
                if (!anchors.Contains(apos))
                {
                    var nextBoats = (BoatSimState[])boats.Clone();
                    nextBoats[biCand].Wait = CoreConstants.AnchorWaitTicks;
                    var nextAnchors = new HashSet<Cell>(anchors) { apos };
                    BranchAnchorsAndSubStepB(pre, nextTick, clearedMask, gateMask, nextBoats, movingSubA, anchorCandidates, aIdx + 1, placed, nextAnchors, maxPieceBudget, maxAnchorBudget, forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent, results);
                }
            }
        }

        private static void BranchSubStepB(
            PrecomputedLevel pre,
            int nextTick,
            int clearedMask,
            int gateMask,
            BoatSimState[] boats,
            List<int> boostBoats,
            int mIdx,
            Dictionary<Cell, PlacedPiece> placed,
            HashSet<Cell> anchors,
            int maxPieceBudget,
            int maxAnchorBudget,
            HashSet<TileKind> forbiddenMechanics,
            HashSet<Cell> forbiddenCells,
            bool forbidPlayerMerge,
            bool forbidCounterCurrent,
            Cell[] dests,
            Dir[] nextHeadings,
            bool[] nextInTunnel,
            bool[] isEmerge,
            List<SearchNode> results)
        {
            if (mIdx >= boostBoats.Count)
            {
                if (!ValidateSubStepCollisions(pre, boats, boostBoats, dests, nextInTunnel, isEmerge))
                    return;

                var nextBoats = (BoatSimState[])boats.Clone();
                int nextCleared = clearedMask;
                int nextGate = gateMask;

                for (int k = 0; k < boostBoats.Count; k++)
                {
                    int bi = boostBoats[k];
                    nextBoats[bi].Pos = dests[bi];
                    nextBoats[bi].Heading = nextHeadings[bi];
                    if (nextInTunnel[bi]) { nextBoats[bi].InTunnel = true; continue; }

                    Cell pos = nextBoats[bi].Pos;
                    Tile baseTile = pre.Level.Grid[pos.X, pos.Y];
                    if (anchors.Contains(pos)) nextBoats[bi].Wait = CoreConstants.AnchorWaitTicks;
                    else if (baseTile.Kind == TileKind.Hyacinth && pre.HyacinthIndex.TryGetValue(pos, out int hIdx))
                    {
                        int bit = 1 << hIdx;
                        if ((nextCleared & bit) == 0)
                        {
                            nextCleared |= bit;
                            nextBoats[bi].Wait = CoreConstants.HyacinthSlowTicks;
                        }
                    }
                    else if (baseTile.Kind == TileKind.Bell && baseTile.ChannelId >= 0 && baseTile.ChannelId < CoreConstants.MaxGateChannels)
                    {
                        nextGate ^= (1 << baseTile.ChannelId);
                    }
                }

                if (!TryProcessDocking(pre, nextBoats)) return;

                int h = ComputeAdmissibleHeuristic(pre, placed, nextBoats, forbiddenMechanics, forbiddenCells, forbidCounterCurrent);
                if (h < Inf && placed.Count + h <= maxPieceBudget)
                {
                    results.Add(new SearchNode(nextTick, nextBoats, nextCleared, nextGate, placed, anchors, h));
                }
                return;
            }

            // Reuse BranchSubStepA's per-cell movement logic on Sub-step B by creating a temporary wrapper list
            var temp = new List<SearchNode>();
            BranchSingleBoostMove(
                pre, nextTick, clearedMask, gateMask, boats, boostBoats, mIdx,
                placed, anchors, maxPieceBudget, maxAnchorBudget,
                forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent,
                dests, nextHeadings, nextInTunnel, isEmerge, results);
        }

        private static void BranchSingleBoostMove(
            PrecomputedLevel pre,
            int nextTick,
            int clearedMask,
            int gateMask,
            BoatSimState[] boats,
            List<int> boostBoats,
            int mIdx,
            Dictionary<Cell, PlacedPiece> placed,
            HashSet<Cell> anchors,
            int maxPieceBudget,
            int maxAnchorBudget,
            HashSet<TileKind> forbiddenMechanics,
            HashSet<Cell> forbiddenCells,
            bool forbidPlayerMerge,
            bool forbidCounterCurrent,
            Cell[] dests,
            Dir[] nextHeadings,
            bool[] nextInTunnel,
            bool[] isEmerge,
            List<SearchNode> results)
        {
            int biCur = boostBoats[mIdx];
            BoatSimState b = boats[biCur];
            Cell dest = b.Pos + b.Heading.Delta();
            if (!pre.Level.InBounds(dest)) return;
            if (forbiddenCells != null && forbiddenCells.Contains(dest)) return;

            Dir inSide = b.Heading.Opp();
            Tile baseT = pre.Level.Grid[dest.X, dest.Y];
            if (baseT.Kind == TileKind.Bank || baseT.Kind == TileKind.Mother) return;
            if (forbiddenMechanics != null && forbiddenMechanics.Contains(baseT.Kind)) return;

            if (baseT.Kind != TileKind.Empty)
            {
                if (!TryFollowFixedTile(baseT, inSide, gateMask, forbidCounterCurrent, out Dir outDir, out bool enterTunnel))
                    return;
                dests[biCur] = dest;
                nextHeadings[biCur] = outDir;
                nextInTunnel[biCur] = enterTunnel;
                isEmerge[biCur] = false;
                BranchSubStepB(pre, nextTick, clearedMask, gateMask, boats, boostBoats, mIdx + 1, placed, anchors, maxPieceBudget, maxAnchorBudget, forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent, dests, nextHeadings, nextInTunnel, isEmerge, results);
                return;
            }

            if (placed.TryGetValue(dest, out PlacedPiece existing))
            {
                if (existing.Sides.Length == 2 && (existing.Sides[0] == inSide || existing.Sides[1] == inSide))
                {
                    dests[biCur] = dest;
                    nextHeadings[biCur] = existing.Sides[0] == inSide ? existing.Sides[1] : existing.Sides[0];
                    nextInTunnel[biCur] = false;
                    isEmerge[biCur] = false;
                    BranchSubStepB(pre, nextTick, clearedMask, gateMask, boats, boostBoats, mIdx + 1, placed, anchors, maxPieceBudget, maxAnchorBudget, forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent, dests, nextHeadings, nextInTunnel, isEmerge, results);
                }
                else if (existing.Sides.Length == 3 && existing.MergeOut.HasValue && ContainsDir(existing.Sides, inSide) && inSide != existing.MergeOut.Value)
                {
                    dests[biCur] = dest;
                    nextHeadings[biCur] = existing.MergeOut.Value;
                    nextInTunnel[biCur] = false;
                    isEmerge[biCur] = false;
                    BranchSubStepB(pre, nextTick, clearedMask, gateMask, boats, boostBoats, mIdx + 1, placed, anchors, maxPieceBudget, maxAnchorBudget, forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent, dests, nextHeadings, nextInTunnel, isEmerge, results);
                }
                return;
            }

            if (placed.Count >= maxPieceBudget) return;
            for (int d = 0; d < 4; d++)
            {
                Dir outDir = AllDirs[d];
                if (outDir == inSide) continue;
                Cell nb = dest + outDir.Delta();
                if (!IsViableNeighbor(pre, nb, outDir.Opp())) continue;
                if (forbiddenCells != null && forbiddenCells.Contains(nb)) continue;

                var copyPlaced = new Dictionary<Cell, PlacedPiece>(placed);
                copyPlaced[dest] = new PlacedPiece(dest, inSide != outDir.Opp(), new[] { inSide, outDir });
                dests[biCur] = dest;
                nextHeadings[biCur] = outDir;
                nextInTunnel[biCur] = false;
                isEmerge[biCur] = false;
                BranchSubStepB(pre, nextTick, clearedMask, gateMask, boats, boostBoats, mIdx + 1, copyPlaced, anchors, maxPieceBudget, maxAnchorBudget, forbiddenMechanics, forbiddenCells, forbidPlayerMerge, forbidCounterCurrent, dests, nextHeadings, nextInTunnel, isEmerge, results);
            }
        }

        private static bool TryFollowFixedTile(Tile t, Dir inSide, int gateMask, bool forbidCounterCurrent, out Dir outDir, out bool enterTunnel)
        {
            outDir = Dir.E;
            enterTunnel = false;
            switch (t.Kind)
            {
                case TileKind.Current:
                    if (forbidCounterCurrent && t.FlowDir == Dir.W) return false;
                    if (!t.FlowDir.HasValue || inSide != t.FlowDir.Value.Opp()) return false;
                    outDir = t.FlowDir.Value;
                    return true;
                case TileKind.Gate:
                    if (t.Sides.Length != 2 || !t.HasSide(inSide)) return false;
                    if (t.ChannelId < 0 || t.ChannelId >= CoreConstants.MaxGateChannels) return false;
                    if ((gateMask & (1 << t.ChannelId)) == 0) return false;
                    outDir = t.Sides[0] == inSide ? t.Sides[1] : t.Sides[0];
                    return true;
                case TileKind.Culvert:
                    if (!t.OpenSide.HasValue || inSide != t.OpenSide.Value) return false;
                    outDir = inSide.Opp();
                    enterTunnel = true;
                    return true;
                case TileKind.Merge:
                    if (!t.MergeOut.HasValue || !t.HasSide(inSide) || inSide == t.MergeOut.Value) return false;
                    outDir = t.MergeOut.Value;
                    return true;
                default:
                    if (t.Sides.Length != 2 || !t.HasSide(inSide)) return false;
                    outDir = t.Sides[0] == inSide ? t.Sides[1] : t.Sides[0];
                    return true;
            }
        }

        private static bool ValidateSubStepCollisions(
            PrecomputedLevel pre,
            BoatSimState[] boats,
            List<int> moving,
            Cell[] dests,
            bool[] nextInTunnel,
            bool[] isEmerge)
        {
            var isMoving = new bool[boats.Length];
            for (int k = 0; k < moving.Count; k++) isMoving[moving[k]] = true;

            for (int k = 0; k < moving.Count; k++)
            {
                int i = moving[k];
                for (int j = 0; j < boats.Length; j++)
                {
                    if (i == j) continue;
                    if (!isMoving[j])
                    {
                        if (dests[i] == boats[j].Pos) return false;
                    }
                    else
                    {
                        if (dests[i] == dests[j]) return false;
                        if (!isEmerge[i] && !isEmerge[j] && dests[i] == boats[j].Pos && dests[j] == boats[i].Pos) return false;
                        if (nextInTunnel[i] && nextInTunnel[j] &&
                            pre.CulvertPartner.TryGetValue(dests[i], out Cell partner) && partner == dests[j]) return false;
                    }
                }
            }
            return true;
        }

        private static bool TryProcessDocking(PrecomputedLevel pre, BoatSimState[] boats)
        {
            bool prevAllDocked = true;
            for (int sIdx = 0; sIdx < pre.SlotCells.Length; sIdx++)
            {
                Cell slotPos = pre.SlotCells[sIdx];
                int occIdx = -1;
                for (int i = 0; i < boats.Length; i++)
                {
                    if (!boats[i].InTunnel && boats[i].Pos == slotPos) { occIdx = i; break; }
                }

                if (occIdx < 0) { prevAllDocked = false; continue; }
                if (boats[occIdx].Docked) continue;
                if (!prevAllDocked) { prevAllDocked = false; continue; }

                if (boats[occIdx].Heading != pre.SlotInDirs[sIdx]) return false;
                if (boats[occIdx].N != sIdx + 1) return false;

                boats[occIdx].Docked = true;
                boats[occIdx].Wait = 0;
            }
            return true;
        }

        private static bool CanAnchorAt(PrecomputedLevel pre, Dictionary<Cell, PlacedPiece> placed, Cell pos)
        {
            if (pre.NoAnchorCells.Contains(pos)) return false;
            if (placed.TryGetValue(pos, out PlacedPiece p))
            {
                return p.Sides != null && p.Sides.Length == 2 && p.Sides[0] == p.Sides[1].Opp();
            }
            Tile t = pre.Level.Grid[pos.X, pos.Y];
            return t.Kind == TileKind.Channel && t.Sides.Length == 2 && t.Sides[0] == t.Sides[1].Opp();
        }

        private static bool IsViableNeighbor(PrecomputedLevel pre, Cell nb, Dir entrySide)
        {
            if (nb.X <= 0 || nb.X >= pre.Width - 1 || nb.Y <= 0 || nb.Y >= pre.Height - 1) return false;
            Tile t = pre.Level.Grid[nb.X, nb.Y];
            if (t.Kind == TileKind.Bank || t.Kind == TileKind.Mother) return false;
            if (t.Kind == TileKind.Empty) return true;
            if (t.Kind == TileKind.Current) return t.FlowDir.HasValue && entrySide == t.FlowDir.Value.Opp();
            if (t.Kind == TileKind.Culvert) return t.OpenSide.HasValue && entrySide == t.OpenSide.Value;
            if (t.Kind == TileKind.Merge) return t.MergeOut.HasValue && t.HasSide(entrySide) && entrySide != t.MergeOut.Value;
            return t.HasSide(entrySide);
        }

        internal static bool AllDocked(BoatSimState[] boats)
        {
            for (int i = 0; i < boats.Length; i++) if (!boats[i].Docked) return false;
            return true;
        }

        internal static bool ContainsDir(Dir[] dirs, Dir target)
        {
            for (int i = 0; i < dirs.Length; i++) if (dirs[i] == target) return true;
            return false;
        }

        internal static Placement ToPlacement(Dictionary<Cell, PlacedPiece> placed, HashSet<Cell> anchors)
        {
            var p = new Placement();
            var keys = new List<Cell>(placed.Keys);
            keys.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
            for (int i = 0; i < keys.Count; i++) p.Pieces.Add(LevelCloning.ClonePiece(placed[keys[i]]));

            var aList = new List<Cell>(anchors);
            aList.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
            p.Anchors.AddRange(aList);
            return p;
        }

        internal static string CanonicalPlacementKey(Placement p)
        {
            var sb = new StringBuilder(128);
            var pieces = new List<PlacedPiece>(p.Pieces);
            pieces.Sort((a, b) => a.Pos.Y != b.Pos.Y ? a.Pos.Y.CompareTo(b.Pos.Y) : a.Pos.X.CompareTo(b.Pos.X));
            for (int i = 0; i < pieces.Count; i++)
            {
                var pc = pieces[i];
                sb.Append(pc.Pos.X).Append(',').Append(pc.Pos.Y).Append(':').Append(LevelCloning.SidesToString(pc.Sides));
                if (pc.MergeOut.HasValue) sb.Append('/').Append(LevelCloning.DirToChar(pc.MergeOut.Value));
                sb.Append(';');
            }
            sb.Append('|');
            var ancs = new List<Cell>(p.Anchors);
            ancs.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
            for (int i = 0; i < ancs.Count; i++) sb.Append(ancs[i].X).Append(',').Append(ancs[i].Y).Append(';');
            return sb.ToString();
        }

        internal static string BuildStateSignature(PrecomputedLevel pre, SearchNode n)
        {
            var sb = pre.SigBuilder;
            sb.Clear();
            sb.Append(n.ClearedHyacinthMask).Append('|').Append(n.GateMask).Append('|');
            for (int i = 0; i < n.Boats.Length; i++)
            {
                var b = n.Boats[i];
                sb.Append(b.Pos.X).Append(',').Append(b.Pos.Y).Append(',').Append((int)b.Heading).Append(',')
                  .Append(b.Wait).Append(',').Append(b.Docked ? '1' : '0').Append(b.InTunnel ? 'T' : 'W').Append(';');
            }
            sb.Append('|');
            var pKeys = new List<Cell>(n.Placed.Keys);
            pKeys.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
            for (int i = 0; i < pKeys.Count; i++)
            {
                var pc = n.Placed[pKeys[i]];
                sb.Append(pc.Pos.X).Append(',').Append(pc.Pos.Y).Append(':').Append(LevelCloning.SidesToString(pc.Sides));
                if (pc.MergeOut.HasValue) sb.Append('/').Append(LevelCloning.DirToChar(pc.MergeOut.Value));
                sb.Append(';');
            }
            sb.Append('|');
            var aKeys = new List<Cell>(n.Anchors);
            aKeys.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
            for (int i = 0; i < aKeys.Count; i++) sb.Append(aKeys[i].X).Append(',').Append(aKeys[i].Y).Append(';');
            return sb.ToString();
        }

        internal static void CollectUsedMechanics(Level level, RunResult run, Placement placement, HashSet<string> used)
        {
            if (placement.Anchors.Count > 0) used.Add("anchor");
            for (int i = 0; i < placement.Pieces.Count; i++)
            {
                if (placement.Pieces[i].Sides.Length == 3) used.Add("merge");
            }

            var visited = new HashSet<Cell>();
            for (int f = 0; f < run.Frames.Count; f++)
            {
                var fr = run.Frames[f];
                for (int b = 0; b < fr.Boats.Length; b++)
                {
                    visited.Add(fr.Boats[b].Pos);
                    if (fr.Boats[b].MidPos.HasValue)
                    {
                        Cell mp = fr.Boats[b].MidPos.Value;
                        visited.Add(mp);
                        if (level.Grid[mp.X, mp.Y].Kind == TileKind.Current)
                        {
                            used.Add("current");
                            if (level.Grid[mp.X, mp.Y].FlowDir == Dir.W) used.Add("counter_current");
                        }
                    }
                }
                if (fr.ClearedHyacinths != null && fr.ClearedHyacinths.Length > 0) used.Add("hyacinth");
                if (fr.RungBells != null && fr.RungBells.Length > 0) used.Add("bell");
            }

            foreach (Cell c in visited)
            {
                TileKind k = level.Grid[c.X, c.Y].Kind;
                if (k == TileKind.Gate) used.Add("gate");
                else if (k == TileKind.Culvert) used.Add("culvert");
                else if (k == TileKind.Merge) used.Add("fixed_merge");
            }
        }

        internal static bool PlacementObeysRestrictions(
            Level level, RunResult run, Placement placement,
            HashSet<TileKind> forbiddenMechanics, HashSet<Cell> forbiddenCells,
            bool forbidPlayerMerge, bool forbidCounterCurrent)
        {
            if (forbidPlayerMerge)
            {
                for (int i = 0; i < placement.Pieces.Count; i++)
                    if (placement.Pieces[i].Sides.Length == 3) return false;
            }
            for (int f = 0; f < run.Frames.Count; f++)
            {
                var fr = run.Frames[f];
                for (int b = 0; b < fr.Boats.Length; b++)
                {
                    Cell p = fr.Boats[b].Pos;
                    if (forbiddenCells != null && forbiddenCells.Contains(p)) return false;
                    Tile t = level.Grid[p.X, p.Y];
                    if (forbiddenMechanics != null && forbiddenMechanics.Contains(t.Kind)) return false;
                    if (forbidCounterCurrent && t.Kind == TileKind.Current && t.FlowDir == Dir.W) return false;
                }
            }
            return true;
        }
    }
}
