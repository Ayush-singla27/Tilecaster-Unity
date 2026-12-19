using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong;

/// <summary>
/// Balance bots for Rogue Run: Excavation (no Unity needed; runs in the editor or under mono).
/// RunSim.Sim(runs, mode): mode 0 = naive (taps whatever is free, clears when it can, buys the first thing it can afford);
/// mode 1 = digger (works down the vault's stack, sets up twins before it takes a tile, manages the rack, uses Talismans,
/// buys a sensible kit). Output: deaths per round (13 = run won), clear rates for hands 1-4, and causes.
/// </summary>
public static class RunSim
{
    public static int RackDeaths, DrawDeaths, StuckDeaths;
    public static string Causes() { var c = "rack " + RackDeaths + " / draws " + DrawDeaths + " / stuck " + StuckDeaths; RackDeaths = DrawDeaths = StuckDeaths = 0; return c; }

    public static string Sim(int n, int mode, int seedBase = 13)
    {
        var hist = new int[14];
        for (int seed = 1; seed <= n; seed++) hist[Math.Min(PlayRun(seed * 7919 + seedBase, mode), 13)]++;
        int alive = n;
        var clear = new List<string>();
        for (int r = 1; r <= 4; r++) { int before = alive; alive -= hist[r]; clear.Add("R" + r + " " + (100 * alive / Math.Max(1, before)) + "%"); }
        return (mode == 0 ? "NAIVE  " : "DIGGER ") + string.Join(" ", Enumerable.Range(1, 13).Select(i => i + ":" + hist[i])) +
               "  | win " + (100.0 * hist[13] / n).ToString("0.0") + "%  " + string.Join(" ", clear);
    }

    public static int PlayRun(int seed, int mode)
    {
        var rng = new Random(seed);
        var r = new RunState(seed);
        r.ChooseStarter(r.StarterChoices[mode == 1 ? BestStarter(r) : 0]);
        for (int round = 1; round <= RunState.Rounds; round++)
        {
            r.StartRound(round);
            bool won = false;
            for (int guard = 0; guard < 600; guard++)
            {
                if (mode == 1) UseTalismans(r);
                var free = r.Pickable();
                if (free.Count == 0) { StuckDeaths++; break; }
                int pick = mode == 0 ? NaivePick(r, free, rng) : DigPick(r, free);
                if (pick == -1) { r.Discard(DiscardChoice(r)); continue; }
                var res = r.Pick(pick);
                if (res.Vault) { won = true; break; }
                if (res.RackFull) { RackDeaths++; break; }
                if (res.OutOfDraws) { DrawDeaths++; break; }
            }
            if (!won) return round;
            r.CashOut();
            Shop(r, mode);
        }
        return 13;
    }

    static int BestStarter(RunState r)
    {
        var pref = new[] { ToolId.Pickaxe, ToolId.TeaThermos, ToolId.Lantern, ToolId.TwinCompass, ToolId.RubbleCart, ToolId.Prospector, ToolId.Sieve };
        foreach (var p in pref) { int i = r.StarterChoices.IndexOf(p); if (i >= 0) return i; }
        return 0;
    }

    static int NaivePick(RunState r, List<int> free, Random rng)
    {
        var b = r.Board;
        if (free.Contains(r.VaultTile)) return r.VaultTile;
        foreach (var i in free) if (r.ClearsNow(i)) return i;
        if (r.Tray.Count >= r.Capacity - 1 && r.Discards > 0) return -1;
        foreach (var i in free) if (b.Kinds[i] < RunState.RubbleKind && free.Any(j => j != i && b.Kinds[j] == b.Kinds[i])) return i;
        return free[rng.Next(free.Count)];
    }

    /// <summary>Takes the vault if it can; clears a twin if it can (preferring tiles in the vault's way); otherwise
    /// takes the in-the-way tile whose twin is easiest to reach next, discarding rubble first when the rack is tight.</summary>
    static int DigPick(RunState r, List<int> free)
    {
        var b = r.Board;
        if (free.Contains(r.VaultTile)) return r.VaultTile;
        var way = r.InTheWay();
        int best = -1; double bestScore = double.MinValue;
        foreach (var i in free)
        {
            if (!r.ClearsNow(i)) continue;
            double s = (way.Contains(i) ? 10 : 0) + (b.CoversSomething(i) ? 1 : 0);
            if (s > bestScore) { bestScore = s; best = i; }
        }
        if (best >= 0) return best;
        bool tight = r.Tray.Count >= r.Capacity - 1;
        if (tight && r.Discards > 0) return -1;
        bestScore = double.MinValue;
        foreach (var i in free)
        {
            int k = b.Kinds[i];
            double s = 0;
            if (way.Contains(i)) s += 6;
            if (k == RunState.RubbleKind) s += r.Has(ToolId.RubbleCart) ? 1 : -8;
            else
            {
                bool twinFree = free.Any(j => j != i && b.Kinds[j] == k);
                bool twinSeen = false;
                for (int j = 0; j < b.Count && !twinSeen; j++) if (j != i && b.Present[j] && b.Kinds[j] == k && r.FaceUp(j)) twinSeen = true;
                if (twinFree) s += 5; else if (twinSeen) s += 2; else s -= 2;
            }
            if (r.BoardEnh[i] == Enh.Jade) s += 2;
            if (r.BoardEnh[i] == Enh.Ember) s += 3;
            if (b.CoversSomething(i)) s += 0.5;
            if (s > bestScore) { bestScore = s; best = i; }
        }
        return best;
    }

    static int DiscardChoice(RunState r)
    {
        int rubble = r.Tray.IndexOf(RunState.RubbleKind);
        if (rubble >= 0) return rubble;
        var b = r.Board;
        int worst = 0, worstScore = int.MaxValue;
        for (int s = 0; s < r.Tray.Count; s++)
        {
            int k = r.Tray[s];
            int sc = 0;
            for (int j = 0; j < b.Count; j++) if (b.Present[j] && b.Kinds[j] == k) sc += r.CanPick(j) ? 5 : r.FaceUp(j) ? 2 : 1;
            if (sc < worstScore) { worstScore = sc; worst = s; }
        }
        return worst;
    }

    static void UseTalismans(RunState r)
    {
        for (int ti = r.Talismans.Count - 1; ti >= 0; ti--)
        {
            var t = r.Talismans[ti];
            int target = -1; bool use = false;
            var way = r.InTheWay();
            switch (t)
            {
                case Talisman.HourglassSand: use = r.Draws <= 3; break;
                case Talisman.Flare: use = r.PicksThisHand == 0; break;
                case Talisman.Sweep: use = r.Tray.Count >= r.Capacity - 1 && r.Discards == 0; break;
                case Talisman.GoldenTouch: use = true; break;
                case Talisman.Firecracker:
                    foreach (int j in way) if (target < 0 || r.Board.BelowOf(j).Length > r.Board.BelowOf(target).Length) target = j;
                    use = target >= 0 && way.Count >= 4; break;
                case Talisman.Seeker:
                    for (int j = 0; j < r.Board.Count && target < 0; j++)
                        if (r.CanTarget(t, j) && !r.CanPick(j) && r.Tray.Contains(r.Board.Kinds[j])) target = j;
                    use = target >= 0; break;
            }
            if (!use) continue;
            PickResult seek;
            r.UseTalisman(ti, target, new PickResult(), out seek);
        }
    }

    static readonly ToolId[] Kit = { ToolId.DeepPockets, ToolId.Pickaxe, ToolId.DowsingRod, ToolId.TeaThermos, ToolId.Mole, ToolId.SecondWind, ToolId.Lantern, ToolId.TwinCompass, ToolId.JadeAbacus, ToolId.EmberBellows, ToolId.Seismograph, ToolId.RubbleCart };

    static void Shop(RunState r, int mode)
    {
        for (int k = 0; k < 5; k++)
        {
            int best = -1, bestScore = -99;
            for (int s = 0; s < r.Shop.Count; s++)
            {
                var it = r.Shop[s];
                if (it.Sold || it.Price > r.Gold) continue;
                if (it.IsTalisman && (mode == 0 || r.Talismans.Count >= RunState.MaxTalismans)) continue;
                if (!it.IsTalisman && !it.IsSlot && !r.ToolSlotFree) continue;
                int sc;
                if (mode == 0) sc = -s;
                else if (it.IsSlot) sc = 9;
                else if (it.IsTalisman) sc = 1;
                else { int i = Array.IndexOf(Kit, it.Tool); sc = i >= 0 ? 8 - i / 2 : 0; }
                if (sc > bestScore) { bestScore = sc; best = s; }
            }
            if (best < 0) break;
            r.Buy(best);
        }
    }
}
