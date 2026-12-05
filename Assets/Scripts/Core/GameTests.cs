using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Mahjong
{
    /// <summary>
    /// Rule tests for every ability and tool, run on real levels. Returns a report; failures are listed.
    /// Run in batches of levels (Unity bridge calls should stay under ~20 s).
    /// </summary>
    public static class GameTests
    {
        static int pass, fail;
        static StringBuilder log;
        static readonly Dictionary<string, int> counts = new Dictionary<string, int>();

        static void Check(bool ok, string test, int level, string detail = "")
        {
            counts.TryGetValue(test, out int c); counts[test] = c + 1;
            if (ok) { pass++; return; }
            fail++;
            if (fail <= 40) log.Append("FAIL ").Append(test).Append(" L").Append(level).Append(' ').Append(detail).Append('\n');
        }

        static bool KindsEven(Board b)
        {
            var c = new Dictionary<int, int>();
            for (int i = 0; i < b.Count; i++) if (b.Present[i]) { c.TryGetValue(b.Kinds[i], out int k); c[b.Kinds[i]] = k + 1; }
            return c.Values.All(v => v % 2 == 0);
        }

        static bool FrozenOnlyPresent(Board b)
        {
            for (int i = 0; i < b.Count; i++) if (b.Frozen[i] && !b.Present[i]) return false;
            return true;
        }

        static string Sig(Board b)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < b.Count; i++) sb.Append(b.Present[i] ? (char)('A' + b.Kinds[i]) : '.').Append(b.Frozen[i] ? '*' : ' ');
            return sb.ToString();
        }

        /// <summary>Play part of the known solution so the board is mid-game (and still solvable).</summary>
        static GameState MidGame(LevelConfig lv, Random rnd, double frac)
        {
            var st = new GameState(lv, lv.Seed);
            var sol = st.Solution.ToArray();
            int steps = (int)(sol.Length * frac);
            for (int i = 0; i < steps; i++) st.Match(sol[i].Item1, sol[i].Item2);
            return st;
        }

        public static string Run(int from, int to, int seed = 1)
        {
            pass = fail = 0; log = new StringBuilder(); counts.Clear();
            var rnd = new Random(seed);
            for (int n = from; n <= to; n++)
            {
                var lv = LevelDatabase.Get(n);

                // ---- Match rules, any two of a kind, frozen and blocked tiles, move counting
                {
                    var st = new GameState(lv, lv.Seed); var B = st.Board;
                    var free = B.FreeTiles();
                    bool crossTested = false, diffTested = false;
                    var partner = new Dictionary<int, int>();
                    foreach (var p in st.Solution) { partner[p.a] = p.b; partner[p.b] = p.a; }
                    foreach (int a in free) foreach (int b in free)
                    {
                        if (a >= b) continue;
                        if (!crossTested && B.Kinds[a] == B.Kinds[b] && partner[a] != b)
                        {
                            var s2 = new GameState(lv, lv.Seed); int mu = s2.MovesUsed;
                            var r = s2.Match(a, b);
                            Check(r.Ok && !s2.Board.Present[a] && !s2.Board.Present[b] && s2.MovesUsed == mu + 1, "match-any-two-of-a-kind", n, r.Message);
                            crossTested = true;
                        }
                        if (!diffTested && B.Kinds[a] != B.Kinds[b])
                        {
                            var s2 = new GameState(lv, lv.Seed);
                            var r = s2.Match(a, b);
                            Check(!r.Ok && s2.Board.Remaining == B.Count && s2.MovesUsed == 0, "match-rejects-different-kinds", n);
                            diffTested = true;
                        }
                    }
                    for (int i = 0; i < B.Count; i++)
                        if (!B.IsFree(i))
                        {
                            int twin = -1;
                            for (int j = 0; j < B.Count; j++) if (j != i && B.Kinds[j] == B.Kinds[i]) { twin = j; break; }
                            var r = st.Match(i, twin);
                            Check(!r.Ok, "match-rejects-blocked-tile", n);
                            break;
                        }
                    for (int i = 0; i < B.Count; i++)
                        if (B.Frozen[i] && B.IsFree(i))
                        {
                            int twin = -1;
                            for (int j = 0; j < B.Count; j++) if (j != i && B.Kinds[j] == B.Kinds[i] && B.IsPickable(j)) { twin = j; break; }
                            if (twin < 0) break;
                            var r = st.Match(i, twin);
                            Check(!r.Ok && B.Present[i], "match-rejects-frozen-tile", n);
                            break;
                        }
                }

                // ---- Full solution: win, move limit, ice thaw, power tiles grant abilities
                {
                    var st = new GameState(lv, lv.Seed); var B = st.Board;
                    int powers = 0; for (int i = 0; i < B.Count; i++) if (st.Power[i] >= 0) powers++;
                    var startCharges = (int[])st.Charges.Clone();
                    int granted = 0; bool thawOk = true, grantOk = true;
                    foreach (var p in st.Solution.ToArray())
                    {
                        var before = st.Charges.Sum();
                        bool pa = st.HasPower(p.a), pb = st.HasPower(p.b);
                        var r = st.Match(p.a, p.b);
                        if (!r.Ok) { thawOk = false; break; }
                        foreach (int t in r.Thawed)
                            if (!(B.Touching(t).Contains(p.a) || B.Touching(t).Contains(p.b))) thawOk = false;
                        int expect = (pa ? 1 : 0) + (pb ? 1 : 0);
                        if (r.Granted.Count != expect || st.Charges.Sum() != before + expect) grantOk = false;
                        granted += r.Granted.Count;
                    }
                    Check(B.Remaining == 0, "solution-clears-board", n);
                    Check(st.MovesUsed == st.Pairs && st.MovesUsed <= st.MoveLimit, "solution-within-move-limit", n, st.MovesUsed + "/" + st.MoveLimit);
                    Check(thawOk, "ice-thaws-only-from-touching-tiles", n);
                    Check(grantOk && granted == powers, "power-tiles-grant-abilities", n, granted + "/" + powers);
                    Check(!B.Frozen.Any(f => f), "no-ice-left-after-win", n);
                }

                // ---- Abilities and tools on a mid-game board
                for (int rep = 0; rep < 2; rep++)
                {
                    double frac = 0.15 + 0.5 * rnd.NextDouble();

                    // Bomb
                    {
                        var st = MidGame(lv, rnd, frac); var B = st.Board; st.Charges[0] = 1;
                        var present = Enumerable.Range(0, B.Count).Where(i => B.Present[i]).ToList();
                        int c = present[rnd.Next(present.Count)];
                        var preview = st.BombTargets(c);
                        var uncovered = new HashSet<int>(present.Where(i => !B.IsCovered(i)));
                        int mu = st.MovesUsed;
                        var r = st.Bomb(c);
                        Check(r.Ok && r.Removed.Count == preview.Count && preview.SetEquals(r.Removed), "bomb-matches-preview", n, "ok=" + r.Ok + " msg=" + r.Message + " preview=" + preview.Count + " removed=" + r.Removed.Count + " extraRemoved=" + string.Join(",", r.Removed.Where(x => !preview.Contains(x))) + " missing=" + string.Join(",", preview.Where(x => !r.Removed.Contains(x))));
                        int gotB = r.Granted.Count(x => x == Ability.Bomb);
                        Check(st.Charges[0] == gotB && st.MovesUsed == mu + 1, "bomb-costs-1-charge-1-move", n);
                        Check(KindsEven(B) && FrozenOnlyPresent(B), "bomb-keeps-pairs", n);
                        Check(B.Remaining == 0 || st.SolveNow() != null, "bomb-no-dead-end", n);
                        if (st.Charges[0] == 0 && B.Remaining > 0)
                        {
                            var left = Enumerable.Range(0, B.Count).First(i => B.Present[i]);
                            Check(!st.Bomb(left).Ok, "bomb-needs-charge", n);
                        }
                    }
                    // Seeker on a buried (or frozen) tile
                    {
                        var st = MidGame(lv, rnd, frac); var B = st.Board; st.Charges[1] = 1;
                        var buried = Enumerable.Range(0, B.Count).Where(i => B.Present[i] && (!B.IsFree(i) || B.Frozen[i])).ToList();
                        if (buried.Count > 0)
                        {
                            int t = buried[rnd.Next(buried.Count)]; int k = B.Kinds[t]; int mu = st.MovesUsed;
                            var r = st.Seek(t);
                            Check(r.Ok && r.Removed.Count == 2 && r.Removed.Contains(t) && r.Removed.All(x => B.Kinds[x] == k), "seeker-removes-tile-and-a-twin", n);
                            Check(st.Charges[1] == r.Granted.Count(x => x == Ability.Seeker) && st.MovesUsed == mu + 1 && KindsEven(B), "seeker-cost-and-pairs", n);
                            Check(B.Remaining == 0 || st.SolveNow() != null, "seeker-no-dead-end", n);
                        }
                        if (st.Charges[1] == 0 && B.Remaining > 0)
                            Check(!st.Seek(Enumerable.Range(0, B.Count).First(i => B.Present[i])).Ok, "seeker-needs-charge", n);
                    }
                    // Wild
                    {
                        var st = MidGame(lv, rnd, frac); var B = st.Board; st.Charges[2] = 1;
                        var free = B.FreeTiles();
                        var pairs = new List<(int, int)>();
                        foreach (int a in free) foreach (int b in free) if (a < b && B.Kinds[a] != B.Kinds[b]) pairs.Add((a, b));
                        if (pairs.Count > 0)
                        {
                            var (a, b) = pairs[rnd.Next(pairs.Count)]; int mu = st.MovesUsed;
                            var r = st.Wild(a, b);
                            if (r.Ok)
                            {
                                Check(!B.Present[a] && !B.Present[b] && st.Charges[2] == r.Granted.Count(x => x == Ability.Wild) && st.MovesUsed == mu + 1, "wild-removes-both-cost", n);
                                Check(KindsEven(B), "wild-relabels-to-keep-pairs", n);
                                Check(B.Remaining == 0 || st.SolveNow() != null, "wild-no-dead-end", n);
                            }
                            else Check(st.Charges[2] == 1 && B.Present[a] && B.Present[b] && st.MovesUsed == mu, "wild-refusal-costs-nothing", n, r.Message);
                        }
                        // same kind with Wild = normal match, no charge used
                        var st2 = MidGame(lv, rnd, frac); st2.Charges[2] = 1;
                        var fp = st2.Board.FreePairs();
                        if (fp.Count > 0) { var r = st2.Wild(fp[0].a, fp[0].b); Check(r.Ok && st2.Charges[2] == 1 + r.Granted.Count(x => x == Ability.Wild), "wild-same-kind-is-free-match", n); }
                    }
                    // Sweep
                    {
                        var st = MidGame(lv, rnd, frac); var B = st.Board; st.Charges[3] = 1;
                        var before = B.FreePairs(); int mu = st.MovesUsed;
                        var pickable = new HashSet<int>(B.FreeTiles());
                        var r = st.Sweep();
                        if (before.Count == 0) Check(!r.Ok, "sweep-needs-a-pair", n);
                        else
                        {
                            Check(r.Ok && r.Removed.Count >= 2 && r.Removed.Count <= 2 * GameState.SweepPairs && r.Removed.All(pickable.Contains), "sweep-only-free-pairs", n, r.Removed.Count.ToString());
                            Check(st.Charges[3] == r.Granted.Count(x => x == Ability.Sweep) && st.MovesUsed == mu + 1 && KindsEven(B), "sweep-cost-and-pairs", n);
                            Check(B.Remaining == 0 || st.SolveNow() != null, "sweep-no-dead-end", n);
                        }
                    }
                    // Shuffle
                    {
                        var st = MidGame(lv, rnd, frac); var B = st.Board; st.Shuffles = 1;
                        var kindsBefore = Enumerable.Range(0, B.Count).Where(i => B.Present[i]).Select(i => B.Kinds[i]).OrderBy(k => k).ToList();
                        var presentBefore = (bool[])B.Present.Clone(); int mu = st.MovesUsed;
                        var r = st.Shuffle();
                        var kindsAfter = Enumerable.Range(0, B.Count).Where(i => B.Present[i]).Select(i => B.Kinds[i]).OrderBy(k => k).ToList();
                        Check(r.Ok && kindsBefore.SequenceEqual(kindsAfter) && presentBefore.SequenceEqual(B.Present), "shuffle-keeps-same-tiles", n);
                        Check(st.Shuffles == 0 && st.MovesUsed == mu, "shuffle-uses-a-shuffle-not-a-move", n);
                        Check(st.KnownSolution != null && Solver.Verify(B, B.Present, B.Frozen, B.Kinds, st.KnownSolution), "shuffle-guarantees-solution", n);
                        Check(!st.Shuffle().Ok, "shuffle-needs-a-shuffle", n);
                    }
                    // Undo (after a match and after an ability)
                    {
                        var st = MidGame(lv, rnd, frac); var B = st.Board; st.Undos = 2; st.Charges[1] = 1;
                        var fp = B.FreePairs();
                        if (fp.Count > 0)
                        {
                            string sig = Sig(B); int mu = st.MovesUsed;
                            st.Match(fp[0].a, fp[0].b);
                            var r = st.Undo();
                            Check(r.Ok && Sig(B) == sig, "undo-restores-board", n);
                            Check(st.MovesUsed == mu && st.Undos == 1, "undo-refunds-move", n);
                            var buried = Enumerable.Range(0, B.Count).Where(i => B.Present[i] && !B.IsFree(i)).ToList();
                            if (buried.Count > 0)
                            {
                                string sig2 = Sig(B); int mu2 = st.MovesUsed; var before = (int[])st.Charges.Clone();
                                var rs = st.Seek(buried[0]);
                                st.GrantCharge(Ability.Wild);   // an ad reward after the step must survive the undo
                                var r2 = st.Undo();
                                bool chargesBack = st.Charges[1] == before[1] && st.Charges[2] == before[2] + 1 && st.Charges[0] == before[0] && st.Charges[3] == before[3];
                                Check(rs.Ok && r2.Ok && Sig(B) == sig2 && st.MovesUsed == mu2 && chargesBack, "undo-refunds-ability-keeps-ad-reward", n, rs.Message + "/" + r2.Message);
                            }
                        }
                        var fresh = new GameState(lv, lv.Seed);
                        Check(!fresh.Undo().Ok, "undo-needs-history", n);
                    }
                    // Hint
                    {
                        var st = MidGame(lv, rnd, frac); var B = st.Board; st.Hints = 1; int mu = st.MovesUsed;
                        if (st.UseHint(out int a, out int b))
                        {
                            Check(B.IsPickable(a) && B.IsPickable(b) && B.Kinds[a] == B.Kinds[b] && a != b, "hint-is-a-valid-pair", n);
                            Check(st.Hints == 0 && st.MovesUsed == mu, "hint-costs-no-move", n);
                            // safe = the pair starts a proven solution, so the rest of that solution still works
                            var ks = st.KnownSolution;
                            bool starts = ks != null && ks.Count > 0 && ((ks[0].a == a && ks[0].b == b) || (ks[0].a == b && ks[0].b == a));
                            Check(starts && Solver.Verify(B, B.Present, B.Frozen, B.Kinds, ks), "hint-pair-is-safe", n);
                            Check(!st.UseHint(out _, out _), "hint-needs-hints-left", n);
                        }
                    }
                }
            }
            var sb = new StringBuilder();
            sb.Append(fail == 0 ? "ALL PASS" : fail + " FAILED").Append(" (").Append(pass + fail).Append(" checks, levels ").Append(from).Append('-').Append(to).Append(")\n");
            sb.Append(string.Join(", ", counts.Keys.OrderBy(k => k))).Append('\n');
            sb.Append(log);
            return sb.ToString();
        }
    }
}
