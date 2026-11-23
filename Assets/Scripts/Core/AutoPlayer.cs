using System;
using System.Collections.Generic;
using System.Text;

namespace Mahjong
{
    /// <summary>Simple bot used to tune move limits: plays greedily and uses abilities sensibly.</summary>
    public static class AutoPlayer
    {
        public struct Result { public bool Cleared; public int Moves; public int AbilitiesUsed; }

        public static Result Play(LevelConfig level, int seed, bool useAbilities = true, int botSeed = -1, int shuffles = -1)
        {
            var s = new GameState(level, seed) { MoveLimit = 100000 };
            if (shuffles >= 0) s.Shuffles = shuffles;
            var B = s.Board;
            var rng = new Random(botSeed >= 0 ? botSeed : seed * 31 + 7);
            int used = 0;
            for (int step = 0; step < 2000; step++)
            {
                if (B.Remaining == 0) return new Result { Cleared = true, Moves = s.MovesUsed, AbilitiesUsed = used };
                var pairs = B.FreePairs();

                if (useAbilities && s.Charges[(int)Ability.Sweep] > 0 && pairs.Count >= 3) { s.Sweep(); used++; continue; }
                if (useAbilities && s.Charges[(int)Ability.Bomb] > 0)
                {
                    int best = -1, bestN = -1;
                    for (int i = 0; i < B.Count; i++)
                    {
                        if (!B.Present[i]) continue;
                        int n = s.BlastSize(i);
                        if (n > bestN) { bestN = n; best = i; }
                    }
                    s.Bomb(best); used++; continue;
                }
                if (useAbilities && s.Charges[(int)Ability.Seeker] > 0)
                {
                    int target = -1;
                    for (int i = 0; i < B.Count; i++) if (B.Present[i] && s.HasPower(i) && !B.IsFree(i)) { target = i; break; }
                    if (target >= 0) { s.Seek(target); used++; continue; }
                }
                if (pairs.Count > 0)
                {
                    var pick = pairs[rng.Next(pairs.Count)];
                    bool found = false;
                    foreach (var p in pairs) if (s.HasPower(p.a) || s.HasPower(p.b)) { pick = p; found = true; break; }
                    if (!found)
                    {
                        var covering = new List<(int a, int b)>();
                        foreach (var p in pairs) if (B.CoversSomething(p.a) || B.CoversSomething(p.b)) covering.Add(p);
                        if (covering.Count > 0) pick = covering[rng.Next(covering.Count)];
                    }
                    s.Match(pick.a, pick.b);
                    continue;
                }
                if (useAbilities && s.Charges[(int)Ability.Seeker] > 0)
                {
                    int best = -1, bestScore = -1;
                    for (int i = 0; i < B.Count; i++) if (B.Present[i] && B.BlockScore(i) > bestScore) { bestScore = B.BlockScore(i); best = i; }
                    s.Seek(best); used++; continue;
                }
                var free = B.FreeTiles();
                if (useAbilities && s.Charges[(int)Ability.Wild] > 0 && free.Count >= 2) { s.Wild(free[0], free[1]); used++; continue; }
                if (s.Shuffles > 0 && s.Shuffle().Ok) continue;
                return new Result { Cleared = false, Moves = s.MovesUsed, AbilitiesUsed = used };
            }
            return new Result { Cleared = false, Moves = s.MovesUsed, AbilitiesUsed = used };
        }

        /// <summary>Per level: pairs, current limit, bot clear rate and move percentiles (with abilities / without).</summary>
        public static string Report(int samples = 40)
        {
            var sb = new StringBuilder();
            foreach (var lv in LevelDatabase.Levels)
            {
                var with = new List<int>(); var without = new List<int>();
                int clearedWith = 0, clearedWithout = 0, abil = 0;
                for (int k = 0; k < samples; k++)
                {
                    int seed = lv.Seed + k * 101;
                    var r = Play(lv, seed, true);
                    if (r.Cleared) { clearedWith++; with.Add(r.Moves); abil += r.AbilitiesUsed; }
                    var r2 = Play(lv, seed, false);
                    if (r2.Cleared) { clearedWithout++; without.Add(r2.Moves); }
                }
                with.Sort(); without.Sort();
                int pairs = new GameState(lv, lv.Seed).Pairs;
                sb.Append($"L{lv.Number} {lv.LayoutId} pairs={pairs} limit={pairs + lv.MoveSlack} | abilities: clear {clearedWith}/{samples} moves p25={Pct(with, 25)} p50={Pct(with, 50)} p75={Pct(with, 75)} avgAbil={(clearedWith > 0 ? abil / (float)clearedWith : 0):0.0}");
                sb.Append($" | none: clear {clearedWithout}/{samples} p50={Pct(without, 50)}\n");
            }
            return sb.ToString();
        }

        /// <summary>CSV per level: n,pairs,limit,cleared,p50,p75,p90 (moves when the bot clears with abilities).</summary>
        public static string Stats(int from, int to, int samples)
        {
            var sb = new StringBuilder();
            for (int n = from; n <= to; n++)
            {
                var lv = LevelDatabase.Get(n);
                var moves = new List<int>();
                int cleared = 0;
                for (int k = 0; k < samples; k++)
                {
                    var r = Play(lv, lv.Seed + k * 101, true);
                    if (r.Cleared) { cleared++; moves.Add(r.Moves); }
                }
                moves.Sort();
                int pairs = new GameState(lv, lv.Seed).Pairs;
                sb.Append($"{n},{pairs},{pairs + lv.MoveSlack},{cleared},{Pct(moves, 50)},{Pct(moves, 75)},{Pct(moves, 90)}\n");
            }
            return sb.ToString();
        }

        /// <summary>CSV per level: n,pairs,limit,abilityCleared,p25,p50,p75,noAbilityWithinLimit (samples each).</summary>
        public static string StarStats(int from, int to, int samples)
        {
            var sb = new StringBuilder();
            for (int n = from; n <= to; n++)
            {
                var lv = LevelDatabase.Get(n);
                var moves = new List<int>();
                int cleared = 0, plain = 0;
                int limit = new GameState(lv, lv.Seed).MoveLimit;
                for (int k = 0; k < samples; k++)
                {
                    var r = Play(lv, lv.Seed + k * 101, true);
                    if (r.Cleared) { cleared++; moves.Add(r.Moves); }
                    var r2 = Play(lv, lv.Seed + k * 101, false);
                    if (r2.Cleared && r2.Moves <= limit) plain++;
                }
                moves.Sort();
                int pairs = new GameState(lv, lv.Seed).Pairs;
                sb.Append($"{n},{pairs},{limit},{cleared},{Pct(moves, 25)},{Pct(moves, 50)},{Pct(moves, 75)},{plain}\n");
            }
            return sb.ToString();
        }

                /// <summary>
        /// Difficulty of candidate deals: for each level and each candidate seed, how often a random greedy
        /// player (no abilities, no shuffles) clears it. CSV: n,seed,rate
        /// </summary>
        public static string SeedSearch(int from, int to, int candidates, int samples)
        {
            if (System.IO.File.Exists("Temp/stop_seedsearch")) return "stopped";
            var sb = new StringBuilder();
            for (int n = from; n <= to; n++)
            {
                var lv = LevelDatabase.Get(n);
                for (int j = 0; j < candidates; j++)
                {
                    int seed = lv.Seed + j * 7919;
                    int ok = 0;
                    for (int k = 0; k < samples; k++) if (Play(lv, seed, false, k * 977 + 13, 0).Cleared) ok++;
                    sb.Append(n).Append(',').Append(seed).Append(',').Append((ok / (float)samples).ToString("0.00")).Append('\n');
                }
            }
            return sb.ToString();
        }

        /// <summary>Stats on the level's real deal. CSV: n,pairs,limit,abilityCleared,p25,p50,p75,plainNoShuffle</summary>
        public static string DealStats(int from, int to, int samples)
        {
            if (System.IO.File.Exists("Temp/stop_dealstats")) return "stopped";
            var sb = new StringBuilder();
            for (int n = from; n <= to; n++)
            {
                var lv = LevelDatabase.Get(n);
                var moves = new List<int>();
                int cleared = 0, plain = 0;
                var gs = new GameState(lv, lv.Seed);
                for (int k = 0; k < samples; k++)
                {
                    var r = Play(lv, lv.Seed, true, k * 977 + 13);
                    if (r.Cleared) { cleared++; moves.Add(r.Moves); }
                    if (Play(lv, lv.Seed, false, k * 977 + 13, 0).Cleared) plain++;
                }
                moves.Sort();
                sb.Append($"{n},{gs.Pairs},{gs.MoveLimit},{cleared},{Pct(moves, 25)},{Pct(moves, 50)},{Pct(moves, 75)},{plain}\n");
            }
            return sb.ToString();
        }

        static int Pct(List<int> v, int p) => v.Count == 0 ? -1 : v[Math.Min(v.Count - 1, v.Count * p / 100)];
    }
}
