using System;
using System.Collections.Generic;

namespace Mahjong
{
    public enum CharmId { JadeRack, DragonsEye, FourWinds, BambooGrove, TenThousand, FullMoon, LuckySevens, Gambler, Momentum, CleanSweep, Pressure, Abacus }

    public class CharmDef
    {
        public CharmId Id;
        public string Name, Desc;
        public bool Stackable;
        public CharmDef(CharmId id, string name, string desc, bool stackable = false) { Id = id; Name = name; Desc = desc; Stackable = stackable; }
    }

    /// <summary>What happened when a tile was picked into the tray (drives the animation and HUD).</summary>
    public class PickResult
    {
        public bool Ok;
        public int Kind;
        public int Slot;             // tray slot the tile lands in (the twin's slot when it matched)
        public bool Matched;
        public int Chips;
        public float Mult;
        public int Chain;
        public long Gained;
        public readonly List<string> Triggers = new List<string>();   // charm names that fired
        public bool RoundWon, TrayFull, BoardOut;
    }

    /// <summary>
    /// Roguelike run rules (no Unity): Mahjong board + a tray of slots. Pick a free tile, it goes to the tray;
    /// two identical tiles in the tray destroy each other and score Chips x Mult. Full tray = run over.
    /// Reach the round's score target to win the round and pick a Charm.
    /// </summary>
    public class RunState
    {
        public const int BaseSlots = 5, MaxCharms = 5;

        public static readonly CharmDef[] AllCharms =
        {
            new CharmDef(CharmId.JadeRack, "Jade Rack", "+1 tray slot", true),
            new CharmDef(CharmId.DragonsEye, "Dragon's Eye", "Dragon pairs: x3 Mult"),
            new CharmDef(CharmId.FourWinds, "Four Winds", "Wind pairs: +6 Mult"),
            new CharmDef(CharmId.BambooGrove, "Bamboo Grove", "Bamboo pairs: +40 Chips"),
            new CharmDef(CharmId.TenThousand, "Ten Thousand", "Character pairs: x1.5 Mult"),
            new CharmDef(CharmId.FullMoon, "Full Moon", "Circle pairs: +3 Mult"),
            new CharmDef(CharmId.LuckySevens, "Lucky Sevens", "Pairs of 7s: +77 Chips"),
            new CharmDef(CharmId.Gambler, "Gambler", "+1 Mult per tile in the tray"),
            new CharmDef(CharmId.Momentum, "Momentum", "Chains grow twice as fast"),
            new CharmDef(CharmId.CleanSweep, "Clean Sweep", "x2 Mult if the pair empties the tray"),
            new CharmDef(CharmId.Pressure, "Pressure", "x3 Mult if the tray was one from full"),
            new CharmDef(CharmId.Abacus, "Abacus", "+3 Chips per pair cleared this round"),
        };

        public static CharmDef Def(CharmId id) => AllCharms[(int)id];

        /// <summary>Boards per round; after the list ends the last boards repeat with rising targets.</summary>
        static readonly string[] RoundLayouts = { "pyramid2", "twins", "butterfly", "cross", "fan", "diamond", "rings", "hourglass", "bridge", "gate", "waves", "lantern" };

        public int Round { get; private set; }
        public long Score { get; private set; }
        public long Target { get; private set; }
        public long TotalScore { get; private set; }
        public int PairsThisRound { get; private set; }
        public int Chain { get; private set; }
        public long BestPair { get; private set; }
        public Board Board { get; private set; }
        public readonly List<int> Tray = new List<int>();
        public readonly List<CharmId> Charms = new List<CharmId>();
        public bool Over { get; private set; }
        public bool RoundComplete { get; private set; }

        readonly Random rng;

        public RunState(int seed) { rng = new Random(seed); }

        public int Capacity
        {
            get { int c = BaseSlots; foreach (var ch in Charms) if (ch == CharmId.JadeRack) c++; return c; }
        }

        public bool Has(CharmId id) => Charms.Contains(id);

        public static string LayoutFor(int round) => RoundLayouts[Math.Min(round, RoundLayouts.Length) - 1];

        /// <summary>Round target: the board's total pair chips x a factor that rises each round.</summary>
        public static double TargetFactor(int round) => 1.1 + 0.35 * (round - 1) + (round > RoundLayouts.Length ? 0.4 * (round - RoundLayouts.Length) : 0);

        public void StartRound(int round)
        {
            Round = round;
            Board = new Board(LayoutLibrary.Get(LayoutFor(round)));
            var all = new List<int>();
            for (int i = 0; i < Board.Count; i++) all.Add(i);
            if (!DealGenerator.Deal(Board, all, DealGenerator.MakeKindPairs(Board.Count / 2, rng), rng))
                throw new Exception("Could not deal run round " + round);
            Tray.Clear();
            Score = 0; Chain = 0; PairsThisRound = 0;
            RoundComplete = false;
            long chips = 0;
            for (int i = 0; i < Board.Count; i++) chips += TileValue(Board.Kinds[i]);   // = sum over pairs of 2*value
            chips += 10 * (Board.Count / 2);
            Target = RoundTo((long)(chips * TargetFactor(round)), 10);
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

        public PickResult Pick(int tile)
        {
            var r = new PickResult();
            if (Over || RoundComplete || tile < 0 || !Board.IsPickable(tile)) return r;
            r.Ok = true;
            int kind = Board.Kinds[tile];
            r.Kind = kind;
            Board.Present[tile] = false;
            int twin = Tray.IndexOf(kind);
            if (twin < 0)
            {
                Tray.Add(kind);
                r.Slot = Tray.Count - 1;
                Chain = 0;
                if (Tray.Count >= Capacity) { r.TrayFull = true; Over = true; }
                else if (Board.Remaining == 0) { r.BoardOut = true; Over = true; }
                return r;
            }

            // A pair: score it, then remove both.
            r.Matched = true;
            r.Slot = twin;
            int held = Tray.Count;                           // tiles in the tray when the pair lands (incl. the twin)
            bool wasNearlyFull = Tray.Count == Capacity - 1;
            Chain += Has(CharmId.Momentum) ? 2 : 1;
            r.Chain = Chain;
            Suit suit = TileKinds.SuitOf(kind);

            int chips = 10 + 2 * TileValue(kind);
            if (suit == Suit.Bamboo && Has(CharmId.BambooGrove)) { chips += 40; r.Triggers.Add("Bamboo Grove"); }
            if (suit <= Suit.Stars && TileKinds.RankOf(kind) == 7 && Has(CharmId.LuckySevens)) { chips += 77; r.Triggers.Add("Lucky Sevens"); }
            if (Has(CharmId.Abacus) && PairsThisRound > 0) { chips += 3 * PairsThisRound; r.Triggers.Add("Abacus"); }

            float mult = 1 + held;
            if (Has(CharmId.Gambler)) { mult += held; r.Triggers.Add("Gambler"); }
            if (suit == Suit.Wind && Has(CharmId.FourWinds)) { mult += 6; r.Triggers.Add("Four Winds"); }
            if (suit == Suit.Dots && Has(CharmId.FullMoon)) { mult += 3; r.Triggers.Add("Full Moon"); }
            if (suit == Suit.Dragon && Has(CharmId.DragonsEye)) { mult *= 3; r.Triggers.Add("Dragon's Eye"); }
            if (suit == Suit.Stars && Has(CharmId.TenThousand)) { mult *= 1.5f; r.Triggers.Add("Ten Thousand"); }
            if (held == 1 && Has(CharmId.CleanSweep)) { mult *= 2; r.Triggers.Add("Clean Sweep"); }
            if (wasNearlyFull && Has(CharmId.Pressure)) { mult *= 3; r.Triggers.Add("Pressure"); }
            mult *= Chain;

            Tray.RemoveAt(twin);
            PairsThisRound++;
            r.Chips = chips;
            r.Mult = mult;
            r.Gained = (long)Math.Round(chips * mult);
            Score += r.Gained;
            TotalScore += r.Gained;
            if (r.Gained > BestPair) BestPair = r.Gained;

            if (Score >= Target) { r.RoundWon = true; RoundComplete = true; }
            else if (Board.Remaining == 0) { r.BoardOut = true; Over = true; }
            return r;
        }

        /// <summary>Three different charm offers the player doesn't already own (Jade Rack may repeat).</summary>
        public List<CharmId> Offers(int count = 3)
        {
            var pool = new List<CharmId>();
            foreach (var d in AllCharms) if (d.Stackable || !Has(d.Id)) pool.Add(d.Id);
            DealGenerator.Shuffle(pool, rng);
            if (pool.Count > count) pool.RemoveRange(count, pool.Count - count);
            return pool;
        }

        public bool CanTakeCharm => Charms.Count < MaxCharms;

        public void TakeCharm(CharmId id) { if (CanTakeCharm) Charms.Add(id); }

        public void ReplaceCharm(int index, CharmId id) { if (index >= 0 && index < Charms.Count) Charms[index] = id; }
    }
}
