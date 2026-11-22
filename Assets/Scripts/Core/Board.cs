using System;
using System.Collections.Generic;

namespace Mahjong
{
    /// <summary>Board state and Mahjong Solitaire free-tile rules.</summary>
    public class Board
    {
        public readonly Slot[] Slots;
        public readonly int[] Kinds;
        public readonly bool[] Present;     // on the board (not removed, not in the tray)
        public int TrayTile = -1;           // tile held by the Lift tray, or -1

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

        public bool IsSelectable(int i) => i == TrayTile || IsFree(i, Present);

        /// <summary>True if this tile is lying on top of another tile still on the board (used by X-Ray).</summary>
        public bool CoversSomething(int i) => Present[i] && Any(covered[i], Present);

        public int Remaining
        {
            get
            {
                int c = TrayTile >= 0 ? 1 : 0;
                foreach (bool p in Present) if (p) c++;
                return c;
            }
        }

        public bool FindPair(out int a, out int b)
        {
            var firstOfKind = new Dictionary<int, int>();
            for (int i = 0; i < Count; i++)
            {
                if (!IsSelectable(i)) continue;
                if (firstOfKind.TryGetValue(Kinds[i], out int other)) { a = other; b = i; return true; }
                firstOfKind[Kinds[i]] = i;
            }
            a = b = -1;
            return false;
        }

        public struct Snapshot { public int[] kinds; public bool[] present; public int tray; }

        public Snapshot Save() => new Snapshot { kinds = (int[])Kinds.Clone(), present = (bool[])Present.Clone(), tray = TrayTile };

        public void Load(Snapshot s)
        {
            Array.Copy(s.kinds, Kinds, Kinds.Length);
            Array.Copy(s.present, Present, Present.Length);
            TrayTile = s.tray;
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

        public static bool Deal(Board board, List<int> indices, List<int> kindPairs, Random rng, List<(int, int)> solution = null)
        {
            if (indices.Count != kindPairs.Count * 2) return false;
            var temp = new bool[board.Count];
            var free = new List<int>();
            var assign = new Dictionary<int, int>();
            var order = new List<(int, int)>();
            for (int attempt = 0; attempt < 500; attempt++)
            {
                Array.Clear(temp, 0, temp.Length);
                foreach (int i in indices) temp[i] = true;
                var pairs = new List<int>(kindPairs);
                Shuffle(pairs, rng);
                assign.Clear(); order.Clear();
                bool ok = true;
                foreach (int kind in pairs)
                {
                    free.Clear();
                    foreach (int i in indices) if (temp[i] && board.IsFree(i, temp)) free.Add(i);
                    if (free.Count < 2) { ok = false; break; }
                    int a = free[rng.Next(free.Count)];
                    int b;
                    do b = free[rng.Next(free.Count)]; while (b == a);
                    assign[a] = kind; assign[b] = kind;
                    temp[a] = false; temp[b] = false;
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
