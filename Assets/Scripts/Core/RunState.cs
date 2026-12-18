using System;
using System.Collections.Generic;

namespace Mahjong
{
    public enum CharmId
    {
        JadeRack, DragonsEye, FourWinds, BambooGrove, TenThousand, FullMoon, LuckySevens, Gambler, Momentum, CleanSweep, Pressure, Abacus,
        Chowhound, PuristsBrush, TwinPines
    }

    /// <summary>Mahjong melds are this mode's hand types (Balatro: Pair, Straight, ...).</summary>
    public enum Meld { Pair, Chow, Gale, Court }

    /// <summary>Boss of the third hand of every Wind.</summary>
    public enum Guardian { None, NarrowGate, Miser, StoneFace, JadeEmperor }

    public class CharmDef
    {
        public CharmId Id;
        public string Name, Desc, Flavor, Glyph;
        public bool Stackable;
        public CharmDef(CharmId id, string glyph, string name, string desc, string flavor, bool stackable = false)
        { Id = id; Glyph = glyph; Name = name; Desc = desc; Flavor = flavor; Stackable = stackable; }
    }

    public class GuardianDef
    {
        public Guardian Id;
        public string Name, Rule, Taunt;
        public GuardianDef(Guardian id, string name, string rule, string taunt) { Id = id; Name = name; Rule = rule; Taunt = taunt; }
    }

    /// <summary>A reward after a won hand: a Charm, or a Scroll that levels up a meld.</summary>
    public struct Reward
    {
        public bool IsScroll;
        public CharmId Charm;
        public Meld Meld;
    }

    /// <summary>What happened when a tile was picked into the tray (drives the animation and HUD).</summary>
    public class PickResult
    {
        public bool Ok;
        public int Kind;
        public int Slot;                                       // tray slot the tile flies to
        public bool Matched;                                   // a meld formed and cleared
        public Meld Meld;
        public readonly List<int> Consumed = new List<int>();  // tray slots used by the meld (before removal)
        public bool Pure;
        public int Chips;
        public float Mult;
        public int Chain;
        public long Gained;
        public readonly List<string> Triggers = new List<string>();   // charm names that fired
        public bool RoundWon, RunWon, TrayFull, BoardOut;
    }

    /// <summary>
    /// Roguelike run rules (no Unity). Mahjong board + a tray of slots: pick a free tile and it goes to the tray.
    /// When the new tile completes a meld with tiles already in the tray (Pair, Chow, Gale, Dragon Court) the meld clears
    /// and scores Chips x Mult. Full tray with no meld = run over. Four Winds x three hands; the third is a Guardian.
    /// </summary>
    public class RunState
    {
        public const int BaseSlots = 5, MaxCharms = 5, HandsPerWind = 3, Winds = 4, TotalRounds = HandsPerWind * Winds;
        public static readonly string[] WindNames = { "East", "South", "West", "North" };

        public static readonly string[] MeldNames = { "Pair", "Chow", "Gale", "Dragon Court" };
        public static readonly string[] MeldDescs = { "Two identical tiles", "Three in a row, same suit", "Three different Winds", "All three Dragons" };
        static readonly int[] MeldChips = { 10, 30, 40, 50 }, MeldMult = { 1, 3, 4, 5 }, ChipsPerLevel = { 10, 20, 25, 25 }, MultPerLevel = { 1, 2, 2, 2 };

        public static readonly CharmDef[] AllCharms =
        {
            new CharmDef(CharmId.JadeRack, "+1", "Jade Rack", "+1 tray slot", "More room for bad decisions.", true),
            new CharmDef(CharmId.DragonsEye, "x3", "Dragon's Eye", "Dragon melds: x3 Mult", "It's watching. It approves."),
            new CharmDef(CharmId.FourWinds, "+6", "Four Winds", "Wind melds: +6 Mult", "Every direction is up."),
            new CharmDef(CharmId.BambooGrove, "+40", "Bamboo Grove", "Bamboo melds: +40 Chips", "Grows an inch a day. Scores more."),
            new CharmDef(CharmId.TenThousand, "x1.5", "Ten Thousand", "Character melds: x1.5 Mult", "Wan wan wan."),
            new CharmDef(CharmId.FullMoon, "+3", "Full Moon", "Circle melds: +3 Mult", "Round tiles, round numbers."),
            new CharmDef(CharmId.LuckySevens, "77", "Lucky Sevens", "Melds with a 7: +77 Chips", "Statistically meaningless. Emotionally vital."),
            new CharmDef(CharmId.Gambler, "x2", "Gambler", "Waiting tiles give double Mult", "Fortune favours the cluttered."),
            new CharmDef(CharmId.Momentum, ">>", "Momentum", "Chains grow twice as fast", "Don't stop. Don't think."),
            new CharmDef(CharmId.CleanSweep, "x2", "Clean Sweep", "x2 Mult if the meld empties the tray", "Marie Kondo has entered the chat."),
            new CharmDef(CharmId.Pressure, "x3", "Pressure", "x3 Mult if the tray was one from full", "Diamonds are made this way."),
            new CharmDef(CharmId.Abacus, "+5", "Abacus", "+5 Chips per meld cleared this hand", "Click, clack, profit."),
            new CharmDef(CharmId.Chowhound, "x2", "Chowhound", "Chows: x2 Mult", "Always hungry for a run."),
            new CharmDef(CharmId.PuristsBrush, "x3", "Purist's Brush", "Pure melds give x3 instead of x2", "One suit. One stroke. One truth."),
            new CharmDef(CharmId.TwinPines, "+30", "Twin Pines", "Pairs: +30 Chips", "Two of a kind, twice the pine."),
        };

        public static readonly GuardianDef[] AllGuardians =
        {
            null,
            new GuardianDef(Guardian.NarrowGate, "The Narrow Gate", "Tray has one fewer slot", "Mind your elbows. It's cosy in here."),
            new GuardianDef(Guardian.Miser, "The Miser", "Pairs score half", "Pairs? How common. Half price."),
            new GuardianDef(Guardian.StoneFace, "Stone Face", "Chains don't multiply", "...")
            ,
            new GuardianDef(Guardian.JadeEmperor, "The Jade Emperor", "One fewer slot, and pairs score half", "You've come far, little tile. No further."),
        };

        public static CharmDef Def(CharmId id) => AllCharms[(int)id];
        public static GuardianDef Def(Guardian g) => AllGuardians[(int)g];

        /// <summary>Boards per round.</summary>
        static readonly string[] RoundLayouts = { "pyramid2", "twins", "butterfly", "cross", "fan", "diamond", "rings", "hourglass", "bridge", "gate", "waves", "lantern" };

        public int Round { get; private set; }
        public long Score { get; private set; }
        public long Target { get; private set; }
        public long TotalScore { get; private set; }
        public int MeldsThisRound { get; private set; }
        public int Chain { get; private set; }
        public long BestMeld { get; private set; }
        public string BestMeldName { get; private set; } = "";
        public Board Board { get; private set; }
        public Guardian Guardian { get; private set; }
        public readonly List<int> Tray = new List<int>();
        public readonly List<CharmId> Charms = new List<CharmId>();
        public readonly int[] MeldLevel = { 1, 1, 1, 1 };
        public bool Over { get; private set; }
        public bool RoundComplete { get; private set; }

        readonly Random rng;
        readonly List<Guardian> guardianOrder;

        public RunState(int seed)
        {
            rng = new Random(seed);
            guardianOrder = new List<Guardian> { Guardian.NarrowGate, Guardian.Miser, Guardian.StoneFace };
            DealGenerator.Shuffle(guardianOrder, rng);
            guardianOrder.Add(Guardian.JadeEmperor);
        }

        public int Wind => (Round - 1) / HandsPerWind;
        public int Hand => (Round - 1) % HandsPerWind;       // 0, 1, 2 (= Guardian)
        public string RoundTitle => WindNames[Math.Min(Wind, Winds - 1)] + " Wind  ·  " + (Hand == 2 ? "Guardian" : "Hand " + (Hand + 1));

        public int Capacity
        {
            get
            {
                int c = BaseSlots;
                foreach (var ch in Charms) if (ch == CharmId.JadeRack) c++;
                if (Guardian == Guardian.NarrowGate || Guardian == Guardian.JadeEmperor) c--;
                return c;
            }
        }

        public bool Has(CharmId id) => Charms.Contains(id);

        public static int MeldChipsAt(Meld m, int level) => MeldChips[(int)m] + ChipsPerLevel[(int)m] * (level - 1);
        public static int MeldMultAt(Meld m, int level) => MeldMult[(int)m] + MultPerLevel[(int)m] * (level - 1);
        public int MeldBaseChips(Meld m) => MeldChipsAt(m, MeldLevel[(int)m]);
        public int MeldBaseMult(Meld m) => MeldMultAt(m, MeldLevel[(int)m]);

        public static string LayoutFor(int round) => RoundLayouts[Math.Min(round, RoundLayouts.Length) - 1];

        /// <summary>Target = the board's total pair chips x a factor that rises each hand (Guardians a little more).</summary>
        public static double TargetFactor(int round) => TargetFactors[Math.Min(round, TargetFactors.Length) - 1] + 0.3 * Math.Max(0, round - TargetFactors.Length);

        // Tuned with bots (no charms): careful pair play clears about 1.05x the board's pair chips, so the first Wind is
        // winnable by playing safe, and later Winds need melds, Pure trays, chains, charms and scrolls.
        static readonly double[] TargetFactors = { 0.55, 0.7, 0.85, 0.95, 1.1, 1.25, 1.4, 1.55, 1.75, 1.95, 2.15, 2.4 };

        public void StartRound(int round)
        {
            Round = round;
            Guardian = Hand == 2 ? guardianOrder[Math.Min(Wind, guardianOrder.Count - 1)] : Guardian.None;
            Board = new Board(LayoutLibrary.Get(LayoutFor(round)));
            var all = new List<int>();
            for (int i = 0; i < Board.Count; i++) all.Add(i);
            if (!DealGenerator.Deal(Board, all, RunKinds(Board.Count / 2), rng))
                throw new Exception("Could not deal run round " + round);
            Tray.Clear();
            Score = 0; Chain = 0; MeldsThisRound = 0;
            RoundComplete = false;
            long chips = 0;
            for (int i = 0; i < Board.Count; i++) chips += TileValue(Board.Kinds[i]);
            chips += 10 * (Board.Count / 2);
            Target = RoundTo((long)(chips * TargetFactor(round)), 10);
        }

        /// <summary>
        /// Kinds for a run board: about 0.6 kinds per pair, so most kinds come as 4 tiles. Numbered kinds are dealt
        /// as contiguous rank windows in two suits (three on big boards), plus the Dragons and then the Winds as the
        /// board grows, so Chows, Gales, Dragon Courts and Pure trays are all realistic.
        /// </summary>
        List<int> RunKinds(int pairs)
        {
            int k = Math.Max(8, Math.Min(25, (int)Math.Round(pairs * 0.6)));
            var kinds = new List<int>();
            if (k >= 12) for (int d = 31; d <= 33; d++) kinds.Add(d);   // Dragons from hand 3
            if (k >= 16) for (int w = 27; w <= 30; w++) kinds.Add(w);   // Winds from the South Wind on
            int numbered = k - kinds.Count;
            var suits = new List<int> { 0, 1, 2 };
            DealGenerator.Shuffle(suits, rng);
            int suitCount = numbered > 16 ? 3 : 2;
            for (int i = 0; i < suitCount; i++)
            {
                int width = Math.Min(9, numbered / suitCount + (i < numbered % suitCount ? 1 : 0));
                int startRank = rng.Next(0, 9 - width + 1);
                for (int r = startRank; r < startRank + width; r++) kinds.Add(suits[i] * 9 + r);
            }
            DealGenerator.Shuffle(kinds, rng);
            var list = new List<int>();
            for (int p = 0; p < pairs; p++) list.Add(kinds[p % kinds.Count]);
            return list;
        }

        static long RoundTo(long v, long step) => (v + step / 2) / step * step;

        /// <summary>Chip value of one tile: number tiles = rank, Winds = 10, Dragons = 15.</summary>
        public static int TileValue(int kind)
        {
            switch (TileKinds.SuitOf(kind))
            {
                case Suit.Wind: return 10;
                case Suit.Dragon: return 15;
                default: return TileKinds.RankOf(kind);
            }
        }

        /// <summary>Dots, Bamboo, Characters, or Honors (Winds + Dragons): the "suit" Pure checks.</summary>
        public static int Family(int kind) => kind < 27 ? kind / 9 : 3;

        static bool IsNumbered(int kind) => kind < 27;

        // ---------------- melds ----------------
        class Candidate { public Meld meld; public List<int> slots; public int chips; public float mult; public bool pure; public List<string> triggers; public long gain; }

        /// <summary>All melds the new tile would complete with the tray as it is.</summary>
        List<Candidate> Candidates(int kind)
        {
            var list = new List<Candidate>();
            int pair = Tray.IndexOf(kind);
            if (pair >= 0) list.Add(new Candidate { meld = Meld.Pair, slots = new List<int> { pair } });
            if (IsNumbered(kind))
            {
                int start = kind / 9 * 9, r = kind % 9;
                int[,] opts = { { -2, -1 }, { -1, 1 }, { 1, 2 } };
                for (int o = 0; o < 3; o++)
                {
                    int a = r + opts[o, 0], b = r + opts[o, 1];
                    if (a < 0 || b > 8) continue;
                    int ia = Tray.IndexOf(start + a), ib = Tray.IndexOf(start + b);
                    if (ia >= 0 && ib >= 0) list.Add(new Candidate { meld = Meld.Chow, slots = new List<int> { ia, ib } });
                }
            }
            else if (TileKinds.SuitOf(kind) == Suit.Wind)
            {
                var slots = new List<int>();
                var seen = new HashSet<int> { kind };
                for (int i = 0; i < Tray.Count && slots.Count < 2; i++)
                    if (TileKinds.SuitOf(Tray[i]) == Suit.Wind && seen.Add(Tray[i])) slots.Add(i);
                if (slots.Count == 2) list.Add(new Candidate { meld = Meld.Gale, slots = slots });
            }
            else
            {
                var slots = new List<int>();
                for (int d = 31; d <= 33; d++)
                {
                    if (d == kind) continue;
                    int i = Tray.IndexOf(d);
                    if (i >= 0) slots.Add(i);
                }
                if (slots.Count == 2) list.Add(new Candidate { meld = Meld.Court, slots = slots });
            }
            foreach (var c in list) Evaluate(c, kind);
            return list;
        }

        void Evaluate(Candidate c, int kind)
        {
            c.triggers = new List<string>();
            var tiles = new List<int> { kind };
            foreach (int s in c.slots) tiles.Add(Tray[s]);
            int fam = Family(kind);
            bool any7 = false;
            int chips = MeldBaseChips(c.meld);
            foreach (int t in tiles) { chips += TileValue(t); if (IsNumbered(t) && t % 9 == 6) any7 = true; }

            if (fam == 1 && Has(CharmId.BambooGrove)) { chips += 40; c.triggers.Add("Bamboo Grove"); }
            if (any7 && Has(CharmId.LuckySevens)) { chips += 77; c.triggers.Add("Lucky Sevens"); }
            if (c.meld == Meld.Pair && Has(CharmId.TwinPines)) { chips += 30; c.triggers.Add("Twin Pines"); }
            if (MeldsThisRound > 0 && Has(CharmId.Abacus)) { chips += 5 * MeldsThisRound; c.triggers.Add("Abacus"); }
            if (c.meld == Meld.Pair && (Guardian == Guardian.Miser || Guardian == Guardian.JadeEmperor)) chips /= 2;

            int waiting = Tray.Count - c.slots.Count;               // tiles left behind in the tray
            float mult = MeldBaseMult(c.meld) + waiting;
            if (waiting > 0 && Has(CharmId.Gambler)) { mult += waiting; c.triggers.Add("Gambler"); }
            Suit suit = TileKinds.SuitOf(kind);
            if (suit == Suit.Wind && Has(CharmId.FourWinds)) { mult += 6; c.triggers.Add("Four Winds"); }
            if (suit == Suit.Dots && Has(CharmId.FullMoon)) { mult += 3; c.triggers.Add("Full Moon"); }
            if (suit == Suit.Dragon && Has(CharmId.DragonsEye)) { mult *= 3; c.triggers.Add("Dragon's Eye"); }
            if (suit == Suit.Stars && Has(CharmId.TenThousand)) { mult *= 1.5f; c.triggers.Add("Ten Thousand"); }
            if (c.meld == Meld.Chow && Has(CharmId.Chowhound)) { mult *= 2; c.triggers.Add("Chowhound"); }
            if (waiting == 0 && Has(CharmId.CleanSweep)) { mult *= 2; c.triggers.Add("Clean Sweep"); }
            if (Tray.Count == Capacity - 1 && Has(CharmId.Pressure)) { mult *= 3; c.triggers.Add("Pressure"); }

            // Pure (the flush): every tile in the tray shares the meld's suit, with at least one more waiting beside the meld.
            c.pure = waiting >= 1 && Tray.Count + 1 >= 3;
            foreach (int t in Tray) if (Family(t) != fam) { c.pure = false; break; }
            if (c.pure)
            {
                bool brush = Has(CharmId.PuristsBrush);
                mult *= brush ? 3 : 2;
                if (brush) c.triggers.Add("Purist's Brush");
            }

            int chain = Chain + (Has(CharmId.Momentum) ? 2 : 1);
            if (Guardian != Guardian.StoneFace) mult *= chain;

            c.chips = chips;
            c.mult = mult;
            c.gain = (long)Math.Round(chips * mult);
        }

        public PickResult Pick(int tile)
        {
            var r = new PickResult();
            if (Over || RoundComplete || tile < 0 || !Board.IsPickable(tile)) return r;
            r.Ok = true;
            int kind = Board.Kinds[tile];
            r.Kind = kind;
            Board.Present[tile] = false;

            Candidate best = null;
            foreach (var c in Candidates(kind))
                if (best == null || c.gain > best.gain || (c.gain == best.gain && c.meld > best.meld)) best = c;

            if (best == null)
            {
                Tray.Add(kind);
                r.Slot = Tray.Count - 1;
                Chain = 0;
                if (Tray.Count >= Capacity) { r.TrayFull = true; Over = true; }
                else if (Board.Remaining == 0) { r.BoardOut = true; Over = true; }
                return r;
            }

            r.Matched = true;
            r.Meld = best.meld;
            r.Consumed.AddRange(best.slots);
            r.Consumed.Sort();
            r.Slot = r.Consumed[0];
            r.Pure = best.pure;
            r.Chips = best.chips;
            r.Mult = best.mult;
            r.Gained = best.gain;
            r.Triggers.AddRange(best.triggers);
            Chain += Has(CharmId.Momentum) ? 2 : 1;
            r.Chain = Guardian == Guardian.StoneFace ? 1 : Chain;
            for (int i = r.Consumed.Count - 1; i >= 0; i--) Tray.RemoveAt(r.Consumed[i]);
            MeldsThisRound++;
            Score += r.Gained;
            TotalScore += r.Gained;
            if (r.Gained > BestMeld) { BestMeld = r.Gained; BestMeldName = (r.Pure ? "Pure " : "") + MeldNames[(int)r.Meld]; }

            if (Score >= Target)
            {
                r.RoundWon = true; RoundComplete = true;
                if (Round >= TotalRounds) { r.RunWon = true; Over = true; }
            }
            else if (Board.Remaining == 0) { r.BoardOut = true; Over = true; }
            return r;
        }

        // ---------------- rewards ----------------
        /// <summary>Three offers: mostly Charms the player doesn't own (Jade Rack may repeat), plus a Scroll that levels a meld.</summary>
        public List<Reward> Offers()
        {
            var pool = new List<CharmId>();
            foreach (var d in AllCharms) if (d.Stackable || !Has(d.Id)) pool.Add(d.Id);
            DealGenerator.Shuffle(pool, rng);
            var offers = new List<Reward>();
            for (int i = 0; i < 2 && i < pool.Count; i++) offers.Add(new Reward { Charm = pool[i] });
            var melds = new List<Meld> { Meld.Pair, Meld.Chow, Meld.Chow, Meld.Gale, Meld.Court };   // Chow scrolls are commoner
            offers.Add(new Reward { IsScroll = true, Meld = melds[rng.Next(melds.Count)] });
            DealGenerator.Shuffle(offers, rng);
            return offers;
        }

        public bool CanTakeCharm => Charms.Count < MaxCharms;

        public void Take(Reward r)
        {
            if (r.IsScroll) { MeldLevel[(int)r.Meld]++; return; }
            if (CanTakeCharm) Charms.Add(r.Charm);
            else Charms[0] = r.Charm;   // full: replaces the oldest
        }
    }
}
