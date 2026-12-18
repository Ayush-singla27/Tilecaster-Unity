using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mahjong
{
    /// <summary>
    /// Rogue Run (experiment): tap a free tile and it flies into the tray. When it completes a meld with tiles already
    /// there (Pair, Chow, Gale, Dragon Court) the meld clears and scores Chips x Mult. Full tray = run over. Four Winds x
    /// three hands, the third a Guardian. Zhong, the Red Dragon, hosts. Rules live in RunState.
    /// Has its own board root and canvas; reuses Board/TileView/TileArt and GameUI's panel + widget helpers.
    /// </summary>
    public class RunController : MonoBehaviour
    {
        const float StepX = TileArt.FaceWorldW / 2f, StepY = TileArt.FaceWorldH / 2f;
        const int ZhongKind = 31;   // Red Dragon
        static readonly Color Blocked = new Color(0.80f, 0.78f, 0.74f);
        static readonly Color MeldHint = new Color(1f, 0.84f, 0.42f, 0.6f);
        static readonly Color ChipsBlue = GameUI.Hex("#2f7fd8"), MultRed = GameUI.Hex("#d8453a"), GuardianRed = GameUI.Hex("#7a1f1a");
        static readonly Color SlotIdle = new Color(1f, 1f, 1f, 0.07f), SlotDanger = new Color(1f, 0.3f, 0.25f, 0.28f);
        static readonly Color[] MeldColors = { GameUI.Hex("#fbf3df"), GameUI.Hex("#8fc8ff"), GameUI.Hex("#7fe3d0"), GameUI.Hex("#ff8a6b") };

        static RunController instance;
        public static RunController Instance => instance;
        public RunState Run => run;
        public bool Busy => busy || dealing;

        GameController game;
        Camera cam;
        Vector3 camBase;
        Transform boardRoot;
        readonly List<TileView> views = new List<TileView>();
        Vector3[] boardPos;
        Vector2 contentMin, contentMax;
        int lastW, lastH;

        RunState run;
        bool active, busy, dealing;
        readonly List<int> shown = new List<int>();   // tray as currently drawn (catches up with run.Tray after animations)
        float shownScore;
        readonly HashSet<Meld> meldsSeen = new HashSet<Meld>();
        bool warnedLastSlot;

        // UI
        Canvas canvas;
        RectTransform safe, flyLayer, trayPanel, slotRow, charmRow, pickPanel, pickCards, toast, guardianPill, host, hostBubble, rulesPanel;
        Text roundText, scoreText, chipsText, multText, comboText, toastText, trayHint, pickTitle, pickNote, guardianText, hostText, rulesBody;
        Image barFill, hostAvatar;
        CanvasGroup toastGroup, hostGroup;
        float toastUntil, hostUntil, lastSay = -10f;
        Rect lastSafe;
        int lastSafeW, lastSafeH;
        readonly List<RectTransform> slotFrames = new List<RectTransform>();
        readonly List<Image> slotTiles = new List<Image>();
        readonly Dictionary<string, RectTransform> charmViews = new Dictionary<string, RectTransform>();

        // ---------------- Zhong's lines ----------------
        static readonly string[] LinesRunStart =
        {
            "Name's Zhong. The red one. Let's make some noise.",
            "Five slots, four winds, one dragon. Me. I'm the dragon.",
            "Welcome back. Try not to fill the tray this time.",
        };
        static readonly string[] LinesHandStart = { "Fresh board. Smells like opportunity.", "Same rules. Bigger numbers.", "Deep breath. Tiles don't bite. Mostly." };
        static readonly string[] LinesLastSlot = { "One slot left. I can't watch.", "Bold. Very bold. Possibly stupid.", "Living on the edge, I see.", "Careful now..." };
        static readonly string[] LinesChain = { "Keep it rolling!", "Chain! Chain! Chain!", "Oh, you're cooking now.", "Don't stop!" };
        static readonly string[] LinesChow = { "A Chow! Now you're speaking mahjong.", "Three in a row. Beautiful.", "Runs score big. Remember that." };
        static readonly string[] LinesGale = { "Three winds! I felt that one.", "A Gale! Hold onto your tiles." };
        static readonly string[] LinesCourt = { "DRAGONS! My family! I'm weeping.", "The Dragon Court assembles. Bow." };
        static readonly string[] LinesPure = { "Pure! One suit. Chef's kiss.", "So clean. So pure. So many points." };
        static readonly string[] LinesBig = { "THAT'S the stuff.", "The numbers! Look at the numbers!", "Somebody frame that." };
        static readonly string[] LinesWon = { "Too easy. The next one bites.", "Hand won. Grab a charm, quick.", "Not bad. For a human." };
        static readonly string[] LinesLostTray = { "The tray giveth, the tray taketh.", "Ouch. Too greedy. I respect it.", "We'll get 'em next run." };
        static readonly string[] LinesLostBoard = { "Out of tiles. Close, though!", "Needed a bigger meld or two." };
        static readonly string[] LinesPick = { "Ooh, good choice.", "I'd have picked that too.", "That one has potential." };
        static readonly string[] LinesScroll = { "Studying, are we? Nerd. Love it.", "Knowledge is power. Power is points." };
        static readonly string[] LinesRunWon = { "You beat the Jade Emperor! I'm... actually impressed." };

        static string Any(string[] lines) => lines[Random.Range(0, lines.Length)];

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
            if (rulesPanel != null) rulesPanel.gameObject.SetActive(false);
            run = new RunState(System.Environment.TickCount);
            meldsSeen.Clear();
            StartRound(1);
            Say(Any(LinesRunStart), 4f, true);
            if (PlayerPrefs.GetInt("run_rules_seen2", 0) == 0) { PlayerPrefs.SetInt("run_rules_seen2", 1); PlayerPrefs.Save(); ShowRules(); }
        }

        void StartRound(int round)
        {
            StopAllCoroutines();
            foreach (Transform c in flyLayer) Destroy(c.gameObject);   // callouts / flyers whose coroutines were just stopped
            cam.transform.position = camBase;
            busy = false;
            warnedLastSlot = false;
            run.StartRound(round);
            shown.Clear();
            shownScore = 0;
            BuildSlots();
            BuildCharms();
            BuildBoard();
            UpdateHud();
            SetReadout(0, 0);
            comboText.text = "";
            FitCamera();
            RefreshLooks();
            StartCoroutine(DealIn());
            var g = RunState.Def(run.Guardian);
            guardianPill.gameObject.SetActive(g != null);
            if (g != null) guardianText.text = g.Name.ToUpperInvariant() + ":  " + g.Rule;
            StartCoroutine(Callout(run.RoundTitle.ToUpperInvariant(), GameUI.V(0, 40), GameUI.GoldTitle, 26, 1.4f, true));
            if (g != null) { Say(g.Taunt == "..." ? "Stone Face doesn't talk. Chains don't count here." : g.Name + ": \"" + g.Taunt + "\"", 4f, true); AudioManager.Play(Sfx.Arm, 0f); }
            else if (round > 1) Say(Any(LinesHandStart) + " Target " + run.Target.ToString("N0") + ".", 3f, true);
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

        /// <summary>Blocked tiles are greyed; free tiles that would complete a meld with the tray glow gold.</summary>
        void RefreshLooks()
        {
            var b = run.Board;
            for (int i = 0; i < b.Count; i++)
            {
                if (!b.Present[i]) continue;
                bool free = b.IsPickable(i);
                Color? glow = free && CompletesMeld(b.Kinds[i]) ? MeldHint : (Color?)null;
                views[i].SetLook(free ? Color.white : Blocked, glow, null, -1, false);
            }
        }

        bool CompletesMeld(int kind)
        {
            var tray = run.Tray;
            if (tray.Contains(kind)) return true;
            if (kind < 27)
            {
                int start = kind / 9 * 9, r = kind % 9;
                bool Has(int rr) => rr >= 0 && rr <= 8 && tray.Contains(start + rr);
                return (Has(r - 2) && Has(r - 1)) || (Has(r - 1) && Has(r + 1)) || (Has(r + 1) && Has(r + 2));
            }
            if (kind < 31)
            {
                var winds = new HashSet<int>();
                foreach (int t in tray) if (t >= 27 && t < 31 && t != kind) winds.Add(t);
                return winds.Count >= 2;
            }
            int others = 0;
            for (int d = 31; d <= 33; d++) if (d != kind && tray.Contains(d)) others++;
            return others == 2;
        }

        void FitCamera()
        {
            lastW = Screen.width; lastH = Screen.height;
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float w = contentMax.x - contentMin.x, h = contentMax.y - contentMin.y;
            // board lives between the top HUD + guardian + charms (~185 of 844) and the readout + tray (~290 of 844)
            const float usableH = 0.44f, usableW = 0.92f, centerY = 0.565f;
            float size = Mathf.Max(h / usableH / 2f, w / usableW / 2f / aspect);
            cam.orthographicSize = size;
            float cx = (contentMin.x + contentMax.x) / 2f, cy = (contentMin.y + contentMax.y) / 2f;
            camBase = new Vector3(cx, cy - (centerY - 0.5f) * 2f * size, -10);
            cam.transform.position = camBase;
            game.FitBackground();
        }

        // ---------------- input + per-frame ----------------
        void Update()
        {
            if (canvas != null && (Screen.safeArea != lastSafe || Screen.width != lastSafeW || Screen.height != lastSafeH)) ApplySafeArea();
            if (toastGroup != null) toastGroup.alpha = Mathf.Clamp01((toastUntil - Time.unscaledTime) / 0.3f);
            if (hostGroup != null)
            {
                hostGroup.alpha = Mathf.Clamp01((hostUntil - Time.unscaledTime) / 0.35f);
                if (hostGroup.alpha > 0) hostAvatar.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.unscaledTime * 9f) * 6f);
            }
            if (!active) return;
            TickScore();
            PulseDanger();
            if (Screen.width != lastW || Screen.height != lastH) FitCamera();
            if (busy || dealing || pickPanel.gameObject.activeSelf || (rulesPanel != null && rulesPanel.gameObject.activeSelf) || (GameUI.Current != null && GameUI.Current.PanelOpen)) return;
            if (Input.GetMouseButtonDown(0) && !PointerOverUI())
                TapTile(HitTest(cam.ScreenToWorldPoint(Input.mousePosition)));
        }

        void TickScore()
        {
            if (run == null) return;
            float target = run.Score;
            if (shownScore < target) shownScore = Mathf.Min(target, shownScore + Mathf.Max(30f, (target - shownScore) * 6f) * Time.deltaTime);
            else shownScore = target;
            scoreText.text = ((long)shownScore).ToString("N0");
            float k = Mathf.Clamp01(shownScore / Mathf.Max(1, run.Target));
            barFill.rectTransform.sizeDelta = new Vector2(190f * k, 0);
            barFill.enabled = k > 0;
        }

        void PulseDanger()
        {
            int n = slotFrames.Count;
            if (shown.Count < n - 1) return;
            float a = 0.18f + 0.16f * Mathf.Sin(Time.time * 7f);
            for (int i = shown.Count; i < n; i++) slotFrames[i].GetComponent<Image>().color = new Color(SlotDanger.r, SlotDanger.g, SlotDanger.b, a);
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
            Vector3 world = boardRoot.TransformPoint(boardPos[tile]);
            Vector2 from = ToFly(cam.WorldToScreenPoint(world));
            float pxPerUnit = Screen.height / (2f * cam.orthographicSize);
            Vector2 fromSize = new Vector2(TileArt.FaceWorldW, TileArt.FaceWorldH) * pxPerUnit / canvas.scaleFactor;
            views[tile].gameObject.SetActive(false);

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
                RefreshLooks();
                StartCoroutine(Bump(slotTiles[shown.Count - 1].rectTransform, 1.12f));
                if (r.TrayFull || r.BoardOut) { yield return new WaitForSeconds(0.4f); RunOver(r.TrayFull); yield break; }
                if (shown.Count == slotFrames.Count - 1 && !warnedLastSlot) { warnedLastSlot = true; Say(Any(LinesLastSlot), 2.5f, true); }
                busy = false;
                yield break;
            }

            // a meld: the consumed tiles pop with the new one, then the score lands (Balatro-style chips, then mult)
            AudioManager.PlayPitch(Sfx.Match, 1f + 0.07f * Mathf.Min(r.Chain - 1, 7) + (r.Meld == Meld.Pair ? 0 : 0.1f));
            if (r.Meld != Meld.Pair) AudioManager.Play(Sfx.Earn, 0.05f);
            string name = (r.Pure ? "PURE " : "") + RunState.MeldNames[(int)r.Meld].ToUpperInvariant() + "!";
            StartCoroutine(Callout(name, MeldCalloutPos(), r.Pure ? GameUI.GoldTitle : MeldColors[(int)r.Meld], r.Meld == Meld.Pair && !r.Pure ? 30 : 40, 0.9f, false));
            comboText.text = MeldLine(r);
            foreach (string trig in r.Triggers) if (charmViews.TryGetValue(trig, out var cv)) StartCoroutine(Bump(cv, 1.25f));
            var pops = new List<Coroutine>();
            foreach (int s in r.Consumed) pops.Add(StartCoroutine(Pop(slotTiles[s].rectTransform)));
            yield return CountReadout(r.Chips, r.Mult);
            foreach (var p in pops) yield return p;
            for (int i = r.Consumed.Count - 1; i >= 0; i--) shown.RemoveAt(r.Consumed[i]);
            DrawTray();
            RefreshLooks();
            bool big = r.Gained >= run.Target * 0.3f;
            StartCoroutine(FloatText("+" + r.Gained.ToString("N0"), to + Vector2.up * 40f, big ? GameUI.GoldTitle : GameUI.Ivory, big ? 36 : 26));
            if (big || r.Meld == Meld.Court) StartCoroutine(Shake(big ? 0.35f : 0.2f));
            UpdateHud();
            ReactTo(r, big);
            if (r.RoundWon) { yield return new WaitForSeconds(0.6f); if (r.RunWon) RunWon(); else RoundWon(); yield break; }
            if (r.BoardOut) { yield return new WaitForSeconds(0.4f); RunOver(false); yield break; }
            busy = false;
        }

        static string MeldLine(PickResult r)
        {
            var parts = new List<string>();
            parts.Add((r.Pure ? "PURE " : "") + RunState.MeldNames[(int)r.Meld].ToUpperInvariant());
            if (r.Chain >= 2) parts.Add("CHAIN x" + r.Chain);
            foreach (var t in r.Triggers) parts.Add(t);
            return string.Join("  ·  ", parts.ToArray());
        }

        void ReactTo(PickResult r, bool big)
        {
            bool first = meldsSeen.Add(r.Meld);
            if (r.Meld == Meld.Court) Say(Any(LinesCourt), 3f, true);
            else if (r.Meld == Meld.Gale) Say(Any(LinesGale), 2.6f, true);
            else if (r.Meld == Meld.Chow && (first || Random.value < 0.35f)) Say(Any(LinesChow), 2.6f, first);
            else if (r.Pure && Random.value < 0.6f) Say(Any(LinesPure), 2.4f);
            else if (big) Say(Any(LinesBig), 2.2f);
            else if (r.Chain >= 3 && Random.value < 0.5f) Say(Any(LinesChain), 2f);
        }

        Vector2 MeldCalloutPos()
        {
            Vector2 p = ToFly(RectTransformUtility.WorldToScreenPoint(null, trayPanel.position));
            return p + Vector2.up * 150f;
        }

        IEnumerator CountReadout(int chips, float mult)
        {
            const float dur = 0.28f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                SetReadout(Mathf.RoundToInt(chips * Mathf.Clamp01(k * 2f)), mult * Mathf.Clamp01(k * 2f - 1f));
                yield return null;
            }
            SetReadout(chips, mult);
        }

        Vector2 ToFly(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(flyLayer, screen, null, out Vector2 local);
            return local;
        }

        IEnumerator Pop(RectTransform rt)
        {
            var img = rt.GetComponent<Image>();
            const float dur = 0.24f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                rt.localScale = Vector3.one * (1f + 0.4f * k);
                img.color = new Color(1, 1, 1, 1 - k);
                yield return null;
            }
            rt.localScale = Vector3.one;
            img.color = Color.white;
        }

        IEnumerator Bump(RectTransform rt, float amount)
        {
            if (rt == null) yield break;
            const float dur = 0.2f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                rt.localScale = Vector3.one * (1f + (amount - 1f) * Mathf.Sin(t / dur * Mathf.PI));
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
        }

        IEnumerator Shake(float dur)
        {
            float amp = cam.orthographicSize * 0.025f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = 1 - t / dur;
                cam.transform.position = camBase + (Vector3)(Random.insideUnitCircle * amp * k);
                yield return null;
            }
            cam.transform.position = camBase;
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

        /// <summary>Big punchy text: pops in, holds, fades. centerAnchored = relative to the screen centre.</summary>
        IEnumerator Callout(string s, Vector2 at, Color color, float size, float hold, bool centerAnchored)
        {
            var t = GameUI.Label(flyLayer, s, TileArt.CinzelBold, size, color, GameUI.V(0.5f, 0.5f), at, GameUI.V(380, 60));
            var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.75f); o.effectDistance = new Vector2(2, -2);
            var rt = t.rectTransform;
            float total = hold + 0.4f;
            for (float k = 0; k < total; k += Time.deltaTime)
            {
                float pop = k < 0.12f ? Mathf.Lerp(0.5f, 1.15f, k / 0.12f) : k < 0.22f ? Mathf.Lerp(1.15f, 1f, (k - 0.12f) / 0.1f) : 1f;
                rt.localScale = Vector3.one * pop;
                float a = k < hold ? 1 : 1 - (k - hold) / 0.4f;
                t.color = new Color(color.r, color.g, color.b, a);
                if (!centerAnchored) rt.anchoredPosition = at + Vector2.up * 12f * k;
                yield return null;
            }
            Destroy(t.gameObject);
        }

        // ---------------- Zhong ----------------
        void Say(string line, float seconds = 2.6f, bool force = false)
        {
            if (!force && Time.unscaledTime - lastSay < 3.5f) return;
            lastSay = Time.unscaledTime;
            hostText.text = line;
            float w = Mathf.Min(270f, hostText.preferredWidth + 4);
            hostText.rectTransform.sizeDelta = new Vector2(w, 0);
            float h = Mathf.Max(34f, LayoutUtility.GetPreferredHeight(hostText.rectTransform) + 16f);
            hostBubble.sizeDelta = new Vector2(w + 26, h);
            hostUntil = Time.unscaledTime + seconds;
            StartCoroutine(Bump(host, 1.15f));
        }

        // ---------------- round flow ----------------
        void RoundWon()
        {
            AudioManager.Play(Sfx.Win, 0f);
            AudioManager.Vibrate();
            busy = true;
            foreach (var v in views) if (v.gameObject.activeSelf) v.Vanish(true);
            Say(Any(LinesWon), 3f, true);
            ShowRewards();
        }

        void RunOver(bool trayFull)
        {
            busy = true;
            AudioManager.Play(Sfx.Lose, 0f);
            Say(Any(trayFull ? LinesLostTray : LinesLostBoard), 5f, true);
            string why = trayFull ? "No meld for the last tile." : "Board ran out before the target.";
            string body = why + "\n" + run.RoundTitle + "  ·  Score " + run.TotalScore.ToString("N0");
            GameUI.Current.ShowPanel(trayFull ? "Tray full!" : "Out of tiles", body, -1,
                ("New run", () => { GameUI.Current.HidePanel(); NewRun(); }, true),
                ("Main menu", () => { GameUI.Current.HidePanel(); game.ShowMainMenu(); }, true));
        }

        void RunWon()
        {
            busy = true;
            AudioManager.Play(Sfx.Win, 0f);
            AudioManager.Vibrate();
            StartCoroutine(Shake(0.5f));
            Say(Any(LinesRunWon), 6f, true);
            string body = "All four Winds cleared!\nScore " + run.TotalScore.ToString("N0") + "  ·  Best: " + run.BestMeldName + " " + run.BestMeld.ToString("N0");
            GameUI.Current.ShowPanel("Run complete!", body, 3,
                ("New run", () => { GameUI.Current.HidePanel(); NewRun(); }, true),
                ("Main menu", () => { GameUI.Current.HidePanel(); game.ShowMainMenu(); }, true));
        }

        public void Pause()
        {
            if (!active || pickPanel.gameObject.activeSelf) return;
            GameUI.Current.ShowPanel("Paused", run.RoundTitle + "\n" + run.Score.ToString("N0") + " / " + run.Target.ToString("N0") + "  ·  " + run.Capacity + " slots", -1,
                ("Resume", () => GameUI.Current.HidePanel(), true),
                ("How to play", ShowRules, true),
                ("Abandon run", () => { GameUI.Current.HidePanel(); game.ShowMainMenu(); }, true));
        }

        void ShowRules()
        {
            GameUI.Current.HidePanel();
            if (rulesPanel == null)
            {
                var V = new System.Func<float, float, Vector2>(GameUI.V);
                rulesPanel = GameUI.Stretch("Rules", canvas.transform);
                rulesPanel.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.75f);
                var card = GameUI.Rect("Card", rulesPanel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, 10), V(350, 600));
                GameUI.Img(card, "menu_card", Color.white, true, true);
                GameUI.Label(card, "How to play", TileArt.CinzelBold, 22, GameUI.GoldTitle, V(0.5f, 1), V(0, -34), V(300, 32));
                rulesBody = GameUI.Label(card, "", TileArt.InterSemi, 12.5f, GameUI.Ivory, V(0.5f, 1), V(0, -290), V(310, 470));
                rulesBody.horizontalOverflow = HorizontalWrapMode.Wrap; rulesBody.lineSpacing = 1.1f;
                rulesBody.alignment = TextAnchor.UpperCenter;
                rulesBody.supportRichText = true;
                var ok = GameUI.Rect("Ok", card, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 40), V(180, 46));
                GameUI.Img(ok, "btn_gold", Color.white, true, true);
                GameUI.Label(ok, "GOT IT", TileArt.CinzelBold, 16, GameUI.Ink, V(0.5f, 0.5f), V(0, 1), V(170, 44));
                GameUI.Clickable(ok, () => rulesPanel.gameObject.SetActive(false));
            }
            var sb = new System.Text.StringBuilder();
            sb.Append("Tap a free tile: it flies into the tray.\nIf it completes a <b>meld</b> with tiles in the tray, the meld clears and scores.\nTray full with no meld = run over.\n\n");
            sb.Append("<color=#f5d06b><b>MELDS</b></color>   (Chips x Mult)\n");
            for (int m = 0; m < 4; m++)
            {
                var meld = (Meld)m;
                sb.Append("<b>" + RunState.MeldNames[m] + "</b> lv" + run.MeldLevel[m] + ":  " + run.MeldBaseChips(meld) + " x " + run.MeldBaseMult(meld) + "\n");
                sb.Append("<color=#d9cba6>" + RunState.MeldDescs[m] + "</color>\n");
            }
            sb.Append("\n<color=#f5d06b><b>BONUSES</b></color>\n");
            sb.Append("+ tile values to Chips (Winds 10, Dragons 15)\n+1 Mult per tile left waiting in the tray\n");
            sb.Append("<b>Pure</b>: meld + other waiting tiles all one suit = x2 Mult\n<b>Chain</b>: melds back-to-back = x2, x3...\n\n");
            sb.Append("Gold glow = that tile completes a meld.\nBeat the target, pick a reward. Each Wind's third hand is a <b>Guardian</b> with a nasty rule. Beat North to win.");
            rulesBody.text = sb.ToString();
            rulesPanel.gameObject.SetActive(true);
        }

        // ---------------- rewards ----------------
        void ShowRewards()
        {
            var offers = run.Offers();
            pickPanel.gameObject.SetActive(true);
            pickTitle.text = run.RoundTitle + " won!";
            foreach (Transform c in pickCards) Destroy(c.gameObject);
            float x0 = -(offers.Count - 1) * 61f;
            for (int i = 0; i < offers.Count; i++)
            {
                var o = offers[i];
                string glyph, name, desc, flavor;
                if (o.IsScroll)
                {
                    int m = (int)o.Meld, lv = run.MeldLevel[m] + 1;
                    glyph = "LV" + lv;
                    name = "Scroll of " + RunState.MeldNames[m];
                    desc = RunState.MeldNames[m] + " becomes " + RunState.MeldChipsAt(o.Meld, lv) + " x " + RunState.MeldMultAt(o.Meld, lv);
                    flavor = "Permanent for this run.";
                }
                else
                {
                    var def = RunState.Def(o.Charm);
                    glyph = def.Glyph; name = def.Name; desc = def.Desc; flavor = def.Flavor;
                }
                var card = GameUI.Rect("Card", pickCards, GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(x0 + i * 122f, 0), GameUI.V(116, 214));
                GameUI.Img(card, "menu_card", o.IsScroll ? new Color(0.75f, 0.9f, 1f) : Color.white, true, true);
                if (o.IsScroll) GameUI.Label(card, "SCROLL", TileArt.InterBold, 9, GameUI.Hex("#8fc8ff"), GameUI.V(0.5f, 1), GameUI.V(0, -16), GameUI.V(100, 14));
                else GameUI.Label(card, "CHARM", TileArt.InterBold, 9, GameUI.Gold, GameUI.V(0.5f, 1), GameUI.V(0, -16), GameUI.V(100, 14));
                GameUI.Label(card, glyph, TileArt.CinzelBold, 30, o.IsScroll ? GameUI.Hex("#8fc8ff") : GameUI.GoldTitle, GameUI.V(0.5f, 1), GameUI.V(0, -46), GameUI.V(104, 40));
                var nt = GameUI.Label(card, name, TileArt.CinzelBold, 13, GameUI.Ivory, GameUI.V(0.5f, 1), GameUI.V(0, -86), GameUI.V(104, 36));
                nt.horizontalOverflow = HorizontalWrapMode.Wrap;
                var dt = GameUI.Label(card, desc, TileArt.InterSemi, 11f, GameUI.Ivory, GameUI.V(0.5f, 1), GameUI.V(0, -128), GameUI.V(100, 44));
                dt.horizontalOverflow = HorizontalWrapMode.Wrap;
                var ft = GameUI.Label(card, flavor, TileArt.InterSemi, 10f, GameUI.Muted, GameUI.V(0.5f, 1), GameUI.V(0, -176), GameUI.V(100, 44));
                ft.horizontalOverflow = HorizontalWrapMode.Wrap; ft.fontStyle = FontStyle.Italic;
                var reward = o;
                GameUI.Clickable(card, () => TakeReward(reward));
            }
            pickNote.text = run.CanTakeCharm ? "Charms last the whole run (max " + RunState.MaxCharms + ")." : "Charm slots full: a new charm replaces your oldest.";
        }

        void TakeReward(Reward r)
        {
            run.Take(r);
            AudioManager.Play(Sfx.Earn, 0f);
            NextRound();
            Say(Any(r.IsScroll ? LinesScroll : LinesPick), 2.5f, true);
        }

        void NextRound()
        {
            pickPanel.gameObject.SetActive(false);
            StartRound(run.Round + 1);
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
            roundText = GameUI.Label(top, "", TileArt.CinzelSemi, 10.5f, GameUI.Gold, V(0.5f, 0.5f), V(0, 25), V(240, 18));
            scoreText = GameUI.Label(top, "0", TileArt.CinzelBold, 26, GameUI.Ivory, V(0.5f, 0.5f), V(0, 2), V(240, 34));
            var track = GameUI.Rect("Track", top, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, -25), V(190, 7));
            GameUI.Img(track, "bar_track", Color.white, true);
            barFill = GameUI.Img(GameUI.Rect("Fill", track, V(0, 0), V(0, 1), V(0, 0.5f), Vector2.zero, V(0, 0)), "bar_fill", Color.white, true);

            // guardian rule pill + charms
            guardianPill = GameUI.Rect("Guardian", safe, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, -116), V(356, 24));
            guardianPill.gameObject.AddComponent<Image>().color = GuardianRed;
            guardianText = GameUI.Label(guardianPill, "", TileArt.InterBold, 11, GameUI.Hex("#ffd9cf"), V(0.5f, 0.5f), Vector2.zero, V(350, 22));
            charmRow = GameUI.Rect("Charms", safe, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, -152), V(370, 44));

            // Balatro-style readout: CHIPS x MULT, with the meld line above
            var readout = GameUI.Rect("Readout", safe, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 236), V(300, 40));
            var chips = GameUI.Rect("Chips", readout, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(-70, 0), V(110, 38));
            chips.gameObject.AddComponent<Image>().color = ChipsBlue;
            chipsText = GameUI.Label(chips, "0", TileArt.CinzelBold, 20, Color.white, V(0.5f, 0.5f), V(0, 1), V(104, 36));
            GameUI.Label(readout, "x", TileArt.CinzelBold, 22, GameUI.Ivory, V(0.5f, 0.5f), V(0, 1), V(20, 36));
            var mult = GameUI.Rect("Mult", readout, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(70, 0), V(110, 38));
            mult.gameObject.AddComponent<Image>().color = MultRed;
            multText = GameUI.Label(mult, "0", TileArt.CinzelBold, 20, Color.white, V(0.5f, 0.5f), V(0, 1), V(104, 36));
            comboText = GameUI.Label(safe, "", TileArt.CinzelBold, 12, GameUI.GoldTitle, V(0.5f, 0), V(0, 272), V(380, 22));

            // tray
            trayPanel = GameUI.Rect("Tray", safe, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 150), V(370, 104));
            GameUI.Img(trayPanel, "hud_panel", Color.white, true);
            slotRow = GameUI.Rect("Slots", trayPanel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), Vector2.zero, V(350, 90));
            trayHint = GameUI.Label(safe, "", TileArt.InterSemi, 11, GameUI.Muted, V(0.5f, 0), V(0, 84), V(360, 18));

            // fly layer, Zhong, toast on top
            flyLayer = GameUI.Stretch("Fly", safe);

            host = GameUI.Rect("Zhong", safe, V(0, 1), V(0, 1), V(0, 1), V(12, -180), V(360, 60));
            hostGroup = host.gameObject.AddComponent<CanvasGroup>();
            hostGroup.blocksRaycasts = false; hostGroup.alpha = 0;
            var av = GameUI.Rect("Avatar", host, V(0, 1), V(0, 1), V(0.5f, 0.5f), V(22, -28), V(40, 52));
            hostAvatar = av.gameObject.AddComponent<Image>();
            hostAvatar.sprite = TileArt.Face(ZhongKind); hostAvatar.preserveAspect = true; hostAvatar.raycastTarget = false;
            hostBubble = GameUI.Rect("Bubble", host, V(0, 1), V(0, 1), V(0, 1), V(50, -6), V(200, 40));
            GameUI.Img(hostBubble, "btn_dark", new Color(1, 1, 1, 0.97f), true);
            hostText = GameUI.Label(hostBubble, "", TileArt.InterSemi, 12.5f, GameUI.Ivory, V(0.5f, 0.5f), V(0, 0), V(260, 0));
            hostText.horizontalOverflow = HorizontalWrapMode.Wrap; hostText.verticalOverflow = VerticalWrapMode.Overflow;
            hostText.alignment = TextAnchor.MiddleLeft;
            hostText.rectTransform.anchorMin = hostText.rectTransform.anchorMax = new Vector2(0, 0.5f);
            hostText.rectTransform.pivot = new Vector2(0, 0.5f);
            hostText.rectTransform.anchoredPosition = new Vector2(13, 0);

            toast = GameUI.Rect("Toast", safe, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 306), V(300, 32));
            GameUI.Img(toast, "btn_dark", new Color(1, 1, 1, 0.95f), true);
            toastText = GameUI.Label(toast, "", TileArt.InterSemi, 12, GameUI.Ivory, V(0.5f, 0.5f), Vector2.zero, V(360, 30));
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false; toastGroup.alpha = 0;

            // reward overlay
            pickPanel = GameUI.Stretch("Pick", go.transform);
            var dim = pickPanel.gameObject.AddComponent<Image>(); dim.color = new Color(0, 0, 0, 0.75f);
            pickTitle = GameUI.Label(pickPanel, "", TileArt.CinzelBold, 22, GameUI.GoldTitle, V(0.5f, 0.5f), V(0, 210), V(380, 40));
            GameUI.Label(pickPanel, "Choose a reward", TileArt.CinzelSemi, 15, GameUI.Ivory, V(0.5f, 0.5f), V(0, 172), V(380, 24));
            pickCards = GameUI.Rect("Cards", pickPanel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, 20), V(380, 220));
            pickNote = GameUI.Label(pickPanel, "", TileArt.InterSemi, 11.5f, GameUI.Muted, V(0.5f, 0.5f), V(0, -112), V(360, 20));
            var skip = GameUI.Rect("Skip", pickPanel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, -160), V(160, 44));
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
            // Tall, narrow screens: scale by width so the 390-wide layout (reward cards, tray) always fits.
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.matchWidthOrHeight = (float)Screen.width / Screen.height < 390f / 844f ? 0f : 0.5f;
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
            for (int i = 0; i < n; i++)
            {
                slotFrames[i].GetComponent<Image>().color = SlotIdle;
                var img = slotTiles[i];
                img.rectTransform.localScale = Vector3.one;
                img.color = Color.white;
                img.enabled = i < shown.Count;
                if (img.enabled) img.sprite = TileArt.Face(shown[i]);
            }
            int free = n - shown.Count;
            trayHint.text = free <= 1 ? "Last slot! Only pick a glowing tile." : free + " free slots  ·  glowing tiles complete a meld";
            trayHint.color = free <= 1 ? GameUI.Hex("#ff8a75") : GameUI.Muted;
        }

        void BuildCharms()
        {
            foreach (Transform c in charmRow) Destroy(c.gameObject);
            charmViews.Clear();
            int n = run.Charms.Count;
            if (n == 0)
            {
                GameUI.Label(charmRow, "No charms yet: win a hand to pick one", TileArt.InterSemi, 11, GameUI.Muted, GameUI.V(0.5f, 0.5f), Vector2.zero, GameUI.V(360, 20));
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
                charmViews[def.Name] = c;
            }
        }

        void UpdateHud()
        {
            roundText.text = run.RoundTitle.ToUpperInvariant() + "  ·  " + run.Target.ToString("N0");
        }

        void SetReadout(int chips, float mult)
        {
            chipsText.text = chips.ToString();
            multText.text = mult % 1f == 0 ? mult.ToString("0") : mult.ToString("0.#");
        }

        void Toast(string msg, float seconds = 2.2f)
        {
            toastText.text = msg;
            toast.sizeDelta = new Vector2(Mathf.Min(370, toastText.preferredWidth + 36), 32);
            toastUntil = Time.unscaledTime + seconds;
        }
    }
}
