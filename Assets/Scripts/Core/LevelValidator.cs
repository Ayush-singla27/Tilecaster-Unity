using System;
using System.Collections.Generic;
using System.Text;

namespace Mahjong
{
    /// <summary>
    /// Checks that no level is "wrong": the layout is sound, every deal can be finished without abilities within
    /// the move limit, 3 stars are reachable, and no ability or shuffle can turn a solvable board into a dead end.
    /// </summary>
    public static class LevelValidator
    {
        /// <summary>Static checks for every level. Returns a report; "ALL OK" in the first line when clean.</summary>
        public static string ValidateAll(int from = 1, int to = -1)
        {
            if (to < 0) to = LevelDatabase.Count;
            var sb = new StringBuilder();
            int bad = 0;
            for (int n = from; n <= to; n++)
            {
                var problems = Validate(LevelDatabase.Get(n));
                if (problems.Count > 0) { bad++; sb.Append("L").Append(n).Append(": ").Append(string.Join("; ", problems)).Append('\n'); }
            }
            return (bad == 0 ? "ALL OK " : bad + " LEVELS WITH PROBLEMS ") + "(" + (to - from + 1) + " checked)\n" + sb;
        }

        public static List<string> Validate(LevelConfig lv)
        {
            var p = new List<string>();
            GameState st;
            try { st = new GameState(lv, lv.Seed); }
            catch (Exception e) { p.Add("deal failed: " + e.Message); return p; }
            var B = st.Board;
            int n = B.Count;

            // layout: even count, no overlapping tiles on a layer, nothing floating
            if (n % 2 != 0) p.Add("odd tile count " + n);
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    Slot a = B.Slots[i], b = B.Slots[j];
                    if (a.z == b.z && Math.Abs(a.x - b.x) < 2 && Math.Abs(a.y - b.y) < 2) p.Add("overlap " + i + "/" + j);
                }
            for (int i = 0; i < n; i++)
            {
                Slot s = B.Slots[i];
                if (s.z == 0) continue;
                bool supported = false;
                for (int j = 0; j < n && !supported; j++)
                {
                    Slot u = B.Slots[j];
                    if (u.z == s.z - 1 && Math.Abs(u.x - s.x) < 2 && Math.Abs(u.y - s.y) < 2) supported = true;
                }
                if (!supported) p.Add("floating tile " + i);
            }

            // every kind appears an even number of times
            var counts = new Dictionary<int, int>();
            foreach (int k in B.Kinds) { counts.TryGetValue(k, out int c); counts[k] = c + 1; }
            foreach (var kv in counts) if (kv.Value % 2 != 0) p.Add("kind " + kv.Key + " appears " + kv.Value + " times");

            // there's a first move
            if (B.FreePairs().Count == 0) p.Add("no opening move");

            // the built-in solution clears the board with plain matches inside the move limit (ice respected)
            var sol = new List<(int a, int b)>(st.Solution);
            if (!Solver.Verify(B, B.Present, B.Frozen, B.Kinds, sol)) p.Add("built-in solution invalid");
            if (sol.Count > st.MoveLimit) p.Add("move limit " + st.MoveLimit + " < pairs " + sol.Count);

            // ice and power tiles where intended
            int fz = 0; foreach (bool f in B.Frozen) if (f) fz++;
            if (fz != lv.FrozenTiles) p.Add("ice " + fz + "/" + lv.FrozenTiles);
            int powers = 0; for (int i = 0; i < n; i++) if (st.Power[i] >= 0) powers++;
            int wantPowers = 0; foreach (int c in lv.PowerTiles) wantPowers += c;
            if (powers != wantPowers) p.Add("power tiles " + powers + "/" + wantPowers);

            // star targets are ordered and reachable
            if (!(lv.Par3 > 0 && lv.Par3 < lv.Par2 && lv.Par2 <= st.MoveLimit)) p.Add("bad star targets " + lv.Par3 + "/" + lv.Par2 + "/" + st.MoveLimit);
            else
            {
                int bestMoves = int.MaxValue;
                for (int k = 0; k < 40 && bestMoves > lv.Par3; k++)
                {
                    var r = AutoPlayer.Play(lv, lv.Seed, true, k * 977 + 13);
                    if (r.Cleared) bestMoves = Math.Min(bestMoves, r.Moves);
                }
                if (bestMoves > lv.Par3) p.Add("3 stars not reached by bot (best " + (bestMoves == int.MaxValue ? "-" : bestMoves.ToString()) + ", par3 " + lv.Par3 + ")");
            }
            return p;
        }

        /// <summary>
        /// Random play with every ability and shuffles. Whenever the board could be cleared before an ability or
        /// shuffle, it must still be clearable after. Returns violations (empty report = safe).
        /// </summary>
        public static string Fuzz(int from, int to, int runsPerLevel, int seed = 1)
        {
            var sb = new StringBuilder();
            int actions = 0, checkedActions = 0, violations = 0;
            var rnd = new Random(seed);
            for (int n = from; n <= to; n++)
            {
                var lv = LevelDatabase.Get(n);
                for (int run = 0; run < runsPerLevel; run++)
                {
                    var st = new GameState(lv, lv.Seed) { MoveLimit = 100000 };
                    var B = st.Board;
                    for (int a = 0; a < GameState.AbilityCount; a++) st.Charges[a] = 3;
                    st.Shuffles = 2;
                    for (int step = 0; step < 400 && B.Remaining > 0; step++)
                    {
                        var pairs = B.FreePairs();
                        int roll = rnd.Next(100);
                        string what = null;
                        bool before = roll < 30 && st.SolveNow(40) != null;
                        if (roll < 30)
                        {
                            int kind = rnd.Next(5);
                            var present = new List<int>(); for (int i = 0; i < B.Count; i++) if (B.Present[i]) present.Add(i);
                            var free = B.FreeTiles();
                            ActionResult r = null;
                            if (kind == 0 && st.Charges[0] > 0) { what = "Bomb"; r = st.Bomb(present[rnd.Next(present.Count)]); }
                            else if (kind == 1 && st.Charges[1] > 0) { what = "Seeker"; r = st.Seek(present[rnd.Next(present.Count)]); }
                            else if (kind == 2 && st.Charges[2] > 0 && free.Count >= 2) { what = "Wild"; int x = free[rnd.Next(free.Count)], y; do y = free[rnd.Next(free.Count)]; while (y == x); if (B.Kinds[x] == B.Kinds[y]) what = null; else r = st.Wild(x, y); }
                            else if (kind == 3 && st.Charges[3] > 0) { what = "Sweep"; r = st.Sweep(); }
                            else if (kind == 4 && st.Shuffles > 0) { what = "Shuffle"; r = st.Shuffle(); }
                            if (what != null && r != null && r.Ok)
                            {
                                actions++;
                                if (before)
                                {
                                    checkedActions++;
                                    var kn = st.KnownSolution;
                                    string knState = kn == null ? "null" : Solver.Verify(B, B.Present, B.Frozen, B.Kinds, kn) ? "valid" : "INVALID";
                                    if (B.Remaining > 0 && st.SolveNow(80) == null &&
                                        Solver.Solve(B, B.Present, B.Frozen, B.Kinds, 2000, rnd.Next(), 5000) == null)
                                    {
                                        violations++;
                                        if (violations <= 20) sb.Append("L").Append(n).Append(" run ").Append(run).Append(" step ").Append(step).Append(": ").Append(what).Append(" left a dead end (").Append(r.Message ?? "").Append(") known=").Append(knState).Append('\n');
                                    }
                                }
                                continue;
                            }
                        }
                        if (pairs.Count == 0)
                        {
                            if (st.Shuffles > 0 && st.Shuffle().Ok) continue;
                            break;
                        }
                        var pk = pairs[rnd.Next(pairs.Count)];
                        st.Match(pk.a, pk.b);
                    }
                }
            }
            return "abilities/shuffles used " + actions + ", checked from a solvable board " + checkedActions + ", dead ends created " + violations + "\n" + sb;
        }
    }
}
