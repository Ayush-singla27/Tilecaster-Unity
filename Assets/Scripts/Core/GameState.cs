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
        /// <summary>A solution already proven valid for the current board (kept up to date when possible).</summary>
        public List<(int a, int b)> KnownSolution;

        /// <summary>One undo step: the board plus everything a clear changes (moves, ability charges, claimed power tiles).</summary>
        struct Step { public Board.Snapshot board; public int moves; public int[] charges; public bool[] claimed; }
        readonly Stack<Step> history = new Stack<Step>();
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
            var iceBlocked = OriginalPowerSpots(solution);   // same rng use as the tuned levels, so ice is unchanged
            PlaceIce(solution, iceBlocked);
            PlacePowers(solution);
            Solution.AddRange(solution);
            KnownSolution = new List<(int a, int b)>(solution);
        }

        /// <summary>
        /// Where the original tuning put its power tiles (Level.IcePowers of them). Nothing is placed there any more:
        /// it only keeps the random sequence and ice exactly as the levels were tuned and difficulty-ordered.
        /// </summary>
        bool[] OriginalPowerSpots(List<(int, int)> solution)
        {
            var spots = new bool[Board.Count];
            int count = Level.IcePowers;
            if (count <= 0) return spots;
            DealGenerator.Shuffle(new List<int>(new int[count]), rng);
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
            for (int i = 0; i < count && i < buried.Count; i++) spots[buried[i]] = true;
            return spots;
        }

        /// <summary>
        /// Seeker and Wild (common, modest) go on upper tiles that come off early: easy to collect.
        /// Bomb and Sweep (rare, powerful) go on buried tiles that come off late in the known solution.
        /// Never on ice. Uses its own random stream so the board and ice never change.
        /// </summary>
        void PlacePowers(List<(int a, int b)> solution)
        {
            var prng = new Random(Level.Seed * 7919 + Level.Number * 31 + 5);
            int n = solution.Count;
            var used = new bool[Board.Count];

            var weak = new List<int>();
            for (int c = 0; c < Level.PowerTiles[(int)Ability.Seeker]; c++) weak.Add((int)Ability.Seeker);
            for (int c = 0; c < Level.PowerTiles[(int)Ability.Wild]; c++) weak.Add((int)Ability.Wild);
            DealGenerator.Shuffle(weak, prng);
            var upper = new List<int>();
            for (int p = n / 8; p < Math.Max(n / 8 + 1, n * 3 / 5); p++)
            {
                var (a, b) = solution[p];
                upper.Add(Board.Slots[a].z >= Board.Slots[b].z ? a : b);   // the higher tile of each early pair
            }
            DealGenerator.Shuffle(upper, prng);
            upper.Sort((x, y) => Board.Slots[y].z.CompareTo(Board.Slots[x].z));   // top layers first (stable after shuffle not needed)
            Assign(weak, upper, used);

            var strong = new List<int>();
            for (int c = 0; c < Level.PowerTiles[(int)Ability.Bomb]; c++) strong.Add((int)Ability.Bomb);
            for (int c = 0; c < Level.PowerTiles[(int)Ability.Sweep]; c++) strong.Add((int)Ability.Sweep);
            DealGenerator.Shuffle(strong, prng);
            var deep = new List<int>();
            var deepOpen = new List<int>();
            for (int p = n * 2 / 3; p < n; p++)
            {
                var (a, b) = solution[p];
                int t = Board.IsFree(a) ? b : a;
                (Board.IsFree(t) ? deepOpen : deep).Add(t);
            }
            DealGenerator.Shuffle(deep, prng);
            DealGenerator.Shuffle(deepOpen, prng);
            deep.AddRange(deepOpen);
            Assign(strong, deep, used);
        }

        /// <summary>Gives each ability a tile from the candidates (skipping ice and taken tiles); falls back to any other tile.</summary>
        void Assign(List<int> abilities, List<int> candidates, bool[] used)
        {
            int k = 0;
            foreach (int t in candidates)
            {
                if (k >= abilities.Count) return;
                if (used[t] || Board.Frozen[t]) continue;
                Power[t] = abilities[k++]; used[t] = true;
            }
            for (int t = 0; t < Board.Count && k < abilities.Count; t++)
                if (!used[t] && !Board.Frozen[t]) { Power[t] = abilities[k++]; used[t] = true; }
        }

        /// <summary>
        /// Ice goes only on tiles that, in the known solution, have a touching tile cleared before them.
        /// So replaying the solution always thaws each frozen tile before it is needed: the level stays solvable.
        /// </summary>
        void PlaceIce(List<(int, int)> solution, bool[] blocked)
        {
            if (Level.FrozenTiles <= 0) return;
            var step = new int[Board.Count];
            for (int p = 0; p < solution.Count; p++) { step[solution[p].Item1] = p; step[solution[p].Item2] = p; }
            var visible = new List<int>();
            var hidden = new List<int>();
            for (int i = 0; i < Board.Count; i++)
            {
                if (blocked[i]) continue;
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

        void Push() => history.Push(MakeStep(Board.Save()));
        Step MakeStep(Board.Snapshot board) => new Step { board = board, moves = MovesUsed, charges = (int[])Charges.Clone(), claimed = (bool[])PowerClaimed.Clone() };

        /// <summary>Extra charge from outside the board (rewarded ad). Kept even if the player undoes earlier steps.</summary>
        public void GrantCharge(Ability a)
        {
            Charges[(int)a]++;
            foreach (var st in history) st.charges[(int)a]++;
        }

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
        /// A checked way to clear the board after removing these tiles (and optionally re-labelling one),
        /// respecting ice. Null if none was found. Abilities use it so they never leave the player in a dead end.
        /// </summary>
        public List<(int a, int b)> SolveAfter(ICollection<int> removed, int relabelTile = -1, int relabelKind = -1, int tries = 40, int maxMs = -1)
        {
            int n = Board.Count;
            var kinds = (int[])Board.Kinds.Clone();
            if (relabelTile >= 0) kinds[relabelTile] = relabelKind;
            var present = (bool[])Board.Present.Clone();
            var frozen = (bool[])Board.Frozen.Clone();
            if (removed != null)
                foreach (int t in removed)
                {
                    if (!present[t]) continue;
                    present[t] = false; frozen[t] = false;
                    foreach (int j in Board.Touching(t)) frozen[j] = false;
                }
            return Solver.Solve(Board, present, frozen, kinds, tries, n * 7919 + Board.Remaining * 31 + MovesUsed, maxMs);
        }

        public bool IsSolvableAfter(ICollection<int> removed, int relabelTile = -1, int relabelKind = -1, int tries = 40) =>
            SolveAfter(removed, relabelTile, relabelKind, tries) != null;

        /// <summary>A checked solution for the board as it is now (null = probably a dead end already).</summary>
        public List<(int a, int b)> SolveNow(int tries = 400)
        {
            if (KnownSolution != null && Solver.Verify(Board, Board.Present, Board.Frozen, Board.Kinds, KnownSolution)) return KnownSolution;
            KnownSolution = SolveAfter(null, -1, -1, tries);
            return KnownSolution;
        }

        /// <summary>A solution with some of its own pairs taken out; still valid (removing tiles early never blocks anything).</summary>
        static List<(int a, int b)> Without(List<(int a, int b)> seq, ICollection<int> removed)
        {
            var list = new List<(int a, int b)>();
            foreach (var p in seq) if (!removed.Contains(p.a) && !removed.Contains(p.b)) list.Add(p);
            return list;
        }

        static int PartnerIn(List<(int a, int b)> seq, int t)
        {
            foreach (var (a, b) in seq) { if (a == t) return b; if (b == t) return a; }
            return -1;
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
            if (KnownSolution != null)
            {
                bool inSol = false;
                foreach (var p in KnownSolution) if ((p.a == a && p.b == b) || (p.a == b && p.b == a)) { inSol = true; break; }
                KnownSolution = inSol ? Without(KnownSolution, new HashSet<int> { a, b }) : null;
            }
            return r;
        }

        /// <summary>Seeker: tap any tile (even blocked); it and its most buried twin are cleared.</summary>
        public ActionResult Seek(int t)
        {
            if (Charges[(int)Ability.Seeker] <= 0) return ActionResult.Fail("No Seeker charges.");
            if (!Board.Present[t]) return ActionResult.Fail("Tap a tile.");
            var candidates = TwinCandidates(t, null);
            if (candidates.Count == 0) return ActionResult.Fail("No twin found.");
            int twin = -1;
            List<(int a, int b)> after = null;
            foreach (int c in candidates)
            {
                after = SolveAfter(new HashSet<int> { t, c }, -1, -1, 40, 40);
                if (after != null) { twin = c; break; }
            }
            if (twin < 0)
            {
                // No verified deep twin: take the twin it pairs with in a known solution. Removing a pair from a
                // valid solution early never breaks the rest of it, so the board stays solvable.
                var sol = SolveNow();
                int p = sol != null ? PartnerIn(sol, t) : -1;
                twin = p >= 0 ? p : candidates[0];
                after = p >= 0 ? Without(sol, new HashSet<int> { t, p }) : null;
            }
            Push();
            Charges[(int)Ability.Seeker]--;
            var r = new ActionResult { Ok = true };
            Remove(t, r); Remove(twin, r);
            MovesUsed++;
            KnownSolution = after;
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
            // Dropped on a buried tile: the bomb lands on the top of that pile.
            for (int guard = 0; Board.IsCovered(center) && guard < 16; guard++)
            {
                int top = -1;
                foreach (int j in Board.CoverersOf(center)) if (top < 0 || Board.Slots[j].z > Board.Slots[top].z) top = j;
                if (top < 0) break;
                center = top;
            }
            Slot c = Board.Slots[center];
            for (int j = 0; j < Board.Count; j++)
                if (Board.Present[j] && !Board.IsCovered(j) && InBlast(c, Board.Slots[j])) list.Add(j);
            return list;
        }

        /// <summary>Number of tiles a Bomb would hit directly (cheap, for the bot).</summary>
        public int BlastSize(int center) => BlastArea(center).Count;

        /// <summary>Tiles a Bomb at this tile would hit, plus the twins it pulls so every kind stays paired.</summary>
        // The preview and the detonation must hit exactly the same tiles, so the result is cached per board state.
        int cacheCenter = -1, cacheRemaining = -1, cacheMoves = -1;
        HashSet<int> cacheTargets; List<(int a, int b)> cacheAfter;

        public HashSet<int> BombTargets(int center) => new HashSet<int>(BombTargets(center, out _));

        HashSet<int> BombTargets(int center, out List<(int a, int b)> after)
        {
            if (center == cacheCenter && Board.Remaining == cacheRemaining && MovesUsed == cacheMoves && cacheTargets != null)
            {
                after = cacheAfter;
                return cacheTargets;
            }
            var t = ComputeBombTargets(center, out after);
            cacheCenter = center; cacheRemaining = Board.Remaining; cacheMoves = MovesUsed; cacheTargets = t; cacheAfter = after;
            return t;
        }

        HashSet<int> ComputeBombTargets(int center, out List<(int a, int b)> after)
        {
            after = null;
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
            HashSet<int> firstTrial = null;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                var trial = new HashSet<int>(set);
                foreach (var cands in odd)
                {
                    if (cands.Count == 0) continue;
                    int pick = attempt == 0 ? 0 : probe.Next(cands.Count);
                    trial.Add(cands[pick]);
                }
                if (firstTrial == null) firstTrial = trial;
                after = SolveAfter(trial, -1, -1, attempt == 0 ? 40 : 16, attempt == 0 ? 50 : 15);
                if (after != null) return trial;
            }
            // Fallback: pull each hit tile's partner from a known solution, which is always safe.
            var sol = SolveNow();
            if (sol == null) return firstTrial ?? set;
            var safe = new HashSet<int>(set);
            foreach (int j in set) { int p = PartnerIn(sol, j); if (p >= 0) safe.Add(p); }
            after = Without(sol, safe);
            return safe;
        }

        public ActionResult Bomb(int center)
        {
            if (Charges[(int)Ability.Bomb] <= 0) return ActionResult.Fail("No Bomb charges.");
            var targets = BombTargets(center, out var after);
            if (targets.Count == 0) return ActionResult.Fail("Tap a tile to drop the Bomb on.");
            Push();
            Charges[(int)Ability.Bomb]--;
            var r = new ActionResult { Ok = true };
            foreach (int t in targets) Remove(t, r);
            MovesUsed++;
            KnownSolution = Board.Remaining == 0 ? new List<(int a, int b)>() : after;
            return r;
        }

        /// <summary>Wild: match any two free tiles. A leftover tile is re-labelled so every kind stays paired.</summary>
        public ActionResult Wild(int a, int b)
        {
            if (a == b || !Board.IsPickable(a) || !Board.IsPickable(b)) return ActionResult.Fail("Pick two free tiles that aren't frozen.");
            if (Board.Kinds[a] == Board.Kinds[b]) return Match(a, b);
            if (Charges[(int)Ability.Wild] <= 0) return ActionResult.Fail("No Wild charges.");
            int ka = Board.Kinds[a], kb = Board.Kinds[b];
            var leftovers = new List<int>();
            for (int j = 0; j < Board.Count; j++) if (j != a && j != b && Board.Present[j] && Board.Kinds[j] == kb) leftovers.Add(j);
            DealGenerator.Shuffle(leftovers, rng);
            int c = -1;
            var gone = new HashSet<int> { a, b };
            List<(int a, int b)> after = null;
            foreach (int cand in leftovers)
            {
                after = SolveAfter(gone, cand, ka, 40, 40);
                if (after != null) { c = cand; break; }
            }
            if (c < 0 && leftovers.Count > 0)
            {
                // Only refuse if the board can be cleared now: never let Wild turn a good board into a dead end.
                if (SolveNow() != null) return ActionResult.Fail("Wild can't pair those two without blocking the board. Try two other tiles.");
                c = leftovers[0];
            }
            Push();
            Charges[(int)Ability.Wild]--;
            var r = new ActionResult { Ok = true };
            Remove(a, r); Remove(b, r);
            if (c >= 0) { Board.Kinds[c] = ka; r.Changed.Add(c); }
            KnownSolution = after;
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
            // keep only pairs that leave the board solvable
            var chosen = new List<(int a, int b)>();
            var gone = new HashSet<int>();
            List<(int a, int b)> after = null;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (var p in pairs)
            {
                if (chosen.Count == SweepPairs || clock.ElapsedMilliseconds > 90) break;
                var trial = new HashSet<int>(gone) { p.a, p.b };
                var s2 = SolveAfter(trial, -1, -1, 24, 25);
                if (s2 != null) { chosen.Add(p); gone = trial; after = s2; }
            }
            if (chosen.Count == 0)
            {
                var sol = SolveNow();
                if (sol != null)
                {
                    // pairs from a known solution that are free right now are always safe to clear together
                    foreach (var p in sol)
                        if (chosen.Count < SweepPairs && Board.IsPickable(p.a) && Board.IsPickable(p.b)) { chosen.Add(p); gone.Add(p.a); gone.Add(p.b); }
                    after = Without(sol, gone);
                }
                else chosen.AddRange(pairs.GetRange(0, Math.Min(SweepPairs, pairs.Count)));
            }
            pairs = chosen;
            Push();
            Charges[(int)Ability.Sweep]--;
            var r = new ActionResult { Ok = true };
            foreach (var (a, b) in pairs) { Remove(a, r); Remove(b, r); }
            MovesUsed++;
            KnownSolution = Board.Remaining == 0 ? new List<(int a, int b)>() : after;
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
            string msg = "Shuffled. A solution is guaranteed.";
            var order = new List<(int, int)>();
            if (!DealGenerator.Deal(Board, indices, kindPairs, new Random(rng.Next()), order, Board.Frozen))
            {
                // the ice leaves no possible order: the shuffle cracks it
                for (int i = 0; i < Board.Count; i++) Board.Frozen[i] = false;
                msg = "Shuffled, and the ice cracked. A solution is guaranteed.";
                order.Clear();
                if (!DealGenerator.Deal(Board, indices, kindPairs, new Random(rng.Next()), order))
                {
                    Board.Load(snap);
                    return ActionResult.Fail("Can't shuffle these tiles.");
                }
            }
            history.Push(MakeStep(snap));
            Shuffles--;
            cacheTargets = null;
            KnownSolution = new List<(int a, int b)>();
            foreach (var (x, y) in order) KnownSolution.Add((x, y));
            var r = new ActionResult { Ok = true, Message = msg };
            r.Changed.AddRange(indices);
            return r;
        }

        public ActionResult Undo()
        {
            if (Undos <= 0) return ActionResult.Fail("No undos left.");
            if (history.Count == 0) return ActionResult.Fail("Nothing to undo.");
            var st = history.Pop();
            Board.Load(st.board); KnownSolution = null; cacheTargets = null;
            MovesUsed = st.moves;                                   // the move comes back
            System.Array.Copy(st.charges, Charges, Charges.Length);  // so do abilities spent (or earned) in that step
            System.Array.Copy(st.claimed, PowerClaimed, PowerClaimed.Length);
            Undos--;
            var r = new ActionResult { Ok = true, Message = "Undone." };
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
            var sol = SolveNow();
            (a, b) = sol != null ? sol[0] : pairs[0];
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
