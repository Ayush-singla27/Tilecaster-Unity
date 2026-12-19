using System;
using System.Collections.Generic;
using System.Linq;
using Mahjong;

/// <summary>
/// Balance bots for Rogue Run (editor only). Call RunSim.Sim(runs, mode) from the MCP console.
/// mode 0 = greedy (first affordable Joker, no Talismans, naive picks)
/// mode 1 = careful (picks with a little lookahead, buys for Resonance, uses Talismans)
/// Returns "round:deaths ..." where 13 = run won, plus the share that cleared each of rounds 1-3.
/// </summary>
public static class RunSim
{
    public static int TrayDeaths, DrawDeaths;
    public static string Causes() { var c = "tray " + TrayDeaths + " / draws " + DrawDeaths; TrayDeaths = DrawDeaths = 0; return c; }
    public static string Sim(int n, int mode, int seedBase = 13)
    {
        var hist = new int[14];
        for (int seed = 1; seed <= n; seed++) hist[Math.Min(PlayRun(seed * 7919 + seedBase, mode), 13)]++;
        int alive = n;
        var clear = new List<string>();
        for (int r = 1; r <= 3; r++) { int before = alive; alive -= hist[r]; clear.Add("R" + r + " " + (100 * alive / Math.Max(1, before)) + "%"); }
        return (mode == 0 ? "GREEDY  " : mode == 1 ? "CAREFUL " : "HOARDER ") + string.Join(" ", Enumerable.Range(1, 13).Select(i => i + ":" + hist[i])) +
               "  | win " + (100.0 * hist[13] / n).ToString("0.0") + "%  " + string.Join(" ", clear);
    }

    /// <summary>Plays one run; returns the round it died in (13 = won).</summary>
    public static int PlayRun(int seed, int mode)
    {
        var r = new RunState(seed);
        if (r.StarterChoices.Count > 0) r.ChooseStarter(r.StarterChoices[0]);
        for (int round = 1; round <= 12; round++)
        {
            r.StartRound(round);
            bool done = false, won = false;
            for (int guard = 0; guard < 400 && !done; guard++)
            {
                var b = r.Board;
                if (mode >= 1) UseTalismans(r);
                var free = b.FreeTiles().Where(i => b.IsPickable(i)).ToList();
                if (free.Count == 0) break;
                int pick = mode == 0 ? GreedyPick(r, free) : mode == 1 ? CarefulPick(r, free) : HoardPick(r, free);
                if (pick < 0) { r.Discard(DiscardChoice(r)); continue; }
                var res = r.Pick(pick);
                if (res.RoundWon) { done = true; won = res.RunWon; break; }
                if (res.TrayFull) { TrayDeaths++; break; }
                if (res.OutOfDraws || res.BoardOut) { DrawDeaths++; break; }
            }
            if (!done) return round;
            if (won) return 13;
            r.CashOut();
            Shop(r, Math.Min(mode, 1));
        }
        return 13;
    }

    static int GreedyPick(RunState r, List<int> free)
    {
        var b = r.Board;
        foreach (var i in free) if (r.CompletesMeld(b.Kinds[i])) return i;
        if (r.Tray.Count >= r.Capacity - 1 && r.Discards > 0) return -1;
        foreach (var i in free) if (free.Any(j => j != i && b.Kinds[j] == b.Kinds[i])) return i;
        return free.OrderByDescending(i => b.CoversSomething(i) ? 1 : 0).First();
    }

    /// <summary>Completes a meld if it can (preferring the bigger ones); otherwise takes a tile that has a partner
    /// in reach (same kind free elsewhere, or a chow neighbour in the tray), favouring tiles that uncover others.
    /// Discards the least useful rack tile before the rack would choke.</summary>
    static int CarefulPick(RunState r, List<int> free)
    {
        var b = r.Board;
        int bestMeld = -1, bestMeldScore = -1;
        foreach (var i in free)
        {
            int k = b.Kinds[i];
            if (!r.CompletesMeld(k)) continue;
            int sc = r.Tray.Contains(k) ? 1 : 3;     // a chow/gale/court beats a pair
            if (sc > bestMeldScore) { bestMeldScore = sc; bestMeld = i; }
        }
        if (bestMeld >= 0) return bestMeld;
        if (r.Tray.Count >= r.Capacity - 1 && r.Discards > 0) return -1;
        int best = free[0]; double bestScore = double.MinValue;
        foreach (var i in free)
        {
            int k = b.Kinds[i];
            double sc = 0;
            if (free.Any(j => j != i && b.Kinds[j] == k)) sc += 3;                    // its twin is free now
            if (k < 27) foreach (int t in r.Tray) if (t < 27 && t / 9 == k / 9 && Math.Abs(t % 9 - k % 9) <= 2 && t != k) sc += 1.5;   // chow material
            if (b.CoversSomething(i)) sc += 1;
            if (r.Tray.Count >= r.Capacity - 2) sc -= 2;                               // getting tight: only strong picks
            if (sc > bestScore) { bestScore = sc; best = i; }
        }
        return best;
    }

    /// <summary>Plays for Chain: fills the rack with tiles that have partners, then cashes melds back-to-back.</summary>
    static int HoardPick(RunState r, List<int> free)
    {
        var b = r.Board;
        int bestMeld = -1, bestMeldScore = -1;
        foreach (var i in free)
        {
            int k = b.Kinds[i];
            if (!r.CompletesMeld(k)) continue;
            int sc = r.Tray.Contains(k) ? 1 : 3;
            if (sc > bestMeldScore) { bestMeldScore = sc; bestMeld = i; }
        }
        bool cashIn = r.Chain > 0 || r.Tray.Count >= r.Capacity - 2 || r.Draws <= r.Tray.Count + 1;
        if (bestMeld >= 0 && cashIn) return bestMeld;
        if (r.Tray.Count >= r.Capacity - 1) { if (bestMeld >= 0) return bestMeld; if (r.Discards > 0) return -1; }
        // build: a tile with a free twin elsewhere (a pair to cash later) or chow material, and that doesn't meld yet
        int best = -1; double bestScore = double.MinValue;
        foreach (var i in free)
        {
            int k = b.Kinds[i];
            if (r.CompletesMeld(k)) continue;
            double sc = 0;
            int twins = free.Count(j => j != i && b.Kinds[j] == k);
            if (twins > 0) sc += 3;
            if (k < 27) foreach (int t in r.Tray) if (t < 27 && t / 9 == k / 9 && t != k && Math.Abs(t % 9 - k % 9) <= 2) sc += 1.5;
            if (b.CoversSomething(i)) sc += 0.5;
            if (sc > bestScore) { bestScore = sc; best = i; }
        }
        if (best < 0 || bestScore < 3) return bestMeld >= 0 ? bestMeld : (best >= 0 ? best : free[0]);
        return best;
    }

    static int DiscardChoice(RunState r)
    {
        var b = r.Board;
        var free = b.FreeTiles().Where(i => b.IsPickable(i)).Select(i => b.Kinds[i]).ToList();
        int worst = 0; int worstScore = int.MaxValue;
        for (int s = 0; s < r.Tray.Count; s++)
        {
            int k = r.Tray[s];
            int sc = free.Count(f => f == k) * 3;
            if (k < 27) sc += r.Tray.Count(t => t < 27 && t / 9 == k / 9 && t != k && Math.Abs(t % 9 - k % 9) <= 2);
            if (r.TrayEnh[s] != Enh.None) sc += 1;
            if (sc < worstScore) { worstScore = sc; worst = s; }
        }
        return worst;
    }

    static void UseTalismans(RunState r)
    {
        for (int ti = r.Talismans.Count - 1; ti >= 0; ti--)
        {
            var t = r.Talismans[ti]; int g; bool use = false;
            if (t == Talisman.JadeSeal || t == Talisman.GoldenTouch || t == Talisman.GildedInk) use = true;
            if (t == Talisman.HourglassSand && r.Draws <= 4) use = true;
            if (t == Talisman.ThunderDrum && r.Chain >= 1) use = true;
            if (t == Talisman.EmberBrush && r.Tray.Count >= 3) use = true;
            if (use && !r.Has(JokerId.CharmCollector)) r.UseTalisman(ti, -1, null, out g);
        }
    }

    static void Shop(RunState r, int mode)
    {
        for (int k = 0; k < 5; k++)
        {
            int best = -1, bestScore = -99;
            for (int s = 0; s < r.Shop.Count; s++)
            {
                var it = r.Shop[s];
                if (it.Sold || it.Price > r.Gold || it.IsScroll) continue;
                if (it.IsTalisman && (mode == 0 || r.Talismans.Count >= r.TalismanSlots)) continue;
                if (!it.IsRack && !it.IsTalisman && !r.JokerSlotFree) continue;
                int sc = 0;
                if (mode == 1 && !it.IsRack && !it.IsTalisman)
                {
                    sc = 2 + r.ResonanceIfBought(it.Joker).Count * 5 + (int)RunState.Def(it.Joker).Rarity;
                    foreach (var tg in RunState.TagsOf(it.Joker)) sc += r.TagCount(tg);
                }
                if (mode == 1 && it.IsRack) sc = it.Rack == RackUp.AddSlot ? 6 : 1;
                if (mode == 0) sc = -s;
                if (sc > bestScore) { bestScore = sc; best = s; }
            }
            if (best < 0) break;
            r.Buy(best);
        }
    }
}
