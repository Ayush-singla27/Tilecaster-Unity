using System;
using System.Collections.Generic;

namespace Mahjong
{
    // =====================================================================================================
    // Rogue Run v1.0: EXCAVATION.
    // Each hand is a dig: a vault tile lies at the bottom of a layered board. Tiles with anything on top are
    // face-down until uncovered. Picked tiles go to the rack; two identical tiles there clear each other.
    // Reach and pick the vault before the draws run out; a full rack ends the run.
    // Pure rules, no Unity: the balance bots (Editor/RunSim.cs) play this class directly.
    // =====================================================================================================

    public enum ToolId
    {
        Lantern, DowsingRod, Pickaxe, DeepPockets, Prospector, TeaThermos, TwinCompass, EmberBellows,
        JadeAbacus, RubbleCart, PatientMiner, Seismograph, SecondWind, Sieve, Mole, GoldPan,
    }

    public enum Rarity { Common, Uncommon, Rare }
    public enum Guardian { None, NarrowGate, DarkSeam, Decoys, Hourglass, IceVein, Rockfall, JadeEmperor }
    public enum Enh { None, Jade, Ember, Gold }
    public enum Talisman { Firecracker, Seeker, Flare, HourglassSand, Sweep, GoldenTouch }

    public class ToolDef
    {
        public ToolId Id; public Rarity Rarity; public string Name, Desc, Flavor; public int Price;
        public ToolDef(ToolId id, Rarity r, string name, string desc, string flavor, int price = 0)
        { Id = id; Rarity = r; Name = name; Desc = desc; Flavor = flavor; Price = price > 0 ? price : (r == Rarity.Common ? 4 : r == Rarity.Uncommon ? 6 : 8); }
    }

    public class Tool
    {
        public ToolId Id; public int Counter;
        public ToolDef Def => RunState.Def(Id);
        public int SellValue => Math.Max(1, Def.Price / 2);
    }

    public class ShopItem
    {
        public bool IsTalisman, IsSlot, Sold;
        public ToolId Tool; public Talisman Talisman;
        public int Price => IsSlot ? 7 : IsTalisman ? 3 : RunState.Def(Tool).Price;
    }

    public class PickResult
    {
        public int Tile, Kind;
        public bool Vault, Cleared, Rubble, ToCart, FreePick, RackFull, OutOfDraws, SecondWind;
        public Enh Treasure;
        public int GoldEarned, DrawsRefunded;
        public int ClearedSlot = -1;                                  // rack slot of the twin that cleared with it
        public readonly List<int> Burned = new List<int>();          // board tiles burnt away (Ember)
        public readonly List<int> BurnedSlots = new List<int>();     // rack slots burnt away (twin was in the rack)
        public readonly List<int> Revealed = new List<int>();        // tiles that flipped face-up
        public readonly List<int> Thawed = new List<int>();
        public readonly List<string> Notes = new List<string>();
    }

    public class RunState
    {
        public const int RubbleKind = 40, VaultKind = 41;
        public const int MaxTools = 5, MaxTalismans = 2, MaxRack = 7, Rounds = 12;

        // tuning knobs (static so the balance sims can sweep them).
        // 300-run sims at these values: smart bot wins ~24% (R1 95%, first guardian 89%); random-ish bot 0%.
        public static int StartSlots = 5;
        public static double DrawFraction = 0.60;
        public static int MinDraws = 10;
        public static double DrawTaper = 0.015;
        public static int BaseDiscards = 2;
        public static double KindsPerPair = 0.8;

        public static readonly ToolDef[] AllTools =
        {
            new ToolDef(ToolId.Lantern, Rarity.Common, "Lantern", "Tiles with only one tile on top show their faces", "See a little further down."),
            new ToolDef(ToolId.DowsingRod, Rarity.Uncommon, "Dowsing Rod", "Tiles in the vault's way glow; decoy markers vanish", "It twitches. It knows."),
            new ToolDef(ToolId.Pickaxe, Rarity.Common, "Pickaxe", "Every 4th pick costs no draw", "Swing, swing, swing, free."),
            new ToolDef(ToolId.DeepPockets, Rarity.Uncommon, "Deep Pockets", "+1 rack slot", "Room for one more worry."),
            new ToolDef(ToolId.Prospector, Rarity.Common, "Prospector", "Gold tiles pay $2 instead of $1", "There's gold in them tiles."),
            new ToolDef(ToolId.TeaThermos, Rarity.Common, "Tea Thermos", "+3 draws every hand", "Still warm. Still digging."),
            new ToolDef(ToolId.TwinCompass, Rarity.Common, "Twin Compass", "Twins of your rack tiles glow on the board, even face-down", "Points at what you're missing."),
            new ToolDef(ToolId.EmberBellows, Rarity.Uncommon, "Ember Bellows", "Ember tiles burn two pairs, not one", "Fan the flames."),
            new ToolDef(ToolId.JadeAbacus, Rarity.Uncommon, "Jade Abacus", "Jade tiles give back 2 draws, not 1", "Click, clack, refund."),
            new ToolDef(ToolId.RubbleCart, Rarity.Common, "Rubble Cart", "Rubble goes in the cart, never the rack", "Somebody has to haul it.", 3),
            new ToolDef(ToolId.PatientMiner, Rarity.Uncommon, "Patient Miner", "Unused draws pay $1 each (up to $10)", "Slow is smooth. Smooth pays."),
            new ToolDef(ToolId.Seismograph, Rarity.Rare, "Seismograph", "Start every hand with 6 buried tiles revealed", "The needle draws a map."),
            new ToolDef(ToolId.SecondWind, Rarity.Rare, "Second Wind", "Once per run, a full rack empties instead of ending it", "Not today."),
            new ToolDef(ToolId.Sieve, Rarity.Common, "Sieve", "Treasure shows through face-down tiles", "Shake it. Something glints.", 3),
            new ToolDef(ToolId.Mole, Rarity.Rare, "Mole", "Tiles with nothing on top can be picked even when both sides are blocked", "Sideways is a direction too."),
            new ToolDef(ToolId.GoldPan, Rarity.Uncommon, "Gold Pan", "Every 3rd pair you clear pays $1", "Swirl, tip, smile.", 5),
        };

        public static ToolDef Def(ToolId id) => AllTools[(int)id];

        public static readonly string[] TalismanNames = { "Firecracker", "Seeker", "Flare", "Hourglass Sand", "Sweep", "Golden Touch" };
        public static readonly string[] TalismanDescs =
        {
            "Burn any tile on the board and its twin", "Pull any face-up tile into your rack, even a blocked one",
            "Reveal 8 face-down tiles", "+5 draws this hand", "Empty your rack", "3 face-up tiles become Gold",
        };
        public static readonly string[] TalismanFlavors =
        {
            "Loud. Effective. Slightly illegal.", "Finders keepers.", "Let there be light. Briefly.",
            "Borrowed time. Spend it.", "A clean slate, a clean conscience.", "Shiny. Very shiny.",
        };

        public static readonly string[] GuardianNames = { "", "The Narrow Gate", "The Dark Seam", "The Decoys", "The Hourglass", "The Ice Vein", "The Rockfall", "The Jade Emperor" };
        public static readonly string[] GuardianRules =
        {
            "", "One fewer rack slot", "Only free tiles show their faces", "Three vault markers; one is real",
            "A third fewer draws", "Some tiles are frozen until a neighbour leaves", "Extra rubble in the seam",
            "Dark seam, decoys and one fewer slot",
        };
        public static readonly string[] EnhNames = { "", "Jade", "Ember", "Gold" };

        readonly Random rng;
        readonly List<Guardian> guardianOrder = new List<Guardian>();

        // run
        public int Round { get; private set; }
        public int Gold { get; private set; } = 4;
        public readonly List<Tool> Tools = new List<Tool>();
        public readonly List<Talisman> Talismans = new List<Talisman>();
        public readonly List<ShopItem> Shop = new List<ShopItem>();
        public readonly List<ToolId> StarterChoices = new List<ToolId>();
        public int ExtraSlots { get; private set; }
        public int RerollCost { get; private set; } = 2;
        public bool SecondWindUsed { get; private set; }
        public int VaultsOpened { get; private set; }
        public int TreasureThisRun { get; private set; }

        // hand
        public Board Board { get; private set; }
        public Enh[] BoardEnh = new Enh[0];
        public bool[] Revealed = new bool[0];
        public int VaultTile { get; private set; } = -1;
        public readonly List<int> Decoys = new List<int>();
        public readonly List<int> Tray = new List<int>();
        public Guardian Guardian { get; private set; }
        public int Draws { get; private set; }
        public int DrawsPerHand { get; private set; }
        public int Discards { get; private set; }
        public int PicksThisHand { get; private set; }
        public int PairsThisHand { get; private set; }
        public int GoldThisHand { get; private set; }
        public int StartInTheWay { get; private set; }
        public bool RoundComplete { get; private set; }

        public int Wind => (Round - 1) / 3;
        public int Hand => (Round - 1) % 3;
        public static readonly string[] WindNames = { "East", "South", "West", "North" };
        public bool IsGuardian => Guardian != Guardian.None;
        bool Dark => Guardian == Guardian.DarkSeam || Guardian == Guardian.JadeEmperor;

        public RunState(int seed)
        {
            rng = new Random(seed);
            var pool = new List<Guardian> { Guardian.NarrowGate, Guardian.DarkSeam, Guardian.Decoys, Guardian.Hourglass, Guardian.IceVein, Guardian.Rockfall };
            DealGenerator.Shuffle(pool, rng);
            for (int i = 0; i < 3; i++) guardianOrder.Add(pool[i]);
            guardianOrder.Add(Guardian.JadeEmperor);
            Talismans.Add((Talisman)rng.Next(4));          // one to start with, to learn on
            var commons = new List<ToolId>();
            foreach (var d in AllTools) if (d.Rarity == Rarity.Common) commons.Add(d.Id);
            DealGenerator.Shuffle(commons, rng);
            for (int i = 0; i < 3 && i < commons.Count; i++) StarterChoices.Add(commons[i]);
        }

        public void ChooseStarter(ToolId id) { if (Tools.Count == 0 && StarterChoices.Contains(id)) { Tools.Add(new Tool { Id = id }); wayCache = -1; if (id == ToolId.TeaThermos) { Draws += 3; DrawsPerHand += 3; } } }

        // ---------------------------------------------------------------- tools
        public bool Has(ToolId id) { foreach (var t in Tools) if (t.Id == id) return true; return false; }
        public int Count(ToolId id) { int n = 0; foreach (var t in Tools) if (t.Id == id) n++; return n; }
        public bool ToolSlotFree => Tools.Count < MaxTools;

        public int Capacity
        {
            get
            {
                int c = StartSlots + ExtraSlots + Count(ToolId.DeepPockets);
                if (Guardian == Guardian.NarrowGate || Guardian == Guardian.JadeEmperor) c--;
                return Math.Max(2, c);
            }
        }
        public int RackSlots => StartSlots + ExtraSlots;   // bought slots (what the rack upgrade buys)

        // ---------------------------------------------------------------- the hand
        static readonly string[][] LayoutTiers =
        {
            new[] { "pyramid2", "lotus", "butterfly" },          // hand 1-2
            new[] { "lantern", "fan", "crown" },                  // 3-4
            new[] { "pagoda", "phoenix", "gate" },                // 5-6
            new[] { "mountain", "cathedral", "twinpeaks" },       // 7-8
            new[] { "temple", "citadel", "labyrinth" },           // 9-10
            new[] { "ziggurat", "monolith", "dragon" },           // 11-12
        };

        public void StartRound(int round)
        {
            Round = round;
            Guardian = Hand == 2 ? guardianOrder[Math.Min(Wind, guardianOrder.Count - 1)] : Guardian.None;
            var tier = LayoutTiers[Math.Min(LayoutTiers.Length - 1, (round - 1) / 2)];
            Board = new Board(LayoutLibrary.Get(tier[rng.Next(tier.Length)]));
            int n = Board.Count;
            Tray.Clear(); Decoys.Clear();
            PicksThisHand = PairsThisHand = GoldThisHand = 0;
            RoundComplete = false;
            BoardEnh = new Enh[n];
            Revealed = new bool[n];
            var paired = new List<int>();

            // the vault: a bottom-layer tile, buried deeper as the run goes on. Rubble: stones with no twin
            // (the odd tile out, plus more later and with the Rockfall). Retried if the pairs can't be dealt.
            bool dealt = false;
            for (int attempt = 0; attempt < 40 && !dealt; attempt++)
            {
                VaultTile = PickVault(round);
                var rest = new List<int>();
                for (int i = 0; i < n; i++) if (i != VaultTile) rest.Add(i);
                DealGenerator.Shuffle(rest, rng);
                int rubble = rest.Count % 2 + 2 * (round / 4) + (Guardian == Guardian.Rockfall ? 4 : 0);
                if ((rest.Count - rubble) % 2 != 0) rubble++;
                var stones = rest.GetRange(0, rubble);
                paired = rest.GetRange(rubble, rest.Count - rubble);
                bool[] frozen = null;
                if (Guardian == Guardian.IceVein && attempt < 30)
                {
                    frozen = new bool[n];
                    int ice = paired.Count / 5;
                    for (int k = 0; k < ice; k++) frozen[paired[k]] = true;
                }
                for (int i = 0; i < n; i++) Board.Frozen[i] = false;
                if (!DealGenerator.Deal(Board, paired, PairKinds(paired.Count / 2), rng, null, frozen)) continue;
                foreach (int s in stones) Board.Kinds[s] = RubbleKind;
                Board.Kinds[VaultTile] = VaultKind;
                if (frozen != null) for (int i = 0; i < n; i++) Board.Frozen[i] = frozen[i];
                dealt = true;
            }
            if (!dealt) throw new Exception("Could not deal dig round " + round);

            // decoy markers
            if (Guardian == Guardian.Decoys || Guardian == Guardian.JadeEmperor)
            {
                var bottom = new List<int>();
                for (int i = 0; i < n; i++) if (i != VaultTile && Board.Slots[i].z == 0 && Board.IsCovered(i)) bottom.Add(i);
                DealGenerator.Shuffle(bottom, rng);
                for (int k = 0; k < 2 && k < bottom.Count; k++) Decoys.Add(bottom[k]);
            }

            // buried treasure: more of it, deeper, as the run goes on
            int treasure = Math.Min(10, 3 + round / 2);
            for (int k = 0, placed = 0; k < paired.Count && placed < treasure; k++)
            {
                int t = paired[paired.Count - 1 - k];
                if (Board.Frozen[t]) continue;
                int roll = rng.Next(100);
                BoardEnh[t] = roll < 40 ? Enh.Gold : roll < 72 ? Enh.Jade : Enh.Ember;
                placed++;
            }

            DrawsPerHand = DrawsFor(n, round) + 3 * Count(ToolId.TeaThermos);
            Draws = DrawsPerHand;
            Discards = BaseDiscards;
            UpdateReveals(null);
            if (Has(ToolId.Seismograph)) RevealRandom(6, null);
            wayCache = -1;
            StartInTheWay = InTheWayCount;
        }

        int DrawsFor(int tiles, int round)
        {
            int d = (int)Math.Round(tiles * (DrawFraction - DrawTaper * (round - 1)));   // fewer spare draws as the run goes on
            if (Guardian == Guardian.Hourglass) d = d * 2 / 3;
            return Math.Max(MinDraws, d);
        }

        /// <summary>Bottom-layer slot for the vault, ranked by how much is in its way; deeper picks as the run goes on.</summary>
        int PickVault(int round)
        {
            // always buried: a bottom-layer tile with something on top and a few tiles in the way
            var cands = new List<(int i, int cost)>();
            for (int i = 0; i < Board.Count; i++)
                if (Board.Slots[i].z == 0 && Board.IsCovered(i)) { int c = InTheWayOf(i).Count; if (c >= 3) cands.Add((i, c)); }
            if (cands.Count == 0)
                for (int i = 0; i < Board.Count; i++)
                    if (Board.Slots[i].z == 0) cands.Add((i, InTheWayOf(i).Count));
            cands.Sort((a, b) => a.cost.CompareTo(b.cost));
            double p = Math.Min(0.95, 0.35 + 0.05 * (round - 1));
            int lo = (int)((cands.Count - 1) * Math.Max(0, p - 0.12)), hi = (int)((cands.Count - 1) * Math.Min(1, p + 0.08));
            return cands[lo + rng.Next(Math.Max(1, hi - lo + 1))].i;
        }

        /// <summary>Kinds for the pairs: ~0.8 kinds per pair, so most kinds appear as a single pair.</summary>
        List<int> PairKinds(int pairs)
        {
            int k = Math.Max(6, Math.Min(34, (int)Math.Round(pairs * KindsPerPair)));
            var kinds = new List<int>();
            for (int i = 0; i < 34; i++) kinds.Add(i);
            DealGenerator.Shuffle(kinds, rng);
            var list = new List<int>();
            for (int p = 0; p < pairs; p++) list.Add(kinds[p % k]);
            return list;
        }

        // ---------------------------------------------------------------- what's in the way
        /// <summary>Tiles that must leave before tile i can be picked: everything stacked above it, plus the cheaper
        /// side of its row (each side tile with whatever is stacked on it).</summary>
        public HashSet<int> InTheWayOf(int i)
        {
            var set = new HashSet<int>();
            AddAbove(i, set);
            if (!Has(ToolId.Mole))
            {
                var left = SideChain(i, true); var right = SideChain(i, false);
                if (left.Count > 0 && right.Count > 0) foreach (int j in left.Count <= right.Count ? left : right) set.Add(j);
            }
            return set;
        }

        public HashSet<int> InTheWay() => VaultTile >= 0 && Board.Present[VaultTile] ? InTheWayOf(VaultTile) : new HashSet<int>();

        int wayCache = -1;
        /// <summary>How many tiles still stand between you and the vault (cached; the HUD reads it every frame).</summary>
        public int InTheWayCount { get { if (wayCache < 0) wayCache = InTheWay().Count; return wayCache; } }

        void AddAbove(int i, HashSet<int> set)
        {
            foreach (int j in Board.AboveOf(i))
                if (Board.Present[j] && set.Add(j)) AddAbove(j, set);
        }

        HashSet<int> SideChain(int i, bool left)
        {
            var set = new HashSet<int>();
            var frontier = new List<int> { i };
            while (frontier.Count > 0)
            {
                var next = new List<int>();
                foreach (int f in frontier)
                    foreach (int j in left ? Board.LeftsOf(f) : Board.RightsOf(f))
                        if (Board.Present[j] && set.Add(j)) { next.Add(j); AddAbove(j, set); }
                frontier = next;
            }
            return set;
        }

        // ---------------------------------------------------------------- faces
        /// <summary>Is this tile's face shown? (revealed, or Lantern sees one layer down)</summary>
        public bool FaceUp(int i)
        {
            if (!Board.Present[i]) return false;
            if (Revealed[i]) return true;
            if (Has(ToolId.Lantern) && !Dark)
            {
                int on = 0; foreach (int j in Board.AboveOf(i)) if (Board.Present[j]) on++;
                if (on == 1) return true;
            }
            return false;
        }

        /// <summary>Treasure visible on this tile? (face-up, or Sieve)</summary>
        public bool TreasureShown(int i) => BoardEnh[i] != Enh.None && (FaceUp(i) || Has(ToolId.Sieve));

        public bool IsMarker(int i) => i == VaultTile || (Decoys.Contains(i) && !Has(ToolId.DowsingRod) && !VaultFound);
        public bool VaultFound => VaultTile >= 0 && (Revealed[VaultTile] || !Board.Present[VaultTile]);

        void UpdateReveals(List<int> into)
        {
            for (int i = 0; i < Board.Count; i++)
            {
                if (!Board.Present[i] || Revealed[i]) continue;
                bool show = Dark ? Board.IsFree(i) : !Board.IsCovered(i);
                if (show) { Revealed[i] = true; into?.Add(i); }
            }
        }

        void RevealRandom(int n, List<int> into)
        {
            var hidden = new List<int>();
            for (int i = 0; i < Board.Count; i++) if (Board.Present[i] && !Revealed[i]) hidden.Add(i);
            DealGenerator.Shuffle(hidden, rng);
            for (int k = 0; k < n && k < hidden.Count; k++) { Revealed[hidden[k]] = true; into?.Add(hidden[k]); }
        }

        // ---------------------------------------------------------------- picking
        public bool CanPick(int i)
        {
            if (i < 0 || i >= Board.Count || !Board.Present[i] || Board.Frozen[i]) return false;
            if (Board.IsFree(i)) return true;
            return Has(ToolId.Mole) && !Board.IsCovered(i);
        }

        public List<int> Pickable()
        {
            var list = new List<int>();
            for (int i = 0; i < Board.Count; i++) if (CanPick(i)) list.Add(i);
            return list;
        }

        /// <summary>Would picking this (face-up) tile clear a pair in the rack right now?</summary>
        public bool ClearsNow(int i) => FaceUp(i) && Board.Kinds[i] < RubbleKind && Tray.Contains(Board.Kinds[i]);

        public PickResult Pick(int i, bool seeker = false)
        {
            var r = new PickResult { Tile = i, Kind = Board.Kinds[i] };
            if (!seeker)
            {
                bool free = Has(ToolId.Pickaxe) && PicksThisHand % 4 == 3;
                if (free) { r.FreePick = true; r.Notes.Add("Pickaxe: free pick"); }
                else Draws--;
            }
            PicksThisHand++;
            Revealed[i] = true;
            RemoveFromBoard(i, r);

            if (i == VaultTile)
            {
                r.Vault = true; RoundComplete = true; VaultsOpened++;
                UpdateReveals(r.Revealed);
                return r;
            }

            // treasure fires as it comes out of the ground
            r.Treasure = BoardEnh[i];
            switch (r.Treasure)
            {
                case Enh.Gold: { int g = Has(ToolId.Prospector) ? 2 : 1; Earn(g); r.GoldEarned += g; } break;
                case Enh.Jade: { int d = Has(ToolId.JadeAbacus) ? 2 : 1; Draws += d; r.DrawsRefunded += d; } break;
                case Enh.Ember: { int burns = Has(ToolId.EmberBellows) ? 2 : 1; for (int b = 0; b < burns; b++) BurnNear(i, r); } break;
            }

            if (r.Kind == RubbleKind)
            {
                r.Rubble = true;
                if (Has(ToolId.RubbleCart)) { r.ToCart = true; r.Notes.Add("Rubble Cart hauls it away"); }
                else AddToRack(r);
            }
            else AddToRack(r);

            UpdateReveals(r.Revealed);
            if (!RoundComplete && !r.RackFull && Draws <= 0) r.OutOfDraws = true;
            return r;
        }

        void AddToRack(PickResult r)
        {
            int twin = r.Kind < RubbleKind ? Tray.IndexOf(r.Kind) : -1;
            if (twin >= 0)
            {
                Tray.RemoveAt(twin);
                r.Cleared = true; r.ClearedSlot = twin;
                PairsThisHand++;
                if (Has(ToolId.GoldPan) && PairsThisHand % 3 == 0) { Earn(1); r.GoldEarned++; r.Notes.Add("Gold Pan: +$1"); }
                return;
            }
            Tray.Add(r.Kind);
            if (Tray.Count >= Capacity)
            {
                if (Has(ToolId.SecondWind) && !SecondWindUsed)
                {
                    SecondWindUsed = true; Tray.Clear(); r.SecondWind = true; r.Notes.Add("Second Wind: the rack empties!");
                }
                else r.RackFull = true;
            }
        }

        void RemoveFromBoard(int i, PickResult r)
        {
            Board.Present[i] = false;
            wayCache = -1;
            foreach (int j in Board.Touching(i))
                if (Board.Present[j] && Board.Frozen[j]) { Board.Frozen[j] = false; r?.Thawed.Add(j); }
        }

        /// <summary>Ember: burn a touching tile (preferring one in the vault's way) together with its twin.</summary>
        void BurnNear(int from, PickResult r)
        {
            var way = InTheWay();
            int best = -1, bestScore = -1;
            foreach (int j in Board.Touching(from))
            {
                if (!Board.Present[j] || j == VaultTile) continue;
                int s = (way.Contains(j) ? 10 : 0) + (Board.CoversSomething(j) ? 2 : 0) + 1;
                if (s > bestScore) { bestScore = s; best = j; }
            }
            if (best < 0) return;
            Burn(best, r);
            r.Notes.Add("Ember burns a pair");
        }

        /// <summary>Removes a board tile and its twin (from the board, or from the rack if it's there). Rubble burns alone.</summary>
        void Burn(int tile, PickResult r)
        {
            int kind = Board.Kinds[tile];
            Revealed[tile] = true;
            RemoveFromBoard(tile, r);
            r.Burned.Add(tile);
            if (kind >= RubbleKind) return;
            int slot = Tray.IndexOf(kind);
            if (slot >= 0) { Tray.RemoveAt(slot); r.BurnedSlots.Add(slot); return; }
            for (int j = 0; j < Board.Count; j++)
                if (Board.Present[j] && j != VaultTile && Board.Kinds[j] == kind) { Revealed[j] = true; RemoveFromBoard(j, r); r.Burned.Add(j); return; }
        }

        public bool Discard(int slot)
        {
            if (Discards <= 0 || slot < 0 || slot >= Tray.Count) return false;
            Tray.RemoveAt(slot);
            Discards--;
            return true;
        }

        void Earn(int g) { Gold += g; GoldThisHand += g; TreasureThisRun += g; }
        public void GiveGold(int g) => Gold += g;

        // ---------------------------------------------------------------- talismans
        public static bool NeedsTarget(Talisman t) => t == Talisman.Firecracker || t == Talisman.Seeker;

        public bool CanTarget(Talisman t, int i)
        {
            if (i < 0 || i >= Board.Count || !Board.Present[i] || i == VaultTile) return false;
            if (t == Talisman.Seeker) return FaceUp(i) && !Board.Frozen[i];
            return true;
        }

        /// <summary>Uses Talisman #index. Returns an error message, or null. Seeker returns its pick in seekPick.</summary>
        public string UseTalisman(int index, int target, PickResult result, out PickResult seekPick)
        {
            seekPick = null;
            if (index < 0 || index >= Talismans.Count) return "No Talisman there";
            var t = Talismans[index];
            if (NeedsTarget(t) && !CanTarget(t, target)) return t == Talisman.Seeker ? "Seeker needs a face-up tile" : "Pick a tile to burn";
            switch (t)
            {
                case Talisman.Firecracker: Burn(target, result); UpdateReveals(result.Revealed); break;
                case Talisman.Seeker: Talismans.RemoveAt(index); seekPick = Pick(target, true); return null;
                case Talisman.Flare: RevealRandom(8, result.Revealed); break;
                case Talisman.HourglassSand: Draws += 5; result.DrawsRefunded += 5; break;
                case Talisman.Sweep: if (Tray.Count == 0) return "Your rack is already empty"; Tray.Clear(); break;
                case Talisman.GoldenTouch:
                    {
                        var c = new List<int>();
                        for (int i = 0; i < Board.Count; i++) if (Board.Present[i] && FaceUp(i) && BoardEnh[i] == Enh.None && i != VaultTile && Board.Kinds[i] < RubbleKind) c.Add(i);
                        if (c.Count == 0) return "No face-up tiles to gild";
                        DealGenerator.Shuffle(c, rng);
                        for (int k = 0; k < 3 && k < c.Count; k++) { BoardEnh[c[k]] = Enh.Gold; result.Revealed.Add(c[k]); }
                    }
                    break;
            }
            Talismans.RemoveAt(index);
            return null;
        }

        // ---------------------------------------------------------------- between hands
        public List<(string label, int amount)> CashOut()
        {
            var lines = new List<(string, int)>();
            lines.Add((IsGuardian ? "Guardian's vault" : "Vault opened", IsGuardian ? 5 : 3));
            if (GoldThisHand > 0) lines.Add(("Treasure dug up", 0));          // already in the purse; shown for the tally
            if (Draws > 0)
            {
                int pay = Has(ToolId.PatientMiner) ? Math.Min(10, Draws) : Math.Min(5, Draws / 2);
                if (pay > 0) lines.Add(("Unused draws (" + Draws + ")", pay));
            }
            int interest = Math.Min(5, Gold / 5);
            if (interest > 0) lines.Add(("Interest", interest));
            foreach (var l in lines) Gold += l.Item2;
            RerollCost = 2;
            RollShop();
            return lines;
        }

        public void RollShop()
        {
            Shop.Clear();
            var taken = new HashSet<ToolId>();
            foreach (var t in Tools) taken.Add(t.Id);
            for (int i = 0; i < 2; i++)
            {
                var pick = RandomTool(taken);
                if (!pick.HasValue) break;
                taken.Add(pick.Value);
                Shop.Add(new ShopItem { Tool = pick.Value });
            }
            Shop.Add(new ShopItem { IsTalisman = true, Talisman = (Talisman)rng.Next(TalismanNames.Length) });
            if (RackSlots < MaxRack) Shop.Add(new ShopItem { IsSlot = true });
        }

        ToolId? RandomTool(HashSet<ToolId> exclude)
        {
            int roll = rng.Next(100);
            var want = roll < 55 ? Rarity.Common : roll < 88 ? Rarity.Uncommon : Rarity.Rare;
            for (int pass = 0; pass < 2; pass++)
            {
                var pool = new List<ToolId>();
                foreach (var d in AllTools)
                    if (!exclude.Contains(d.Id) && (pass == 1 || d.Rarity == want) && (d.Id == ToolId.DeepPockets || !Has(d.Id))) pool.Add(d.Id);
                if (pool.Count > 0) return pool[rng.Next(pool.Count)];
            }
            return null;
        }

        public bool CanReroll => Gold >= RerollCost;
        public void Reroll() { if (!CanReroll) return; Gold -= RerollCost; RerollCost++; RollShop(); }

        public string Buy(int index)
        {
            if (index < 0 || index >= Shop.Count) return "Gone";
            var item = Shop[index];
            if (item.Sold) return "Sold out";
            if (Gold < item.Price) return "Not enough gold";
            if (item.IsTalisman && Talismans.Count >= MaxTalismans) return "Talisman slots full: use one first";
            if (!item.IsTalisman && !item.IsSlot && !ToolSlotFree) return "Tool belt full: sell one first";
            Gold -= item.Price;
            item.Sold = true;
            if (item.IsTalisman) Talismans.Add(item.Talisman);
            else if (item.IsSlot) ExtraSlots++;
            else Tools.Add(new Tool { Id = item.Tool });
            wayCache = -1;
            return null;
        }

        public int Sell(int toolIndex)
        {
            if (toolIndex < 0 || toolIndex >= Tools.Count) return 0;
            int v = Tools[toolIndex].SellValue;
            Tools.RemoveAt(toolIndex);
            Gold += v;
            return v;
        }

        public void MoveTool(int from, int to)
        {
            if (from < 0 || from >= Tools.Count || to < 0 || to >= Tools.Count) return;
            var t = Tools[from]; Tools.RemoveAt(from); Tools.Insert(to, t);
        }

        // debug / test helpers
        public void GiveTool(ToolId id) { if (ToolSlotFree) Tools.Add(new Tool { Id = id }); }
        public void GiveTalisman(Talisman t) { if (Talismans.Count < MaxTalismans) Talismans.Add(t); }
    }
}
