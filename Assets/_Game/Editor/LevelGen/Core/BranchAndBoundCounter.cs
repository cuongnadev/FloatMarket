// Algorithm 4.4: DFS có quay lui và cắt nhánh (branch and bound).
// Counts distinct shortest solutions up to maxSolutionsK using the same admissible 0-1 BFS
// heuristic as LevelSolverAStar, pruning whenever placedCount + h > shortestBudget.
// Tracks StatesExploredBeforeFirstSolution as the cognitive search-difficulty metric.
// Zero UnityEngine / UnityEditor dependencies.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using GheGame.Core;

namespace GheGame.Editor.LevelGen
{
    public sealed class BranchAndBoundResult
    {
        public bool TimedOut;
        public int SolutionsCounted;
        public int StatesExploredBeforeFirstSolution;
        public int TotalStatesExplored;
        public List<Placement> Solutions = new List<Placement>();
    }

    public static class BranchAndBoundCounter
    {
        public static BranchAndBoundResult CountSolutionsAndStates(
            Level level,
            int shortestBudget,
            int maxAnchorBudget,
            int maxSolutionsK,
            int timeoutMs,
            int nodeLimit = 60000)
        {
            var res = new BranchAndBoundResult();
            if (level == null || level.Grid == null) return res;

            var sw = Stopwatch.StartNew();
            var pre = new PrecomputedLevel(level);
            var initPlaced = new Dictionary<Cell, PlacedPiece>();
            var initAnchors = new HashSet<Cell>();

            int initH = LevelSolverAStar.ComputeAdmissibleHeuristic(pre, initPlaced, pre.InitialBoats);
            if (initH > shortestBudget) return res;

            var initNode = new SearchNode(0, pre.InitialBoats, 0, pre.InitialGateMask, initPlaced, initAnchors, initH);
            var foundKeys = new HashSet<string>();
            var visited = new HashSet<string>();
            bool foundFirst = false;

            DfsBranchAndBound(
                pre, initNode, shortestBudget, maxAnchorBudget,
                maxSolutionsK, timeoutMs, nodeLimit, sw,
                foundKeys, visited, ref foundFirst, res);

            if (!foundFirst)
            {
                res.StatesExploredBeforeFirstSolution = res.TotalStatesExplored;
            }
            return res;
        }

        private static void DfsBranchAndBound(
            PrecomputedLevel pre,
            SearchNode node,
            int shortestBudget,
            int maxAnchorBudget,
            int maxSolutionsK,
            int timeoutMs,
            int nodeLimit,
            Stopwatch sw,
            HashSet<string> foundKeys,
            HashSet<string> visited,
            ref bool foundFirst,
            BranchAndBoundResult res)
        {
            if (res.SolutionsCounted >= maxSolutionsK) return;
            if ((res.TotalStatesExplored & 63) == 0 && (sw.ElapsedMilliseconds >= timeoutMs || res.TotalStatesExplored >= nodeLimit))
            {
                if (sw.ElapsedMilliseconds >= timeoutMs) res.TimedOut = true;
                return;
            }

            // Branch-and-bound admissible lower-bound cut
            if (node.Placed.Count + node.Heuristic > shortestBudget) return;

            res.TotalStatesExplored++;
            if (!foundFirst) res.StatesExploredBeforeFirstSolution = res.TotalStatesExplored;

            string sig = LevelSolverAStar.BuildStateSignature(pre, node);
            if (!visited.Add(sig)) return;

            if (LevelSolverAStar.AllDocked(node.Boats))
            {
                Placement placement = LevelSolverAStar.ToPlacement(node.Placed, node.Anchors);
                string key = LevelSolverAStar.CanonicalPlacementKey(placement);
                if (foundKeys.Add(key))
                {
                    RunResult verify = Simulation.Run(pre.Level, placement);
                    if (verify.Outcome == Outcome.Won)
                    {
                        foundFirst = true;
                        res.Solutions.Add(placement);
                        res.SolutionsCounted++;
                    }
                }
                return;
            }

            if (node.Tick >= pre.Level.MaxTicks) return;

            List<SearchNode> children = LevelSolverAStar.ExpandOneTick(
                pre, node, shortestBudget, maxAnchorBudget,
                null, null, false, false);

            // Order children by smaller estimated total cost f = g + h first
            children.Sort((a, b) =>
            {
                int fa = a.Placed.Count + a.Heuristic;
                int fb = b.Placed.Count + b.Heuristic;
                return fa != fb ? fa.CompareTo(fb) : a.Heuristic.CompareTo(b.Heuristic);
            });

            for (int i = 0; i < children.Count; i++)
            {
                if (res.SolutionsCounted >= maxSolutionsK || res.TimedOut || res.TotalStatesExplored >= nodeLimit) return;
                DfsBranchAndBound(
                    pre, children[i], shortestBudget, maxAnchorBudget,
                    maxSolutionsK, timeoutMs, nodeLimit, sw,
                    foundKeys, visited, ref foundFirst, res);
            }
        }
    }
}
