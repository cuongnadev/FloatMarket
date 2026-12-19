// Algorithm 4.1: Random self-avoiding walk với quay lui (randomized DFS).
// Generates a random non-self-intersecting path on the interior open grid from start to goal,
// backtracking deterministically when stuck. Zero UnityEngine / UnityEditor dependencies.

using System;
using System.Collections.Generic;
using GheGame.Core;

namespace GheGame.Editor.LevelGen
{
    public static class RandomSawPathGenerator
    {
        private static readonly Dir[] AllDirs = { Dir.N, Dir.E, Dir.S, Dir.W };

        /// <summary>
        /// Generates a single self-avoiding path from start to goal staying within interior water bounds [1..w-2, 1..h-2].
        /// </summary>
        public static List<Cell> GeneratePath(
            int width,
            int height,
            Cell start,
            Dir startHeading,
            Cell goal,
            HashSet<Cell> blocked,
            int minLength,
            int maxLength,
            float turnProbability,
            int maxBacktracks,
            Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (minLength < 1) minLength = 1;
            if (maxLength < minLength) maxLength = minLength;

            var visited = new HashSet<Cell> { start };
            var path = new List<Cell>(maxLength + 1) { start };
            int backtracks = 0;

            bool ok = DfsWalk(
                width, height, start, startHeading, goal,
                blocked, minLength, maxLength, turnProbability,
                maxBacktracks, rng, visited, path, ref backtracks);

            return ok ? path : null;
        }

        private static bool DfsWalk(
            int width,
            int height,
            Cell current,
            Dir heading,
            Cell goal,
            HashSet<Cell> blocked,
            int minLength,
            int maxLength,
            float turnProbability,
            int maxBacktracks,
            Random rng,
            HashSet<Cell> visited,
            List<Cell> path,
            ref int backtracks)
        {
            if (current == goal)
            {
                return path.Count >= minLength && path.Count <= maxLength;
            }

            if (path.Count >= maxLength) return false;

            int remainingSteps = maxLength - path.Count;
            int manhattan = Math.Abs(goal.X - current.X) + Math.Abs(goal.Y - current.Y);
            if (manhattan > remainingSteps) return false;

            // Build candidate next directions honoring turnProbability
            var candidates = new List<Dir>(4);
            for (int i = 0; i < 4; i++)
            {
                Dir d = AllDirs[i];
                if (path.Count == 1 && d != heading) continue; // Respect boat starting heading
                Cell next = current + d.Delta();
                if (next.X < 1 || next.X > width - 2 || next.Y < 1 || next.Y > height - 2) continue;
                if (visited.Contains(next)) continue;
                if (next != goal && blocked != null && blocked.Contains(next)) continue;
                candidates.Add(d);
            }

            if (candidates.Count == 0)
            {
                backtracks++;
                return false;
            }

            // Order candidates: prefer straight or turning based on turnProbability, shuffling ties deterministically
            bool preferTurn = rng.NextDouble() < turnProbability;
            var scored = new List<(Dir dir, double score)>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                Dir d = candidates[i];
                Cell next = current + d.Delta();
                int nextDist = Math.Abs(goal.X - next.X) + Math.Abs(goal.Y - next.Y);
                bool isTurn = d != heading;
                double bias = (isTurn == preferTurn) ? 0.65 : 0.0;
                // Mild pull toward goal while keeping randomness for non-straight detours
                double distBonus = nextDist < manhattan ? 0.25 : 0.0;
                double score = bias + distBonus + rng.NextDouble() * 0.9;
                scored.Add((d, score));
            }
            scored.Sort((a, b) => b.score.CompareTo(a.score));

            for (int i = 0; i < scored.Count; i++)
            {
                if (backtracks > maxBacktracks) return false;
                Dir nextDir = scored[i].dir;
                Cell next = current + nextDir.Delta();

                visited.Add(next);
                path.Add(next);

                if (DfsWalk(width, height, next, nextDir, goal, blocked, minLength, maxLength, turnProbability, maxBacktracks, rng, visited, path, ref backtracks))
                {
                    return true;
                }

                path.RemoveAt(path.Count - 1);
                visited.Remove(next);
                backtracks++;
            }

            return false;
        }

        /// <summary>
        /// Samples 1..3 boat starts + SAW paths converging on the dock entry bottleneck (slotLast.X - 1, dockY).
        /// For multi-boat levels, intentionally places Boat 2/3 closer to the dock or on flanking rows to create order inversion.
        /// </summary>
        public static List<(int x, int y, Dir dir, List<Cell> path)> GenerateMultiBoatPaths(
            int width,
            int height,
            int dockY,
            int boatCount,
            ChapterGenSettings settings,
            Random rng)
        {
            int entryX = Math.Max(3, width - 2 - boatCount);
            Cell entry = new Cell(entryX, dockY);

            var results = new List<(int x, int y, Dir dir, List<Cell> path)>(boatCount);
            var usedStarts = new HashSet<Cell>();

            for (int i = 0; i < boatCount; i++)
            {
                int startY;
                int startX;
                Dir dir = Dir.E;

                if (boatCount == 1)
                {
                    startX = 1;
                    startY = (dockY <= height / 2) ? Math.Min(height - 2, dockY + 2 + rng.Next(0, 2)) : Math.Max(1, dockY - 2 - rng.Next(0, 2));
                }
                else if (i == 0)
                {
                    // Boat 1 starts farther west on an upper or middle row
                    startX = 1;
                    startY = Math.Max(1, dockY - 2);
                }
                else if (i == 1)
                {
                    // Boat 2 starts closer (order inversion) on dock row or lower row
                    startX = Math.Min(entryX - 2, 2 + rng.Next(1, 3));
                    startY = (rng.Next(0, 2) == 0) ? dockY : Math.Min(height - 2, dockY + 2);
                }
                else
                {
                    // Boat 3 starts flanked on the remaining row
                    startX = Math.Min(entryX - 2, 1 + rng.Next(1, 3));
                    startY = Math.Min(height - 2, dockY + 2 + (i % 2));
                }

                startX = Math.Max(1, Math.Min(entryX - 2, startX));
                startY = Math.Max(1, Math.Min(height - 2, startY));
                Cell start = new Cell(startX, startY);
                while (usedStarts.Contains(start) && start.Y > 1) start = new Cell(start.X, start.Y - 1);
                while (usedStarts.Contains(start) && start.Y < height - 2) start = new Cell(start.X, start.Y + 1);
                usedStarts.Add(start);

                int minLen = Math.Max(Math.Abs(entry.X - start.X) + Math.Abs(entry.Y - start.Y) + 1, settings.sawMinLength);
                int maxLen = Math.Max(minLen + 2, settings.sawMaxLength);

                List<Cell> path = GeneratePath(
                    width, height, start, dir, entry, usedStarts,
                    minLen, maxLen, settings.sawTurnProbability, settings.sawMaxBacktracks, rng);

                if (path == null)
                {
                    // Fallback deterministic L-shape path if random SAW hit backtrack budget
                    path = BuildFallbackManhattanPath(start, entry);
                }

                results.Add((start.X, start.Y, dir, path));
            }

            return results;
        }

        private static List<Cell> BuildFallbackManhattanPath(Cell start, Cell goal)
        {
            var path = new List<Cell> { start };
            Cell cur = start;
            while (cur.X != goal.X)
            {
                cur = new Cell(cur.X + Math.Sign(goal.X - cur.X), cur.Y);
                path.Add(cur);
            }
            while (cur.Y != goal.Y)
            {
                cur = new Cell(cur.X, cur.Y + Math.Sign(goal.Y - cur.Y));
                path.Add(cur);
            }
            return path;
        }
    }
}
