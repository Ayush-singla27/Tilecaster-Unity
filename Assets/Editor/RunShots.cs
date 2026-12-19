using System;
using System.Linq;
using System.Reflection;
using Mahjong;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor-only helper for UI review: puts Rogue Run into a given screen state (Play mode must be on) and captures it.
/// RunShots.Stage("hud") ... then RunShots.Shot("name") on a later call so the frame has rendered.
/// </summary>
public static class RunShots
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    public static string Dir = "/Users/ayush.si/Desktop/Personal/Ai_Games/MahjongAbilities/Builds/shots/";

    static RunController RC => RunController.Instance;
    static RunState Run => (RunState)typeof(RunController).GetField("run", F).GetValue(RC);
    static void Call(string m, params object[] a) => typeof(RunController).GetMethod(m, F).Invoke(RC, a);

    public static string Start()
    {
        PlayerPrefs.SetInt("run_rules_seen6", 1);
        var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Mahjong.GameController")).First(x => x != null);
        t.GetMethod("StartRun").Invoke(UnityEngine.Object.FindObjectOfType(t), null);
        return "run started";
    }

    /// <summary>A mid-run loadout so every HUD element has something in it.</summary>
    public static void Loadout()
    {
        var r = Run;
        if (r.Jokers.Count == 0)
        {
            r.GiveJoker(JokerId.KiteMaker);
            r.GiveJoker(JokerId.Mirror);
            r.GiveJoker(JokerId.WindChime, Edition.Holo);
            r.GiveJoker(JokerId.AncestralShrine, Edition.Foil);
            r.GiveJoker(JokerId.CharmCollector, Edition.Poly);
        }
        while (r.Talismans.Count > 0) r.Talismans.RemoveAt(0);
        r.GiveTalisman(Talisman.Firecracker); r.GiveTalisman(Talisman.HourglassSand); r.GiveTalisman(Talisman.GildedInk);
        r.GiveGold(40);
        Call("BuildShelf"); Call("BuildSlots"); Call("RefreshHud"); Call("RefreshSeals");
    }

    public static string Stage(string state)
    {
        var r = Run;
        switch (state)
        {
            case "starter": Call("CloseOverlay"); typeof(RunController).GetMethod("ShowStarter", F).Invoke(RC, null); break;
            case "rules": Call("ShowRules"); break;
            case "hud":
                Call("CloseOverlay"); Loadout();
                // a few tiles in the rack
                var b = r.Board;
                for (int k = 0; k < 3 && r.Tray.Count < 3; k++)
                {
                    var free = b.FreeTiles().Where(i => b.IsPickable(i) && !r.CompletesMeld(b.Kinds[i])).ToList();
                    if (free.Count > 0) RC.TapTile(free[0]);
                }
                break;
            case "discard": Call("OnDiscardButton"); break;
            case "shop": Loadout(); r.RollShop(); Call("ShowShop"); break;
            case "cashout": RC.StartCoroutine((System.Collections.IEnumerator)typeof(RunController).GetMethod("CashOutScreen", F).Invoke(RC, null)); break;
            case "pause": RC.Pause(); break;
            case "over": Call("RunOver", "Rack full!"); break;
            case "won": Call("RunWon"); break;
            case "round": { int n = 3; typeof(RunController).GetMethod("StartRound", F).Invoke(RC, new object[] { n }); Loadout(); } break;
            case "late": { typeof(RunController).GetMethod("StartRound", F).Invoke(RC, new object[] { 11 }); Loadout(); } break;
        }
        return "staged " + state;
    }

    /// <summary>Stages and captures every screen in turn (runs as a coroutine on the RunController).</summary>
    public static string All(string prefix)
    {
        // host on GameController: RunController.StartRound stops its own coroutines
        var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Mahjong.GameController")).First(x => x != null);
        ((MonoBehaviour)UnityEngine.Object.FindObjectOfType(t)).StartCoroutine(AllCo(prefix));
        return "capturing " + prefix;
    }

    static System.Collections.IEnumerator AllCo(string prefix)
    {
        string[] states = { "starter", "rules", "hud", "discard", "cashout", "shop", "pause", "over", "late" };
        foreach (var st in states)
        {
            if (st == "cashout" || st == "pause" || st == "over" || st == "late") { Call("CloseOverlay"); typeof(RunController).GetField("busy", F).SetValue(RC, false); }
            Stage(st);
            yield return new WaitForSecondsRealtime(st == "cashout" || st == "late" ? 2.2f : 1.0f);
            ScreenCapture.CaptureScreenshot(Dir + prefix + "_" + st + ".png");
            yield return new WaitForSecondsRealtime(0.3f);
        }
        Done = prefix;
    }
    public static string Done = "";

    public static string Shot(string name)
    {
        ScreenCapture.CaptureScreenshot(Dir + "ui_" + name + ".png");
        EditorApplication.QueuePlayerLoopUpdate();
        return "shot " + name;
    }

    /// <summary>Device Simulator device index (2 = Punch Hole Left, the user's default).</summary>
    public static string Device(int index)
    {
        var w = Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(x => x.GetType().Name == "SimulatorWindow");
        if (w == null) return "no simulator";
        var main = w.GetType().GetField("m_Main", F).GetValue(w);
        var p = main.GetType().GetProperty("deviceIndex", F);
        int before = (int)p.GetValue(main);
        p.SetValue(main, index);
        w.Repaint();
        return "device " + before + " -> " + index + "  screen " + Screen.width + "x" + Screen.height;
    }
}
