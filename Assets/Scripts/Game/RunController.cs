using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mahjong
{
    /// <summary>
    /// Roguelike run (experiment): tap a free tile and it flies into the tray; twins in the tray destroy each other
    /// and score Chips x Mult. Full tray = run over. Beat the round target to pick a Charm. Rules live in RunState.
    /// Has its own board root and canvas; reuses Board/TileView/TileArt and GameUI's panel + widget helpers.
    /// </summary>
    public class RunController : MonoBehaviour
    {
        const float StepX = TileArt.FaceWorldW / 2f, StepY = TileArt.FaceWorldH / 2f;
        static readonly Color Blocked = new Color(0.80f, 0.78f, 0.74f);
        static readonly Color ChipsBlue = GameUI.Hex("#2f7fd8"), MultRed = GameUI.Hex("#d8453a");
        static readonly Color SlotIdle = new Color(1f, 1f, 1f, 0.07f), SlotDanger = new Color(1f, 0.3f, 0.25f, 0.28f);

        static RunController instance;
        public static RunController Instance => instance;
        public RunState Run => run;
        public bool Busy => busy || dealing;

        GameController game;
        Camera cam;
        Transform boardRoot;
        readonly List<TileView> views = new List<TileView>();
        Vector3[] boardPos;
        Vector2 contentMin, contentMax;
        int lastW, lastH;

        RunState run;
        bool active, busy, dealing;
        readonly List<int> shown = new List<int>();   // tray as currently drawn (catches up with run.Tray after animations)

        // UI
        Canvas canvas;
        RectTransform safe, flyLayer, trayPanel, slotRow, charmRow, pickPanel, pickCards, toast;
        Text roundText, scoreText, chipsText, multText, chainText, toastText, trayHint, pickTitle;
        Image barFill;
        CanvasGroup toastGroup;
        float toastUntil;
        Rect lastSafe;
        int lastSafeW, lastSafeH;
        readonly List<RectTransform> slotFrames = new List<RectTransform>();
        readonly List<Image> slotTiles = new List<Image>();

        // ---------------- lifecycle ----------------
        public static void Begin(GameController game, Camera cam)
        {
            if (instance == null) instance = new GameObject("Run").AddComponent<RunController>();
            instance.game = game;
            instance.cam = cam;
            instance.NewRun();
        }

        public static void StopIfRunning() { if (instance != null && instance.active) instance.Stop(); }

        void Stop()
        {
            active = false; busy = dealing = false;
            StopAllCoroutines();
            if (boardRoot != null) boardRoot.gameObject.SetActive(false);
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        public void NewRun()
        {
            if (canvas == null) BuildUI();
            if (boardRoot == null) boardRoot = new GameObject("RunBoard").transform;
            canvas.gameObject.SetActive(true);
            boardRoot.gameObject.SetActive(true);
            active = true;
            pickPanel.gameObject.SetActive(false);
            run = new RunState(System.Environment.TickCount);
            StartRound(1);
            Toast("Tap a free tile to send it to the tray. Twins clear and score!", 4f);
            if (PlayerPrefs.GetInt("run_rules_seen", 0) == 0) { PlayerPrefs.SetInt("run_rules_seen", 1); PlayerPrefs.Save(); ShowRules(); }
        }

        void StartRound(int round)
        {
            StopAllCoroutines();
            busy = false;
            run.StartRound(round);
            shown.Clear();
            BuildSlots();
            BuildCharms();
            BuildBoard();
            UpdateHud();
            SetReadout(0, 0, 0);
            FitCamera();
            RefreshLooks();
            StartCoroutine(DealIn());
        }

        // ---------------- board ----------------
        void BuildBoard()
        {
            var board = run.Board;
            while (views.Count < board.Count) views.Add(TileView.Create(boardRoot));
            boardPos = new Vector3[board.Count];
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < board.Count; i++)
            {
                Slot s = board.Slots[i];
                var p = new Vector3(s.x * StepX - s.z * TileArt.LayerX, -s.y * StepY + s.z * TileArt.LayerY, 0);
                boardPos[i] = p;
                minX = Mathf.Min(minX, p.x - StepX); maxX = Mathf.Max(maxX, p.x + StepX + 0.1f);
                minY = Mathf.Min(minY, p.y - StepY - 0.1f); maxY = Mathf.Max(maxY, p.y + StepY);
            }
            var center = new Vector3((minX + maxX) / 2f, (minY + maxY) / 2f, 0);
            for (int i = 0; i < board.Count; i++) boardPos[i] -= center;
            contentMin = new Vector2(minX - center.x, minY - center.y);
            contentMax = new Vector2(maxX - center.x, maxY - center.y);
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                if (i >= board.Count) { v.gameObject.SetActive(false); continue; }
                v.Index = i;
                v.Renderer.sprite = TileArt.Face(board.Kinds[i]);
                Slot s = board.Slots[i];
                v.Place(boardPos[i], (s.z * 1000 + s.y * 30 + s.x) * 3, s.z * 3000);
                v.Appear();
            }
        }

        IEnumerator DealIn()
        {
            dealing = true;
            var board = run.Board;
            float maxDelay = 0, span = Mathf.Min(0.9f, 0.012f * board.Count + 0.25f);
            int maxZ = 0;
            for (int i = 0; i < board.Count; i++) maxZ = Mathf.Max(maxZ, board.Slots[i].z);
            for (int i = 0; i < board.Count; i++)
            {
                Slot s = board.Slots[i];
                float d = span * (s.z / (float)(maxZ + 1)) + 0.02f * (s.y / 2) + 0.012f * (s.x / 2) + Random.value * 0.04f;
                views[i].DropIn(d);
                maxDelay = Mathf.Max(maxDelay, d);
            }
            yield return new WaitForSeconds(maxDelay + 0.3f);
            dealing = false;
        }

        void RefreshLooks()
        {
            var b = run.Board;
            for (int i = 0; i < b.Count; i++)
                if (b.Present[i]) views[i].SetLook(b.IsPickable(i) ? Color.white : Blocked, null, null, -1, false);
        }

        void FitCamera()
        {
            lastW = Screen.width; lastH = Screen.height;
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float w = contentMax.x - contentMin.x, h = contentMax.y - contentMin.y;
            // board lives between the top HUD + charm row (~170 of 844) and the readout + tray (~280 of 844)
            const float usableH = 0.46f, usableW = 0.92f, centerY = 0.565f;
            float size = Mathf.Max(h / usableH / 2f, w / usableW / 2f / aspect);
            cam.orthographicSize = size;
            float cx = (contentMin.x + contentMax.x) / 2f, cy = (contentMin.y + contentMax.y) / 2f;
            cam.transform.position = new Vector3(cx, cy - (centerY - 0.5f) * 2f * size, -10);
            game.FitBackground();
        }

        // ---------------- input ----------------
        void Update()
        {
            if (canvas != null && (Screen.safeArea != lastSafe || Screen.width != lastSafeW || Screen.height != lastSafeH)) ApplySafeArea();
            if (toastGroup != null) toastGroup.alpha = Mathf.Clamp01((toastUntil - Time.unscaledTime) / 0.3f);
            if (!active) return;
            if (Screen.width != lastW || Screen.height != lastH) FitCamera();
            if (busy || dealing || pickPanel.gameObject.activeSelf || (rulesPanel != null && rulesPanel.gameObject.activeSelf) || (GameUI.Current != null && GameUI.Current.PanelOpen)) return;
            if (Input.GetMouseButtonDown(0) && !PointerOverUI())
                TapTile(HitTest(cam.ScreenToWorldPoint(Input.mousePosition)));
        }

        static bool PointerOverUI()
        {
            var es = EventSystem.current;
            if (es == null) return false;
            if (Input.touchCount > 0) return es.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
            return es.IsPointerOverGameObject();
        }

        int HitTest(Vector3 wp)
        {
            int best = -1, bestOrder = int.MinValue;
            var b = run.Board;
            for (int i = 0; i < b.Count; i++)
            {
                if (!b.Present[i]) continue;
                Vector3 p = boardPos[i];
                if (Mathf.Abs(wp.x - p.x) > StepX || Mathf.Abs(wp.y - p.y) > StepY) continue;
                Slot s = b.Slots[i];
                int order = s.z * 1000 + s.y * 30 + s.x;
                if (order > bestOrder) { bestOrder = order; best = i; }
            }
            return best;
        }

        /// <summary>Public so automation can play by tile index.</summary>
        public void TapTile(int i)
        {
            if (!active || busy || dealing || i < 0) return;
            if (!run.Board.IsPickable(i)) { views[i].Shake(); AudioManager.Play(Sfx.Blocked); return; }
            var r = run.Pick(i);
            if (!r.Ok) return;
            AudioManager.Play(Sfx.Tap, 0.04f);
            StartCoroutine(Resolve(i, r));
        }

        // ---------------- pick animation + resolution ----------------
        IEnumerator Resolve(int tile, PickResult r)
        {
            busy = true;
            // where the tile is on screen right now
            Vector3 world = boardRoot.TransformPoint(boardPos[tile]);
            Vector2 from = ToFly(cam.WorldToScreenPoint(world));
            float pxPerUnit = Screen.height / (2f * cam.orthographicSize);
            Vector2 fromSize = new Vector2(TileArt.FaceWorldW, TileArt.FaceWorldH) * pxPerUnit / canvas.scaleFactor;
            views[tile].gameObject.SetActive(false);
            RefreshLooks();

            int slot = r.Matched ? r.Slot : shown.Count;
            var target = slotFrames[Mathf.Min(slot, slotFrames.Count - 1)];
            Vector2 to = ToFly(RectTransformUtility.WorldToScreenPoint(null, target.position));
            Vector2 toSize = target.rect.size * 0.92f;

            var fly = GameUI.Rect("Flyer", flyLayer, GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), from, fromSize);
            var img = fly.gameObject.AddComponent<Image>();
            img.sprite = TileArt.Face(r.Kind); img.preserveAspect = true; img.raycastTarget = false;
            const float dur = 0.2f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur, e = 1 - (1 - k) * (1 - k);
                fly.anchoredPosition = Vector2.Lerp(from, to, e) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 30f;
                fly.sizeDelta = Vector2.Lerp(fromSize, toSize, e);
                yield return null;
            }
            Destroy(fly.gameObject);

            if (!r.Matched)
            {
                shown.Add(r.Kind);
                DrawTray();
                StartCoroutine(Bump(slotTiles[shown.Count - 1].rectTransform, 1.12f));
                if (r.TrayFull || r.BoardOut) { yield return new WaitForSeconds(0.35f); RunOver(r.TrayFull); yield break; }
                busy = false;
                yield break;
            }

            // matched: the twin pops with the new tile, then the score lands
            var twinImg = slotTiles[r.Slot];
            AudioManager.PlayPitch(Sfx.Match, 1f + 0.07f * Mathf.Min(r.Chain - 1, 7));
            SetReadout(r.Chips, r.Mult, r.Chain);
            if (r.Triggers.Count > 0) Toast(string.Join("  ·  ", r.Triggers.ToArray()), 1.4f);
            yield return Pop(twinImg.rectTransform);
            shown.RemoveAt(r.Slot);
            DrawTray();
            StartCoroutine(FloatText("+" + r.Gained.ToString("N0"), to + Vector2.up * 40f, r.Chain >= 3 ? GameUI.GoldTitle : GameUI.Ivory, r.Chain >= 3 ? 34 : 26));
            UpdateHud();
            if (r.RoundWon) { yield return new WaitForSeconds(0.45f); RoundWon(); yield break; }
            if (r.BoardOut) { yield return new WaitForSeconds(0.35f); RunOver(false); yield break; }
            busy = false;
        }

        Vector2 ToFly(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(flyLayer, screen, null, out Vector2 local);
            return local;
        }

        IEnumerator Pop(RectTransform rt)
        {
            var img = rt.GetComponent<Image>();
            const float dur = 0.22f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                rt.localScale = Vector3.one * (1f + 0.35f * k);
                img.color = new Color(1, 1, 1, 1 - k);
                yield return null;
            }
            rt.localScale = Vector3.one;
            img.color = Color.white;
        }

        IEnumerator Bump(RectTransform rt, float amount)
        {
            const float dur = 0.18f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                rt.localScale = Vector3.one * (1f + (amount - 1f) * Mathf.Sin(t / dur * Mathf.PI));
                yield return null;
            }
            rt.localScale = Vector3.one;
        }

        IEnumerator FloatText(string s, Vector2 at, Color color, float size)
        {
            var t = GameUI.Label(flyLayer, s, TileArt.CinzelBold, size, color, GameUI.V(0.5f, 0.5f), at, GameUI.V(260, 50));
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
            var rt = t.rectTransform;
            const float dur = 0.9f;
            for (float k = 0; k < dur; k += Time.deltaTime)
            {
                float e = k / dur;
                rt.anchoredPosition = at + Vector2.up * 70f * (1 - (1 - e) * (1 - e));
                t.color = new Color(color.r, color.g, color.b, e < 0.6f ? 1 : 1 - (e - 0.6f) / 0.4f);
                yield return null;
            }
            Destroy(t.gameObject);
        }

        // ---------------- round flow ----------------
        void RoundWon()
        {
            AudioManager.Play(Sfx.Win, 0f);
            AudioManager.Vibrate();
            busy = true;
            foreach (var v in views) if (v.gameObject.activeSelf) v.Vanish(true);
            ShowCharmPick();
        }

        void RunOver(bool trayFull)
        {
            busy = true;
            AudioManager.Play(Sfx.Lose, 0f);
            string why = trayFull ? "No twins left to clear." : "Board ran out before the target.";
            string body = why + "\nRound " + run.Round + "  ·  Score " + run.TotalScore.ToString("N0") + "  ·  Best " + run.BestPair.ToString("N0");
            GameUI.Current.ShowPanel(trayFull ? "Tray full!" : "Out of tiles", body, -1,
                ("New run", () => { GameUI.Current.HidePanel(); NewRun(); }, true),
                ("Main menu", () => { GameUI.Current.HidePanel(); game.ShowMainMenu(); }, true));
        }

        public void Pause()
        {
            if (!active || pickPanel.gameObject.activeSelf) return;
            GameUI.Current.ShowPanel("Paused", "Round " + run.Round + "  ·  " + run.Score.ToString("N0") + " / " + run.Target.ToString("N0") +
                "\n" + run.Capacity + " slots  ·  " + run.Charms.Count + "/" + RunState.MaxCharms + " charms", -1,
                ("Resume", () => GameUI.Current.HidePanel(), true),
                ("How to play", ShowRules, true),
                ("Abandon run", () => { GameUI.Current.HidePanel(); game.ShowMainMenu(); }, true));
        }

        RectTransform rulesPanel;

        void ShowRules()
        {
            GameUI.Current.HidePanel();
            if (rulesPanel == null)
            {
                var V = new System.Func<float, float, Vector2>(GameUI.V);
                rulesPanel = GameUI.Stretch("Rules", canvas.transform);
                rulesPanel.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.72f);
                var card = GameUI.Rect("Card", rulesPanel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, 10), V(340, 470));
                GameUI.Img(card, "menu_card", Color.white, true, true);
                GameUI.Label(card, "How to play", TileArt.CinzelBold, 22, GameUI.GoldTitle, V(0.5f, 1), V(0, -36), V(300, 32));
                var body = GameUI.Label(card,
                    "Tap a free tile: it flies into the tray.\n" +
                    "Two identical tiles in the tray clear and score.\n" +
                    "Tray full with no twin = run over.\n\n" +
                    "SCORE = CHIPS x MULT\n" +
                    "Chips: 10 + 2 x tile value (Winds 10, Dragons 15)\n" +
                    "Mult: 1 + tiles waiting in the tray\n" +
                    "Chain: pairs cleared back-to-back multiply it x2, x3...\n\n" +
                    "Hoard tiles for a big chain, but don't fill the tray!\n" +
                    "Beat the target to win the round and pick a Charm.",
                    TileArt.InterSemi, 13.5f, GameUI.Ivory, V(0.5f, 1), V(0, -210), V(296, 320));
                body.horizontalOverflow = HorizontalWrapMode.Wrap; body.lineSpacing = 1.12f;
                var ok = GameUI.Rect("Ok", card, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 44), V(180, 48));
                GameUI.Img(ok, "btn_gold", Color.white, true, true);
                GameUI.Label(ok, "GOT IT", TileArt.CinzelBold, 16, GameUI.Ink, V(0.5f, 0.5f), V(0, 1), V(170, 44));
                GameUI.Clickable(ok, () => rulesPanel.gameObject.SetActive(false));
            }
            rulesPanel.gameObject.SetActive(true);
        }

        // ---------------- charm pick ----------------
        void ShowCharmPick()
        {
            var offers = run.Offers();
            pickPanel.gameObject.SetActive(true);
            pickTitle.text = "Round " + run.Round + " cleared!";
            foreach (Transform c in pickCards) Destroy(c.gameObject);
            float x0 = -(offers.Count - 1) * 61f;
            for (int i = 0; i < offers.Count; i++)
            {
                var def = RunState.Def(offers[i]);
                var card = GameUI.Rect("Card", pickCards, GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(x0 + i * 122f, 0), GameUI.V(114, 176));
                GameUI.Img(card, "menu_card", Color.white, true, true);
                GameUI.Label(card, CharmGlyph(def.Id), TileArt.CinzelBold, 34, GameUI.GoldTitle, GameUI.V(0.5f, 1), GameUI.V(0, -40), GameUI.V(100, 44));
                var name = GameUI.Label(card, def.Name, TileArt.CinzelBold, 14, GameUI.Ivory, GameUI.V(0.5f, 1), GameUI.V(0, -84), GameUI.V(104, 36));
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                var desc = GameUI.Label(card, def.Desc, TileArt.InterSemi, 11.5f, GameUI.Muted, GameUI.V(0.5f, 1), GameUI.V(0, -128), GameUI.V(98, 54));
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                var id = def.Id;
                GameUI.Clickable(card, () => TakeCharm(id));
            }
            string note = run.CanTakeCharm ? "Pick one. Charms last for the whole run." : "Charm slots full: picking one replaces your oldest.";
            pickPanel.Find("Note").GetComponent<Text>().text = note;
        }

        void TakeCharm(CharmId id)
        {
            if (run.CanTakeCharm) run.TakeCharm(id);
            else run.ReplaceCharm(0, id);
            AudioManager.Play(Sfx.Earn, 0f);
            NextRound();
        }

        void NextRound()
        {
            pickPanel.gameObject.SetActive(false);
            StartRound(run.Round + 1);
            Toast("Round " + run.Round + ": reach " + run.Target.ToString("N0"), 2.5f);
        }

        static string CharmGlyph(CharmId id)
        {
            switch (id)
            {
                case CharmId.JadeRack: return "+1";
                case CharmId.DragonsEye: return "x3";
                case CharmId.FourWinds: return "+6";
                case CharmId.BambooGrove: return "+40";
                case CharmId.TenThousand: return "x1.5";
                case CharmId.FullMoon: return "+3";
                case CharmId.LuckySevens: return "77";
                case CharmId.Gambler: return "x2";
                case CharmId.Momentum: return ">>";
                case CharmId.CleanSweep: return "x2";
                case CharmId.Pressure: return "x3";
                default: return "+3";
            }
        }

        // ---------------- UI ----------------
        void BuildUI()
        {
            var go = new GameObject("RunUI", typeof(RectTransform));
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9;   // GameUI (10) panels draw above this
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(390, 844);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            safe = GameUI.Stretch("Safe", go.transform);
            var V = new System.Func<float, float, Vector2>(GameUI.V);

            // top bar: menu, round + target, score and progress bar, rules
            var top = GameUI.Rect("TopBar", safe, V(0, 1), V(1, 1), V(0.5f, 1), V(0, -18), V(-32, 84));
            GameUI.Img(top, "hud_panel", Color.white, true, true);
            var menu = GameUI.Rect("Menu", top, V(0, 0.5f), V(0, 0.5f), V(0.5f, 0.5f), V(37, 0), V(46, 46));
            GameUI.Img(menu, "hud_menu"); GameUI.Clickable(menu, Pause);
            var help = GameUI.Rect("Help", top, V(1, 0.5f), V(1, 0.5f), V(0.5f, 0.5f), V(-37, 0), V(46, 46));
            GameUI.Img(help, "btn_round", Color.white, false, true);
            GameUI.Img(GameUI.Rect("Icon", help, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), Vector2.zero, V(20, 20)), "icon_help", GameUI.Gold);
            GameUI.Clickable(help, ShowRules);
            roundText = GameUI.Label(top, "", TileArt.CinzelSemi, 11, GameUI.Gold, V(0.5f, 0.5f), V(0, 25), V(240, 18));
            scoreText = GameUI.Label(top, "0", TileArt.CinzelBold, 26, GameUI.Ivory, V(0.5f, 0.5f), V(0, 2), V(240, 34));
            var track = GameUI.Rect("Track", top, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, -25), V(190, 7));
            GameUI.Img(track, "bar_track", Color.white, true);
            barFill = GameUI.Img(GameUI.Rect("Fill", track, V(0, 0), V(0, 1), V(0, 0.5f), Vector2.zero, V(0, 0)), "bar_fill", Color.white, true);

            // charms
            charmRow = GameUI.Rect("Charms", safe, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, -130), V(370, 44));

            // Balatro-style readout: CHIPS x MULT, then the chain
            var readout = GameUI.Rect("Readout", safe, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 236), V(300, 40));
            var chips = GameUI.Rect("Chips", readout, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(-70, 0), V(110, 38));
            chips.gameObject.AddComponent<Image>().color = ChipsBlue;
            chipsText = GameUI.Label(chips, "0", TileArt.CinzelBold, 20, Color.white, V(0.5f, 0.5f), V(0, 1), V(104, 36));
            GameUI.Label(readout, "x", TileArt.CinzelBold, 22, GameUI.Ivory, V(0.5f, 0.5f), V(0, 1), V(20, 36));
            var mult = GameUI.Rect("Mult", readout, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(70, 0), V(110, 38));
            mult.gameObject.AddComponent<Image>().color = MultRed;
            multText = GameUI.Label(mult, "0", TileArt.CinzelBold, 20, Color.white, V(0.5f, 0.5f), V(0, 1), V(104, 36));
            chainText = GameUI.Label(safe, "", TileArt.CinzelBold, 14, GameUI.GoldTitle, V(0.5f, 0), V(0, 272), V(200, 22));

            // tray
            trayPanel = GameUI.Rect("Tray", safe, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 150), V(370, 104));
            GameUI.Img(trayPanel, "hud_panel", Color.white, true);
            slotRow = GameUI.Rect("Slots", trayPanel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), Vector2.zero, V(350, 90));
            trayHint = GameUI.Label(safe, "", TileArt.InterSemi, 11, GameUI.Muted, V(0.5f, 0), V(0, 84), V(360, 18));

            // fly layer + toast on top
            flyLayer = GameUI.Stretch("Fly", safe);
            toast = GameUI.Rect("Toast", safe, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, -180), V(300, 32));
            GameUI.Img(toast, "btn_dark", new Color(1, 1, 1, 0.95f), true);
            toastText = GameUI.Label(toast, "", TileArt.InterSemi, 12, GameUI.Ivory, V(0.5f, 0.5f), Vector2.zero, V(360, 30));
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false; toastGroup.alpha = 0;

            // charm pick overlay
            pickPanel = GameUI.Stretch("Pick", go.transform);
            var dim = pickPanel.gameObject.AddComponent<Image>(); dim.color = new Color(0, 0, 0, 0.72f);
            pickTitle = GameUI.Label(pickPanel, "", TileArt.CinzelBold, 26, GameUI.GoldTitle, V(0.5f, 0.5f), V(0, 190), V(380, 40));
            GameUI.Label(pickPanel, "Choose a Charm", TileArt.CinzelSemi, 15, GameUI.Ivory, V(0.5f, 0.5f), V(0, 150), V(380, 24));
            pickCards = GameUI.Rect("Cards", pickPanel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, 20), V(380, 180));
            var note = GameUI.Label(pickPanel, "", TileArt.InterSemi, 11.5f, GameUI.Muted, V(0.5f, 0.5f), V(0, -96), V(360, 20));
            note.name = "Note";
            var skip = GameUI.Rect("Skip", pickPanel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, -150), V(160, 44));
            GameUI.Img(skip, "btn_dark", Color.white, true, true);
            GameUI.Label(skip, "SKIP", TileArt.CinzelSemi, 14, GameUI.GoldLight, V(0.5f, 0.5f), V(0, 1), V(150, 40));
            GameUI.Clickable(skip, NextRound);
            pickPanel.gameObject.SetActive(false);
            ApplySafeArea();
        }

        void ApplySafeArea()
        {
            lastSafe = Screen.safeArea; lastSafeW = Screen.width; lastSafeH = Screen.height;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Rect sa = Screen.safeArea;
            // In the Editor, Screen.safeArea can disagree with the Game view size: ignore one that doesn't fit the screen.
            if (sa.xMax > Screen.width + 1 || sa.yMax > Screen.height + 1 || sa.width <= 0 || sa.height <= 0) sa = new Rect(0, 0, Screen.width, Screen.height);
            safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
        }

        void BuildSlots()
        {
            foreach (Transform c in slotRow) Destroy(c.gameObject);
            slotFrames.Clear(); slotTiles.Clear();
            int n = run.Capacity;
            const float gap = 6f;
            float w = Mathf.Min(58f, (350f - (n - 1) * gap) / n), h = w * 70f / 54f;
            float x0 = -((n - 1) * (w + gap)) / 2f;
            for (int i = 0; i < n; i++)
            {
                var f = GameUI.Rect("Slot" + i, slotRow, GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(x0 + i * (w + gap), 0), GameUI.V(w, h));
                var bg = f.gameObject.AddComponent<Image>(); bg.color = SlotIdle; bg.raycastTarget = false;
                var tile = GameUI.Rect("Tile", f, GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), Vector2.zero, GameUI.V(w * 0.96f, h * 0.96f));
                var img = tile.gameObject.AddComponent<Image>(); img.preserveAspect = true; img.raycastTarget = false; img.enabled = false;
                slotFrames.Add(f); slotTiles.Add(img);
            }
            DrawTray();
        }

        void DrawTray()
        {
            int n = slotFrames.Count;
            bool danger = shown.Count >= n - 1;
            for (int i = 0; i < n; i++)
            {
                slotFrames[i].GetComponent<Image>().color = danger && i >= shown.Count ? SlotDanger : SlotIdle;
                var img = slotTiles[i];
                img.rectTransform.localScale = Vector3.one;
                img.color = Color.white;
                img.enabled = i < shown.Count;
                if (img.enabled) img.sprite = TileArt.Face(shown[i]);
            }
            int free = n - shown.Count;
            trayHint.text = free <= 1 ? "Last slot! Only pick a tile whose twin is in the tray." : free + " free slots  ·  twins clear and score";
            trayHint.color = free <= 1 ? GameUI.Hex("#ff8a75") : GameUI.Muted;
        }

        void BuildCharms()
        {
            foreach (Transform c in charmRow) Destroy(c.gameObject);
            int n = run.Charms.Count;
            if (n == 0)
            {
                GameUI.Label(charmRow, "No charms yet: win a round to pick one", TileArt.InterSemi, 11, GameUI.Muted, GameUI.V(0.5f, 0.5f), Vector2.zero, GameUI.V(360, 20));
                return;
            }
            const float w = 70f, gap = 4f;
            float x0 = -((n - 1) * (w + gap)) / 2f;
            for (int i = 0; i < n; i++)
            {
                var def = RunState.Def(run.Charms[i]);
                var c = GameUI.Rect("Charm", charmRow, GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(x0 + i * (w + gap), 0), GameUI.V(w, 42));
                GameUI.Img(c, "btn_dark", Color.white, true, true);
                var t = GameUI.Label(c, def.Name, TileArt.CinzelSemi, 10, GameUI.GoldLight, GameUI.V(0.5f, 0.5f), GameUI.V(0, 0), GameUI.V(64, 38));
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                string msg = def.Name + ": " + def.Desc;
                GameUI.Clickable(c, () => Toast(msg, 2.5f));
            }
        }

        void UpdateHud()
        {
            roundText.text = "ROUND " + run.Round + "   ·   TARGET " + run.Target.ToString("N0");
            scoreText.text = run.Score.ToString("N0");
            float k = Mathf.Clamp01(run.Score / (float)Mathf.Max(1, run.Target));
            barFill.rectTransform.sizeDelta = new Vector2(190f * k, 0);
            barFill.enabled = k > 0;
        }

        void SetReadout(int chips, float mult, int chain)
        {
            chipsText.text = chips.ToString();
            multText.text = mult % 1f == 0 ? mult.ToString("0") : mult.ToString("0.#");
            chainText.text = chain >= 2 ? "CHAIN x" + chain : "";
        }

        void Toast(string msg, float seconds = 2.2f)
        {
            toastText.text = msg;
            toast.sizeDelta = new Vector2(Mathf.Min(370, toastText.preferredWidth + 36), 32);
            toastUntil = Time.unscaledTime + seconds;
        }
    }
}
