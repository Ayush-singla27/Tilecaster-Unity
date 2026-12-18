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
        static readonly Color StepChips = GameUI.Hex("#8fc8ff"), StepMult = GameUI.Hex("#ff8a6b");
        static readonly Color[] RarityColors = { GameUI.Hex("#c9b98a"), GameUI.Hex("#5fd3b8"), GameUI.Hex("#c48bff") };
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
        readonly List<Enh> shownEnh = new List<Enh>();
        readonly List<Image> slotEnh = new List<Image>();
        readonly List<RectTransform> talismanButtons = new List<RectTransform>();
        RectTransform talismanBar;
        int armedTalisman = -1;
        static readonly Color[] EnhTints = { Color.clear, new Color(0.22f, 0.85f, 0.55f, 0.38f), new Color(1f, 0.42f, 0.2f, 0.38f), new Color(1f, 0.82f, 0.25f, 0.45f) };
        static readonly Color TalismanCol = GameUI.Hex("#c48bff");
        static readonly string[] TalismanGlyphs = { "BOOM", "SEEK", "EMBER", "JADE", "GOLD" };
        static readonly string[] TalismanFlavors =
        {
            "Loud. Effective. Slightly illegal.", "Finds what's buried. Even secrets.", "Paint it hot.",
            "Press firmly. Wait for green.", "Shiny. Very shiny.",
        };
        static readonly string[] LinesTalisman = { "Ooh, magic.", "Use it wisely. Or loudly.", "Now we're playing!" };
        static readonly string[] LinesBoom = { "BOOM! Cleaned that right up.", "Subtle as always." };
        float shownScore;
        readonly HashSet<Meld> meldsSeen = new HashSet<Meld>();
        bool warnedLastSlot;

        // UI
        Canvas canvas;
        RectTransform safe, flyLayer, trayPanel, slotRow, jokerRow, readout, pickPanel, shopJokers, shopItems, shopActions, toast, guardianPill, host, hostBubble, rulesPanel;
        Text roundText, scoreText, goldText, chipsText, multText, comboText, toastText, trayHint, pickTitle, shopPayout, shopGold, shopSellText, rerollText, guardianText, hostText, rulesBody;
        Image barFill, hostAvatar;
        CanvasGroup toastGroup, hostGroup;
        float toastUntil, hostUntil, lastSay = -10f;
        Rect lastSafe;
        int lastSafeW, lastSafeH;
        readonly List<RectTransform> slotFrames = new List<RectTransform>();
        readonly List<Image> slotTiles = new List<Image>();
        readonly List<RectTransform> jokerViews = new List<RectTransform>();
        List<(string label, int amount)> lastPayout;
        int shopSelected = -1;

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
        static readonly string[] LinesWon = { "Too easy. The next one bites.", "Hand won. Tea house is open.", "Not bad. For a human." };
        static readonly string[] LinesLostTray = { "The tray giveth, the tray taketh.", "Ouch. Too greedy. I respect it.", "We'll get 'em next run." };
        static readonly string[] LinesLostBoard = { "Out of tiles. Close, though!", "Needed a bigger meld or two." };
        static readonly string[] LinesShop = { "Welcome to my tea house. No refunds.", "Jokers fire left to right. Arrange them wisely.", "Buy something. The tea isn't free either.", "Fresh stock. Mostly fresh." };
        static readonly string[] LinesBuy = { "Pleasure doing business.", "Ooh, good choice.", "That one has potential.", "I'd have picked that too." };
        static readonly string[] LinesScroll = { "Studying, are we? Nerd. Love it.", "Knowledge is power. Power is points." };
        static readonly string[] LinesSell = { "I'll give it a good home.", "Sold! No take-backs." };
        static readonly string[] LinesBroke = { "Gold first, then jokers.", "This is a tea house, not a charity." };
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
            if (PlayerPrefs.GetInt("run_rules_seen4", 0) == 0) { PlayerPrefs.SetInt("run_rules_seen4", 1); PlayerPrefs.Save(); ShowRules(); }
        }

        void StartRound(int round)
        {
            StopAllCoroutines();
            foreach (Transform c in flyLayer) Destroy(c.gameObject);   // callouts / flyers whose coroutines were just stopped
            cam.transform.position = camBase;
            busy = false;
            warnedLastSlot = false;
            run.StartRound(round);
            shown.Clear(); shownEnh.Clear();
            armedTalisman = -1;
            shownScore = 0;
            BuildSlots();
            BuildJokers();
            BuildBoard();
            RefreshTalismans();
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
                Enh e = run.BoardEnh.Length > i ? run.BoardEnh[i] : Enh.None;
                Color? tint = e != Enh.None ? EnhTints[(int)e] : (Color?)null;
                bool seeking = armedTalisman >= 0 && armedTalisman < run.Talismans.Count && run.Talismans[armedTalisman] == Talisman.Seeker;
                views[i].SetLook(free || seeking ? Color.white : Blocked, seeking && !free ? new Color(0.77f, 0.55f, 1f, 0.7f) : glow, tint, -1, false);
            }
        }

        bool CompletesMeld(int kind) => run.CompletesMeld(kind);

        void FitCamera()
        {
            lastW = Screen.width; lastH = Screen.height;
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float w = contentMax.x - contentMin.x, h = contentMax.y - contentMin.y;
            // board lives between the top HUD + guardian + jokers (~185 of 844) and the readout + tray (~290 of 844)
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
            goldText.text = "$" + run.Gold;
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
            bool seeking = armedTalisman >= 0 && armedTalisman < run.Talismans.Count && run.Talismans[armedTalisman] == Talisman.Seeker;
            if (!seeking && !run.Board.IsPickable(i)) { views[i].Shake(); AudioManager.Play(Sfx.Blocked); return; }
            var r = run.Pick(i, seeking ? armedTalisman : -1);
            if (!r.Ok) return;
            if (seeking) { armedTalisman = -1; RefreshTalismans(); AudioManager.Play(Sfx.Seeker, 0f); }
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
                shown.Add(r.Kind); shownEnh.Add(r.Enh);
                DrawTray();
                RefreshLooks();
                if (r.GoldEarned > 0) GoldPop(r.GoldEarned);
                if (r.RhythmSaved) Toast("Steady Rhythm: your Chain survives!", 2f);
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
            var pops = new List<Coroutine>();
            foreach (int s in r.Consumed) pops.Add(StartCoroutine(Pop(slotTiles[s].rectTransform)));
            yield return CountReadout(r.Steps[0].Chips, r.Steps[0].Mult);
            foreach (var p in pops) yield return p;
            for (int i = r.Consumed.Count - 1; i >= 0; i--) { shown.RemoveAt(r.Consumed[i]); shownEnh.RemoveAt(r.Consumed[i]); }
            if (r.CapacityChanged) BuildSlots(); else DrawTray();
            RefreshLooks();
            foreach (int t in r.Enchanted) views[t].Pop();
            if (r.GoldEarned > 0) GoldPop(r.GoldEarned);
            if (r.Notes.Count > 0) Toast(string.Join("  ·  ", r.Notes.ToArray()), 2.6f);
            // then every modifier fires in order (Guardian, Pure, Jokers left to right, Chain, Echo), Balatro-style
            for (int i = 1; i < r.Steps.Count; i++)
            {
                var st = r.Steps[i];
                SetReadout(st.Chips, st.Mult);
                Color col = st.Kind == 0 ? StepChips : st.Kind == 3 ? GameUI.GoldTitle : StepMult;
                Vector2 at;
                if (st.JokerIndex >= 0 && st.JokerIndex < jokerViews.Count)
                {
                    var jv = jokerViews[st.JokerIndex];
                    StartCoroutine(Bump(jv, 1.3f));
                    at = ToFly(RectTransformUtility.WorldToScreenPoint(null, jv.position)) + Vector2.down * 34f;
                }
                else at = ToFly(RectTransformUtility.WorldToScreenPoint(null, readout.position)) + new Vector2(st.Kind == 0 ? -70f : 70f, 34f);
                StartCoroutine(FloatText(st.Label, at, col, 17));
                StartCoroutine(Bump(st.Kind == 0 ? chipsText.rectTransform : multText.rectTransform, 1.25f));
                AudioManager.PlayPitch(Sfx.Tap, 1.15f + 0.08f * Mathf.Min(i, 8));
                yield return new WaitForSeconds(0.22f);
            }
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
            foreach (var st in r.Steps) if (st.JokerIndex >= 0 && !parts.Contains(st.Source)) parts.Add(st.Source);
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
            StartCoroutine(OpenShopSoon());
        }

        void RunOver(bool trayFull)
        {
            busy = true;
            AudioManager.Play(Sfx.Lose, 0f);
            Say(Any(trayFull ? LinesLostTray : LinesLostBoard), 5f, true);
            string why = trayFull ? "No meld for the last tile." : "Board ran out before the target.";
            string body = why + "\n" + run.RoundTitle + "  ·  Score " + run.TotalScore.ToString("N0") + "  ·  " + run.Jokers.Count + " Jokers";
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
            sb.Append("<color=#f5d06b><b>JOKERS</b></color>\nBought in Zhong's Tea House. They fire <b>left to right</b>: +Mult before xMult. Tags (HOARD, CHAIN, PURE, HONOR, ENCHANT, TALISMAN, GOLD...) show which ones combo.\n\n");
            sb.Append("<color=#f5d06b><b>ENCHANTED TILES</b></color>\n<color=#5fe0a0>Jade</color> +25 Chips  ·  <color=#ff8a5b>Ember</color> +3 Mult  ·  <color=#ffd24a>Gold</color> +$1, when they score in a meld.\n\n");
            sb.Append("<color=#f5d06b><b>TALISMANS</b></color> (2 slots, one use)\nFirecracker, Seeker, Ember Brush, Jade Seal, Golden Touch. Tap one under the tray.\n\n");
            sb.Append("Gold glow = that tile completes a meld. Beat the target to earn gold ($1 interest per $5 held). Each Wind's third hand is a <b>Guardian</b> with a nasty rule. Beat North to win.");
            rulesBody.text = sb.ToString();
            rulesPanel.gameObject.SetActive(true);
        }

        // ---------------- Zhong's Tea House (shop) ----------------
        IEnumerator OpenShopSoon()
        {
            yield return new WaitForSeconds(0.7f);
            lastPayout = run.CashOut();
            shopSelected = -1;
            pickPanel.gameObject.SetActive(true);
            RefreshShop();
            AudioManager.Play(Sfx.Earn, 0f);
            Say(Any(LinesShop), 3.5f, true);
        }

        void RefreshShop()
        {
            pickTitle.text = run.RoundTitle + " won!";
            var parts = new List<string>();
            foreach (var p in lastPayout) parts.Add(p.label + " +$" + p.amount);
            shopPayout.text = string.Join("   ·   ", parts.ToArray());
            shopGold.text = "$" + run.Gold;

            foreach (Transform c in shopJokers) Destroy(c.gameObject);
            const float jw = 66f, jg = 6f;
            float x0 = -((RunState.MaxJokers - 1) * (jw + jg)) / 2f;
            for (int i = 0; i < RunState.MaxJokers; i++)
            {
                var pos = GameUI.V(x0 + i * (jw + jg), 0);
                if (i >= run.Jokers.Count)
                {
                    var empty = GameUI.Rect("Empty", shopJokers, GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), pos, GameUI.V(jw, 84));
                    empty.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.06f);
                    continue;
                }
                var card = JokerCard(shopJokers, run.Jokers[i], pos, GameUI.V(jw, 84), 10f, i == shopSelected);
                int k = i;
                GameUI.Clickable(card, () => { shopSelected = shopSelected == k ? -1 : k; RefreshShop(); if (shopSelected >= 0) Toast(JokerBlurb(run.Jokers[k]), 3f); });
            }
            shopActions.gameObject.SetActive(shopSelected >= 0 && shopSelected < run.Jokers.Count);
            if (shopActions.gameObject.activeSelf) shopSellText.text = "SELL $" + run.Jokers[shopSelected].SellValue;

            foreach (Transform c in shopItems) Destroy(c.gameObject);
            float ix0 = -(run.Shop.Count - 1) * 61f;
            for (int i = 0; i < run.Shop.Count; i++)
            {
                var item = run.Shop[i];
                string tag, glyph, name, desc, flavor, tags = ""; Color tagCol;
                if (item.IsTalisman)
                {
                    int t = (int)item.Talisman;
                    tag = "TALISMAN"; tagCol = TalismanCol; glyph = TalismanGlyphs[t];
                    name = RunState.TalismanNames[t]; desc = RunState.TalismanDescs[t]; flavor = TalismanFlavors[t];
                    tags = "ONE USE";
                }
                else if (item.IsScroll)
                {
                    int m = (int)item.Meld, lv = run.MeldLevel[m] + 1;
                    tag = "SCROLL"; tagCol = StepChips; glyph = "LV" + lv;
                    name = "Scroll of " + RunState.MeldNames[m];
                    desc = RunState.MeldNames[m] + " becomes " + RunState.MeldChipsAt(item.Meld, lv) + " x " + RunState.MeldMultAt(item.Meld, lv);
                    flavor = "Permanent for this run.";
                }
                else
                {
                    var def = RunState.Def(item.Joker);
                    tag = def.Rarity.ToString().ToUpperInvariant() + " JOKER"; tagCol = RarityColors[(int)def.Rarity];
                    glyph = JokerGlyph(item.Joker); name = def.Name; desc = def.Desc; flavor = def.Flavor; tags = def.Tags;
                }
                var pos = GameUI.V(ix0 + i * 122f, 0);
                var card = GameUI.Rect("Item", shopItems, GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), pos, GameUI.V(116, 196));
                var bg = GameUI.Img(card, "menu_card", item.IsScroll ? new Color(0.75f, 0.9f, 1f) : item.IsTalisman ? new Color(0.9f, 0.8f, 1f) : Color.white, true, true);
                if (item.Sold) bg.color = new Color(1, 1, 1, 0.35f);
                GameUI.Label(card, tag, TileArt.InterBold, 8.5f, tagCol, GameUI.V(0.5f, 1), GameUI.V(0, -15), GameUI.V(108, 14));
                if (tags.Length > 0) GameUI.Label(card, tags, TileArt.InterBold, 7.5f, TagColor(tags), GameUI.V(0.5f, 1), GameUI.V(0, -27), GameUI.V(108, 12));
                var gl = GameUI.Label(card, glyph, TileArt.CinzelBold, 26, item.IsScroll ? StepChips : tagCol, GameUI.V(0.5f, 1), GameUI.V(0, -50), GameUI.V(104, 34));
                gl.resizeTextForBestFit = true; gl.resizeTextMinSize = 12; gl.resizeTextMaxSize = 26;
                var nt = GameUI.Label(card, name, TileArt.CinzelBold, 12.5f, GameUI.Ivory, GameUI.V(0.5f, 1), GameUI.V(0, -84), GameUI.V(104, 30));
                nt.horizontalOverflow = HorizontalWrapMode.Wrap;
                var dt = GameUI.Label(card, desc, TileArt.InterSemi, 10.5f, GameUI.Ivory, GameUI.V(0.5f, 1), GameUI.V(0, -122), GameUI.V(100, 44));
                dt.horizontalOverflow = HorizontalWrapMode.Wrap;
                var ft = GameUI.Label(card, flavor, TileArt.InterSemi, 9.5f, GameUI.Muted, GameUI.V(0.5f, 1), GameUI.V(0, -164), GameUI.V(100, 40));
                ft.horizontalOverflow = HorizontalWrapMode.Wrap; ft.fontStyle = FontStyle.Italic;

                var buy = GameUI.Rect("Buy", shopItems, GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), pos + GameUI.V(0, -122), GameUI.V(104, 36));
                bool afford = run.Gold >= item.Price;
                GameUI.Img(buy, item.Sold || !afford ? "btn_dark" : "btn_gold", Color.white, true, true);
                GameUI.Label(buy, item.Sold ? "SOLD" : "BUY $" + item.Price, TileArt.CinzelBold, 13, item.Sold || !afford ? GameUI.Muted : GameUI.Ink, GameUI.V(0.5f, 0.5f), GameUI.V(0, 1), GameUI.V(100, 34));
                int idx = i;
                if (!item.Sold) GameUI.Clickable(buy, () => BuyItem(idx));
            }
            rerollText.text = "REROLL $" + run.RerollCost;
        }

        void BuyItem(int i)
        {
            bool scroll = run.Shop[i].IsScroll, tal = run.Shop[i].IsTalisman;
            string err = run.Buy(i);
            if (err != null) { Toast(err, 2f); AudioManager.Play(Sfx.Blocked); if (err.StartsWith("Not enough")) Say(Any(LinesBroke), 2.4f, true); return; }
            AudioManager.Play(Sfx.Earn, 0f);
            Say(Any(scroll ? LinesScroll : tal ? LinesTalisman : LinesBuy), 2.4f, true);
            BuildJokers();
            RefreshTalismans();
            RefreshShop();
        }

        void SellSelected()
        {
            if (shopSelected < 0 || shopSelected >= run.Jokers.Count) return;
            run.Sell(shopSelected);
            shopSelected = -1;
            AudioManager.Play(Sfx.Undo, 0f);
            Say(Any(LinesSell), 2.2f, true);
            BuildJokers();
            RefreshShop();
        }

        void MoveSelected(int dir)
        {
            if (shopSelected < 0) return;
            shopSelected = run.Move(shopSelected, dir);
            AudioManager.Play(Sfx.Tap, 0f);
            BuildJokers();
            RefreshShop();
        }

        void RerollShop()
        {
            if (!run.Reroll()) { Toast("Not enough gold to reroll", 2f); AudioManager.Play(Sfx.Blocked); Say(Any(LinesBroke), 2.4f, true); return; }
            AudioManager.Play(Sfx.Shuffle, 0f);
            RefreshShop();
        }

        void NextRound()
        {
            pickPanel.gameObject.SetActive(false);
            StartRound(run.Round + 1);
        }

        static Color TagColor(string tags)
        {
            if (tags.StartsWith("HOARD")) return GameUI.Hex("#ffb35c");
            if (tags.StartsWith("CHAIN")) return GameUI.Hex("#ff8a6b");
            if (tags.StartsWith("PURE")) return GameUI.Hex("#8fc8ff");
            if (tags.StartsWith("HONOR")) return GameUI.Hex("#ff6b6b");
            if (tags.StartsWith("ENCHANT")) return GameUI.Hex("#5fe0a0");
            if (tags.StartsWith("TALISMAN") || tags.StartsWith("ONE USE")) return GameUI.Hex("#c48bff");
            if (tags.StartsWith("GOLD")) return GameUI.Hex("#ffd24a");
            if (tags.StartsWith("PAIR") || tags.StartsWith("CHOW")) return GameUI.Hex("#fbf3df");
            return GameUI.Hex("#d9cba6");
        }

        void GoldPop(int amount)
        {
            Vector2 at = ToFly(RectTransformUtility.WorldToScreenPoint(null, goldText.rectTransform.position)) + Vector2.down * 26f;
            StartCoroutine(FloatText("+$" + amount, at, GameUI.Hex("#ffd24a"), 18));
            AudioManager.Play(Sfx.Earn, 0.05f);
        }

        // ---------------- talismans ----------------
        void RefreshTalismans()
        {
            if (talismanBar == null) return;
            for (int i = 0; i < talismanButtons.Count; i++)
            {
                var b = talismanButtons[i];
                bool has = i < run.Talismans.Count;
                var img = b.GetComponent<Image>();
                img.color = !has ? new Color(1, 1, 1, 0.35f) : i == armedTalisman ? GameUI.GoldTitle : Color.white;
                var label = b.Find("Label").GetComponent<Text>();
                label.text = has ? RunState.TalismanNames[(int)run.Talismans[i]].ToUpperInvariant() : "EMPTY TALISMAN SLOT";
                label.color = has ? (i == armedTalisman ? GameUI.Ink : TalismanCol) : GameUI.Muted;
            }
        }

        void OnTalisman(int i)
        {
            if (!active || busy || dealing || i >= run.Talismans.Count) { if (i >= run.Talismans.Count) Toast("Buy Talismans in Zhong's Tea House", 2f); return; }
            if (armedTalisman == i) { armedTalisman = -1; RefreshTalismans(); RefreshLooks(); Toast("Cancelled", 1f); return; }
            var t = run.Talismans[i];
            if (t == Talisman.Seeker || t == Talisman.Firecracker)
            {
                armedTalisman = i;
                RefreshTalismans(); RefreshLooks();
                AudioManager.Play(Sfx.Arm, 0f);
                Toast(t == Talisman.Seeker ? "Seeker: tap ANY tile on the board, even a buried one" : "Firecracker: tap a tile in your tray to blow it up", 4f);
                return;
            }
            var changed = new List<int>();
            string err = run.UseTalisman(i, -1, changed, out int gold);
            if (err != null) { Toast(err, 2f); AudioManager.Play(Sfx.Blocked); return; }
            AfterTalisman(t, changed, gold);
        }

        void OnSlotTapped(int slot)
        {
            if (armedTalisman < 0 || armedTalisman >= run.Talismans.Count || run.Talismans[armedTalisman] != Talisman.Firecracker || busy) return;
            if (slot >= shown.Count) return;
            var changed = new List<int>();
            int idx = armedTalisman;
            string err = run.UseTalisman(idx, slot, changed, out int gold);
            if (err != null) { Toast(err, 2f); return; }
            Vector2 at = ToFly(RectTransformUtility.WorldToScreenPoint(null, slotFrames[slot].position));
            StartCoroutine(Callout("BOOM!", at + Vector2.up * 30f, GameUI.Hex("#ff8a6b"), 30, 0.4f, false));
            StartCoroutine(Shake(0.2f));
            AfterTalisman(Talisman.Firecracker, changed, gold);
        }

        void AfterTalisman(Talisman t, List<int> changed, int gold)
        {
            armedTalisman = -1;
            shown.Clear(); shown.AddRange(run.Tray);
            shownEnh.Clear(); shownEnh.AddRange(run.TrayEnh);
            DrawTray();
            RefreshLooks();
            foreach (int c in changed) views[c].Pop();
            RefreshTalismans();
            BuildJokers();   // Firework Show / Midas values change
            if (gold > 0) GoldPop(gold);
            switch (t)
            {
                case Talisman.Firecracker: AudioManager.Play(Sfx.Bomb, 0f); Say(Any(LinesBoom), 2f, true); break;
                case Talisman.EmberBrush: AudioManager.Play(Sfx.Wild, 0f); Say("Ember everywhere. Hot hot hot.", 2f, true); break;
                case Talisman.JadeSeal: AudioManager.Play(Sfx.Sweep, 0f); Say("Jade! Polished and ready.", 2f, true); break;
                case Talisman.GoldenTouch: AudioManager.Play(Sfx.Earn, 0f); Say("Gold tiles! Score them, get paid.", 2f, true); break;
            }
        }

        string JokerBlurb(Joker j)
        {
            string v = run.JokerValue(j);
            return j.Def.Name + ": " + j.Def.Desc + (v.Length > 0 ? "  (now " + v + ")" : "");
        }

        static string JokerGlyph(JokerId id)
        {
            switch (id)
            {
                case JokerId.BambooGrove: return "+40";
                case JokerId.FullMoon: return "+4";
                case JokerId.TenThousand: return "+20";
                case JokerId.TwinPines: return "+30";
                case JokerId.LuckySevens: return "77";
                case JokerId.Abacus: return "+4";
                case JokerId.GoldenToad: return "$3";
                case JokerId.Lantern: return "+1";
                case JokerId.Gambler: return "+1";
                case JokerId.FourWinds: return "+8";
                case JokerId.Chowhound: return "x2";
                case JokerId.CleanSweep: return "x2";
                case JokerId.Momentum: return ">>";
                case JokerId.JadeRack: return "+1";
                case JokerId.PaperTiger: return "+M";
                case JokerId.HungryGhost: return "+C";
                case JokerId.GappedBridge: return "2-4-6";
                case JokerId.DragonsEye: return "x3";
                case JokerId.Pressure: return "x3";
                case JokerId.PuristsBrush: return "x1.5";
                case JokerId.MixedBlessing: return "MIX";
                case JokerId.EchoChamber: return "x2!";
                case JokerId.Packrat: return "+8";
                case JokerId.Drummer: return "+M";
                case JokerId.SteadyRhythm: return "~";
                case JokerId.Jeweler: return "+2";
                case JokerId.Firekeeper: return "x1.5";
                case JokerId.Alchemist: return "ALC";
                case JokerId.Midas: return "$M";
                case JokerId.Prospector: return "$2";
                case JokerId.FireworkShow: return "+3";
                case JokerId.Recycler: return "$2";
                case JokerId.FengShui: return "+1";
                case JokerId.InkStone: return "LV+";
                case JokerId.LuckyCat: return "$1";
                case JokerId.AncestralShrine: return "+15";
                default: return "x1.5";
            }
        }

        /// <summary>A Joker card: rarity strip, glyph, name, live value for scaling Jokers.</summary>
        RectTransform JokerCard(Transform parent, Joker j, Vector2 pos, Vector2 size, float nameSize, bool selected)
        {
            var def = j.Def;
            var card = GameUI.Rect("Joker", parent, GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), pos, size);
            GameUI.Img(card, "btn_dark", selected ? GameUI.GoldTitle : Color.white, true, true);
            var strip = GameUI.Rect("Rarity", card, GameUI.V(0, 1), GameUI.V(1, 1), GameUI.V(0.5f, 1), GameUI.V(0, -3), GameUI.V(-14, 4));
            strip.gameObject.AddComponent<Image>().color = RarityColors[(int)def.Rarity];
            bool tall = size.y >= 70;
            if (tall) GameUI.Label(card, JokerGlyph(j.Id), TileArt.CinzelBold, 17, RarityColors[(int)def.Rarity], GameUI.V(0.5f, 1), GameUI.V(0, -22), GameUI.V(size.x - 4, 22));
            var t = GameUI.Label(card, def.Name, TileArt.CinzelSemi, nameSize, GameUI.GoldLight, GameUI.V(0.5f, 0.5f), GameUI.V(0, tall ? -8 : 2), GameUI.V(size.x - 8, 26));
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 6; t.resizeTextMaxSize = Mathf.RoundToInt(nameSize);
            string v = run.JokerValue(j);
            if (v.Length > 0) GameUI.Label(card, v, TileArt.InterBold, 8.5f, StepMult, GameUI.V(0.5f, 0), GameUI.V(0, 8), GameUI.V(size.x - 4, 12));
            return card;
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

            goldText = GameUI.Label(top, "$0", TileArt.CinzelBold, 15, GameUI.GoldTitle, V(1, 0.5f), V(-88, 2), V(56, 24));

            // guardian rule pill + jokers
            guardianPill = GameUI.Rect("Guardian", safe, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, -116), V(356, 24));
            guardianPill.gameObject.AddComponent<Image>().color = GuardianRed;
            guardianText = GameUI.Label(guardianPill, "", TileArt.InterBold, 11, GameUI.Hex("#ffd9cf"), V(0.5f, 0.5f), Vector2.zero, V(350, 22));
            jokerRow = GameUI.Rect("Jokers", safe, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, -156), V(370, 50));

            // Balatro-style readout: CHIPS x MULT, with the meld line above
            readout = GameUI.Rect("Readout", safe, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 236), V(300, 40));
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
            trayHint = GameUI.Label(safe, "", TileArt.InterSemi, 11, GameUI.Muted, V(0.5f, 0), V(0, 86), V(360, 18));
            talismanBar = GameUI.Rect("Talismans", safe, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 52), V(360, 38));
            for (int i = 0; i < RunState.MaxTalismans; i++)
            {
                var b = GameUI.Rect("Talisman" + i, talismanBar, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(i == 0 ? -90 : 90, 0), V(172, 36));
                GameUI.Img(b, "btn_dark", Color.white, true, true);
                var l = GameUI.Label(b, "", TileArt.CinzelBold, 12, TalismanCol, V(0.5f, 0.5f), V(0, 1), V(166, 32));
                l.name = "Label";
                int k = i; GameUI.Clickable(b, () => OnTalisman(k));
                talismanButtons.Add(b);
            }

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

            // Zhong's Tea House (shop overlay): under Zhong and the toast so he can talk while you shop
            pickPanel = GameUI.Stretch("Shop", safe);
            pickPanel.SetSiblingIndex(host.GetSiblingIndex());
            var dim = pickPanel.gameObject.AddComponent<Image>(); dim.color = new Color(0, 0, 0, 0.8f);
            pickTitle = GameUI.Label(pickPanel, "", TileArt.CinzelBold, 21, GameUI.GoldTitle, V(0.5f, 0.5f), V(0, 318), V(380, 34));
            shopPayout = GameUI.Label(pickPanel, "", TileArt.InterSemi, 11, GameUI.Muted, V(0.5f, 0.5f), V(0, 290), V(380, 18));
            shopGold = GameUI.Label(pickPanel, "$0", TileArt.CinzelBold, 30, GameUI.GoldTitle, V(0.5f, 0.5f), V(0, 256), V(200, 40));
            GameUI.Label(pickPanel, "YOUR JOKERS  ·  FIRE LEFT TO RIGHT", TileArt.InterBold, 9.5f, GameUI.Gold, V(0.5f, 0.5f), V(0, 214), V(380, 16));
            shopJokers = GameUI.Rect("Jokers", pickPanel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, 158), V(380, 90));
            shopActions = GameUI.Rect("Actions", pickPanel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, 92), V(300, 40));
            var left = GameUI.Rect("Left", shopActions, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(-100, 0), V(56, 38));
            GameUI.Img(left, "btn_dark", Color.white, true, true);
            GameUI.Label(left, "<", TileArt.CinzelBold, 20, GameUI.GoldLight, V(0.5f, 0.5f), V(0, 1), V(50, 36));
            GameUI.Clickable(left, () => MoveSelected(-1));
            var right = GameUI.Rect("Right", shopActions, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(-36, 0), V(56, 38));
            GameUI.Img(right, "btn_dark", Color.white, true, true);
            GameUI.Label(right, ">", TileArt.CinzelBold, 20, GameUI.GoldLight, V(0.5f, 0.5f), V(0, 1), V(50, 36));
            GameUI.Clickable(right, () => MoveSelected(1));
            var sell = GameUI.Rect("Sell", shopActions, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(70, 0), V(128, 38));
            sell.gameObject.AddComponent<Image>().color = GuardianRed;
            shopSellText = GameUI.Label(sell, "SELL", TileArt.CinzelBold, 14, GameUI.Hex("#ffd9cf"), V(0.5f, 0.5f), V(0, 1), V(120, 36));
            GameUI.Clickable(sell, SellSelected);
            shopActions.gameObject.SetActive(false);
            GameUI.Label(pickPanel, "ZHONG'S TEA HOUSE", TileArt.CinzelBold, 14, GameUI.Ivory, V(0.5f, 0.5f), V(0, 52), V(380, 22));
            shopItems = GameUI.Rect("Items", pickPanel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, -66), V(380, 200));
            var reroll = GameUI.Rect("Reroll", pickPanel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(-88, -258), V(160, 46));
            GameUI.Img(reroll, "btn_dark", Color.white, true, true);
            rerollText = GameUI.Label(reroll, "REROLL $2", TileArt.CinzelSemi, 14, GameUI.GoldLight, V(0.5f, 0.5f), V(0, 1), V(150, 40));
            GameUI.Clickable(reroll, RerollShop);
            var next = GameUI.Rect("Next", pickPanel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(88, -258), V(160, 46));
            GameUI.Img(next, "btn_gold", Color.white, true, true);
            GameUI.Label(next, "NEXT HAND", TileArt.CinzelBold, 14, GameUI.Ink, V(0.5f, 0.5f), V(0, 1), V(150, 40));
            GameUI.Clickable(next, NextRound);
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
            slotFrames.Clear(); slotTiles.Clear(); slotEnh.Clear();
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
                var enh = GameUI.Rect("Enh", f, GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), GameUI.V(0.5f, 0.5f), Vector2.zero, GameUI.V(w * 0.96f, h * 0.96f));
                var eimg = enh.gameObject.AddComponent<Image>(); eimg.sprite = TileArt.TileTint; eimg.preserveAspect = true; eimg.raycastTarget = false; eimg.enabled = false;
                int k = i; GameUI.Clickable(f, () => OnSlotTapped(k));
                slotFrames.Add(f); slotTiles.Add(img); slotEnh.Add(eimg);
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
                Enh e = i < shownEnh.Count ? shownEnh[i] : Enh.None;
                slotEnh[i].enabled = img.enabled && e != Enh.None;
                if (slotEnh[i].enabled) slotEnh[i].color = EnhTints[(int)e];
            }
            int free = n - shown.Count;
            trayHint.text = free <= 1 ? "Last slot! Only pick a glowing tile." : free + " free slots  ·  glowing tiles complete a meld";
            trayHint.color = free <= 1 ? GameUI.Hex("#ff8a75") : GameUI.Muted;
        }

        void BuildJokers()
        {
            foreach (Transform c in jokerRow) Destroy(c.gameObject);
            jokerViews.Clear();
            int n = run.Jokers.Count;
            if (n == 0)
            {
                GameUI.Label(jokerRow, "No Jokers yet: win a hand, then shop at Zhong's", TileArt.InterSemi, 11, GameUI.Muted, GameUI.V(0.5f, 0.5f), Vector2.zero, GameUI.V(360, 20));
                return;
            }
            const float w = 68f, gap = 4f;
            float x0 = -((n - 1) * (w + gap)) / 2f;
            for (int i = 0; i < n; i++)
            {
                var j = run.Jokers[i];
                var c = JokerCard(jokerRow, j, GameUI.V(x0 + i * (w + gap), 0), GameUI.V(w, 48), 9.5f, false);
                string msg = JokerBlurb(j);
                GameUI.Clickable(c, () => Toast(msg, 3f));
                jokerViews.Add(c);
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
