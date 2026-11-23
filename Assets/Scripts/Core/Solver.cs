using System;
using System.Collections.Generic;

namespace Mahjong
{
    /// <summary>
    /// Finds a way to clear a board with plain matches, respecting frozen tiles (they thaw when a touching
    /// tile is removed). Heuristic greedy play with randomised restarts. If it returns a sequence, that
    /// sequence is a real, checked solution. Used so abilities, shuffles and hints never leave the
    /// player with an impossible board.
    /// </summary>
    public static class Solver
    {
        /// <summary>Time budget per call, so a dead-end board can't stall the game (phones are slower than this machine).</summary>
        public static int MaxMilliseconds = 120;

        public static List<(int a, int b)> Solve(Board board, bool[] present, bool[] frozen, int[] kinds, int tries, int seed, int maxMs = -1)
        {
            if (maxMs < 0) maxMs = MaxMilliseconds;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int n = board.Count;
            var temp = new bool[n];
            var fz = new bool[n];
            var free = new List<int>();
            var byKind = new Dictionary<int, List<int>>();
            var remainingOfKind = new Dictionary<int, int>();
            var seq = new List<(int, int)>();
            var rnd = new Random(seed);
            var score = new float[n];

            for (int attempt = 0; attempt < tries; attempt++)
            {
                if (attempt > 0 && clock.ElapsedMilliseconds > maxMs) break;
                int left = 0;
                remainingOfKind.Clear();
                for (int i = 0; i < n; i++)
                {
                    temp[i] = present[i]; fz[i] = frozen != null && frozen[i];
                    if (temp[i]) { left++; remainingOfKind.TryGetValue(kinds[i], out int c); remainingOfKind[kinds[i]] = c + 1; }
                }
                seq.Clear();
                float noise = attempt == 0 ? 0f : 0.6f + 0.15f * Math.Min(attempt, 20);
                while (left > 0)
                {
                    byKind.Clear();
                    for (int i = 0; i < n; i++)
                    {
                        if (!temp[i] || fz[i] || !board.IsFree(i, temp)) continue;
                        if (!byKind.TryGetValue(kinds[i], out var l)) byKind[kinds[i]] = l = new List<int>();
                        l.Add(i);
                    }
                    // 1) Safe moves: every remaining tile of a kind is free -> clear them all, it can never hurt.
                    bool safe = false;
                    foreach (var kv in byKind)
                    {
                        var g = kv.Value;
                        if (g.Count >= 2 && g.Count % 2 == 0 && g.Count == remainingOfKind[kv.Key])
                        {
                            for (int p = 0; p + 1 < g.Count; p += 2) Take(board, g[p], g[p + 1], temp, fz, seq);
                            remainingOfKind[kv.Key] -= g.Count; left -= g.Count; safe = true;
                            break;
                        }
                    }
                    if (safe) continue;
                    // 2) Otherwise pick the pair that unblocks the most, with some randomness on restarts.
                    int bestA = -1, bestB = -1; float best = float.MinValue;
                    foreach (var kv in byKind)
                    {
                        var g = kv.Value;
                        if (g.Count < 2) continue;
                        foreach (int i in g) score[i] = Unblock(board, i, temp, fz) + (float)rnd.NextDouble() * noise * 3f;
                        g.Sort((x, y) => score[y].CompareTo(score[x]));
                        // with 3 free of 4 remaining, keeping the weakest back is usually right
                        float s = score[g[0]] + score[g[1]] + (g.Count == 3 ? 0.5f : 0f);
                        if (s > best) { best = s; bestA = g[0]; bestB = g[1]; }
                    }
                    if (bestA < 0) break;
                    Take(board, bestA, bestB, temp, fz, seq);
                    remainingOfKind[kinds[bestA]] -= 2; left -= 2;
                }
                if (left == 0) return new List<(int a, int b)>(seq);
            }
            return null;
        }

        static void Take(Board board, int a, int b, bool[] temp, bool[] fz, List<(int, int)> seq)
        {
            temp[a] = temp[b] = false;
            foreach (int j in board.Touching(a)) fz[j] = false;
            foreach (int j in board.Touching(b)) fz[j] = false;
            seq.Add((a, b));
        }

        /// <summary>How much removing this tile helps: tiles it covers, side neighbours it blocks, ice it thaws, height.</summary>
        static float Unblock(Board board, int i, bool[] temp, bool[] fz)
        {
            float s = board.Slots[i].z * 0.6f;
            foreach (int j in board.Touching(i))
            {
                if (!temp[j]) continue;
                if (board.Slots[j].z < board.Slots[i].z) s += 2f;      // something underneath
                else if (board.Slots[j].z == board.Slots[i].z) s += 0.7f; // a side neighbour
                if (fz[j]) s += 1.2f;
            }
            return s;
        }

        /// <summary>Check that a sequence really clears the board under the rules (used by the level validator).</summary>
        public static bool Verify(Board board, bool[] present, bool[] frozen, int[] kinds, List<(int a, int b)> seq)
        {
            int n = board.Count;
            var temp = (bool[])present.Clone();
            var fz = frozen != null ? (bool[])frozen.Clone() : new bool[n];
            foreach (var (a, b) in seq)
            {
                if (a == b || !temp[a] || !temp[b] || kinds[a] != kinds[b]) return false;
                if (fz[a] || fz[b] || !board.IsFree(a, temp) || !board.IsFree(b, temp)) return false;
                temp[a] = temp[b] = false;
                foreach (int j in board.Touching(a)) fz[j] = false;
                foreach (int j in board.Touching(b)) fz[j] = false;
            }
            for (int i = 0; i < n; i++) if (temp[i]) return false;
            return true;
        }
    }
}
