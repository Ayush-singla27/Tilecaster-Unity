using System;
using System.Collections.Generic;

namespace Mahjong
{
    public enum JokerId
    {
        // common
        BambooGrove, FullMoon, TenThousand, TwinPines, LuckySevens, Abacus, GoldenToad, Lantern,
        // uncommon
        Gambler, FourWinds, Chowhound, CleanSweep, Momentum, JadeRack, PaperTiger, HungryGhost, GappedBridge,
        // rare
        DragonsEye, Pressure, PuristsBrush, MixedBlessing, EchoChamber, EmperorsSeal,
        // synergy bridges (v0.5)
        Packrat, Drummer, SteadyRhythm, Jeweler, Firekeeper, Alchemist, Midas, Prospector, FireworkShow, Recycler, FengShui, InkStone, LuckyCat, AncestralShrine,
        // tempo + discard (v0.6)
        PatientMonk, ThirdHand, Scavenger, BurningIncense, Thrifty, LastGasp,
        // resonance bridges (v0.7)
        Mirror, LacquerCabinet, Kiln, TempleBell, KiteMaker, WindChime, CharmCollector, TeaMaster, EmptyBowl, SweptCourtyard,
        BountyHunter, TrophyWall, Gallery, JadeMerchant,
    }

    /// <summary>Joker editions (Balatro): Foil +50 Chips, Holographic +10 Mult, Polychrome x1.5 Mult, always on.</summary>
    public enum Edition { None, Foil, Holo, Poly }

    /// <summary>Enchanted tiles (Balatro's enhanced cards): Jade +25 Chips, Ember +3 Mult, Gold +$1 when scored.</summary>
    public enum Enh { None, Jade, Ember, Gold }

    /// <summary>A rack slot. Special slots enchant a tile that comes to rest in them (same values as Enh).</summary>
    public enum SlotKind { Plain, Jade, Ember, Gold }

    /// <summary>Rack upgrades sold in the Tea House.</summary>
    public enum RackUp { AddSlot, Jade, Ember, Gold }

    /// <summary>One-use consumables (the classic mode's abilities, reborn). Two slots.</summary>
    public enum Talisman { Firecracker, Seeker, EmberBrush, JadeSeal, GoldenTouch, HourglassSand, GildedInk, ThunderDrum }

    public enum Rarity { Common, Uncommon, Rare }

    /// <summary>Mahjong melds are this mode's hand types (Balatro: Pair, Straight, ...).</summary>
    public enum Meld { Pair, Chow, Gale, Court }

    /// <summary>Boss of the third hand of every Wind.</summary>
    public enum Guardian { None, NarrowGate, Miser, StoneFace, JadeEmperor, Hourglass, Hermit }

    public class JokerDef
    {
        public JokerId Id;
        public Rarity Rarity;
        public string Name, Desc, Flavor, Tags;
        public bool Stackable, Scaling;
        public JokerDef(JokerId id, Rarity rarity, string name, string desc, string flavor, bool stackable = false, bool scaling = false, string tags = "")
        { Id = id; Rarity = rarity; Name = name; Desc = desc; Flavor = flavor; Stackable = stackable; Scaling = scaling; Tags = tags; }
        public int Price => Rarity == Rarity.Common ? 4 : Rarity == Rarity.Uncommon ? 6 : 8;
    }

    /// <summary>An owned Joker. Counter holds a scaling Joker's growth.</summary>
    public class Joker
    {
        public JokerId Id;
        public int Counter;
        public Edition Edition;
        public JokerDef Def => RunState.Def(Id);
        public int SellValue => Math.Max(1, (Def.Price + RunState.EditionPrice(Edition)) / 2);
    }

    public class GuardianDef
    {
        public Guardian Id;
        public string Name, Rule, Taunt;
        public GuardianDef(Guardian id, string name, string rule, string taunt) { Id = id; Name = name; Rule = rule; Taunt = taunt; }
    }

    /// <summary>Something for sale in the shop: a Joker, or a Scroll that levels up a meld.</summary>
    public class ShopItem
    {
        public bool IsScroll, IsTalisman, IsRack;
        public RackUp Rack;
        public Edition Edition;
        public JokerId Joker;
        public Meld Meld;
        public Talisman Talisman;
        public bool Sold;
        public int Price => IsRack ? (Rack == RackUp.AddSlot ? 7 : 5) : IsScroll || IsTalisman ? 3 : RunState.Def(Joker).Price + RunState.EditionPrice(Edition);
    }

    /// <summary>One step of the scoring sequence (Balatro-style): who fired, what it did, chips/mult after it.</summary>
    public class ScoreStep
    {
        public string Source;          // meld name, "Pure", "Chain", a Guardian or Joker name
        public int JokerIndex = -1;    // >= 0 when a Joker fired (its slot, left to right)
        public string Label;           // "+40 Chips", "+4 Mult", "x2 Mult"
        public int Kind;               // 0 = chips, 1 = +mult, 2 = xmult, 3 = other
        public int Chips;
        public float Mult;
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
        public bool Pure, Echo;
        public int Chips;
        public float Mult;
        public int Chain;
        public long Gained;
        public readonly List<ScoreStep> Steps = new List<ScoreStep>();
        public bool RoundWon, RunWon, TrayFull, BoardOut;
        public Enh Enh;                                        // enchantment of the picked tile
        public int GoldEarned;                                 // Gold tiles, Lucky Cat
        public readonly List<int> Enchanted = new List<int>(); // board tiles Alchemist enchanted
        public bool CapacityChanged, RhythmSaved, OutOfDraws, SlotEnchanted;
        public int DrawsRefunded;                              // Temple Bell, Swept Courtyard
        public readonly List<Talisman> TalismansGained = new List<Talisman>();   // Wind Chime
        public readonly List<string> Notes = new List<string>(); // "Ink Stone: Chow lv3", "Drummer +1"
    }

    /// <summary>
    /// Roguelike run rules (no Unity). Mahjong board + a tray of slots: pick a free tile and it goes to the tray.
    /// When the new tile completes a meld with tiles already in the tray (Pair, Chow, Gale, Dragon Court) the meld clears
    /// and scores Chips x Mult, then every Joker fires left to right. Full tray with no meld = run over.
    /// Four Winds x three hands; the third is a Guardian. Gold from won hands buys Jokers and Scrolls in the shop.
    /// </summary>
    public class RunState
    {
        public const int BaseSlots = 5, MaxJokers = 5, HandsPerWind = 3, Winds = 4, TotalRounds = HandsPerWind * Winds, StartGold = 4;
        public static readonly string[] WindNames = { "East", "South", "West", "North" };

        public static readonly string[] MeldNames = { "Pair", "Chow", "Gale", "Dragon Court" };
        public static readonly string[] MeldDescs = { "Two identical tiles", "Three in a row, same suit", "Three different Winds", "All three Dragons" };
        static readonly int[] MeldChips = { 10, 30, 40, 50 }, MeldMult = { 1, 3, 4, 5 }, ChipsPerLevel = { 10, 20, 25, 25 }, MultPerLevel = { 1, 2, 2, 2 };

        public static readonly JokerDef[] AllJokers =
        {
            new JokerDef(JokerId.BambooGrove, Rarity.Common, "Bamboo Grove", "Bamboo melds: +40 Chips", "Grows an inch a day. Scores more.", tags: "PURE"),
            new JokerDef(JokerId.FullMoon, Rarity.Common, "Full Moon", "Circle melds: +4 Mult", "Round tiles, round numbers.", tags: "PURE"),
            new JokerDef(JokerId.TenThousand, Rarity.Common, "Ten Thousand", "Character melds: +20 Chips, +2 Mult", "Wan wan wan.", tags: "PURE"),
            new JokerDef(JokerId.TwinPines, Rarity.Common, "Twin Pines", "Pairs: +30 Chips", "Two of a kind, twice the pine.", tags: "PAIR"),
            new JokerDef(JokerId.LuckySevens, Rarity.Common, "Lucky Sevens", "Melds with a 7: +77 Chips", "Statistically meaningless. Emotionally vital.", tags: "CHOW"),
            new JokerDef(JokerId.Abacus, Rarity.Common, "Abacus", "+4 Chips per meld already cleared this hand", "Click, clack, profit.", tags: "CHAIN"),
            new JokerDef(JokerId.GoldenToad, Rarity.Common, "Golden Toad", "+$3 at the end of every hand", "Three legs, one coin, zero shame.", tags: "GOLD"),
            new JokerDef(JokerId.Lantern, Rarity.Uncommon, "Lantern", "+1 Mult per empty tray slot", "Light travels best through empty rooms.", tags: "TIDY"),

            new JokerDef(JokerId.Gambler, Rarity.Uncommon, "Gambler", "+1 Mult per tile left waiting", "Fortune favours the cluttered.", tags: "HOARD"),
            new JokerDef(JokerId.FourWinds, Rarity.Uncommon, "Four Winds", "Wind melds: +8 Mult", "Every direction is up.", tags: "HONOR"),
            new JokerDef(JokerId.Chowhound, Rarity.Uncommon, "Chowhound", "Chows: x2 Mult", "Always hungry for a run.", tags: "CHOW"),
            new JokerDef(JokerId.CleanSweep, Rarity.Uncommon, "Clean Sweep", "x2 Mult if the meld empties the tray", "Marie Kondo has entered the chat.", tags: "TIDY"),
            new JokerDef(JokerId.Momentum, Rarity.Uncommon, "Momentum", "Chains grow twice as fast", "Don't stop. Don't think.", tags: "CHAIN"),
            new JokerDef(JokerId.JadeRack, Rarity.Uncommon, "Jade Rack", "+1 tray slot", "More room for bad decisions.", stackable: true, tags: "HOARD"),
            new JokerDef(JokerId.PaperTiger, Rarity.Uncommon, "Paper Tiger", "+1 Mult for every Chow cleared this run", "Roars a little louder each time.", scaling: true, tags: "CHOW"),
            new JokerDef(JokerId.HungryGhost, Rarity.Uncommon, "Hungry Ghost", "+5 Chips for every Pair cleared this run", "Never full. Never satisfied.", scaling: true, tags: "PAIR"),
            new JokerDef(JokerId.GappedBridge, Rarity.Uncommon, "Gapped Bridge", "Chows may skip a rank (2-4-6)", "Mind the gap. Then jump it.", tags: "CHOW"),

            new JokerDef(JokerId.DragonsEye, Rarity.Rare, "Dragon's Eye", "Dragon melds: x3 Mult", "It's watching. It approves.", tags: "HONOR"),
            new JokerDef(JokerId.Pressure, Rarity.Rare, "Pressure", "x3 Mult if the tray was one from full", "Diamonds are made this way.", tags: "HOARD"),
            new JokerDef(JokerId.PuristsBrush, Rarity.Rare, "Purist's Brush", "Pure melds: x1.5 more Mult", "One suit. One stroke. One truth.", tags: "PURE"),
            new JokerDef(JokerId.MixedBlessing, Rarity.Rare, "Mixed Blessing", "Chows may mix suits", "Rules are suggestions.", tags: "CHOW"),
            new JokerDef(JokerId.EchoChamber, Rarity.Rare, "Echo Chamber", "First meld of each hand scores twice", "Echo... echo... echo...", tags: "CHAIN"),
            new JokerDef(JokerId.EmperorsSeal, Rarity.Rare, "Emperor's Seal", "x1.5 Mult, +x0.5 per Guardian beaten", "Stamped, approved, unstoppable.", scaling: true, tags: "GUARDIAN"),

            new JokerDef(JokerId.Packrat, Rarity.Common, "Packrat", "+8 Chips per tile left waiting", "Never throws anything away.", tags: "HOARD"),
            new JokerDef(JokerId.Drummer, Rarity.Uncommon, "Drummer", "+1 Mult for good each time you reach Chain x3", "Boom. Boom. Boom-boom.", scaling: true, tags: "CHAIN"),
            new JokerDef(JokerId.SteadyRhythm, Rarity.Uncommon, "Steady Rhythm", "Once per hand, a miss doesn't break your Chain", "Missed a beat? Nobody noticed.", tags: "CHAIN"),
            new JokerDef(JokerId.Jeweler, Rarity.Uncommon, "Jeweler", "Jade tiles also give +2 Mult", "Polishes until it hurts.", tags: "ENCHANT"),
            new JokerDef(JokerId.Firekeeper, Rarity.Rare, "Firekeeper", "Ember tiles give x1.5 Mult instead of +3", "Tends the flame. Feeds the flame.", tags: "ENCHANT"),
            new JokerDef(JokerId.Alchemist, Rarity.Uncommon, "Alchemist", "Pure melds enchant 2 free board tiles", "Lead into jade. Usually.", tags: "ENCHANT · PURE"),
            new JokerDef(JokerId.Midas, Rarity.Uncommon, "Midas", "+1 Mult per $4 you hold", "Everything he touches. Everything.", scaling: true, tags: "GOLD"),
            new JokerDef(JokerId.Prospector, Rarity.Common, "Prospector", "Gold tiles give $2 and +20 Chips", "There's gold in them tiles.", tags: "GOLD · ENCHANT"),
            new JokerDef(JokerId.FireworkShow, Rarity.Uncommon, "Firework Show", "+3 Mult per Talisman used this run", "Ooooh. Aaaah.", scaling: true, tags: "TALISMAN"),
            new JokerDef(JokerId.Recycler, Rarity.Common, "Recycler", "Using a Talisman gives $2", "Waste not.", tags: "TALISMAN · GOLD"),
            new JokerDef(JokerId.FengShui, Rarity.Rare, "Feng Shui", "Gales and Dragon Courts: +1 tray slot this hand", "Move the plant. Gain a slot.", tags: "HONOR · HOARD"),
            new JokerDef(JokerId.InkStone, Rarity.Rare, "Ink Stone", "Pure melds level up that meld", "Every stroke, a little wiser.", tags: "PURE"),
            new JokerDef(JokerId.LuckyCat, Rarity.Uncommon, "Lucky Cat", "Pairs give $1", "Waves at you. Pays you.", tags: "PAIR · GOLD"),
            new JokerDef(JokerId.AncestralShrine, Rarity.Common, "Ancestral Shrine", "+15 Chips per Wind or Dragon in the meld", "The ancestors are watching. And scoring.", tags: "HONOR"),

            new JokerDef(JokerId.PatientMonk, Rarity.Uncommon, "Patient Monk", "+2 Mult per discard left", "The tile you don't throw is the tile that wins.", tags: "DISCARD"),
            new JokerDef(JokerId.ThirdHand, Rarity.Uncommon, "Third Hand", "+4 draws every hand", "Where did it come from? Don't ask.", tags: "TEMPO"),
            new JokerDef(JokerId.Scavenger, Rarity.Common, "Scavenger", "Discarding a tile gives $1", "One tile's trash...", tags: "DISCARD · GOLD"),
            new JokerDef(JokerId.BurningIncense, Rarity.Common, "Burning Incense", "+3 Chips for every tile discarded this run", "Sweet smoke, sweeter numbers.", scaling: true, tags: "DISCARD"),
            new JokerDef(JokerId.Thrifty, Rarity.Common, "Thrifty", "Unused draws pay double", "A penny saved is a pick unspent.", tags: "TEMPO · GOLD"),
            new JokerDef(JokerId.LastGasp, Rarity.Rare, "Last Gasp", "x3 Mult on your last 3 draws", "Clutch. Pure clutch.", tags: "TEMPO"),

            new JokerDef(JokerId.Mirror, Rarity.Rare, "Mirror", "Scores like the Joker to its right, and counts as its tags", "Which one is the real one?", tags: "WILD"),
            new JokerDef(JokerId.LacquerCabinet, Rarity.Uncommon, "Lacquer Cabinet", "+3 Mult per special rack slot", "A drawer for every jewel.", tags: "HOARD · ENCHANT"),
            new JokerDef(JokerId.Kiln, Rarity.Uncommon, "Kiln", "Discarding an enchanted tile: +2 Mult for good", "Fire it. Keep the glaze.", scaling: true, tags: "DISCARD · ENCHANT"),
            new JokerDef(JokerId.TempleBell, Rarity.Uncommon, "Temple Bell", "Melds at Chain x3 or more refund a draw", "Each ring buys a breath.", tags: "CHAIN · TEMPO"),
            new JokerDef(JokerId.KiteMaker, Rarity.Common, "Kite Maker", "Every 3rd discard makes a Firecracker", "Paper, string, a little gunpowder.", tags: "DISCARD · TALISMAN"),
            new JokerDef(JokerId.WindChime, Rarity.Uncommon, "Wind Chime", "Gales and Dragon Courts give a random Talisman", "Listen. The wind brought you something.", tags: "HONOR · TALISMAN"),
            new JokerDef(JokerId.CharmCollector, Rarity.Rare, "Charm Collector", "x1 Mult, +x0.5 per Talisman you're holding", "Never uses them. Never needs to.", tags: "TALISMAN"),
            new JokerDef(JokerId.TeaMaster, Rarity.Uncommon, "Tea Master", "Each won hand: +1 Mult for good per 4 unused draws", "Patience, steeped.", scaling: true, tags: "TEMPO"),
            new JokerDef(JokerId.EmptyBowl, Rarity.Common, "Empty Bowl", "+12 Chips per empty rack slot", "Its usefulness is its emptiness.", tags: "TIDY"),
            new JokerDef(JokerId.SweptCourtyard, Rarity.Uncommon, "Swept Courtyard", "A meld that empties your rack: +1 draw, +$1", "Sweep, bow, begin again.", tags: "TIDY · TEMPO"),
            new JokerDef(JokerId.BountyHunter, Rarity.Common, "Bounty Hunter", "Beating a Guardian pays $6 more", "Wanted: one Guardian. Dead or bored.", tags: "GUARDIAN · GOLD"),
            new JokerDef(JokerId.TrophyWall, Rarity.Uncommon, "Trophy Wall", "+5 Mult per Guardian beaten", "Mind the antlers.", scaling: true, tags: "GUARDIAN"),
            new JokerDef(JokerId.Gallery, Rarity.Uncommon, "Gallery", "x1 Mult, +x0.4 per Joker with an edition", "Shiny things deserve a wall.", tags: "ENCHANT"),
            new JokerDef(JokerId.JadeMerchant, Rarity.Common, "Jade Merchant", "Jade tiles also give $1", "Buys low. Sells green.", tags: "ENCHANT · GOLD"),
        };

        // ---------------- resonance (v0.7) ----------------
        // Jokers that share a tag power each other up: 2 of a tag = Resonance II, 3+ = Resonance III. A Mirror counts as
        // the tags of the Joker to its right. This is the glue between archetypes: a dual-tag Joker pushes two sets at once.
        public static readonly string[] ResTags = { "HOARD", "TIDY", "CHAIN", "PURE", "PAIR", "CHOW", "HONOR", "ENCHANT", "TALISMAN", "GOLD", "DISCARD", "TEMPO", "GUARDIAN" };
        public static readonly string[] ResII =
        {
            "+1 rack slot", "Melds that empty the rack: +20 Chips", "Your first miss each hand keeps the Chain", "Pure is x3 instead of x2",
            "Pairs score 2 levels higher", "Chows score 2 levels higher", "Gales and Courts score 2 levels higher", "+2 enchanted tiles on every board",
            "+1 Talisman slot", "Interest can reach $10", "+2 discards per hand", "+3 draws per hand", "Guardians pay $5 more",
        };
        public static readonly string[] ResIII =
        {
            "Waiting tiles give +2 Mult each, not +1", "...and x1.5 Mult", "Chain multiplier +1", "Any one-suit meld is Pure",
            "Pairs score 4 levels higher", "Chows may skip a rank", "Wind and Dragon tiles: +20 Chips each", "Enchantments are twice as strong",
            "Start every hand with a Talisman", "+$1 for every meld", "Discards refund a draw", "+3 more draws, unused draws pay double", "Guardian rules don't apply",
        };

        public static string[] TagsOf(JokerId id)
        {
            string t = Def(id).Tags;
            if (string.IsNullOrEmpty(t)) return new string[0];
            var parts = t.Split('·');
            for (int i = 0; i < parts.Length; i++) parts[i] = parts[i].Trim();
            return parts;
        }

        /// <summary>How many owned Jokers carry this tag (a Mirror counts as its right neighbour's tags).</summary>
        public int TagCount(string tag, List<Joker> jokers = null)
        {
            jokers = jokers ?? Jokers;
            int n = 0;
            for (int i = 0; i < jokers.Count; i++)
            {
                var id = jokers[i].Id;
                if (id == JokerId.Mirror) { if (i + 1 < jokers.Count && jokers[i + 1].Id != JokerId.Mirror) id = jokers[i + 1].Id; else continue; }
                if (Array.IndexOf(TagsOf(id), tag) >= 0) n++;
            }
            return n;
        }

        /// <summary>Resonance level of a tag: 0, 2 (II) or 3 (III).</summary>
        public int Res(string tag) { int n = TagCount(tag); return n >= 3 ? 3 : n >= 2 ? 2 : 0; }
        public static string ResLabel(int level) => level >= 3 ? "III" : level >= 2 ? "II" : "";
        public static string ResDesc(string tag, int level)
        {
            int i = Array.IndexOf(ResTags, tag);
            if (i < 0) return "";
            return level >= 3 ? ResII[i] + "; " + ResIII[i].TrimStart('.') : ResII[i];
        }

        /// <summary>Active resonances, strongest first: (tag, level).</summary>
        public List<KeyValuePair<string, int>> ActiveResonances()
        {
            var list = new List<KeyValuePair<string, int>>();
            foreach (var t in ResTags) { int l = Res(t); if (l > 0) list.Add(new KeyValuePair<string, int>(t, l)); }
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            return list;
        }

        /// <summary>Resonances a purchase would switch on or raise (for the shop's hint).</summary>
        public List<KeyValuePair<string, int>> ResonanceIfBought(JokerId id)
        {
            var after = new List<Joker>(Jokers) { new Joker { Id = id } };
            var list = new List<KeyValuePair<string, int>>();
            foreach (var t in ResTags)
            {
                int now = Res(t), n = TagCount(t, after), then = n >= 3 ? 3 : n >= 2 ? 2 : 0;
                if (then > now) list.Add(new KeyValuePair<string, int>(t, then));
            }
            return list;
        }

        /// <summary>The Guardian whose rule applies (none with GUARDIAN III).</summary>
        public Guardian Rule => Res("GUARDIAN") >= 3 ? Guardian.None : Guardian;

        public static readonly GuardianDef[] AllGuardians =
        {
            null,
            new GuardianDef(Guardian.NarrowGate, "The Narrow Gate", "Tray has one fewer slot", "Mind your elbows. It's cosy in here."),
            new GuardianDef(Guardian.Miser, "The Miser", "Pairs score half Chips", "Pairs? How common. Half price."),
            new GuardianDef(Guardian.StoneFace, "Stone Face", "Chains don't multiply", "..."),
            new GuardianDef(Guardian.JadeEmperor, "The Jade Emperor", "One fewer slot, pairs half Chips", "You've come far, little tile. No further."),
            new GuardianDef(Guardian.Hourglass, "The Hourglass", "A third fewer draws", "Tick. Tock. Choose quickly."),
            new GuardianDef(Guardian.Hermit, "The Hermit", "No discards", "What you take, you keep."),
        };

        public const int MaxTalismans = 3;   // with TALISMAN II
        public int TalismanSlots => Res("TALISMAN") >= 2 ? 3 : 2;
        public const int TalismanKinds = 8;
        public static readonly string[] TalismanNames = { "Firecracker", "Seeker", "Ember Brush", "Jade Seal", "Golden Touch", "Hourglass Sand", "Gilded Ink", "Thunder Drum" };
        public static readonly string[] TalismanDescs =
        {
            "Blow up a board tile and every tile touching it", "Pick any tile, even a buried one", "Every tile in your tray becomes Ember",
            "3 free board tiles become Jade", "2 free board tiles become Gold",
            "+5 draws this hand", "A Joker without an edition becomes Foil, Holo or Poly", "+2 to your Chain",
        };
        public static readonly string[] EnhNames = { "", "Jade", "Ember", "Gold" };

        public static JokerDef Def(JokerId id) => AllJokers[(int)id];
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
        public int GuardiansBeaten { get; private set; }
        public int Gold { get; private set; } = StartGold;
        public readonly List<int> Tray = new List<int>();
        /// <summary>The rack: one entry per base slot, left to right. Upgrades add slots or make them special.</summary>
        public readonly List<SlotKind> Rack = new List<SlotKind>();
        public const int MaxRack = 7;
        /// <summary>Tuning knobs (static so the balance sims can sweep them).</summary>
        public static int StartSlots = 4;
        public static double KindsPerPair = 0.8;   // fewer copies of each tile: twins are scarce, so picks need planning
        public static int MinDraws = 8;
        public static readonly string[] RackUpNames = { "Extra Slot", "Jade Slot", "Ember Slot", "Gold Slot" };
        public static readonly string[] RackUpDescs =
        {
            "+1 rack slot for the rest of the run", "Tiles that rest here turn Jade (+25 Chips)",
            "Tiles that rest here turn Ember (+3 Mult)", "Tiles that rest here turn Gold (+$1)",
        };
        public readonly List<Enh> TrayEnh = new List<Enh>();
        public Enh[] BoardEnh { get; private set; } = new Enh[0];
        public readonly List<Talisman> Talismans = new List<Talisman>();
        public int TalismansUsed { get; private set; }
        int bonusSlots;
        public int Draws { get; private set; }
        public int DrawsPerHand { get; private set; }
        public int Discards { get; private set; }
        public int DiscardsPerHand => Rule == Guardian.Hermit ? 0 : BaseDiscards + (Res("DISCARD") >= 2 ? 2 : 0);
        public static int BaseDiscards = 2;
        public int DiscardedThisRun { get; private set; }
        bool rhythmUsed, resChainUsed;
        public readonly List<Joker> Jokers = new List<Joker>();
        public readonly int[] MeldLevel = { 1, 1, 1, 1 };
        public readonly List<ShopItem> Shop = new List<ShopItem>();
        public int RerollCost { get; private set; } = 2;
        public bool Over { get; private set; }
        public bool RoundComplete { get; private set; }

        readonly Random rng;
        readonly List<Guardian> guardianOrder;

        public RunState(int seed)
        {
            rng = new Random(seed);
            for (int i = 0; i < StartSlots; i++) Rack.Add(SlotKind.Plain);
            guardianOrder = new List<Guardian> { Guardian.NarrowGate, Guardian.Miser, Guardian.StoneFace, Guardian.Hourglass, Guardian.Hermit };
            DealGenerator.Shuffle(guardianOrder, rng);
            guardianOrder.RemoveRange(3, guardianOrder.Count - 3);
            guardianOrder.Add(Guardian.JadeEmperor);
            Talismans.Add((Talisman)rng.Next(6));   // one to start with, to learn on (not Gilded Ink / Thunder Drum)
            // three dual-tag starters to choose from (Balatro's decks, in miniature): each one is half of two resonances
            var pool = new List<JokerId>();
            foreach (var d in AllJokers) if (d.Rarity != Rarity.Rare && TagsOf(d.Id).Length >= 2) pool.Add(d.Id);
            DealGenerator.Shuffle(pool, rng);
            var usedTags = new HashSet<string>();
            foreach (var id in pool)
            {
                if (StarterChoices.Count >= 3) break;
                var tags = TagsOf(id);
                bool clash = false; foreach (var t in tags) if (usedTags.Contains(t)) clash = true;
                if (clash) continue;
                StarterChoices.Add(id); foreach (var t in tags) usedTags.Add(t);
            }
        }

        /// <summary>The three Jokers offered at the start of a run (pick one, free).</summary>
        public readonly List<JokerId> StarterChoices = new List<JokerId>();
        public void ChooseStarter(JokerId id) { if (Jokers.Count == 0 && StarterChoices.Contains(id)) Jokers.Add(new Joker { Id = id }); }

        public int Wind => (Round - 1) / HandsPerWind;
        public int Hand => (Round - 1) % HandsPerWind;       // 0, 1, 2 (= Guardian)
        public string RoundTitle => WindNames[Math.Min(Wind, Winds - 1)] + " Wind  ·  " + (Hand == 2 ? "Guardian" : "Hand " + (Hand + 1));

        public int Capacity
        {
            get
            {
                int c = Rack.Count + Count(JokerId.JadeRack) + bonusSlots + (Res("HOARD") >= 2 ? 1 : 0);
                if (Rule == Guardian.NarrowGate || Rule == Guardian.JadeEmperor) c--;
                return c;
            }
        }

        /// <summary>What kind of slot index i is (slots past the upgraded rack are plain).</summary>
        public SlotKind SlotAt(int i) => i >= 0 && i < Rack.Count ? Rack[i] : SlotKind.Plain;

        public bool Has(JokerId id) { foreach (var j in Jokers) if (j.Id == id) return true; return false; }
        public int Count(JokerId id) { int n = 0; foreach (var j in Jokers) if (j.Id == id) n++; return n; }

        public static int MeldChipsAt(Meld m, int level) => MeldChips[(int)m] + ChipsPerLevel[(int)m] * (level - 1);
        public static int MeldMultAt(Meld m, int level) => MeldMult[(int)m] + MultPerLevel[(int)m] * (level - 1);
        public int MeldBaseChips(Meld m) => MeldChipsAt(m, MeldLevel[(int)m] + LevelBonus(m));
        public int MeldBaseMult(Meld m) => MeldMultAt(m, MeldLevel[(int)m] + LevelBonus(m));
        /// <summary>Extra meld levels from PAIR / CHOW / HONOR resonance.</summary>
        public int LevelBonus(Meld m)
        {
            int l = Res(m == Meld.Pair ? "PAIR" : m == Meld.Chow ? "CHOW" : "HONOR");
            if (m == Meld.Pair) return l >= 3 ? 4 : l >= 2 ? 2 : 0;
            return l >= 2 ? 2 : 0;
        }

        public static string LayoutFor(int round) => RoundLayouts[Math.Min(round, RoundLayouts.Length) - 1];

        public static double TargetFactor(int round) => TargetFactors[Math.Min(round, TargetFactors.Length) - 1] * Math.Pow(1.45, Math.Max(0, round - TargetFactors.Length));

        // v0.8 "think before you pick" tuning (4-slot rack, 2 discards, 0.8 kinds per pair; 300-run bot sims):
        // pairing as you go (greedy bot) clears hand 1 ~76% and hand 2 ~52%, and wins ~1%. Holding tiles that have
        // partners and then clearing melds back-to-back for Chain (hoarder bot) clears the first three hands ~98% and
        // wins ~13%. The targets are set for planned play, not for matching whatever is free.
        static readonly double[] TargetFactors = { 0.52, 0.72, 0.77, 2.0, 4.0, 3.8, 11, 26, 36, 62, 108, 96 };

        public void StartRound(int round)
        {
            Round = round;
            Guardian = Hand == 2 ? guardianOrder[Math.Min(Wind, guardianOrder.Count - 1)] : Guardian.None;
            Board = new Board(LayoutLibrary.Get(LayoutFor(round)));
            var all = new List<int>();
            for (int i = 0; i < Board.Count; i++) all.Add(i);
            if (!DealGenerator.Deal(Board, all, RunKinds(Board.Count / 2), rng))
                throw new Exception("Could not deal run round " + round);
            Tray.Clear(); TrayEnh.Clear();
            Score = 0; Chain = 0; MeldsThisRound = 0;
            bonusSlots = 0; rhythmUsed = false; resChainUsed = false;
            int tempo = Res("TEMPO");
            DrawsPerHand = DrawsFor(Board.Count, Rule) + 4 * Count(JokerId.ThirdHand) + (tempo >= 2 ? 3 : 0) + (tempo >= 3 ? 3 : 0);
            Draws = DrawsPerHand;
            Discards = DiscardsPerHand;
            RoundComplete = false;
            // enchanted tiles: a few per board, more as the run goes on
            BoardEnh = new Enh[Board.Count];
            var spots = new List<int>(all);
            DealGenerator.Shuffle(spots, rng);
            int enchant = Math.Min(8, 2 + round / 2) + (Res("ENCHANT") >= 2 ? 2 : 0);
            for (int i = 0; i < enchant && i < spots.Count; i++) BoardEnh[spots[i]] = RandomEnh();
            long chips = 0;
            for (int i = 0; i < Board.Count; i++) chips += TileValue(Board.Kinds[i]);
            chips += 10 * (Board.Count / 2);
            Target = RoundTo((long)(chips * TargetFactor(round)), 10);
            StartedWithTalisman = false;
            if (Res("TALISMAN") >= 3 && Talismans.Count < TalismanSlots) { Talismans.Add(RandomTalisman()); StartedWithTalisman = true; }
        }

        /// <summary>True when TALISMAN III handed out a Talisman at the start of this hand (for the UI).</summary>
        public bool StartedWithTalisman { get; private set; }

        Talisman RandomTalisman() => (Talisman)rng.Next(TalismanKinds);

        /// <summary>
        /// Kinds for a run board: about 0.6 kinds per pair, so most kinds come as 4 tiles. Numbered kinds are dealt
        /// as contiguous rank windows in two suits (three on big boards), plus the Dragons and then the Winds as the
        /// board grows, so Chows, Gales, Dragon Courts and Pure trays are all realistic.
        /// </summary>
        List<int> RunKinds(int pairs)
        {
            int k = Math.Max(8, Math.Min(30, (int)Math.Round(pairs * KindsPerPair)));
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

        Enh RandomEnh()
        {
            int roll = rng.Next(100);
            return roll < 40 ? Enh.Jade : roll < 75 ? Enh.Ember : Enh.Gold;
        }

        /// <summary>Enchant up to n random free, unenchanted board tiles.</summary>
        List<int> EnchantFree(int n, Enh? kind)
        {
            var free = new List<int>();
            foreach (int t in Board.FreeTiles()) if (BoardEnh[t] == Enh.None) free.Add(t);
            DealGenerator.Shuffle(free, rng);
            var done = new List<int>();
            for (int i = 0; i < n && i < free.Count; i++) { BoardEnh[free[i]] = kind ?? RandomEnh(); done.Add(free[i]); }
            return done;
        }

        static long RoundTo(long v, long step) => (v + step / 2) / step * step;

        /// <summary>
        /// Draws per hand (Balatro's hands): about 45% of the board's tiles, so a hand can't be won by clearing
        /// everything and every pick has to count. The Hourglass takes a third away.
        /// </summary>
        public static int DrawsFor(int tiles, Guardian g)
        {
            int d = (int)Math.Round(tiles * DrawFraction);
            if (g == Guardian.Hourglass) d = d * 2 / 3;
            return Math.Max(MinDraws, d);
        }
        public static double DrawFraction = 0.5;

        public static int EditionPrice(Edition e) => e == Edition.Foil ? 2 : e == Edition.Holo ? 3 : e == Edition.Poly ? 5 : 0;
        public static readonly string[] EditionNames = { "", "Foil", "Holographic", "Polychrome" };
        public static readonly string[] EditionDescs = { "", "+50 Chips", "+10 Mult", "x1.5 Mult" };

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
        class Candidate { public Meld meld; public List<int> slots; public PickResult score; }

        /// <summary>True if picking this kind now would complete a meld (drives the gold glow).</summary>
        public bool CompletesMeld(int kind) => FindMelds(kind, false).Count > 0;

        /// <summary>All melds the new tile would complete with the tray as it is (scored when score = true).</summary>
        List<Candidate> FindMelds(int kind, bool score, Enh newEnh = Enh.None)
        {
            var list = new List<Candidate>();
            int pair = Tray.IndexOf(kind);
            if (pair >= 0) list.Add(new Candidate { meld = Meld.Pair, slots = new List<int> { pair } });
            if (IsNumbered(kind))
            {
                int r = kind % 9;
                var steps = new List<int> { 1 };
                if (Has(JokerId.GappedBridge) || Res("CHOW") >= 3) steps.Add(2);
                foreach (int d in steps)
                {
                    int[,] opts = { { -2 * d, -d }, { -d, d }, { d, 2 * d } };
                    for (int o = 0; o < 3; o++)
                    {
                        int ra = r + opts[o, 0], rb = r + opts[o, 1];
                        if (ra < 0 || rb > 8) continue;
                        int ia = FindRank(kind, ra, -1), ib = FindRank(kind, rb, ia);
                        if (ia >= 0 && ib >= 0) list.Add(new Candidate { meld = Meld.Chow, slots = new List<int> { ia, ib } });
                    }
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
            if (score) foreach (var c in list) c.score = Evaluate(c, kind, newEnh);
            return list;
        }

        /// <summary>Tray slot holding a numbered tile of this rank: same suit, or any suit with Mixed Blessing.</summary>
        int FindRank(int kind, int rank, int except)
        {
            int same = kind / 9 * 9 + rank;
            for (int i = 0; i < Tray.Count; i++) if (i != except && Tray[i] == same) return i;
            if (!Has(JokerId.MixedBlessing)) return -1;
            for (int i = 0; i < Tray.Count; i++) if (i != except && Tray[i] < 27 && Tray[i] % 9 == rank) return i;
            return -1;
        }

        static string Fmt(float v) => v % 1f == 0 ? v.ToString("0") : v.ToString("0.#");

        /// <summary>
        /// Balatro-style scoring: the meld's base (+ tile chips, + waiting tiles), Guardian rules, Pure, then every Joker
        /// left to right (order matters: +Mult before xMult is worth more), then Chain, then Echo.
        /// </summary>
        PickResult Evaluate(Candidate c, int kind, Enh newEnh)
        {
            var r = new PickResult { Meld = c.meld };
            var tiles = new List<int> { kind };
            var enhs = new List<Enh> { newEnh };
            foreach (int s in c.slots) { tiles.Add(Tray[s]); enhs.Add(TrayEnh[s]); }
            int fam = Family(kind);
            Suit suit = TileKinds.SuitOf(kind);
            int waiting = Tray.Count - c.slots.Count;
            bool any7 = false;
            int chips = MeldBaseChips(c.meld);
            foreach (int t in tiles) { chips += TileValue(t); if (IsNumbered(t) && t % 9 == 6) any7 = true; }
            int hoard = Res("HOARD"), pureRes = Res("PURE"), ench = Res("ENCHANT");
            float mult = MeldBaseMult(c.meld) + waiting * (hoard >= 3 ? 2 : 1);
            bool pure = pureRes >= 3 || (waiting >= 1 && Tray.Count + 1 >= 3);
            if (pureRes < 3) foreach (int t in Tray) if (Family(t) != fam) { pure = false; break; }
            foreach (int t in tiles) if (Family(t) != fam) { pure = false; break; }   // a Mixed Blessing chow is never Pure
            r.Pure = pure;

            void Step(string src, int joker, string label, int kindOfStep) =>
                r.Steps.Add(new ScoreStep { Source = src, JokerIndex = joker, Label = label, Kind = kindOfStep, Chips = chips, Mult = mult });

            int lvBonus = LevelBonus(c.meld);
            Step(MeldNames[(int)c.meld] + (lvBonus > 0 ? " +" + lvBonus + " lv" : ""), -1, chips + " x " + Fmt(mult), 3);
            int enchMul = ench >= 3 ? 2 : 1;
            // enchanted tiles in the meld (Jeweler, Firekeeper and Prospector change what they do)
            foreach (var e in enhs)
            {
                if (e == Enh.Jade)
                {
                    chips += 25 * enchMul; Step("Jade", -1, "+" + 25 * enchMul + " Chips", 0);
                    if (Has(JokerId.Jeweler)) { mult += 2; Step("Jeweler", IndexOf(JokerId.Jeweler), "+2 Mult", 1); }
                }
                else if (e == Enh.Ember)
                {
                    if (Has(JokerId.Firekeeper)) { float x = enchMul > 1 ? 2f : 1.5f; mult *= x; Step("Firekeeper", IndexOf(JokerId.Firekeeper), "x" + Fmt(x) + " Mult", 2); }
                    else { mult += 3 * enchMul; Step("Ember", -1, "+" + 3 * enchMul + " Mult", 1); }
                }
                else if (e == Enh.Gold)
                {
                    if (Has(JokerId.Prospector)) { chips += 20; Step("Prospector", IndexOf(JokerId.Prospector), "+20 Chips  +$2", 0); }
                    else Step("Gold", -1, "+$" + enchMul, 3);
                }
            }
            if (c.meld == Meld.Pair && (Rule == Guardian.Miser || Rule == Guardian.JadeEmperor))
            { chips /= 2; Step(Def(Guardian).Name, -1, "Chips halved", 0); }
            if (pure) { float px = pureRes >= 2 ? 3f : 2f; mult *= px; Step("Pure", -1, "x" + Fmt(px) + " Mult", 2); }
            // resonance that scores
            int tidy = Res("TIDY");
            if (tidy >= 2 && waiting == 0)
            {
                chips += 20; Step("Tidy " + ResLabel(tidy), -1, "+20 Chips", 0);
                if (tidy >= 3) { mult *= 1.5f; Step("Tidy III", -1, "x1.5 Mult", 2); }
            }
            if (Res("HONOR") >= 3)
            {
                int hon = 0; foreach (int t in tiles) if (t >= 27) hon++;
                if (hon > 0) { chips += 20 * hon; Step("Honor III", -1, "+" + 20 * hon + " Chips", 0); }
            }
            int editions = 0; foreach (var jj in Jokers) if (jj.Edition != Edition.None) editions++;

            // one Joker's scoring ability (a Mirror fires its right neighbour's through here too)
            void Fire(Joker jk, int j)
            {
                switch (jk.Id)
                {
                    case JokerId.BambooGrove: if (fam == 1) { chips += 40; Step(jk.Def.Name, j, "+40 Chips", 0); } break;
                    case JokerId.FullMoon: if (fam == 0) { mult += 4; Step(jk.Def.Name, j, "+4 Mult", 1); } break;
                    case JokerId.TenThousand: if (fam == 2) { chips += 20; mult += 2; Step(jk.Def.Name, j, "+20 Chips +2 Mult", 1); } break;
                    case JokerId.TwinPines: if (c.meld == Meld.Pair) { chips += 30; Step(jk.Def.Name, j, "+30 Chips", 0); } break;
                    case JokerId.LuckySevens: if (any7) { chips += 77; Step(jk.Def.Name, j, "+77 Chips", 0); } break;
                    case JokerId.Abacus: if (MeldsThisRound > 0) { chips += 4 * MeldsThisRound; Step(jk.Def.Name, j, "+" + 4 * MeldsThisRound + " Chips", 0); } break;
                    case JokerId.Lantern: { int empty = Capacity - waiting; if (empty > 0) { mult += empty; Step(jk.Def.Name, j, "+" + empty + " Mult", 1); } } break;
                    case JokerId.Gambler: if (waiting > 0) { mult += waiting; Step(jk.Def.Name, j, "+" + waiting + " Mult", 1); } break;
                    case JokerId.FourWinds: if (suit == Suit.Wind) { mult += 8; Step(jk.Def.Name, j, "+8 Mult", 1); } break;
                    case JokerId.Chowhound: if (c.meld == Meld.Chow) { mult *= 2; Step(jk.Def.Name, j, "x2 Mult", 2); } break;
                    case JokerId.CleanSweep: if (waiting == 0) { mult *= 2; Step(jk.Def.Name, j, "x2 Mult", 2); } break;
                    case JokerId.PaperTiger: if (jk.Counter > 0) { mult += jk.Counter; Step(jk.Def.Name, j, "+" + jk.Counter + " Mult", 1); } break;
                    case JokerId.HungryGhost: if (jk.Counter > 0) { chips += 5 * jk.Counter; Step(jk.Def.Name, j, "+" + 5 * jk.Counter + " Chips", 0); } break;
                    case JokerId.DragonsEye: if (suit == Suit.Dragon) { mult *= 3; Step(jk.Def.Name, j, "x3 Mult", 2); } break;
                    case JokerId.Pressure: if (Tray.Count == Capacity - 1) { mult *= 3; Step(jk.Def.Name, j, "x3 Mult", 2); } break;
                    case JokerId.PuristsBrush: if (pure) { mult *= 1.5f; Step(jk.Def.Name, j, "x1.5 Mult", 2); } break;
                    case JokerId.EmperorsSeal: { float x = 1.5f + 0.5f * GuardiansBeaten; mult *= x; Step(jk.Def.Name, j, "x" + Fmt(x) + " Mult", 2); } break;
                    case JokerId.Packrat: if (waiting > 0) { chips += 8 * waiting; Step(jk.Def.Name, j, "+" + 8 * waiting + " Chips", 0); } break;
                    case JokerId.Drummer: if (jk.Counter > 0) { mult += jk.Counter; Step(jk.Def.Name, j, "+" + jk.Counter + " Mult", 1); } break;
                    case JokerId.Midas: if (Gold >= 4) { mult += Gold / 4; Step(jk.Def.Name, j, "+" + Gold / 4 + " Mult", 1); } break;
                    case JokerId.FireworkShow: if (TalismansUsed > 0) { mult += 3 * TalismansUsed; Step(jk.Def.Name, j, "+" + 3 * TalismansUsed + " Mult", 1); } break;
                    case JokerId.AncestralShrine:
                        {
                            int honors = 0; foreach (int t in tiles) if (t >= 27) honors++;
                            if (honors > 0) { chips += 15 * honors; Step(jk.Def.Name, j, "+" + 15 * honors + " Chips", 0); }
                        }
                        break;
                    case JokerId.PatientMonk: if (Discards > 0) { mult += 2 * Discards; Step(jk.Def.Name, j, "+" + 2 * Discards + " Mult", 1); } break;
                    case JokerId.BurningIncense: if (DiscardedThisRun > 0) { chips += 3 * DiscardedThisRun; Step(jk.Def.Name, j, "+" + 3 * DiscardedThisRun + " Chips", 0); } break;
                    case JokerId.LastGasp: if (Draws <= 2) { mult *= 3; Step(jk.Def.Name, j, "x3 Mult", 2); } break;
                    case JokerId.LacquerCabinet: { int sp = SpecialSlots; if (sp > 0) { mult += 3 * sp; Step(jk.Def.Name, j, "+" + 3 * sp + " Mult", 1); } } break;
                    case JokerId.Kiln: if (jk.Counter > 0) { mult += 2 * jk.Counter; Step(jk.Def.Name, j, "+" + 2 * jk.Counter + " Mult", 1); } break;
                    case JokerId.CharmCollector: { float x = 1f + 0.5f * Talismans.Count; if (x > 1f) { mult *= x; Step(jk.Def.Name, j, "x" + Fmt(x) + " Mult", 2); } } break;
                    case JokerId.TeaMaster: if (jk.Counter > 0) { mult += jk.Counter; Step(jk.Def.Name, j, "+" + jk.Counter + " Mult", 1); } break;
                    case JokerId.EmptyBowl: { int empty = Capacity - waiting; if (empty > 0) { chips += 12 * empty; Step(jk.Def.Name, j, "+" + 12 * empty + " Chips", 0); } } break;
                    case JokerId.TrophyWall: if (GuardiansBeaten > 0) { mult += 5 * GuardiansBeaten; Step(jk.Def.Name, j, "+" + 5 * GuardiansBeaten + " Mult", 1); } break;
                    case JokerId.Gallery: { float x = 1f + 0.4f * editions; if (x > 1f) { mult *= x; Step(jk.Def.Name, j, "x" + Fmt(x) + " Mult", 2); } } break;
                }
            }

            for (int j = 0; j < Jokers.Count; j++)
            {
                var jk = Jokers[j];
                if (jk.Id == JokerId.Mirror)
                {
                    if (j + 1 < Jokers.Count && Jokers[j + 1].Id != JokerId.Mirror)
                    {
                        int before = r.Steps.Count;
                        Fire(Jokers[j + 1], j);
                        for (int k = before; k < r.Steps.Count; k++) r.Steps[k].Source = "Mirror: " + r.Steps[k].Source;
                    }
                }
                else Fire(jk, j);
                // editions fire with their Joker, every time
                if (jk.Edition == Edition.Foil) { chips += 50; Step("Foil", j, "+50 Chips", 0); }
                else if (jk.Edition == Edition.Holo) { mult += 10; Step("Holographic", j, "+10 Mult", 1); }
                else if (jk.Edition == Edition.Poly) { mult *= 1.5f; Step("Polychrome", j, "x1.5 Mult", 2); }
            }

            int chain = Chain + (Has(JokerId.Momentum) ? 2 : 1);
            if (Rule == Guardian.StoneFace) chain = 1;
            if (chain >= 2)
            {
                int cx = chain + (Res("CHAIN") >= 3 ? 1 : 0);
                mult *= cx; Step(cx > chain ? "Chain III" : "Chain", -1, "x" + cx + " Mult", 2);
            }
            r.Chain = chain;
            r.Chips = chips;
            r.Mult = mult;
            r.Gained = (long)Math.Round(chips * mult);
            if (MeldsThisRound == 0 && Has(JokerId.EchoChamber))
            {
                r.Echo = true;
                r.Gained *= 2;
                r.Steps.Add(new ScoreStep { Source = "Echo Chamber", JokerIndex = IndexOf(JokerId.EchoChamber), Label = "Scores twice!", Kind = 3, Chips = chips, Mult = mult });
            }
            return r;
        }

        /// <summary>Jade / Ember / Gold slots in the rack (Lacquer Cabinet).</summary>
        public int SpecialSlots { get { int n = 0; foreach (var k in Rack) if (k != SlotKind.Plain) n++; return n; } }

        int IndexOf(JokerId id) { for (int i = 0; i < Jokers.Count; i++) if (Jokers[i].Id == id) return i; return -1; }

        /// <summary>Pick a free tile into the tray. With seekTalisman (a Seeker's slot) any tile on the board can be taken.</summary>
        public PickResult Pick(int tile, int seekTalisman = -1)
        {
            if (Over || RoundComplete || tile < 0 || tile >= Board.Count || !Board.Present[tile]) return new PickResult();
            bool seek = seekTalisman >= 0 && seekTalisman < Talismans.Count && Talismans[seekTalisman] == Talisman.Seeker;
            if (!seek && !Board.IsPickable(tile)) return new PickResult();
            if (Draws <= 0) return new PickResult();
            int kind = Board.Kinds[tile];
            Enh enh = BoardEnh[tile];
            BoardEnh[tile] = Enh.None;
            Board.Present[tile] = false;
            Draws--;
            int talismanGold = 0;
            if (seek) { Talismans.RemoveAt(seekTalisman); talismanGold = TalismanUsed(); }

            Candidate best = null;
            foreach (var c in FindMelds(kind, true, enh))
                if (best == null || c.score.Gained > best.score.Gained || (c.score.Gained == best.score.Gained && c.meld > best.meld)) best = c;

            if (best == null)
            {
                var miss = new PickResult { Ok = true, Kind = kind, Enh = enh, GoldEarned = talismanGold };
                var slotKind = SlotAt(Tray.Count);
                if (enh == Enh.None && slotKind != SlotKind.Plain) { enh = (Enh)(int)slotKind; miss.Enh = enh; miss.SlotEnchanted = true; }
                Tray.Add(kind); TrayEnh.Add(enh);
                miss.Slot = Tray.Count - 1;
                if (Chain > 0 && Has(JokerId.SteadyRhythm) && !rhythmUsed) { rhythmUsed = true; miss.RhythmSaved = true; }
                else if (Chain > 0 && Res("CHAIN") >= 2 && !resChainUsed) { resChainUsed = true; miss.RhythmSaved = true; miss.Notes.Add("Chain " + ResLabel(Res("CHAIN")) + " holds the Chain"); }
                else Chain = 0;
                if (Tray.Count >= Capacity) { miss.TrayFull = true; Over = true; }
                else if (Board.Remaining == 0) { miss.BoardOut = true; Over = true; }
                else if (Draws <= 0) { miss.OutOfDraws = true; Over = true; }
                return miss;
            }

            var r = best.score;
            r.Ok = true;
            r.Kind = kind;
            r.Enh = enh;
            r.Matched = true;
            r.Consumed.AddRange(best.slots);
            r.Consumed.Sort();
            r.Slot = r.Consumed[0];
            int before = Chain;
            Chain += Has(JokerId.Momentum) ? 2 : 1;
            // gold: Gold tiles in the meld, Lucky Cat on pairs, Recycler on a Seeker pick
            int gold = talismanGold;
            int perGold = (Has(JokerId.Prospector) ? 2 : 1) * (Res("ENCHANT") >= 3 ? 2 : 1);
            int perJade = Count(JokerId.JadeMerchant);
            if (enh == Enh.Gold) gold += perGold;
            if (enh == Enh.Jade) gold += perJade;
            foreach (int sIdx in r.Consumed) { if (TrayEnh[sIdx] == Enh.Gold) gold += perGold; if (TrayEnh[sIdx] == Enh.Jade) gold += perJade; }
            if (r.Meld == Meld.Pair && Has(JokerId.LuckyCat)) gold += 1;
            if (Res("GOLD") >= 3) gold += 1;
            r.GoldEarned = gold;
            Gold += gold;
            for (int i = r.Consumed.Count - 1; i >= 0; i--) { Tray.RemoveAt(r.Consumed[i]); TrayEnh.RemoveAt(r.Consumed[i]); }
            MeldsThisRound++;
            // bridge Jokers that change the run itself
            if (before < 3 && Chain >= 3) foreach (var j in Jokers) if (j.Id == JokerId.Drummer) { j.Counter++; r.Notes.Add("Drummer +1 Mult"); }
            if (r.Pure && Has(JokerId.Alchemist)) { r.Enchanted.AddRange(EnchantFree(2, null)); if (r.Enchanted.Count > 0) r.Notes.Add("Alchemist enchants " + r.Enchanted.Count); }
            if (r.Pure && Has(JokerId.InkStone)) { MeldLevel[(int)r.Meld]++; r.Notes.Add("Ink Stone: " + MeldNames[(int)r.Meld] + " lv" + MeldLevel[(int)r.Meld]); }
            if ((r.Meld == Meld.Gale || r.Meld == Meld.Court) && Has(JokerId.FengShui)) { bonusSlots++; r.CapacityChanged = true; r.Notes.Add("Feng Shui: +1 slot"); }
            if ((r.Meld == Meld.Gale || r.Meld == Meld.Court) && Has(JokerId.WindChime) && Talismans.Count < TalismanSlots)
            { var t = RandomTalisman(); Talismans.Add(t); r.TalismansGained.Add(t); r.Notes.Add("Wind Chime: " + TalismanNames[(int)t]); }
            if (Chain >= 3 && Has(JokerId.TempleBell)) { Draws += Count(JokerId.TempleBell); r.DrawsRefunded += Count(JokerId.TempleBell); r.Notes.Add("Temple Bell: +1 draw"); }
            if (Tray.Count == 0 && Has(JokerId.SweptCourtyard)) { Draws++; r.DrawsRefunded++; Gold++; r.GoldEarned++; r.Notes.Add("Swept Courtyard: +1 draw, +$1"); }
            // scaling Jokers grow after they've fired
            foreach (var j in Jokers)
            {
                if (j.Id == JokerId.PaperTiger && r.Meld == Meld.Chow) j.Counter++;
                if (j.Id == JokerId.HungryGhost && r.Meld == Meld.Pair) j.Counter++;
            }
            Score += r.Gained;
            TotalScore += r.Gained;
            if (r.Gained > BestMeld) { BestMeld = r.Gained; BestMeldName = (r.Pure ? "Pure " : "") + MeldNames[(int)r.Meld]; }

            if (Score >= Target)
            {
                r.RoundWon = true; RoundComplete = true;
                if (Guardian != Guardian.None) GuardiansBeaten++;
                if (Round >= TotalRounds) { r.RunWon = true; Over = true; }
            }
            else if (Board.Remaining == 0) { r.BoardOut = true; Over = true; }
            else if (Draws <= 0) { r.OutOfDraws = true; Over = true; }
            return r;
        }

        /// <summary>Throw a tray tile away (Balatro's discard). Returns gold gained (Scavenger), or -1 if not allowed.</summary>
        public int Discard(int traySlot)
        {
            if (Discards <= 0 || traySlot < 0 || traySlot >= Tray.Count || Over || RoundComplete) return -1;
            var thrown = TrayEnh[traySlot];
            Tray.RemoveAt(traySlot); TrayEnh.RemoveAt(traySlot);
            Discards--;
            DiscardedThisRun++;
            LastDiscardNotes.Clear();
            int gold = Has(JokerId.Scavenger) ? Count(JokerId.Scavenger) : 0;
            Gold += gold;
            if (thrown != Enh.None) foreach (var j in Jokers) if (j.Id == JokerId.Kiln) { j.Counter++; LastDiscardNotes.Add("Kiln +2 Mult"); }
            foreach (var j in Jokers)
                if (j.Id == JokerId.KiteMaker && ++j.Counter % 3 == 0 && Talismans.Count < TalismanSlots)
                { Talismans.Add(Talisman.Firecracker); LastDiscardNotes.Add("Kite Maker: Firecracker!"); }
            if (Res("DISCARD") >= 3) { Draws++; LastDiscardNotes.Add("Discard III: +1 draw"); }
            return gold;
        }

        /// <summary>What the last discard set off (Kiln, Kite Maker, DISCARD III), for the UI.</summary>
        public readonly List<string> LastDiscardNotes = new List<string>();

        // ---------------- economy + shop ----------------
        /// <summary>Gold for a won hand: base (Guardians pay more), interest ($1 per $5 held, max $5), Golden Toads.</summary>
        public List<(string label, int amount)> CashOut()
        {
            var lines = new List<(string, int)>();
            lines.Add((Guardian != Guardian.None ? "Guardian beaten" : "Hand won", Guardian != Guardian.None ? 5 : 3));
            if (Guardian != Guardian.None)
            {
                if (Res("GUARDIAN") >= 2) lines.Add(("Guardian II bounty", 5));
                int hunters = Count(JokerId.BountyHunter);
                if (hunters > 0) lines.Add(("Bounty Hunter", 6 * hunters));
            }
            if (Draws > 0)
            {
                bool dbl = Has(JokerId.Thrifty) || Res("TEMPO") >= 3;
                int pay = dbl ? Math.Min(10, Draws) : Math.Min(5, Draws / 2);
                if (pay > 0) lines.Add(("Unused draws (" + Draws + ")", pay));
                foreach (var j in Jokers) if (j.Id == JokerId.TeaMaster) j.Counter += Draws / 4;
            }
            int interest = Math.Min(Res("GOLD") >= 2 ? 10 : 5, Gold / 5);
            if (interest > 0) lines.Add(("Interest", interest));
            int toads = Count(JokerId.GoldenToad);
            if (toads > 0) lines.Add(("Golden Toad", 3 * toads));
            foreach (var l in lines) Gold += l.Item2;
            RerollCost = 2;
            RollShop();
            return lines;
        }

        /// <summary>Two Jokers (weighted by rarity, not already owned unless stackable) and one Scroll.</summary>
        public void RollShop()
        {
            Shop.Clear();
            var taken = new HashSet<JokerId>();
            for (int i = 0; i < 2; i++)
            {
                // the first offer leans toward your build: 60% of the time it shares a tag with a Joker you own
                var pick = i == 0 && Jokers.Count > 0 && rng.Next(100) < 60 ? RandomJoker(taken, true) : null;
                if (!pick.HasValue) pick = RandomJoker(taken);
                if (pick.HasValue) { taken.Add(pick.Value); Shop.Add(new ShopItem { Joker = pick.Value, Edition = RollEdition() }); }
            }
            if (rng.Next(2) == 0)
            {
                var melds = new List<Meld> { Meld.Pair, Meld.Chow, Meld.Chow, Meld.Gale, Meld.Court };   // Chow scrolls are commoner
                Shop.Add(new ShopItem { IsScroll = true, Meld = melds[rng.Next(melds.Count)] });
            }
            else Shop.Add(new ShopItem { IsTalisman = true, Talisman = RandomTalisman() });
            var ups = new List<RackUp>();
            if (Rack.Count < MaxRack) ups.Add(RackUp.AddSlot);
            if (Rack.Contains(SlotKind.Plain)) { ups.Add(RackUp.Jade); ups.Add(RackUp.Ember); ups.Add(RackUp.Gold); }
            if (ups.Count > 0) Shop.Add(new ShopItem { IsRack = true, Rack = ups[rng.Next(ups.Count)] });
        }

        /// <summary>Apply a rack upgrade: add a slot at the right end, or make the rightmost plain slot special.</summary>
        void ApplyRack(RackUp up)
        {
            if (up == RackUp.AddSlot) { if (Rack.Count < MaxRack) Rack.Add(SlotKind.Plain); return; }
            for (int i = Rack.Count - 1; i >= 0; i--)
                if (Rack[i] == SlotKind.Plain) { Rack[i] = (SlotKind)(int)up; return; }
        }

        Edition RollEdition()
        {
            int roll = rng.Next(100);
            return roll < 2 ? Edition.Poly : roll < 7 ? Edition.Holo : roll < 15 ? Edition.Foil : Edition.None;
        }

        bool SharesTag(JokerId id)
        {
            foreach (var t in TagsOf(id)) if (t != "WILD" && TagCount(t) > 0) return true;
            return id == JokerId.Mirror;
        }

        JokerId? RandomJoker(HashSet<JokerId> exclude, bool matching)
        {
            var pool = new List<JokerId>();
            foreach (var d in AllJokers)
                if (!exclude.Contains(d.Id) && (d.Stackable || !Has(d.Id)) && SharesTag(d.Id))
                    for (int w = 0; w < (d.Rarity == Rarity.Common ? 6 : d.Rarity == Rarity.Uncommon ? 3 : 1); w++) pool.Add(d.Id);
            return pool.Count > 0 ? pool[rng.Next(pool.Count)] : (JokerId?)null;
        }

        JokerId? RandomJoker(HashSet<JokerId> exclude)
        {
            int roll = rng.Next(100);
            Rarity want = roll < 60 ? Rarity.Common : roll < 90 ? Rarity.Uncommon : Rarity.Rare;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var pool = new List<JokerId>();
                foreach (var d in AllJokers)
                    if (d.Rarity == want && !exclude.Contains(d.Id) && (d.Stackable || !Has(d.Id))) pool.Add(d.Id);
                if (pool.Count > 0) return pool[rng.Next(pool.Count)];
                want = (Rarity)(((int)want + 1) % 3);
            }
            return null;
        }

        public bool CanReroll => Gold >= RerollCost;

        public bool Reroll()
        {
            if (!CanReroll) return false;
            Gold -= RerollCost;
            RerollCost++;
            RollShop();
            return true;
        }

        public bool JokerSlotFree => Jokers.Count < MaxJokers;

        /// <summary>Buy a shop item. Returns null on success, or why not.</summary>
        public string Buy(int index)
        {
            if (index < 0 || index >= Shop.Count || Shop[index].Sold) return "Sold out";
            var item = Shop[index];
            if (Gold < item.Price) return "Not enough gold";
            if (item.IsTalisman && Talismans.Count >= TalismanSlots) return "Talisman slots full: use one first";
            if (!item.IsScroll && !item.IsTalisman && !item.IsRack && !JokerSlotFree) return "Joker slots full: sell one first";
            Gold -= item.Price;
            item.Sold = true;
            if (item.IsScroll) MeldLevel[(int)item.Meld]++;
            else if (item.IsRack) ApplyRack(item.Rack);
            else if (item.IsTalisman) Talismans.Add(item.Talisman);
            else Jokers.Add(new Joker { Id = item.Joker, Edition = item.Edition });
            return null;
        }

        public void Sell(int index)
        {
            if (index < 0 || index >= Jokers.Count) return;
            Gold += Jokers[index].SellValue;
            Jokers.RemoveAt(index);
        }

        /// <summary>Move a Joker one slot left (-1) or right (+1). Order matters: Jokers fire left to right.</summary>
        public int Move(int index, int dir)
        {
            int to = index + dir;
            if (index < 0 || index >= Jokers.Count || to < 0 || to >= Jokers.Count) return index;
            var j = Jokers[index]; Jokers[index] = Jokers[to]; Jokers[to] = j;
            return to;
        }

        /// <summary>A scaling Joker's current bonus, for its card (empty for the rest).</summary>
        public string JokerValue(Joker j)
        {
            switch (j.Id)
            {
                case JokerId.PaperTiger: return "+" + j.Counter + " Mult";
                case JokerId.HungryGhost: return "+" + 5 * j.Counter + " Chips";
                case JokerId.EmperorsSeal: return "x" + Fmt(1.5f + 0.5f * GuardiansBeaten) + " Mult";
                case JokerId.Drummer: return "+" + j.Counter + " Mult";
                case JokerId.Midas: return "+" + Gold / 4 + " Mult";
                case JokerId.FireworkShow: return "+" + 3 * TalismansUsed + " Mult";
                case JokerId.BurningIncense: return "+" + 3 * DiscardedThisRun + " Chips";
                case JokerId.PatientMonk: return "+" + 2 * Discards + " Mult";
                case JokerId.Kiln: return "+" + 2 * j.Counter + " Mult";
                case JokerId.TeaMaster: return "+" + j.Counter + " Mult";
                case JokerId.TrophyWall: return "+" + 5 * GuardiansBeaten + " Mult";
                case JokerId.CharmCollector: return "x" + Fmt(1f + 0.5f * Talismans.Count) + " Mult";
                case JokerId.LacquerCabinet: return "+" + 3 * SpecialSlots + " Mult";
                case JokerId.KiteMaker: return (j.Counter % 3) + "/3";
                case JokerId.Gallery: { int e = 0; foreach (var x in Jokers) if (x.Edition != Edition.None) e++; return "x" + Fmt(1f + 0.4f * e) + " Mult"; }
                case JokerId.Mirror: { int i = Jokers.IndexOf(j); return i >= 0 && i + 1 < Jokers.Count ? "= " + Jokers[i + 1].Def.Name : "no target"; }
                default: return "";
            }
        }

        // ---------------- talismans ----------------
        int TalismanUsed()
        {
            TalismansUsed++;
            int gold = Has(JokerId.Recycler) ? 2 : 0;
            Gold += gold;
            return gold;
        }

        /// <summary>Use a non-Seeker Talisman (Seeker is used by Pick). Firecracker needs a board tile (passed as target). Returns null or why not.</summary>
        public string UseTalisman(int index, int traySlot, List<int> boardChanged, out int goldGained)
        {
            goldGained = 0;
            if (index < 0 || index >= Talismans.Count || Over || RoundComplete) return "Can't use that now";
            var t = Talismans[index];
            switch (t)
            {
                case Talisman.Seeker: return "Tap any tile to pull it into your tray";
                case Talisman.Firecracker:
                    {
                        int t0 = traySlot;   // for the Firecracker this is a board tile
                        if (t0 < 0 || t0 >= Board.Count || !Board.Present[t0]) return "Tap a tile on the board";
                        var blast = new List<int> { t0 };
                        foreach (int n in Board.Touching(t0)) if (Board.Present[n] && !blast.Contains(n)) blast.Add(n);
                        foreach (int b in blast) { Board.Present[b] = false; BoardEnh[b] = Enh.None; }
                        boardChanged?.AddRange(blast);
                        if (Board.Remaining == 0) { RoundComplete = Score >= Target; Over = !RoundComplete; }
                    }
                    break;
                case Talisman.EmberBrush:
                    if (Tray.Count == 0) return "Your tray is empty";
                    for (int i = 0; i < TrayEnh.Count; i++) TrayEnh[i] = Enh.Ember;
                    break;
                case Talisman.JadeSeal: { var d = EnchantFree(3, Enh.Jade); if (d.Count == 0) return "No free tiles to enchant"; boardChanged?.AddRange(d); } break;
                case Talisman.GoldenTouch: { var d = EnchantFree(2, Enh.Gold); if (d.Count == 0) return "No free tiles to enchant"; boardChanged?.AddRange(d); } break;
                case Talisman.HourglassSand: Draws += 5; break;
                case Talisman.GildedInk:
                    {
                        var plain = new List<Joker>(); foreach (var j in Jokers) if (j.Edition == Edition.None) plain.Add(j);
                        if (plain.Count == 0) return Jokers.Count == 0 ? "You have no Jokers to gild" : "Every Joker already has an edition";
                        var pick = plain[rng.Next(plain.Count)];
                        int roll = rng.Next(100);
                        pick.Edition = roll < 50 ? Edition.Foil : roll < 85 ? Edition.Holo : Edition.Poly;
                        LastGilded = pick;
                    }
                    break;
                case Talisman.ThunderDrum: Chain += 2; break;
            }
            Talismans.RemoveAt(index);
            goldGained = TalismanUsed();
            return null;
        }

        // automation / tests
        public void GiveGold(int amount) => Gold += amount;
        public void GiveJoker(JokerId id) { if (JokerSlotFree) Jokers.Add(new Joker { Id = id }); }
        public void GiveTalisman(Talisman t) { if (Talismans.Count < TalismanSlots) Talismans.Add(t); }
        /// <summary>The Joker the last Gilded Ink changed.</summary>
        public Joker LastGilded { get; private set; }
        public void GiveJoker(JokerId id, Edition e) { if (JokerSlotFree) Jokers.Add(new Joker { Id = id, Edition = e }); }
    }
}
