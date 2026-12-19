using System;
using System.Collections.Generic;

namespace Mahjong
{
    /// <summary>Board state and Mahjong Solitaire free-tile rules.</summary>
    public class Board
    {
        public readonly Slot[] Slots;
        public readonly int[] Kinds;
        public readonly bool[] Present;
        public readonly bool[] Frozen;      // iced tiles can't be picked until a touching tile is cleared

        readonly int[][] coverers;          // tiles on higher layers overlapping this one
        readonly int[][] covered;           // tiles this one sits on top of
        readonly int[][] lefts, rights;     // same-layer neighbours touching left/right edges

        public int Count => Slots.Length;

        public Board(Layout layout)
        {
            Slots = layout.Slots.ToArray();
            int n = Slots.Length;
            Kinds = new int[n];
            Present = new bool[n];
            Frozen = new bool[n];
            for (int i = 0; i < n; i++) Present[i] = true;

            var cov = new List<int>[n]; var und = new List<int>[n]; var l = new List<int>[n]; var r = new List<int>[n];
            for (int i = 0; i < n; i++) { cov[i] = new List<int>(); und[i] = new List<int>(); l[i] = new List<int>(); r[i] = new List<int>(); }
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (i == j) continue;
                Slot a = Slots[i], b = Slots[j];
                bool overlapY = Math.Abs(a.y - b.y) < 2;
                if (b.z > a.z && Math.Abs(a.x - b.x) < 2 && overlapY) { cov[i].Add(j); und[j].Add(i); }
                if (b.z == a.z && overlapY)
                {
                    if (b.x == a.x - 2) l[i].Add(j);
                    else if (b.x == a.x + 2) r[i].Add(j);
                }
            }
            coverers = new int[n][]; covered = new int[n][]; lefts = new int[n][]; rights = new int[n][];
            for (int i = 0; i < n; i++) { coverers[i] = cov[i].ToArray(); covered[i] = und[i].ToArray(); lefts[i] = l[i].ToArray(); rights[i] = r[i].ToArray(); }
        }

        static bool Any(int[] list, bool[] present)
        {
            foreach (int j in list) if (present[j]) return true;
            return false;
        }

        /// <summary>Free = present, nothing on top, and at least one of left/right open.</summary>
        public bool IsFree(int i, bool[] present) =>
            present[i] && !Any(coverers[i], present) && (!Any(lefts[i], present) || !Any(rights[i], present));

        public bool IsFree(int i) => IsFree(i, Present);

        /// <summary>Free and not frozen: the player can pick it.</summary>
        public bool IsPickable(int i) => IsFree(i) && !Frozen[i];

        /// <summary>Tiles touching this one: left/right neighbours and tiles directly above or below.</summary>
        public IEnumerable<int> Touching(int i)
        {
            foreach (int j in lefts[i]) yield return j;
            foreach (int j in rights[i]) yield return j;
            foreach (int j in coverers[i]) yield return j;
            foreach (int j in covered[i]) yield return j;
        }

        public bool CoversSomething(int i) => Present[i] && Any(covered[i], Present);

        /// <summary>Present tiles lying directly on top of this one.</summary>
        public IEnumerable<int> CoverersOf(int i)
        {
            foreach (int j in coverers[i]) if (Present[j]) yield return j;
        }

        /// <summary>True if another tile is lying on top of this one.</summary>
        public bool IsCovered(int i) => Any(coverers[i], Present);

        /// <summary>How buried a tile is: 2 per tile on top of it, +1 if both sides are blocked.</summary>
        public int BlockScore(int i)
        {
            int s = 0;
            foreach (int j in coverers[i]) if (Present[j]) s += 2;
            if (Any(lefts[i], Present) && Any(rights[i], Present)) s += 1;
            return s;
        }

        public int Remaining
        {
            get
            {
                int c = 0;
                foreach (bool p in Present) if (p) c++;
                return c;
            }
        }

        public List<int> FreeTiles()
        {
            var list = new List<int>();
            for (int i = 0; i < Count; i++) if (IsPickable(i)) list.Add(i);
            return list;
        }

        /// <summary>All disjoint pairs that can be matched right now.</summary>
        public List<(int a, int b)> FreePairs()
        {
            var pairs = new List<(int, int)>();
            var waiting = new Dictionary<int, int>();
            for (int i = 0; i < Count; i++)
            {
                if (!IsPickable(i)) continue;
                if (waiting.TryGetValue(Kinds[i], out int other)) { pairs.Add((other, i)); waiting.Remove(Kinds[i]); }
                else waiting[Kinds[i]] = i;
            }
            return pairs;
        }

        public bool FindPair(out int a, out int b)
        {
            var pairs = FreePairs();
            if (pairs.Count == 0) { a = b = -1; return false; }
            a = pairs[0].a; b = pairs[0].b;
            return true;
        }

        /// <summary>Read-only neighbour lists (all tiles, present or not): same-layer left/right, and tiles above.</summary>
        public int[] LeftsOf(int i) => lefts[i];
        public int[] RightsOf(int i) => rights[i];
        public int[] AboveOf(int i) => coverers[i];
        public int[] BelowOf(int i) => covered[i];

        public struct Snapshot { public int[] kinds; public bool[] present; public bool[] frozen; }

        public Snapshot Save() => new Snapshot { kinds = (int[])Kinds.Clone(), present = (bool[])Present.Clone(), frozen = (bool[])Frozen.Clone() };

        public void Load(Snapshot s)
        {
            Array.Copy(s.kinds, Kinds, Kinds.Length);
            Array.Copy(s.present, Present, Present.Length);
            if (s.frozen != null) Array.Copy(s.frozen, Frozen, Frozen.Length);
        }
    }

    /// <summary>Builds deals that are always solvable by removing random free pairs and assigning kinds in that order.</summary>
    public static class DealGenerator
    {
        public static List<int> MakeKindPairs(int pairs, Random rng)
        {
            var kinds = new List<int>();
            for (int k = 0; k < TileKinds.Count; k++) kinds.Add(k);
            Shuffle(kinds, rng);
            var list = new List<int>();
            for (int p = 0; p < pairs; p++) list.Add(kinds[(p / 2) % TileKinds.Count]); // each kind used as 2 pairs (4 tiles)
            return list;
        }

        /// <param name="frozen">Optional ice: the deal is built in forward play order, so frozen tiles are only
        /// picked after a touching tile is cleared and the result is solvable with the ice in place.</param>
        public static bool Deal(Board board, List<int> indices, List<int> kindPairs, Random rng, List<(int, int)> solution = null, bool[] frozen = null)
        {
            if (indices.Count != kindPairs.Count * 2) return false;
            var temp = new bool[board.Count];
            var fz = new bool[board.Count];
            var free = new List<int>();
            var assign = new Dictionary<int, int>();
            var order = new List<(int, int)>();
            for (int attempt = 0; attempt < 500; attempt++)
            {
                Array.Clear(temp, 0, temp.Length);
                foreach (int i in indices) temp[i] = true;
                for (int i = 0; i < fz.Length; i++) fz[i] = frozen != null && frozen[i];
                var pairs = new List<int>(kindPairs);
                Shuffle(pairs, rng);
                assign.Clear(); order.Clear();
                bool ok = true;
                foreach (int kind in pairs)
                {
                    free.Clear();
                    foreach (int i in indices) if (temp[i] && !fz[i] && board.IsFree(i, temp)) free.Add(i);
                    if (free.Count < 2) { ok = false; break; }
                    int a = free[rng.Next(free.Count)];
                    int b;
                    do b = free[rng.Next(free.Count)]; while (b == a);
                    assign[a] = kind; assign[b] = kind;
                    temp[a] = false; temp[b] = false;
                    foreach (int j in board.Touching(a)) fz[j] = false;
                    foreach (int j in board.Touching(b)) fz[j] = false;
                    order.Add((a, b));
                }
                if (!ok) continue;
                foreach (var kv in assign) board.Kinds[kv.Key] = kv.Value;
                solution?.AddRange(order);
                return true;
            }
            return false;
        }

        public static void Shuffle<T>(IList<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
