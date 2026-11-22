using System;
using System.Collections.Generic;

namespace Mahjong
{
    public enum Ability { Bomb, Seeker, Wild, Sweep }

    public class ActionResult
    {
        public bool Ok;
        public string Message;
        public readonly List<int> Removed = new List<int>();
        public readonly List<Ability> Granted = new List<Ability>();
        public readonly List<int> Changed = new List<int>();   // tiles whose kind changed (Wild, Shuffle, Undo)
        public readonly List<int> Thawed = new List<int>();    // tiles whose ice broke
        public static ActionResult Fail(string msg) => new ActionResult { Ok = false, Message = msg };
    }

    /// <summary>
    /// Pure rules engine for one level (no Unity dependencies, so it can be simulated).
    /// Every clear (match or ability) costs 1 move. Shuffle and Undo are free tools with limited uses.
    /// Clearing a glowing power tile grants its ability.
    /// </summary>
    public class GameState
    {
        public const int AbilityCount = 4;
        public static readonly string[] AbilityNames = { "Bomb", "Seeker", "Wild", "Sweep" };

        public readonly Board Board;
        public readonly LevelConfig Level;
        public readonly int Pairs;
        public int MoveLimit;
        public int MovesUsed;
        public readonly int[] Charges = new int[AbilityCount];
        public int Shuffles, Undos, Hints;
        public readonly int[] Power;          // ability index per tile, or -1
        public readonly bool[] PowerClaimed;

        /// <summary>The order the deal was built in: a guaranteed way to clear the board with plain matches.</summary>
        public readonly List<(int a, int b)> Solution = new List<(int a, int b)>();

        readonly Stack<Board.Snapshot> history = new Stack<Board.Snapshot>();
        readonly Random rng;

        public int MovesLeft => MoveLimit - MovesUsed;
        public bool CanUndo => Undos > 0 && history.Count > 0;
        public bool HasPower(int i) => Power[i] >= 0 && !PowerClaimed[i];

        public GameState(LevelConfig level, int seed)
        {
            Level = level;
            Board = new Board(LayoutLibrary.Get(level.LayoutId));
            rng = new Random(seed);
            Pairs = Board.Count / 2;
            var all = new List<int>();
            for (int i = 0; i < Board.Count; i++) all.Add(i);
            var solution = new List<(int, int)>();
            if (!DealGenerator.Deal(Board, all, DealGenerator.MakeKindPairs(Pairs, rng), rng, solution))
                throw new Exception("Could not deal level " + level.Number);

            MoveLimit = Pairs + level.MoveSlack;
            Array.Copy(level.StartCharges, Charges, AbilityCount);
            Shuffles = level.Shuffles;
            Undos = level.Undos;
            Hints = level.Hints;
            Power = new int[Board.Count];
            PowerClaimed = new bool[Board.Count];
            for (int i = 0; i < Power.Length; i++) Power[i] = -1;
            PlacePowers(solution);
            PlaceIce(solution);
            Solution.AddRange(solution);
        }

        /// <summary>Power tiles go on tiles that come off late in the known solution, i.e. deeper in the layout.</summary>
        void PlacePowers(List<(int, int)> solution)
        {
            var abilities = new List<int>();
            for (int a = 0; a < AbilityCount; a++)
                for (int c = 0; c < Level.PowerTiles[a]; c++) abilities.Add(a);
            if (abilities.Count == 0) return;
            DealGenerator.Shuffle(abilities, rng);

            var buried = new List<int>();
            var open = new List<int>();
            for (int p = solution.Count / 3; p < solution.Count; p++)
            {
                var (a, b) = solution[p];
                int t = Board.IsFree(a) ? b : a;
                (Board.IsFree(t) ? open : buried).Add(t);
            }
            DealGenerator.Shuffle(buried, rng);
            DealGenerator.Shuffle(open, rng);
            buried.AddRange(open);
            for (int i = 0; i < abilities.Count && i < buried.Count; i++) Power[buried[i]] = abilities[i];
        }

        /// <summary>
        /// Ice goes only on tiles that, in the known solution, have a touching tile cleared before them.
        /// So replaying the solution always thaws each frozen tile before it is needed: the level stays solvable.
        /// </summary>
        void PlaceIce(List<(int, int)> solution)
        {
            if (Level.FrozenTiles <= 0) return;
            var step = new int[Board.Count];
            for (int p = 0; p < solution.Count; p++) { step[solution[p].Item1] = p; step[solution[p].Item2] = p; }
            var visible = new List<int>();
            var hidden = new List<int>();
            for (int i = 0; i < Board.Count; i++)
            {
                if (Power[i] >= 0) continue;
                int earliest = int.MaxValue;
                foreach (int j in Board.Touching(i)) earliest = Math.Min(earliest, step[j]);
                if (earliest >= step[i]) continue;
                (Board.IsCovered(i) ? hidden : visible).Add(i);
            }
            DealGenerator.Shuffle(visible, rng);
            DealGenerator.Shuffle(hidden, rng);
            visible.AddRange(hidden);
            for (int k = 0; k < Level.FrozenTiles && k < visible.Count; k++) Board.Frozen[visible[k]] = true;
        }

        void Push() => history.Push(Board.Save());

        void Remove(int t, ActionResult r)
        {
            if (!Board.Present[t]) return;
            Board.Present[t] = false;
            Board.Frozen[t] = false;
            r.Removed.Add(t);
            foreach (int j in Board.Touching(t))
                if (Board.Present[j] && Board.Frozen[j]) { Board.Frozen[j] = false; r.Thawed.Add(j); }
            if (HasPower(t))
            {
                PowerClaimed[t] = true;
                Charges[Power[t]]++;
                r.Granted.Add((Ability)Power[t]);
            }
        }

        public const int SweepPairs = 3;

        /// <summary>Other tiles of the same kind; most buried first (Seeker digs) or most exposed first (Bomb).</summary>
        List<int> TwinCandidates(int t, ICollection<int> exclude, bool deepestFirst = true)
        {
            var list = new List<int>();
            for (int j = 0; j < Board.Count; j++)
            {
                if (j == t || !Board.Present[j] || Board.Kinds[j] != Board.Kinds[t]) continue;
                if (exclude != null && exclude.Contains(j)) continue;
                list.Add(j);
            }
            list.Sort((a, b) => (Board.BlockScore(b) * 10 - Board.Slots[b].z).CompareTo(Board.BlockScore(a) * 10 - Board.Slots[a].z));
            if (!deepestFirst) list.Reverse();
            return list;
        }

        /// <summary>
        /// Quick check that the board can still be cleared with plain matches (randomised greedy, several tries).
        /// Abilities use it so they never leave the player in a dead end.
        /// </summary>
        public bool IsSolvableAfter(ICollection<int> removed, int relabelTile = -1, int relabelKind = -1, int tries = 24)
        {
            int n = Board.Count;
            var kinds = (int[])Board.Kinds.Clone();
            if (relabelTile >= 0) kinds[relabelTile] = relabelKind;
            var temp = new bool[n];
            var free = new List<int>();
            var byKind = new Dictionary<int, List<int>>();
            var probe = new Random(n * 7919 + Board.Remaining);
            for (int attempt = 0; attempt < tries; attempt++)
            {
                int left = 0;
                for (int i = 0; i < n; i++) { temp[i] = Board.Present[i] && (removed == null || !removed.Contains(i)); if (temp[i]) left++; }
                while (left > 0)
                {
                    byKind.Clear();
                    for (int i = 0; i < n; i++)
                    {
                        if (!temp[i] || !Board.IsFree(i, temp)) continue;
                        if (!byKind.TryGetValue(kinds[i], out var l)) byKind[kinds[i]] = l = new List<int>();
                        l.Add(i);
                    }
                    free.Clear();
                    foreach (var kv in byKind) if (kv.Value.Count >= 2) free.Add(kv.Key);
                    if (free.Count == 0) break;
                    var group = byKind[free[probe.Next(free.Count)]];
                    int a = probe.Next(group.Count), b;
                    do b = probe.Next(group.Count); while (b == a);
                    temp[group[a]] = false; temp[group[b]] = false;
                    left -= 2;
                }
                if (left == 0) return true;
            }
            return false;
        }

        // ---------------- actions ----------------
        public ActionResult Match(int a, int b)
        {
            if (a == b || !Board.IsFree(a) || !Board.IsFree(b)) return ActionResult.Fail("Those tiles aren't free.");
            if (Board.Frozen[a] || Board.Frozen[b]) return ActionResult.Fail("That tile is frozen. Clear a tile touching it.");
            if (Board.Kinds[a] != Board.Kinds[b]) return ActionResult.Fail("Those tiles don't match.");
            Push();
            var r = new ActionResult { Ok = true };
            Remove(a, r); Remove(b, r);
            MovesUsed++;
            return r;
        }

        /// <summary>Seeker: tap any tile (even blocked); it and its most buried twin are cleared.</summary>
        public ActionResult Seek(int t)
        {
            if (Charges[(int)Ability.Seeker] <= 0) return ActionResult.Fail("No Seeker charges.");
            if (!Board.Present[t]) return ActionResult.Fail("Tap a tile.");
            var candidates = TwinCandidates(t, null);
            if (candidates.Count == 0) return ActionResult.Fail("No twin found.");
            int twin = candidates[0];
            foreach (int c in candidates)
                if (IsSolvableAfter(new HashSet<int> { t, c })) { twin = c; break; }
            Push();
            Charges[(int)Ability.Seeker]--;
            var r = new ActionResult { Ok = true };
            Remove(t, r); Remove(twin, r);
            MovesUsed++;
            return r;
        }

        /// <summary>Bomb area: the tapped spot and the four spots touching it (a + shape).</summary>
        static bool InBlast(Slot c, Slot s)
        {
            int dx = Math.Abs(s.x - c.x), dy = Math.Abs(s.y - c.y);
            return (dx <= 2 && dy <= 1) || (dx <= 1 && dy <= 2);
        }

        /// <summary>Top (uncovered) tiles inside the + shaped blast area. Piles underneath are left alone.</summary>
        List<int> BlastArea(int center)
        {
            var list = new List<int>();
            if (center < 0 || !Board.Present[center]) return list;
            Slot c = Board.Slots[center];
            for (int j = 0; j < Board.Count; j++)
                if (Board.Present[j] && !Board.IsCovered(j) && InBlast(c, Board.Slots[j])) list.Add(j);
            return list;
        }

        /// <summary>Number of tiles a Bomb would hit directly (cheap, for the bot).</summary>
        public int BlastSize(int center) => BlastArea(center).Count;

        /// <summary>Tiles a Bomb at this tile would hit, plus the twins it pulls so every kind stays paired.</summary>
        public HashSet<int> BombTargets(int center)
        {
            var set = new HashSet<int>();
            var counts = new Dictionary<int, int>();
            var firstOfKind = new Dictionary<int, int>();
            foreach (int j in BlastArea(center))
            {
                set.Add(j);
                int k = Board.Kinds[j];
                counts.TryGetValue(k, out int n);
                counts[k] = n + 1;
                if (!firstOfKind.ContainsKey(k)) firstOfKind[k] = j;
            }
            var odd = new List<List<int>>();
            foreach (var kv in counts)
                if (kv.Value % 2 != 0) odd.Add(TwinCandidates(firstOfKind[kv.Key], set, deepestFirst: false));
            // First choice: the most exposed twin for every kind. If that leaves a dead end, try other combinations.
            var probe = new Random(center * 131 + Board.Remaining);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var trial = new HashSet<int>(set);
                foreach (var cands in odd)
                {
                    if (cands.Count == 0) continue;
                    int pick = attempt == 0 ? 0 : probe.Next(cands.Count);
                    trial.Add(cands[pick]);
                }
                if (odd.Count == 0 || attempt == 11 || IsSolvableAfter(trial)) return trial;
            }
            return set;
        }

        public ActionResult Bomb(int center)
        {
            if (Charges[(int)Ability.Bomb] <= 0) return ActionResult.Fail("No Bomb charges.");
            var targets = BombTargets(center);
            if (targets.Count == 0) return ActionResult.Fail("Tap a tile to drop the Bomb on.");
            Push();
            Charges[(int)Ability.Bomb]--;
            var r = new ActionResult { Ok = true };
            foreach (int t in targets) Remove(t, r);
            MovesUsed++;
            return r;
        }

        /// <summary>Wild: match any two free tiles. A leftover tile is re-labelled so every kind stays paired.</summary>
        public ActionResult Wild(int a, int b)
        {
            if (a == b || !Board.IsPickable(a) || !Board.IsPickable(b)) return ActionResult.Fail("Pick two free tiles that aren't frozen.");
            if (Board.Kinds[a] == Board.Kinds[b]) return Match(a, b);
            if (Charges[(int)Ability.Wild] <= 0) return ActionResult.Fail("No Wild charges.");
            Push();
            Charges[(int)Ability.Wild]--;
            int ka = Board.Kinds[a], kb = Board.Kinds[b];
            var r = new ActionResult { Ok = true };
            Remove(a, r); Remove(b, r);
            var leftovers = new List<int>();
            for (int j = 0; j < Board.Count; j++) if (Board.Present[j] && Board.Kinds[j] == kb) leftovers.Add(j);
            if (leftovers.Count > 0)
            {
                DealGenerator.Shuffle(leftovers, rng);
                int c = leftovers[0];
                foreach (int cand in leftovers)
                    if (IsSolvableAfter(null, cand, ka)) { c = cand; break; }
                Board.Kinds[c] = ka;
                r.Changed.Add(c);
            }
            MovesUsed++;
            return r;
        }

        /// <summary>Sweep: clear up to 3 free pairs at once (higher tiles first, since they unblock more).</summary>
        public ActionResult Sweep()
        {
            if (Charges[(int)Ability.Sweep] <= 0) return ActionResult.Fail("No Sweep charges.");
            var pairs = Board.FreePairs();
            if (pairs.Count == 0) return ActionResult.Fail("No free pairs to sweep right now.");
            pairs.Sort((p, q) => (Board.Slots[q.a].z + Board.Slots[q.b].z).CompareTo(Board.Slots[p.a].z + Board.Slots[p.b].z));
            if (pairs.Count > SweepPairs) pairs.RemoveRange(SweepPairs, pairs.Count - SweepPairs);
            Push();
            Charges[(int)Ability.Sweep]--;
            var r = new ActionResult { Ok = true };
            foreach (var (a, b) in pairs) { Remove(a, r); Remove(b, r); }
            MovesUsed++;
            return r;
        }

        public ActionResult Shuffle()
        {
            if (Shuffles <= 0) return ActionResult.Fail("No shuffles left.");
            var indices = new List<int>();
            var counts = new Dictionary<int, int>();
            for (int i = 0; i < Board.Count; i++)
            {
                if (!Board.Present[i]) continue;
                indices.Add(i);
                counts.TryGetValue(Board.Kinds[i], out int c);
                counts[Board.Kinds[i]] = c + 1;
            }
            var kindPairs = new List<int>();
            foreach (var kv in counts)
            {
                if (kv.Value % 2 != 0) return ActionResult.Fail("Can't shuffle these tiles.");
                for (int p = 0; p < kv.Value / 2; p++) kindPairs.Add(kv.Key);
            }
            var snap = Board.Save();
            if (!DealGenerator.Deal(Board, indices, kindPairs, new Random(rng.Next())))
            {
                Board.Load(snap);
                return ActionResult.Fail("Can't shuffle these tiles.");
            }
            history.Push(snap);
            Shuffles--;
            var r = new ActionResult { Ok = true, Message = "Shuffled. A solution is guaranteed." };
            r.Changed.AddRange(indices);
            return r;
        }

        public ActionResult Undo()
        {
            if (Undos <= 0) return ActionResult.Fail("No undos left.");
            if (history.Count == 0) return ActionResult.Fail("Nothing to undo.");
            Board.Load(history.Pop());
            Undos--;
            var r = new ActionResult { Ok = true, Message = "Undone. Moves and abilities are not refunded." };
            for (int i = 0; i < Board.Count; i++) r.Changed.Add(i);
            return r;
        }

        /// <summary>Hint: a pair the player can match right now (does not cost a move).</summary>
        public bool UseHint(out int a, out int b)
        {
            a = b = -1;
            if (Hints <= 0) return false;
            var pairs = Board.FreePairs();
            if (pairs.Count == 0) return false;
            (a, b) = pairs[0];
            foreach (var p in pairs)
                if (IsSolvableAfter(new HashSet<int> { p.a, p.b })) { (a, b) = p; break; }
            Hints--;
            return true;
        }

        // ---------------- queries ----------------
        public bool HasFreePair => Board.FreePairs().Count > 0;

        public bool CanRecoverFromStuck =>
            Charges[(int)Ability.Seeker] > 0 || Charges[(int)Ability.Bomb] > 0 ||
            (Charges[(int)Ability.Wild] > 0 && Board.FreeTiles().Count >= 2) || Shuffles > 0 || CanUndo;
    }
}
