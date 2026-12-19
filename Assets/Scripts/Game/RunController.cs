using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Mahjong
{
    /// <summary>
    /// Rogue Run (experiment branch). Tap a free tile and it flies into the tray rack. When it completes a meld with
    /// tiles already there (Pair, Chow, Gale, Dragon Court) the meld clears and scores Chips x Mult, then every Joker
    /// fires left to right. Each hand has limited draws and discards; reach the target before the draws run out.
    /// Four Winds x three hands, the third a Guardian. Zhong, the Red Dragon tile, hosts and runs the Tea House.
    /// Rules live in RunState; this class owns the board view, the HUD ("lacquer and jade" art in Art/run) and flow.
    /// </summary>
    public class RunController : MonoBehaviour
    {
        // ---------------------------------------------------------------- palette
        const float StepX = TileArt.FaceWorldW / 2f, StepY = TileArt.FaceWorldH / 2f;
        static readonly Color Blocked = new Color(0.78f, 0.76f, 0.72f);
        static readonly Color MeldHint = new Color(1f, 0.84f, 0.42f, 0.65f);
        // One family, four roles. Neutrals: jade ink (panels), bone (text). Accent: antique gold (titles, primary
        // buttons, resonance). Lacquer cinnabar (score card, rack, Mult, danger). Functional: porcelain cobalt = Chips,
        // jade = Jade tiles / uncommon, ember orange = Ember tiles, gold = Gold tiles. Rarity: bone, jade, cinnabar.
        static readonly Color SeekHint = new Color(0.56f, 0.72f, 0.93f, 0.8f);
        static readonly Color BombHint = new Color(0.94f, 0.57f, 0.35f, 0.8f);
        static readonly Color Gold = GameUI.Hex("#d9b25a"), GoldLight = GameUI.Hex("#f1dfae"), GoldTitle = GameUI.Hex("#f0cd6c");
        static readonly Color Ivory = GameUI.Hex("#f3e9d2"), Muted = GameUI.Hex("#c2b48e"), Ink = GameUI.Hex("#2a1d05"), InkText = GameUI.Hex("#3a2a12");
        static readonly Color ChipsCol = GameUI.Hex("#93b9ea"), MultCol = GameUI.Hex("#f08f76"), Danger = GameUI.Hex("#f08f76");
        static readonly Color JadeCol = GameUI.Hex("#7fd3ad"), EmberCol = GameUI.Hex("#f0985e"), TalismanCol = GameUI.Hex("#efc865");
        static readonly Color[] RarityCol = { GameUI.Hex("#e3d3a8"), GameUI.Hex("#7fd3ad"), GameUI.Hex("#f0957a") };
        static readonly Color[] EnhTints = { Color.clear, new Color(0.31f, 0.80f, 0.57f, 0.40f), new Color(0.94f, 0.50f, 0.24f, 0.40f), new Color(0.95f, 0.80f, 0.33f, 0.48f) };
        static readonly Color[] MeldCol = { GameUI.Hex("#f3e9d2"), GameUI.Hex("#93b9ea"), GameUI.Hex("#7fd3ad"), GameUI.Hex("#f0957a") };
        static readonly Color[] EditionCol = { Color.clear, GameUI.Hex("#c4d5e8"), GameUI.Hex("#e9bfd0"), GameUI.Hex("#ecd08a") };

        /// <summary>Shrink-to-fit text: wraps, never spills out of its box.</summary>
        static Text Fit(Text t, int min, int max)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = min; t.resizeTextMaxSize = max;
            return t;
        }
        static readonly string[] RarityNames = { "COMMON", "UNCOMMON", "RARE" };
        static readonly string[] CardSprites = { "card_common", "card_uncommon", "card_rare" };
        static readonly string[] WindSprites = { "wind_east", "wind_south", "wind_west", "wind_north" };
        static readonly string[] TalismanIcons = { "icon_bomb", "icon_seek", "icon_brush", "icon_seal", "icon_coin", "icon_sand", "icon_ink", "icon_drum" };
        static readonly string[] TalismanFlavors =
        {
            "Loud. Effective. Slightly illegal.", "Finds what's buried. Even secrets.", "Paint it hot.",
            "Press firmly. Wait for green.", "Shiny. Very shiny.",
            "Borrowed time. Spend it.", "One stroke of gold leaf.", "Boom. Boom. BOOM.",
        };

        enum Mood { Happy, Smug, Shock, Sad }
        enum Arm { None, Discard, Seeker, Firecracker }

        // ---------------------------------------------------------------- state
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
        readonly List<int> shown = new List<int>();     // tray as drawn (catches up with run.Tray after animations)
        readonly List<Enh> shownEnh = new List<Enh>();
        float shownScore;
        Arm arm;
        int armedTalisman = -1, selectedSeal = -1;
        readonly HashSet<Meld> meldsSeen = new HashSet<Meld>();
        bool warnedLastSlot, warnedDraws;

        // ---------------------------------------------------------------- UI refs
        Canvas canvas;
        RectTransform safe, fly, leftPanel, rightPanel, center, shelf, rack, slotRow, discardBtn, host, hostBubble, toast, overlay, resRow;
        Text titleText, subText, ruleText, goldText, targetText, scoreText, chipsText, multText, drawsText, discardText, runText, jokerCount, hostText, toastText;
        Image barFill, windImg, hostFace, discardImg;
        CanvasGroup hostGroup, toastGroup;
        Text shopSub; string shopLine;
        float hostUntil, toastUntil, lastSay = -10f;
        Rect lastSafe; int lastSafeW, lastSafeH;
        readonly List<RectTransform> jokerViews = new List<RectTransform>();
        readonly List<RectTransform> slotFrames = new List<RectTransform>();
        readonly List<Image> slotBg = new List<Image>(), slotTiles = new List<Image>(), slotEnh = new List<Image>();
        readonly List<RectTransform> seals = new List<RectTransform>();
        int shopSelected = -1;
        List<(string label, int amount)> lastPayout;

        // ---------------------------------------------------------------- Zhong's lines
        static readonly string[] LinesRunStart = { "Name's Zhong. The red one. Let's make some noise.", "Five slots, four winds, one dragon. Me. I'm the dragon.", "Welcome back. Count your draws this time." };
        static readonly string[] LinesHandStart = { "Fresh board. Smells like opportunity.", "Same rules. Bigger numbers.", "Deep breath. Tiles don't bite. Mostly." };
        static readonly string[] LinesLastSlot = { "One slot left. I can't watch.", "Bold. Very bold. Possibly stupid.", "Discard something. Please." };
        static readonly string[] LinesLowDraws = { "Three draws left. Make them count.", "Running out of picks, friend." };
        static readonly string[] LinesChain = { "Keep it rolling!", "Chain! Chain! Chain!", "Oh, you're cooking now." };
        static readonly string[] LinesChow = { "A Chow! Now you're speaking mahjong.", "Three in a row. Beautiful.", "Runs score big. Remember that." };
        static readonly string[] LinesGale = { "Three winds! I felt that one.", "A Gale! Hold onto your tiles." };
        static readonly string[] LinesCourt = { "DRAGONS! My family! I'm weeping.", "The Dragon Court assembles. Bow." };
        static readonly string[] LinesPure = { "Pure! One suit. Chef's kiss.", "So clean. So pure. So many points." };
        static readonly string[] LinesBig = { "THAT'S the stuff.", "The numbers! Look at the numbers!", "Somebody frame that." };
        static readonly string[] LinesWon = { "Too easy. The next one bites.", "Hand won. Tea house is open.", "Not bad. For a human." };
        static readonly string[] LinesLostTray = { "The tray giveth, the tray taketh.", "Ouch. Too greedy. I respect it." };
        static readonly string[] LinesLostDraws = { "Out of draws. So close!", "Needed a bigger meld or two." };
        static readonly string[] LinesShop = { "Welcome to my tea house. No refunds.", "Jokers fire left to right. Arrange them wisely.", "Buy something. The tea isn't free either." };
        static readonly string[] LinesBuy = { "Pleasure doing business.", "Ooh, good choice.", "That one has potential." };
        static readonly string[] LinesScroll = { "Studying, are we? Nerd. Love it.", "Knowledge is power. Power is points." };
        static readonly string[] LinesTalisman = { "Ooh, magic.", "Use it wisely. Or loudly." };
        static readonly string[] LinesSell = { "I'll give it a good home.", "Sold! No take-backs." };
        static readonly string[] LinesBroke = { "Gold first, then jokers.", "This is a tea house, not a charity." };
        static readonly string[] LinesDiscard = { "Out you go.", "Tidy tray, tidy mind.", "Bye, tile." };
        static string Any(string[] lines) => lines[Random.Range(0, lines.Length)];

        // ================================================================ lifecycle
        public static void Begin(GameController game, Camera cam)
        {
            if (instance == null) instance = new GameObject("Run").AddComponent<RunController>();
            instance.game = game;
            instance.cam = cam;
            Screen.orientation = ScreenOrientation.LandscapeLeft;   // Rogue Run plays in landscape; Classic stays portrait
            instance.NewRun();
        }

        public static void StopIfRunning() { if (instance != null && instance.active) instance.Stop(); }

        void Stop()
        {
            active = false; busy = dealing = false;
            StopAllCoroutines();
            if (boardRoot != null) boardRoot.gameObject.SetActive(false);
            if (canvas != null) canvas.gameObject.SetActive(false);
            Screen.orientation = ScreenOrientation.Portrait;
        }

        public void NewRun()
        {
            if (canvas == null) BuildUI();
            if (boardRoot == null) boardRoot = new GameObject("RunBoard").transform;
            canvas.gameObject.SetActive(true);
            boardRoot.gameObject.SetActive(true);
            CloseOverlay();
            active = true;
            run = new RunState(Environment.TickCount);
            meldsSeen.Clear();
            StartRound(1);
            if (PlayerPrefs.GetInt("run_rules_seen6", 0) == 0) { PlayerPrefs.SetInt("run_rules_seen6", 1); PlayerPrefs.Save(); ShowRules(); }
            else ShowStarter();
        }

        /// <summary>Run start: pick one of three free dual-tag Jokers. Each is half of two Resonances, so the shop's
        /// "MAKES ... II" banners show up from the very first Tea House.</summary>
        void ShowStarter()
        {
            if (run == null || run.Jokers.Count > 0 || run.Round != 1 || run.StarterChoices.Count == 0) { CloseOverlay(); return; }
            var card = OpenOverlay(new Vector2(560, 320), "panel_ink");
            var face = R("Zhong", card, new Vector2(0.5f, 1), new Vector2(0, 4), new Vector2(40, 52));
            var fi = face.gameObject.AddComponent<Image>(); fi.sprite = TileArt.Face(31); fi.preserveAspect = true; fi.raycastTarget = false;
            T(card, "CHOOSE YOUR FIRST JOKER", TileArt.CinzelBold, 20, GoldTitle, new Vector2(0.5f, 1), new Vector2(0, -46), new Vector2(520, 28));
            var sub = T(card, "On the house. Each carries two tags: own two Jokers with the same tag and they Resonate.", TileArt.InterSemi, 11, Muted, new Vector2(0.5f, 1), new Vector2(0, -68), new Vector2(520, 16));
            sub.horizontalOverflow = HorizontalWrapMode.Wrap;
            int n = run.StarterChoices.Count;
            const float cw = 128f, ch = 180f, gap = 14f;
            float x0 = -((n - 1) * (cw + gap)) / 2f;
            for (int i = 0; i < n; i++)
            {
                var id = run.StarterChoices[i];
                var pos = new Vector2(x0 + i * (cw + gap), -82 - ch / 2f);
                var c = ItemCard(card, new ShopItem { Joker = id }, pos, new Vector2(cw, ch), new Vector2(0.5f, 1));
                Action pick = () =>
                {
                    run.ChooseStarter(id);
                    AudioManager.Play(Sfx.Earn, 0f);
                    BuildShelf(); RefreshHud();
                    CloseOverlay();
                    Say(RunState.Def(id).Name + ". Now find it a partner: look for matching tags in my Tea House.", Mood.Smug, 3.6f, true);
                };
                GameUI.Clickable(c, pick);
                Btn(card, "TAKE", "btn_gold", Ink, new Vector2(0.5f, 1), new Vector2(pos.x, -82 - ch - 22), new Vector2(cw - 10, 34), pick);
            }
        }

        void StartRound(int round)
        {
            StopAllCoroutines();
            foreach (Transform c in fly) Destroy(c.gameObject);
            if (cam != null) cam.transform.position = camBase;
            CloseOverlay();
            busy = false;
            warnedLastSlot = warnedDraws = false;
            arm = Arm.None; armedTalisman = -1; selectedSeal = -1;
            run.StartRound(round);
            shown.Clear(); shownEnh.Clear();
            shownScore = 0;
            BuildSlots();
            BuildShelf();
            BuildBoard();
            Canvas.ForceUpdateCanvases();
            RefreshHud();
            RefreshSeals();
            SetReadout(0, 0);
            FitCamera();
            RefreshLooks();
            StartCoroutine(DealIn());
            StartCoroutine(HandIntro());
            if (run.StartedWithTalisman) StartCoroutine(Later(2.2f, () => Toast("TALISMAN III: a free " + RunState.TalismanNames[(int)run.Talismans[run.Talismans.Count - 1]] + " for this hand", 3f)));
        }

        IEnumerator Later(float t, Action a) { yield return new WaitForSeconds(t); a(); }

        // ================================================================ board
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
                float d = 0.25f + span * (s.z / (float)(maxZ + 1)) + 0.02f * (s.y / 2) + 0.012f * (s.x / 2) + Random.value * 0.04f;
                views[i].DropIn(d);
                maxDelay = Mathf.Max(maxDelay, d);
            }
            yield return new WaitForSeconds(maxDelay + 0.3f);
            dealing = false;
        }

        /// <summary>Blocked tiles grey; free tiles that complete a meld glow gold; enchanted tiles are tinted;
        /// while aiming a Seeker or Firecracker every target glows.</summary>
        void RefreshLooks()
        {
            var b = run.Board;
            for (int i = 0; i < b.Count; i++)
            {
                if (!b.Present[i]) continue;
                bool free = b.IsPickable(i);
                Enh e = run.BoardEnh.Length > i ? run.BoardEnh[i] : Enh.None;
                Color? tint = e != Enh.None ? EnhTints[(int)e] : (Color?)null;
                Color? glow = null;
                if (arm == Arm.Seeker) glow = free ? (run.CompletesMeld(b.Kinds[i]) ? MeldHint : (Color?)null) : SeekHint;
                else if (arm == Arm.Firecracker) glow = BombHint;
                else if (free && run.CompletesMeld(b.Kinds[i])) glow = MeldHint;
                bool lit = free || arm == Arm.Seeker || arm == Arm.Firecracker;
                views[i].SetLook(lit ? Color.white : Blocked, glow, tint, -1, false);
            }
        }

        /// <summary>Fit the board into the centre column, above the rack (landscape: side panels left and right).</summary>
        const float RackBaseY = 46f, RackGap = 18f;

        /// <summary>
        /// Fits the board into the centre column above the rack. On wide phones the board is height-bound and fills the
        /// column; on squarer screens (tablets) it is width-bound, so the board and rack are kept together as one block and
        /// centred vertically instead of leaving a gap between them.
        /// </summary>
        void FitCamera()
        {
            if (cam == null) return;
            lastW = Screen.width; lastH = Screen.height;
            if (rack != null) rack.anchoredPosition = new Vector2(0, RackBaseY);
            Canvas.ForceUpdateCanvases();
            float k = canvas != null ? canvas.scaleFactor : 1f;
            float left = 0, right = Screen.width, top = Screen.height, bottom = 0, colBottom = 0;
            if (center != null)
            {
                var c = new Vector3[4];
                center.GetWorldCorners(c); left = c[0].x; right = c[2].x; top = c[1].y - 6f * k; colBottom = c[0].y;   // overlay canvas: world = screen px
                rack.GetWorldCorners(c); bottom = c[1].y + RackGap * k;      // room for the meld callout
            }
            float regionW = Mathf.Max(120f, right - left), regionH = Mathf.Max(100f, top - bottom);
            float w = contentMax.x - contentMin.x, h = contentMax.y - contentMin.y;
            float size = Mathf.Max(h * Screen.height / (2f * regionH * 0.96f), w * Screen.height / (2f * regionW * 0.96f));
            cam.orthographicSize = size;
            float ppu = Screen.height / (2f * size);
            float boardPx = h * ppu;
            float slack = regionH - boardPx;
            float cyScr = (top + bottom) / 2f;
            if (center != null && slack > 24f * k)
            {
                // width-bound: pull the rack up under the board and centre the pair in the column
                float shift = slack / 2f;
                rack.anchoredPosition = new Vector2(0, RackBaseY + shift / k);
                cyScr = top - shift - boardPx / 2f;
                // the rack moved up by shift; the board block is centred in what's left above it
                float colH = top - colBottom;
                float groupH = boardPx + RackGap * k + rack.rect.height * k;
                float groupTop = top - (colH - groupH) / 2f;
                cyScr = groupTop - boardPx / 2f;
                float rackCenterPx = groupTop - boardPx - RackGap * k - rack.rect.height * k / 2f;
                rack.anchoredPosition = new Vector2(0, (rackCenterPx - colBottom) / k);
            }
            float cxScr = (left + right) / 2f;
            float cx = (contentMin.x + contentMax.x) / 2f, cy = (contentMin.y + contentMax.y) / 2f;
            camBase = new Vector3(cx - (cxScr - Screen.width / 2f) / ppu, cy - (cyScr - Screen.height / 2f) / ppu, -10);
            cam.transform.position = camBase;
            game.FitBackground();
        }

        // ================================================================ per-frame + input
        void Update()
        {
            if (canvas != null && (Screen.safeArea != lastSafe || Screen.width != lastSafeW || Screen.height != lastSafeH)) ApplySafeArea();
            if (toastGroup != null) toastGroup.alpha = Mathf.Clamp01((toastUntil - Time.unscaledTime) / 0.3f);
            if (hostGroup != null) hostGroup.alpha = Mathf.Clamp01((hostUntil - Time.unscaledTime) / 0.35f);
            if (!active || run == null) return;
            TickScore();
            Pulse();
            if (Screen.width != lastW || Screen.height != lastH) FitCamera();
            if (busy || dealing || overlay.gameObject.activeSelf) return;
            if (Input.GetMouseButtonDown(0) && !PointerOverUI())
                TapTile(HitTest(cam.ScreenToWorldPoint(Input.mousePosition)));
        }

        void TickScore()
        {
            float target = run.Score;
            shownScore = shownScore < target ? Mathf.Min(target, shownScore + Mathf.Max(40f, (target - shownScore) * 7f) * Time.deltaTime) : target;
            scoreText.text = ((long)shownScore).ToString("N0");
            float k = Mathf.Clamp01(shownScore / Mathf.Max(1, run.Target));
            barFill.rectTransform.anchorMax = new Vector2(k, 1);
            barFill.enabled = k > 0.01f;
            barFill.sprite = S(k >= 1 ? "bar_fill_done" : "bar_fill");
        }

        void Pulse()
        {
            float t = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);
            int n = slotFrames.Count;
            bool danger = shown.Count >= n - 1 || arm == Arm.Discard;
            for (int i = 0; i < n; i++)
            {
                bool hot = arm == Arm.Discard ? i < shown.Count : danger && i >= shown.Count;
                slotBg[i].sprite = S(hot ? "slot_danger" : "slot");
                slotBg[i].color = hot ? new Color(1, 1, 1, 0.55f + 0.45f * t) : Color.white;
            }
            if (drawsText != null) drawsText.color = run.Draws <= 3 ? Color.Lerp(Ivory, Danger, t) : Ivory;
            for (int i = 0; i < seals.Count; i++)
            {
                var glow = seals[i].Find("Glow");
                if (glow != null) glow.gameObject.SetActive(i == armedTalisman || i == selectedSeal);
                if (glow != null) glow.localScale = Vector3.one * (0.95f + 0.1f * t);
            }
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

        /// <summary>A tap on a board tile (public so automation can play by index).</summary>
        public void TapTile(int i)
        {
            if (!active || busy || dealing || i < 0) return;
            if (arm == Arm.Firecracker) { Firecracker(i); return; }
            if (arm == Arm.Discard) { Disarm(); }
            bool seeking = arm == Arm.Seeker;
            if (!seeking && !run.Board.IsPickable(i)) { views[i].Shake(); AudioManager.Play(Sfx.Blocked); return; }
            var r = run.Pick(i, seeking ? armedTalisman : -1);
            if (!r.Ok) return;
            if (seeking) { arm = Arm.None; armedTalisman = -1; RefreshSeals(); AudioManager.Play(Sfx.Seeker, 0f); }
            AudioManager.Play(Sfx.Tap, 0.04f);
            RefreshHud();
            StartCoroutine(Resolve(i, r));
        }

        // ================================================================ a pick: fly, land, score
        IEnumerator Resolve(int tile, PickResult r)
        {
            busy = true;
            Vector2 from = ToFly(cam.WorldToScreenPoint(boardRoot.TransformPoint(boardPos[tile])));
            float pxPerUnit = Screen.height / (2f * cam.orthographicSize);
            Vector2 fromSize = new Vector2(TileArt.FaceWorldW, TileArt.FaceWorldH) * pxPerUnit / canvas.scaleFactor;
            views[tile].gameObject.SetActive(false);
            int slot = r.Matched ? r.Slot : shown.Count;
            var target = slotFrames[Mathf.Min(slot, slotFrames.Count - 1)];
            Vector2 to = ToFly(Scr(target));
            Vector2 toSize = target.rect.size * 0.9f;

            var f = R("Flyer", fly, Center, from, fromSize);
            var img = f.gameObject.AddComponent<Image>();
            img.sprite = TileArt.Face(r.Kind); img.preserveAspect = true; img.raycastTarget = false;
            const float dur = 0.2f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur, e = 1 - (1 - k) * (1 - k);
                f.anchoredPosition = Vector2.Lerp(from, to, e) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 34f;
                f.sizeDelta = Vector2.Lerp(fromSize, toSize, e);
                f.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(k * Mathf.PI) * 8f);
                yield return null;
            }
            Destroy(f.gameObject);

            if (!r.Matched)
            {
                shown.Add(r.Kind); shownEnh.Add(r.Enh);
                DrawTray();
                RefreshLooks();
                StartCoroutine(Bump(slotTiles[shown.Count - 1].rectTransform, 1.14f));
                if (r.GoldEarned > 0) GoldPop(r.GoldEarned);
                if (r.RhythmSaved) Toast(r.Notes.Count > 0 ? r.Notes[0] : "Steady Rhythm keeps your Chain alive", 2f);
                if (r.TrayFull || r.OutOfDraws || r.BoardOut) { yield return new WaitForSeconds(0.5f); RunOver(r.TrayFull ? "Tray full!" : r.OutOfDraws ? "Out of draws" : "Out of tiles"); yield break; }
                if (shown.Count == slotFrames.Count - 1 && !warnedLastSlot) { warnedLastSlot = true; Say(Any(LinesLastSlot), Mood.Shock, 2.8f, true); }
                else if (run.Draws <= 3 && !warnedDraws) { warnedDraws = true; Say(Any(LinesLowDraws), Mood.Shock, 2.6f, true); }
                busy = false;
                yield break;
            }

            // a meld: its tiles pop, the callout lands, then every modifier fires in order (Balatro-style)
            AudioManager.PlayPitch(Sfx.Match, 1f + 0.07f * Mathf.Min(r.Chain - 1, 7) + (r.Meld == Meld.Pair ? 0 : 0.1f));
            if (r.Meld != Meld.Pair) AudioManager.Play(Sfx.Earn, 0.05f);
            string name = (r.Pure ? "PURE " : "") + RunState.MeldNames[(int)r.Meld].ToUpperInvariant() + "!";
            Vector2 callAt = ToFly(Scr(rack)) + Vector2.up * 84f;
            StartCoroutine(Callout(name, callAt, r.Pure ? GoldTitle : MeldCol[(int)r.Meld], r.Meld == Meld.Pair && !r.Pure ? 30 : 40, 0.9f));
            var pops = new List<Coroutine>();
            foreach (int s in r.Consumed) pops.Add(StartCoroutine(Pop(slotTiles[s].rectTransform)));
            yield return CountReadout(r.Steps[0].Chips, r.Steps[0].Mult);
            foreach (var p in pops) yield return p;
            for (int i = r.Consumed.Count - 1; i >= 0; i--) { shown.RemoveAt(r.Consumed[i]); shownEnh.RemoveAt(r.Consumed[i]); }
            if (r.CapacityChanged) BuildSlots(); else DrawTray();
            RefreshLooks();

            for (int i = 1; i < r.Steps.Count; i++)
            {
                var st = r.Steps[i];
                SetReadout(st.Chips, st.Mult);
                Color col = st.Kind == 0 ? ChipsCol : st.Kind == 3 ? GoldTitle : MultCol;
                Vector2 at;
                if (st.JokerIndex >= 0 && st.JokerIndex < jokerViews.Count)
                {
                    var jv = jokerViews[st.JokerIndex];
                    StartCoroutine(Bump(jv, 1.22f));
                    StartCoroutine(Wiggle(jv));
                    at = ToFly(Scr(jv)) + Vector2.down * 4f;
                }
                else at = ToFly(Scr(st.Kind == 0 ? chipsText.rectTransform : multText.rectTransform)) + Vector2.down * 26f;
                StartCoroutine(FloatText(st.Label, at, col, 15, 48f));
                StartCoroutine(Bump(st.Kind == 0 ? chipsText.transform.parent as RectTransform : multText.transform.parent as RectTransform, 1.14f));
                AudioManager.PlayPitch(Sfx.Tap, 1.15f + 0.08f * Mathf.Min(i, 8));
                yield return new WaitForSeconds(0.2f);
            }

            foreach (int t in r.Enchanted) views[t].Pop();
            if (r.GoldEarned > 0) GoldPop(r.GoldEarned);
            if (r.Notes.Count > 0) Toast(string.Join("  ·  ", r.Notes.ToArray()), 2.6f);
            if (r.DrawsRefunded > 0) StartCoroutine(FloatText("+" + r.DrawsRefunded + " DRAW", ToFly(Scr(drawsText.rectTransform)) + Vector2.down * 22f, ChipsCol, 15, 40f));
            if (r.TalismansGained.Count > 0) { RefreshSeals(); AudioManager.Play(Sfx.Arm, 0f); }
            RefreshHud();
            bool big = r.Gained >= run.Target * 0.3f;
            StartCoroutine(FloatText("+" + r.Gained.ToString("N0"), ToFly(Scr(scoreText.rectTransform)) + Vector2.down * 18f, big ? GoldTitle : Ivory, big ? 30 : 22, 40f));
            if (big || r.Meld == Meld.Court) StartCoroutine(Shake(big ? 0.35f : 0.2f));
            BuildShelf();   // scaling Jokers show their new values
            RefreshHud();
            ReactTo(r, big);
            if (r.RoundWon) { yield return new WaitForSeconds(0.6f); if (r.RunWon) RunWon(); else RoundWon(); yield break; }
            if (r.BoardOut || r.OutOfDraws) { yield return new WaitForSeconds(0.5f); RunOver(r.OutOfDraws ? "Out of draws" : "Out of tiles"); yield break; }
            if (run.Draws <= 3 && !warnedDraws) { warnedDraws = true; Say(Any(LinesLowDraws), Mood.Shock, 2.6f, true); }
            busy = false;
        }

        void ReactTo(PickResult r, bool big)
        {
            bool first = meldsSeen.Add(r.Meld);
            if (r.Meld == Meld.Court) Say(Any(LinesCourt), Mood.Happy, 3f, true);
            else if (r.Meld == Meld.Gale) Say(Any(LinesGale), Mood.Happy, 2.6f, true);
            else if (r.Meld == Meld.Chow && (first || Random.value < 0.3f)) Say(Any(LinesChow), Mood.Happy, 2.6f, first);
            else if (r.Pure && Random.value < 0.6f) Say(Any(LinesPure), Mood.Smug, 2.4f);
            else if (big) Say(Any(LinesBig), Mood.Happy, 2.2f);
            else if (r.Chain >= 3 && Random.value < 0.5f) Say(Any(LinesChain), Mood.Smug, 2f);
        }

        IEnumerator CountReadout(int chips, float mult)
        {
            const float dur = 0.26f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                SetReadout(Mathf.RoundToInt(chips * Mathf.Clamp01(k * 2f)), mult * Mathf.Clamp01(k * 2f - 1f));
                yield return null;
            }
            SetReadout(chips, mult);
        }

        // ================================================================ discards
        void OnDiscardButton()
        {
            if (!active || busy || dealing) return;
            if (arm == Arm.Discard) { Disarm(); return; }
            if (run.Discards <= 0) { Toast(run.Guardian == Guardian.Hermit ? "The Hermit allows no discards" : "No discards left this hand", 2f); AudioManager.Play(Sfx.Blocked); return; }
            if (shown.Count == 0) { Toast("Your tray is empty", 1.6f); return; }
            Disarm();
            arm = Arm.Discard;
            AudioManager.Play(Sfx.Arm, 0f);
            Toast("Tap a tile in your rack to discard it", 3f);
            RefreshHud();
        }

        void OnSlotTapped(int slot)
        {
            if (busy || arm != Arm.Discard || slot >= shown.Count) return;
            int gold = run.Discard(slot);
            if (gold < 0) return;
            StartCoroutine(DiscardFx(slot, gold));
        }

        IEnumerator DiscardFx(int slot, int gold)
        {
            busy = true;
            arm = Arm.None;
            var src = slotTiles[slot];
            var ghost = R("Discarded", fly, Center, ToFly(Scr(src.rectTransform)), src.rectTransform.rect.size);
            var gi = ghost.gameObject.AddComponent<Image>(); gi.sprite = src.sprite; gi.preserveAspect = true; gi.raycastTarget = false;
            shown.RemoveAt(slot); shownEnh.RemoveAt(slot);
            DrawTray();
            RefreshHud();
            AudioManager.Play(Sfx.Undo, 0f);
            Vector2 start = ghost.anchoredPosition;
            for (float t = 0; t < 0.35f; t += Time.deltaTime)
            {
                float k = t / 0.35f;
                ghost.anchoredPosition = start + new Vector2(30f * k, -90f * k * k + 20f * k);
                ghost.localRotation = Quaternion.Euler(0, 0, -50f * k);
                gi.color = new Color(1, 1, 1, 1 - k);
                yield return null;
            }
            Destroy(ghost.gameObject);
            if (gold > 0) GoldPop(gold);
            if (run.LastDiscardNotes.Count > 0) { Toast(string.Join("  ·  ", run.LastDiscardNotes.ToArray()), 2.4f); RefreshSeals(); RefreshHud(); }
            else if (Random.value < 0.35f) Say(Any(LinesDiscard), Mood.Smug, 1.8f);
            BuildShelf();
            RefreshLooks();
            busy = false;
        }

        void Disarm()
        {
            arm = Arm.None; armedTalisman = -1; selectedSeal = -1;
            RefreshSeals(); RefreshHud(); RefreshLooks();
        }

        // ================================================================ talismans
        void OnSeal(int i)
        {
            if (!active || busy || dealing) return;
            if (i >= run.Talismans.Count) { Toast("Talismans are sold in Zhong's Tea House", 2f); return; }
            var t = run.Talismans[i];
            if (armedTalisman == i) { Disarm(); Toast("Cancelled", 1f); return; }
            if (selectedSeal != i)
            {
                // first tap: explain; Seeker and Firecracker arm right away (the next tap picks the target)
                Disarm();
                if (t == Talisman.Seeker || t == Talisman.Firecracker)
                {
                    armedTalisman = i; selectedSeal = i;
                    arm = t == Talisman.Seeker ? Arm.Seeker : Arm.Firecracker;
                    AudioManager.Play(Sfx.Arm, 0f);
                    Toast(RunState.TalismanNames[(int)t] + ": tap " + (t == Talisman.Seeker ? "ANY tile, even a buried one" : "a board tile to blow it and its neighbours up"), 4f);
                    RefreshSeals(); RefreshLooks();
                    return;
                }
                selectedSeal = i;
                Toast(RunState.TalismanNames[(int)t] + ": " + RunState.TalismanDescs[(int)t] + ".  Tap again to use.", 3.5f);
                RefreshSeals();
                return;
            }
            var changed = new List<int>();
            string err = run.UseTalisman(i, -1, changed, out int gold);
            if (err != null) { Toast(err, 2f); AudioManager.Play(Sfx.Blocked); return; }
            AfterTalisman(t, changed, gold);
        }

        void Firecracker(int tile)
        {
            if (tile < 0) return;
            int idx = armedTalisman;
            var changed = new List<int>();
            string err = run.UseTalisman(idx, tile, changed, out int gold);
            if (err != null) { Toast(err, 2f); return; }
            Vector2 at = ToFly(cam.WorldToScreenPoint(boardRoot.TransformPoint(boardPos[tile])));
            StartCoroutine(Callout("BOOM!", at, MultCol, 34, 0.35f));
            StartCoroutine(Burst(at, EmberCol, 14));
            StartCoroutine(Shake(0.3f));
            foreach (int c in changed) views[c].Vanish(true);
            AfterTalisman(Talisman.Firecracker, new List<int>(), gold);
            AudioManager.Play(Sfx.Bomb, 0f);
            AudioManager.Vibrate();
        }

        void AfterTalisman(Talisman t, List<int> changed, int gold)
        {
            arm = Arm.None; armedTalisman = -1; selectedSeal = -1;
            shown.Clear(); shown.AddRange(run.Tray);
            shownEnh.Clear(); shownEnh.AddRange(run.TrayEnh);
            DrawTray();
            RefreshLooks();
            foreach (int c in changed) views[c].Pop();
            RefreshSeals();
            BuildShelf();
            RefreshHud();
            if (gold > 0) GoldPop(gold);
            switch (t)
            {
                case Talisman.Firecracker: Say("BOOM! Cleaned that right up.", Mood.Smug, 2f, true); break;
                case Talisman.EmberBrush: AudioManager.Play(Sfx.Wild, 0f); Say("Ember everywhere. Hot hot hot.", Mood.Happy, 2f, true); break;
                case Talisman.JadeSeal: AudioManager.Play(Sfx.Sweep, 0f); Say("Jade! Polished and ready.", Mood.Happy, 2f, true); break;
                case Talisman.GoldenTouch: AudioManager.Play(Sfx.Earn, 0f); Say("Gold tiles! Score them, get paid.", Mood.Smug, 2f, true); break;
                case Talisman.HourglassSand:
                    AudioManager.Play(Sfx.Wild, 0f); Say("Five more draws. Don't waste them.", Mood.Happy, 2f, true);
                    StartCoroutine(FloatText("+5 DRAWS", ToFly(Scr(drawsText.rectTransform)) + Vector2.down * 22f, ChipsCol, 16, 40f));
                    break;
                case Talisman.GildedInk:
                    {
                        AudioManager.Play(Sfx.Earn, 0f);
                        var g = run.LastGilded;
                        int gi = g != null ? run.Jokers.IndexOf(g) : -1;
                        if (gi >= 0 && gi < jokerViews.Count) { StartCoroutine(Bump(jokerViews[gi], 1.25f)); StartCoroutine(Burst(ToFly(Scr(jokerViews[gi])), GoldTitle, 12)); }
                        Say(g != null ? g.Def.Name + " is " + RunState.EditionNames[(int)g.Edition] + " now. Fancy." : "Gilded!", Mood.Smug, 2.4f, true);
                    }
                    break;
                case Talisman.ThunderDrum:
                    AudioManager.Play(Sfx.Bomb, 0f); StartCoroutine(Shake(0.2f));
                    Say("Chain x" + (run.Chain + 1) + " on your next meld!", Mood.Happy, 2.2f, true);
                    break;
            }
            if (run.RoundComplete) { busy = true; StartCoroutine(AfterBoardCleared()); }
            else if (run.Over) RunOver("Out of tiles");
        }

        IEnumerator AfterBoardCleared() { yield return new WaitForSeconds(0.5f); RoundWon(); }

        // ================================================================ round flow
        IEnumerator HandIntro()
        {
            yield return new WaitForSeconds(0.05f);
            var g = RunState.Def(run.Guardian);
            Vector2 mid = ToFly(Scr(center)) + new Vector2(0, 16);
            var card = R("Intro", fly, Center, mid, new Vector2(320, g != null ? 188 : 150));
            Sp(card, "panel_lacquer");
            var cg = card.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false;
            var wind = R("Wind", card, new Vector2(0, 0.5f), new Vector2(46, g != null ? 22 : 8), new Vector2(46, 60));
            var wi = wind.gameObject.AddComponent<Image>(); wi.sprite = TileArt.Face(27 + Mathf.Min(run.Wind, 3)); wi.preserveAspect = true; wi.raycastTarget = false;
            T(card, run.RoundTitle.ToUpperInvariant(), TileArt.CinzelBold, 17, GoldTitle, new Vector2(0.5f, 1), new Vector2(30, -30), new Vector2(220, 26));
            T(card, "Score at least", TileArt.InterSemi, 11, Muted, new Vector2(0.5f, 1), new Vector2(30, -56), new Vector2(220, 16));
            T(card, run.Target.ToString("N0"), TileArt.CinzelBold, 30, Ivory, new Vector2(0.5f, 1), new Vector2(30, -84), new Vector2(220, 38));
            T(card, run.DrawsPerHand + " draws   ·   " + run.DiscardsPerHand + " discards   ·   reward $" + (g != null ? 5 : 3), TileArt.InterBold, 10.5f, GoldLight, new Vector2(0.5f, 1), new Vector2(30, -114), new Vector2(230, 16));
            if (g != null)
            {
                var rib = R("Guardian", card, new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(276, 40));
                Sp(rib, "pill_mult");
                T(rib, g.Name.ToUpperInvariant(), TileArt.CinzelBold, 12, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, 7), new Vector2(260, 16));
                T(rib, g.Rule, TileArt.InterBold, 10.5f, GameUI.Hex("#f8dcd2"), new Vector2(0.5f, 0.5f), new Vector2(0, -8), new Vector2(260, 14));
                Say(g.Taunt == "..." ? "Stone Face doesn't talk. Chains won't help here." : g.Name + ": \"" + g.Taunt + "\"", Mood.Shock, 4f, true);
                AudioManager.Play(Sfx.Arm, 0f);
            }
            else if (run.Round == 1) Say(Any(LinesRunStart), Mood.Happy, 4f, true);
            else Say(Any(LinesHandStart), Mood.Smug, 3f, true);
            for (float t = 0; t < 0.18f; t += Time.deltaTime) { float k = t / 0.18f; card.localScale = Vector3.one * Mathf.Lerp(0.7f, 1f, k); cg.alpha = k; yield return null; }
            card.localScale = Vector3.one; cg.alpha = 1;
            yield return new WaitForSeconds(g != null ? 2.2f : 1.4f);
            for (float t = 0; t < 0.25f; t += Time.deltaTime) { float k = t / 0.25f; cg.alpha = 1 - k; card.anchoredPosition = mid + new Vector2(0, 30 * k); yield return null; }
            Destroy(card.gameObject);
        }

        void RoundWon()
        {
            AudioManager.Play(Sfx.Win, 0f);
            AudioManager.Vibrate();
            busy = true;
            foreach (var v in views) if (v.gameObject.activeSelf) v.Vanish(true);
            Say(Any(LinesWon), Mood.Happy, 3f, true);
            StartCoroutine(CashOutScreen());
        }

        /// <summary>Balatro-style cash out: each payout line ticks in, then on to the Tea House.</summary>
        IEnumerator CashOutScreen()
        {
            yield return new WaitForSeconds(0.6f);
            lastPayout = run.CashOut();
            var card = OpenOverlay(new Vector2(360, 150 + 30 * lastPayout.Count), "panel_lacquer");
            T(card, run.RoundTitle.ToUpperInvariant(), TileArt.CinzelSemi, 11, GoldLight, new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(290, 16));
            T(card, "HAND CLEARED", TileArt.CinzelBold, 24, GoldTitle, new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(290, 32));
            int total = 0;
            for (int i = 0; i < lastPayout.Count; i++)
            {
                var (label, amount) = lastPayout[i];
                total += amount;
                float y = -92 - 30 * i;
                var row = R("Row", card, new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(276, 26));
                Sp(row, "inset");
                T(row, label, TileArt.InterSemi, 13, Ivory, new Vector2(0, 0.5f), new Vector2(84, 0), new Vector2(150, 22), TextAnchor.MiddleLeft);
                T(row, "+$" + amount, TileArt.CinzelBold, 15, GoldTitle, new Vector2(1, 0.5f), new Vector2(-40, 0), new Vector2(70, 22), TextAnchor.MiddleRight);
                row.localScale = Vector3.zero;
                StartCoroutine(PopIn(row, 0.12f * i));
            }
            var btn = Btn(card, "TEA HOUSE   $" + run.Gold, "btn_gold", Ink, new Vector2(0.5f, 0), new Vector2(0, 38), new Vector2(220, 48), () => { CloseOverlay(); ShowShop(); });
            btn.localScale = Vector3.zero;
            for (int i = 0; i < lastPayout.Count; i++) { yield return new WaitForSeconds(0.12f); AudioManager.Play(Sfx.Earn, 0.05f); }
            StartCoroutine(PopIn(btn, 0.1f));
        }

        void RunOver(string title)
        {
            busy = true;
            arm = Arm.None;
            AudioManager.Play(Sfx.Lose, 0f);
            bool tray = title.StartsWith("Tray");
            Say(Any(tray ? LinesLostTray : LinesLostDraws), Mood.Sad, 6f, true);
            string why = tray ? "No meld for the last tile." : title.StartsWith("Out of draws") ? "The target was " + run.Target.ToString("N0") + "." : "The board ran out before the target.";
            Modal(title, why, Mood.Sad,
                new[] { ("Reached", run.RoundTitle), ("Total score", run.TotalScore.ToString("N0")), ("Best meld", run.BestMeld > 0 ? run.BestMeldName + " " + run.BestMeld.ToString("N0") : "-") },
                ("NEW RUN", "btn_gold", (Action)(() => { CloseOverlay(); NewRun(); })),
                ("MAIN MENU", "btn_ink", (Action)(() => { CloseOverlay(); game.ShowMainMenu(); })));
        }

        void RunWon()
        {
            busy = true;
            AudioManager.Play(Sfx.Win, 0f);
            AudioManager.Vibrate();
            StartCoroutine(Shake(0.5f));
            Say("You beat the Jade Emperor! I'm... actually impressed.", Mood.Happy, 6f, true);
            Modal("Run complete!", "All four Winds cleared.", Mood.Happy,
                new[] { ("Total score", run.TotalScore.ToString("N0")), ("Best meld", run.BestMeldName + " " + run.BestMeld.ToString("N0")), ("Jokers", run.Jokers.Count.ToString()) },
                ("NEW RUN", "btn_gold", (Action)(() => { CloseOverlay(); NewRun(); })),
                ("MAIN MENU", "btn_ink", (Action)(() => { CloseOverlay(); game.ShowMainMenu(); })));
        }

        public void Pause()
        {
            if (!active || overlay.gameObject.activeSelf) return;
            Disarm();
            Modal("Paused", run.RoundTitle, Mood.Smug,
                new[] { ("Score", run.Score.ToString("N0") + " / " + run.Target.ToString("N0")), ("Draws left", run.Draws.ToString()), ("Discards left", run.Discards.ToString()) },
                ("RESUME", "btn_gold", (Action)CloseOverlay),
                ("HOW TO PLAY", "btn_ink", (Action)(() => { CloseOverlay(); ShowRules(); })),
                ("ABANDON RUN", "btn_red", (Action)(() => { CloseOverlay(); game.ShowMainMenu(); })));
        }

        // ================================================================ Zhong's Tea House
        void ShowShop()
        {
            shopSelected = -1;
            OpenOverlay(Vector2.zero, null);
            RefreshShop();
            Say(Any(LinesShop), Mood.Smug, 3.5f, true);
        }

        void RefreshShop()
        {
            foreach (Transform c in overlay) if (c.name != "Dim") Destroy(c.gameObject);
            var root = GameUI.Stretch("Shop", overlay);
            root.offsetMin = new Vector2(12, 8); root.offsetMax = new Vector2(-12, -8);

            // top bar: Zhong, title, gold, next hand
            var top = R("Top", root, new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(0, 54), new Vector2(0.5f, 0.5f));
            top.anchorMin = new Vector2(0, 1); top.anchorMax = new Vector2(1, 1); top.sizeDelta = new Vector2(0, 54);
            Sp(top, "panel_lacquer");
            var face = R("Zhong", top, new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(30, 39));
            var fi = face.gameObject.AddComponent<Image>(); fi.sprite = TileArt.Face(31); fi.preserveAspect = true; fi.raycastTarget = false;
            var title = T(top, "ZHONG'S TEA HOUSE", TileArt.CinzelBold, 18, GoldTitle, new Vector2(0, 0.5f), new Vector2(56, 7), new Vector2(300, 24), TextAnchor.MiddleLeft);
            title.rectTransform.pivot = new Vector2(0, 0.5f);
            var sub = Fit(T(top, shopLine ?? "Buy, sell and arrange: Jokers fire in order.", TileArt.InterSemi, 10.5f, GoldLight, new Vector2(0, 0.5f), new Vector2(56, -11), new Vector2(400, 14), TextAnchor.MiddleLeft), 7, 11);
            shopSub = sub;
            sub.rectTransform.pivot = new Vector2(0, 0.5f);
            Btn(top, "NEXT HAND", "btn_gold", Ink, new Vector2(1, 0.5f), new Vector2(-86, 0), new Vector2(156, 42), NextRound);
            var gp = R("Gold", top, new Vector2(1, 0.5f), new Vector2(-220, 0), new Vector2(84, 38));
            Sp(gp, "pill_dark");
            Sp(R("Coin", gp, new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(20, 20)), "icon_coin", null, false);
            T(gp, "$" + run.Gold, TileArt.CinzelBold, 18, GoldTitle, Center, new Vector2(10, 1), new Vector2(56, 28));

            // left: for sale
            var sale = R("Sale", root, new Vector2(0, 1), new Vector2(0, -64), new Vector2(470, 300), new Vector2(0, 1));
            Sp(sale, "panel_ink");
            // narrow safe areas (notches): shrink both panels together so they never overlap
            float fit = Mathf.Clamp((safe.rect.width - 24f) / 850f, 0.6f, 1f);
            sale.localScale = Vector3.one * fit;
            T(sale, "FOR SALE", TileArt.CinzelBold, 13, Ivory, new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(200, 18));
            int n = run.Shop.Count;
            const float cw = 104f, ch = 180f, cg = 8f;
            float x0 = -((n - 1) * (cw + cg)) / 2f;
            for (int i = 0; i < n; i++)
            {
                var item = run.Shop[i];
                var pos = new Vector2(x0 + i * (cw + cg), -38 - ch / 2f);
                var card = ItemCard(sale, item, pos, new Vector2(cw, ch), new Vector2(0.5f, 1));
                if (item.Sold) card.GetComponent<Image>().color = new Color(1, 1, 1, 0.3f);
                if (!item.Sold && !item.IsScroll && !item.IsTalisman && !item.IsRack)
                {
                    var gain = run.ResonanceIfBought(item.Joker);
                    if (gain.Count > 0)
                    {
                        // this Joker would switch a resonance on (or up): say so right on the card
                        var hp = R("ResHint", sale, new Vector2(0.5f, 1), new Vector2(pos.x, -38), new Vector2(cw - 6, 17));
                        Sp(hp, "tag", ResColor(gain[0].Value));
                        string ht = "MAKES " + gain[0].Key + " " + RunState.ResLabel(gain[0].Value) + (gain.Count > 1 ? " +" + (gain.Count - 1) : "");
                        var tt = T(hp, ht, TileArt.InterBold, 8.5f, Ink, Center, Vector2.zero, new Vector2(cw - 10, 14));
                        tt.resizeTextForBestFit = true; tt.resizeTextMinSize = 6; tt.resizeTextMaxSize = 9;
                        string why = string.Join("\n", gain.ConvertAll(g => g.Key + " " + RunState.ResLabel(g.Value) + ": " + RunState.ResDesc(g.Key, g.Value)).ToArray());
                        GameUI.Clickable(hp, () => Toast("Buying this Resonates:\n" + why, 4f));
                    }
                }
                bool afford = run.Gold >= item.Price;
                int idx = i;
                Btn(sale, item.Sold ? "SOLD" : "BUY  $" + item.Price, item.Sold || !afford ? "btn_ink" : "btn_gold", item.Sold || !afford ? Muted : Ink,
                    new Vector2(0.5f, 1), new Vector2(pos.x, -38 - ch - 22), new Vector2(cw - 4, 34), item.Sold ? (Action)null : () => BuyItem(idx));
            }
            Btn(sale, "REROLL  $" + run.RerollCost, run.CanReroll ? "btn_jade" : "btn_ink", run.CanReroll ? Color.white : Muted,
                new Vector2(0.5f, 0), new Vector2(0, 21), new Vector2(170, 34), RerollShop);

            // right: your jokers, rack, talismans
            var mine = R("Mine", root, new Vector2(1, 1), new Vector2(0, -64), new Vector2(336, 300), new Vector2(1, 1));
            Sp(mine, "panel_ink");
            mine.localScale = Vector3.one * fit;
            T(mine, "YOUR JOKERS  " + run.Jokers.Count + "/" + RunState.MaxJokers + "  ·  FIRE LEFT TO RIGHT", TileArt.InterBold, 9, Gold, new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(320, 12));
            const float jw = 60f, jh = 84f, jg = 5f;
            float jx0 = -((RunState.MaxJokers - 1) * (jw + jg)) / 2f;
            for (int i = 0; i < RunState.MaxJokers; i++)
            {
                var pos = new Vector2(jx0 + i * (jw + jg), -34 - jh / 2f);
                if (i >= run.Jokers.Count) { Sp(R("Empty", mine, new Vector2(0.5f, 1), pos, new Vector2(jw, jh)), "card_empty"); continue; }
                var card = JokerCard(mine, run.Jokers[i], pos, new Vector2(jw, jh), i == shopSelected, new Vector2(0.5f, 1));
                int k = i;
                GameUI.Clickable(card, () => { shopSelected = shopSelected == k ? -1 : k; RefreshShop(); if (shopSelected >= 0) Toast(JokerBlurb(run.Jokers[k]), 3.5f); });
            }
            if (shopSelected >= 0 && shopSelected < run.Jokers.Count)
            {
                Btn(mine, "<", "btn_ink", GoldLight, new Vector2(0.5f, 1), new Vector2(-104, -146), new Vector2(56, 34), () => MoveSelected(-1));
                Btn(mine, ">", "btn_ink", GoldLight, new Vector2(0.5f, 1), new Vector2(-42, -146), new Vector2(56, 34), () => MoveSelected(1));
                Btn(mine, "SELL  $" + run.Jokers[shopSelected].SellValue, "btn_red", Color.white, new Vector2(0.5f, 1), new Vector2(64, -146), new Vector2(140, 34), SellSelected);
            }
            else
            {
                var rr = R("Resonance", mine, new Vector2(0.5f, 1), new Vector2(0, -144), new Vector2(312, 20));
                ResonancePills(rr, 312f, 4);
            }

            T(mine, "YOUR RACK  " + run.Rack.Count + " SLOTS", TileArt.InterBold, 9, Gold, new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(320, 12));
            var rk = R("Rack", mine, new Vector2(0.5f, 1), new Vector2(0, -206), new Vector2(312, 52));
            Sp(rk, "rack");
            float sw = 30, sg = 5, sx0 = -((run.Rack.Count - 1) * (sw + sg)) / 2f;
            for (int i = 0; i < run.Rack.Count; i++)
            {
                var sl = R("Slot", rk, Center, new Vector2(sx0 + i * (sw + sg), 1), new Vector2(sw, 38));
                Sp(sl, "slot");
                if (run.Rack[i] != SlotKind.Plain)
                {
                    Sp(R("Rim", sl, Center, Vector2.zero, new Vector2(sw + 4, 42)), "card_select", SlotTints[(int)run.Rack[i]]);
                    Sp(R("Gem", sl, Center, Vector2.zero, new Vector2(12, 12)), "gem", SlotTints[(int)run.Rack[i]], false);
                }
            }

            T(mine, "TALISMANS", TileArt.InterBold, 9, Gold, new Vector2(0.5f, 1), new Vector2(0, -248), new Vector2(120, 12));
            for (int i = 0; i < run.TalismanSlots; i++)
            {
                var s2 = R("Seal", mine, new Vector2(0.5f, 1), new Vector2(-(run.TalismanSlots - 1) * 23 + i * 46, -274), new Vector2(36, 36));
                bool has = i < run.Talismans.Count;
                Sp(s2, has ? "seal" : "seal_empty", null, false);
                if (has)
                {
                    Sp(R("Icon", s2, Center, Vector2.zero, new Vector2(18, 18)), TalismanIcons[(int)run.Talismans[i]], null, false);
                    int k = i; GameUI.Clickable(s2, () => Toast(RunState.TalismanNames[(int)run.Talismans[k]] + ": " + RunState.TalismanDescs[(int)run.Talismans[k]], 3f));
                }
            }
        }

        void BuyItem(int i)
        {
            var item = run.Shop[i];
            bool scroll = item.IsScroll, tal = item.IsTalisman;
            var gain = !scroll && !tal && !item.IsRack ? run.ResonanceIfBought(item.Joker) : new List<KeyValuePair<string, int>>();
            string err = run.Buy(i);
            if (err != null) { Toast(err, 2f); AudioManager.Play(Sfx.Blocked); if (err.StartsWith("Not enough")) Say(Any(LinesBroke), Mood.Sad, 2.4f, true); return; }
            AudioManager.Play(Sfx.Earn, 0f);
            if (gain.Count > 0)
            {
                Say("Resonance! " + gain[0].Key + " " + RunState.ResLabel(gain[0].Value) + ": " + RunState.ResDesc(gain[0].Key, gain[0].Value), Mood.Smug, 3.6f, true);
                AudioManager.Play(Sfx.Wild, 0.05f);
            }
            else Say(item.IsRack ? "A finer rack for a finer player." : Any(scroll ? LinesScroll : tal ? LinesTalisman : LinesBuy), Mood.Happy, 2.4f, true);
            BuildShelf(); RefreshSeals();
            if (gain.Count > 0) BuildSlots();   // HOARD II adds a slot
            if (item.IsRack) BuildSlots();
            RefreshShop();
        }

        void SellSelected()
        {
            if (shopSelected < 0 || shopSelected >= run.Jokers.Count) return;
            run.Sell(shopSelected);
            shopSelected = -1;
            AudioManager.Play(Sfx.Undo, 0f);
            Say(Any(LinesSell), Mood.Smug, 2.2f, true);
            BuildShelf();
            RefreshShop();
        }

        void MoveSelected(int dir)
        {
            if (shopSelected < 0) return;
            shopSelected = run.Move(shopSelected, dir);
            AudioManager.Play(Sfx.Tap, 0f);
            BuildShelf();
            RefreshShop();
        }

        void RerollShop()
        {
            if (!run.Reroll()) { Toast("Not enough gold to reroll", 2f); AudioManager.Play(Sfx.Blocked); Say(Any(LinesBroke), Mood.Sad, 2.4f, true); return; }
            AudioManager.Play(Sfx.Shuffle, 0f);
            RefreshShop();
        }

        void NextRound()
        {
            CloseOverlay();
            StartRound(run.Round + 1);
        }

        // ================================================================ how to play
        void ShowRules()
        {
            var card = OpenOverlay(new Vector2(756, 360), "panel_ink");
            T(card, "HOW TO PLAY", TileArt.CinzelBold, 20, GoldTitle, new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(300, 28));
            var leftCol = R("Melds", card, new Vector2(0, 1), new Vector2(194, -190), new Vector2(356, 300));
            T(leftCol, "MELDS  (Chips x Mult)", TileArt.InterBold, 10, Gold, new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(340, 14));
            int[][] examples = { new[] { 13, 13 }, new[] { 2, 3, 4 }, new[] { 27, 28, 29 }, new[] { 31, 32, 33 } };
            for (int m = 0; m < 4; m++)
            {
                var row = R("Meld" + m, leftCol, new Vector2(0.5f, 1), new Vector2(0, -44 - m * 50), new Vector2(348, 44));
                Sp(row, "inset");
                for (int k = 0; k < examples[m].Length; k++)
                {
                    var ti = R("Tile", row, new Vector2(0, 0.5f), new Vector2(22 + k * 25, 0), new Vector2(24, 32));
                    var im = ti.gameObject.AddComponent<Image>(); im.sprite = TileArt.Face(examples[m][k]); im.preserveAspect = true; im.raycastTarget = false;
                }
                var meld = (Meld)m;
                T(row, RunState.MeldNames[m] + "  <size=10>LV " + run.MeldLevel[m] + "</size>", TileArt.CinzelBold, 13, MeldCol[m], new Vector2(0, 0.5f), new Vector2(165, 8), new Vector2(150, 18), TextAnchor.MiddleLeft);
                T(row, RunState.MeldDescs[m], TileArt.InterSemi, 10, Muted, new Vector2(0, 0.5f), new Vector2(165, -9), new Vector2(150, 14), TextAnchor.MiddleLeft);
                var pr = R("Score", row, new Vector2(1, 0.5f), new Vector2(-38, 0), new Vector2(64, 26));
                Sp(pr, "pill_dark");
                T(pr, run.MeldBaseChips(meld) + " x " + run.MeldBaseMult(meld), TileArt.CinzelBold, 11, Ivory, Center, Vector2.zero, new Vector2(62, 20));
            }
            var rightCol = R("Rules", card, new Vector2(1, 1), new Vector2(-194, -186), new Vector2(356, 300));
            float y = -4;
            Para(rightCol, "Tap a free tile: it flies into your <b>rack</b>. If it completes a meld there, the meld clears and scores. A full rack with no meld ends the run.", ref y, 42);
            Para(rightCol, "<color=#93b9ea><b>Chips</b></color> = meld + tile values. <color=#f08f76><b>Mult</b></color> = meld + 1 per tile left waiting. <b>Pure</b> (one suit) x2. <b>Chain</b> (melds back-to-back) x2, x3...", ref y, 42);
            Para(rightCol, "Limited <b>draws</b> and 2 <b>discards</b> per hand. <b>Tip:</b> don't just pair as you go. Hold tiles that have partners, then clear melds back-to-back.", ref y, 42);
            Para(rightCol, "<color=#f0cd6c><b>Jokers</b></color> fire in order after each meld. <color=#7fd3ad>Jade</color>, <color=#f0985e>Ember</color>, <color=#f3d57c>Gold</color> tiles and special <b>rack slots</b> add bonuses. <color=#efc865>Talismans</color> are one-use tricks.", ref y, 42);
            Para(rightCol, "Every third hand is a <color=#f08f76><b>Guardian</b></color> with a nasty rule.", ref y, 18);
            Para(rightCol, "<color=#f0cd6c><b>Resonance</b></color>: Jokers that share a tag power each other up. 2 of a tag = II, 3 = III.", ref y, 30);
            Btn(card, "GOT IT", "btn_gold", Ink, new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(180, 42), ShowStarter);
        }

        void Para(RectTransform card, string text, ref float y, float h)
        {
            var t = T(card, text, TileArt.InterSemi, 11, Ivory, new Vector2(0.5f, 1), new Vector2(0, y - h / 2), new Vector2(350, h), TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.supportRichText = true; t.lineSpacing = 1.05f;
            y -= h + 6;
        }

        // ================================================================ modal helper
        RectTransform OpenOverlay(Vector2 size, string panel)
        {
            overlay.gameObject.SetActive(true);
            hostUntil = 0f; if (hostGroup != null) hostGroup.alpha = 0f;   // modals have their own Zhong: never two
            foreach (Transform c in overlay) if (c.name != "Dim") Destroy(c.gameObject);
            if (panel == null) return overlay;
            var card = R("Card", overlay, Center, new Vector2(0, -6), size);
            Sp(card, panel);
            card.gameObject.GetComponent<Image>().raycastTarget = true;
            card.localScale = Vector3.one * 0.9f;
            StartCoroutine(PopIn(card, 0f));
            return card;
        }

        void CloseOverlay()
        {
            shopSub = null; shopLine = null;
            if (overlay == null) return;
            foreach (Transform c in overlay) if (c.name != "Dim") Destroy(c.gameObject);
            overlay.gameObject.SetActive(false);
        }

        void Modal(string title, string body, Mood mood, (string k, string v)[] stats, params (string label, string sprite, Action act)[] buttons)
        {
            float h = 92 + 32 * Mathf.Max(1, stats.Length) + 76;
            var card = OpenOverlay(new Vector2(440, h), "panel_ink");
            var face = R("Zhong", card, new Vector2(0.5f, 1), new Vector2(0, 4), new Vector2(40, 52));
            var fi = face.gameObject.AddComponent<Image>(); fi.sprite = TileArt.Face(31); fi.preserveAspect = true; fi.raycastTarget = false;
            T(card, title, TileArt.CinzelBold, 22, GoldTitle, new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(400, 30));
            Fit(T(card, body, TileArt.InterSemi, 12.5f, Muted, new Vector2(0.5f, 1), new Vector2(0, -75), new Vector2(400, 18)), 9, 13);
            float y = -104;
            foreach (var (k, v) in stats)
            {
                var row = R("Stat", card, new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(380, 26));
                Sp(row, "inset");
                T(row, k, TileArt.InterSemi, 12, Muted, new Vector2(0, 0.5f), new Vector2(84, 0), new Vector2(150, 22), TextAnchor.MiddleLeft);
                Fit(T(row, v, TileArt.CinzelBold, 13, Ivory, new Vector2(1, 0.5f), new Vector2(-104, 0), new Vector2(190, 20), TextAnchor.MiddleRight), 9, 13);
                y -= 32;
            }
            float bw = buttons.Length >= 3 ? 128 : 170, gap = 10;
            float x0 = -((buttons.Length - 1) * (bw + gap)) / 2f;
            for (int i = 0; i < buttons.Length; i++)
            {
                var (label, sprite, act) = buttons[i];
                Btn(card, label, sprite, sprite == "btn_gold" ? Ink : Color.white, new Vector2(0.5f, 0), new Vector2(x0 + i * (bw + gap), 36), new Vector2(bw, 46), act);
            }
        }

        // ================================================================ Zhong + toasts
        void Say(string line, Mood mood, float seconds = 2.6f, bool force = false)
        {
            if (!force && Time.unscaledTime - lastSay < 3.5f) return;
            lastSay = Time.unscaledTime;
            
            if (overlay != null && overlay.gameObject.activeSelf)
            {
                shopLine = line;
                if (shopSub != null) { shopSub.text = line; shopSub.color = GoldLight; }
                return;
            }
            hostText.text = line;
            float w = Mathf.Min(250f, hostText.preferredWidth + 2);
            hostText.rectTransform.sizeDelta = new Vector2(w, 0);
            float h = Mathf.Max(36f, LayoutUtility.GetPreferredHeight(hostText.rectTransform) + 18f);
            hostBubble.sizeDelta = new Vector2(w + 28, h);
            hostUntil = Time.unscaledTime + seconds;
            StartCoroutine(Bump(hostFace.rectTransform, 1.15f));
        }

        void Toast(string msg, float seconds = 2.2f)
        {
            toastText.text = msg;
            float tw = Mathf.Min(372f, toastText.preferredWidth + 34);
            toastText.rectTransform.sizeDelta = new Vector2(tw - 26, 0);
            float th = Mathf.Max(32f, LayoutUtility.GetPreferredHeight(toastText.rectTransform) + 14f);
            toastText.rectTransform.sizeDelta = new Vector2(tw - 26, th - 8);
            toast.sizeDelta = new Vector2(tw, th);
            toastUntil = Time.unscaledTime + seconds;
        }

        void GoldPop(int amount)
        {
            StartCoroutine(FloatText("+$" + amount, ToFly(Scr(goldText.rectTransform)) + Vector2.down * 22f, GoldTitle, 17, 36f));
            StartCoroutine(Bump(goldText.transform.parent as RectTransform, 1.2f));
            AudioManager.Play(Sfx.Earn, 0.05f);
        }

        // ================================================================ HUD build (landscape)
        void BuildUI()
        {
            var go = new GameObject("RunUI", typeof(RectTransform));
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 11;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(844, 390);
            scaler.matchWidthOrHeight = 1f;
            scaler.referencePixelsPerUnit = 100;
            go.AddComponent<GraphicRaycaster>();
            if (FindAnyObjectByType<EventSystem>() == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            safe = GameUI.Stretch("Safe", go.transform);

            BuildLeftPanel();
            BuildRightPanel();
            center = GameUI.Stretch("Center", safe);
            center.offsetMin = new Vector2(216, 8); center.offsetMax = new Vector2(-212, -8);
            rack = R("Rack", center, new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(420, 92));
            Sp(rack, "rack");
            slotRow = R("Slots", rack, Center, new Vector2(0, 2), new Vector2(396, 72));

            fly = GameUI.Stretch("Fly", safe);

            // Zhong (the Red Dragon tile) + speech bubble, top-left of the board
            host = R("Zhong", center, new Vector2(0, 1), new Vector2(0, 0), new Vector2(360, 72), new Vector2(0, 1));
            hostGroup = host.gameObject.AddComponent<CanvasGroup>(); hostGroup.blocksRaycasts = false; hostGroup.alpha = 0;
            var face = R("Face", host, new Vector2(0, 1), new Vector2(20, -28), new Vector2(34, 44));
            hostFace = face.gameObject.AddComponent<Image>(); hostFace.sprite = TileArt.Face(31); hostFace.preserveAspect = true; hostFace.raycastTarget = false;
            hostBubble = R("Bubble", host, new Vector2(0, 1), new Vector2(46, -6), new Vector2(200, 40), new Vector2(0, 1));
            Sp(hostBubble, "bubble");
            var tail = R("Tail", hostBubble, new Vector2(0, 1), new Vector2(-6, -18), new Vector2(14, 14));
            Sp(tail, "bubble_tail", null, false);
            hostText = T(hostBubble, "", TileArt.InterSemi, 12f, InkText, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(240, 0), TextAnchor.MiddleLeft);
            hostText.rectTransform.pivot = new Vector2(0, 0.5f);
            hostText.horizontalOverflow = HorizontalWrapMode.Wrap; hostText.verticalOverflow = VerticalWrapMode.Overflow;

            overlay = GameUI.Stretch("Overlay", safe);
            var dim = R("Dim", overlay, Center, Vector2.zero, Vector2.zero);
            dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.sizeDelta = Vector2.zero;
            var di = dim.gameObject.AddComponent<Image>(); di.color = new Color(0.01f, 0.05f, 0.04f, 0.86f);
            overlay.gameObject.SetActive(false);
            host.SetParent(safe, true); host.SetAsLastSibling();

            toast = R("Toast", center, new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(300, 32));
            Sp(toast, "pill_dark");
            toastText = T(toast, "", TileArt.InterSemi, 12, Ivory, Center, Vector2.zero, new Vector2(346, 28));
            toastText.horizontalOverflow = HorizontalWrapMode.Wrap;
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>(); toastGroup.blocksRaycasts = false; toastGroup.alpha = 0;
            toast.SetParent(safe, true); toast.SetAsLastSibling();
            ApplySafeArea();
        }

        /// <summary>Left: the hand (wind, guardian rule, target), round score, Chips x Mult, draws, gold, discard, menu.</summary>
        void BuildLeftPanel()
        {
            leftPanel = R("Left", safe, new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(200, 374), new Vector2(0, 0.5f));
            Sp(leftPanel, "panel_ink");
            var blind = R("Blind", leftPanel, new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(190, 120), new Vector2(0.5f, 1));
            Sp(blind, "panel_lacquer");
            var wind = R("Wind", blind, new Vector2(0, 1), new Vector2(30, -36), new Vector2(34, 44));
            windImg = wind.gameObject.AddComponent<Image>(); windImg.preserveAspect = true; windImg.raycastTarget = false;
            titleText = Fit(T(blind, "", TileArt.CinzelBold, 14, GoldTitle, new Vector2(0, 1), new Vector2(56, -22), new Vector2(124, 20), TextAnchor.MiddleLeft), 9, 14);
            titleText.rectTransform.pivot = new Vector2(0, 0.5f);
            subText = Fit(T(blind, "", TileArt.InterBold, 9.5f, GoldLight, new Vector2(0, 1), new Vector2(56, -40), new Vector2(124, 14), TextAnchor.MiddleLeft), 7, 10);
            subText.rectTransform.pivot = new Vector2(0, 0.5f);
            ruleText = Fit(T(blind, "", TileArt.InterSemi, 9f, GameUI.Hex("#f6c2b2"), new Vector2(0, 1), new Vector2(56, -58), new Vector2(124, 24), TextAnchor.UpperLeft), 7, 9);
            ruleText.rectTransform.pivot = new Vector2(0, 0.5f); ruleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            T(blind, "SCORE AT LEAST", TileArt.InterBold, 8.5f, GoldLight, new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(170, 12));
            targetText = Fit(T(blind, "", TileArt.CinzelBold, 20, Ivory, new Vector2(0.5f, 0), new Vector2(0, 17), new Vector2(170, 26)), 11, 20);
            targetText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.5f);

            var well = R("Score", leftPanel, new Vector2(0.5f, 1), new Vector2(0, -156), new Vector2(188, 60));
            Sp(well, "inset");
            T(well, "ROUND SCORE", TileArt.InterBold, 8.5f, Muted, new Vector2(0.5f, 1), new Vector2(0, -9), new Vector2(170, 12));
            scoreText = Fit(T(well, "0", TileArt.CinzelBold, 24, Ivory, Center, new Vector2(0, 2), new Vector2(180, 30)), 12, 24);
            scoreText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.6f);
            var track = R("Track", well, new Vector2(0.5f, 0), new Vector2(0, 9), new Vector2(170, 9));
            Sp(track, "bar_track");
            var fillRt = R("Fill", track, new Vector2(0, 0), Vector2.zero, Vector2.zero, new Vector2(0, 0.5f));
            fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = new Vector2(0, 1); fillRt.offsetMin = Vector2.zero; fillRt.offsetMax = Vector2.zero;
            barFill = Sp(fillRt, "bar_fill");

            var chips = R("Chips", leftPanel, new Vector2(0.5f, 1), new Vector2(-47, -210), new Vector2(84, 36));
            Sp(chips, "pill_chips");
            chipsText = Fit(T(chips, "0", TileArt.CinzelBold, 18, Color.white, Center, new Vector2(0, 1), new Vector2(80, 30)), 10, 18);
            chipsText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.45f);
            T(leftPanel, "x", TileArt.CinzelBold, 16, GoldLight, new Vector2(0.5f, 1), new Vector2(0, -209), new Vector2(16, 24));
            var mult = R("Mult", leftPanel, new Vector2(0.5f, 1), new Vector2(47, -210), new Vector2(84, 36));
            Sp(mult, "pill_mult");
            multText = Fit(T(mult, "0", TileArt.CinzelBold, 18, Color.white, Center, new Vector2(0, 1), new Vector2(80, 30)), 10, 18);
            multText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.45f);

            var draws = R("Draws", leftPanel, new Vector2(0.5f, 1), new Vector2(-47, -254), new Vector2(88, 40));
            Sp(draws, "pill_dark");
            Sp(R("Icon", draws, new Vector2(0, 0.5f), new Vector2(17, 0), new Vector2(18, 18)), "icon_draw", null, false);
            drawsText = Fit(T(draws, "0", TileArt.CinzelBold, 18, Ivory, Center, new Vector2(10, 5), new Vector2(56, 22)), 10, 18);
            T(draws, "DRAWS", TileArt.InterBold, 7.5f, Muted, Center, new Vector2(10, -11), new Vector2(56, 10));
            var gold = R("Gold", leftPanel, new Vector2(0.5f, 1), new Vector2(47, -254), new Vector2(88, 40));
            Sp(gold, "pill_dark");
            Sp(R("Coin", gold, new Vector2(0, 0.5f), new Vector2(17, 0), new Vector2(20, 20)), "icon_coin", null, false);
            goldText = Fit(T(gold, "$4", TileArt.CinzelBold, 18, GoldTitle, Center, new Vector2(10, 5), new Vector2(56, 22)), 10, 18);
            T(gold, "GOLD", TileArt.InterBold, 7.5f, Muted, Center, new Vector2(10, -11), new Vector2(56, 10));

            discardBtn = R("Discard", leftPanel, new Vector2(0.5f, 1), new Vector2(0, -302), new Vector2(182, 44));
            discardImg = Sp(discardBtn, "btn_red");
            Sp(R("Icon", discardBtn, new Vector2(0, 0.5f), new Vector2(26, 2), new Vector2(18, 18)), "icon_discard", null, false);
            discardText = Fit(T(discardBtn, "DISCARD  3", TileArt.CinzelBold, 13, Color.white, Center, new Vector2(10, 2), new Vector2(140, 26)), 9, 13);
            GameUI.Clickable(discardBtn, OnDiscardButton);

            var menu = R("Menu", leftPanel, new Vector2(0, 0), new Vector2(26, 24), new Vector2(36, 36));
            Sp(menu, "btn_ink"); var mi = R("Icon", menu, Center, new Vector2(0, 1), new Vector2(16, 16)).gameObject.AddComponent<Image>(); mi.sprite = TileArt.UI("icon_menu"); mi.color = Gold; mi.raycastTarget = false;
            GameUI.Clickable(menu, Pause);
            var help = R("Help", leftPanel, new Vector2(0, 0), new Vector2(68, 24), new Vector2(36, 36));
            Sp(help, "btn_ink"); var hi = R("Icon", help, Center, new Vector2(0, 1), new Vector2(16, 16)).gameObject.AddComponent<Image>(); hi.sprite = TileArt.UI("icon_help"); hi.color = Gold; hi.raycastTarget = false;
            GameUI.Clickable(help, ShowRules);
            runText = Fit(T(leftPanel, "", TileArt.InterBold, 9, Muted, new Vector2(1, 0), new Vector2(-50, 24), new Vector2(96, 26), TextAnchor.MiddleRight), 7, 9);
            runText.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        /// <summary>Right: the Jokers (2 x 3 grid, fired in reading order) and the Talisman seals in the sixth cell.</summary>
        void BuildRightPanel()
        {
            rightPanel = R("Right", safe, new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(196, 374), new Vector2(1, 0.5f));
            Sp(rightPanel, "panel_ink");
            jokerCount = T(rightPanel, "JOKERS", TileArt.InterBold, 9.5f, Gold, new Vector2(0.5f, 1), new Vector2(0, -15), new Vector2(180, 14));
            shelf = R("Jokers", rightPanel, new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(170, 310), new Vector2(0.5f, 1));
            resRow = R("Resonance", rightPanel, new Vector2(0.5f, 0), new Vector2(0, 21), new Vector2(178, 20));
        }

        void ApplySafeArea()
        {
            lastSafe = Screen.safeArea; lastSafeW = Screen.width; lastSafeH = Screen.height;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            // wide phones scale by height; squarer screens (tablets) by width so both side panels always fit
            canvas.GetComponent<CanvasScaler>().matchWidthOrHeight = (float)Screen.width / Screen.height >= 844f / 390f ? 1f : 0f;
            Rect sa = Screen.safeArea;
            if (sa.xMax > Screen.width + 1 || sa.yMax > Screen.height + 1 || sa.width <= 0 || sa.height <= 0) sa = new Rect(0, 0, Screen.width, Screen.height);
            safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            if (run != null && active) FitCamera();
        }

        // ================================================================ HUD refresh
        void RefreshHud()
        {
            var g = RunState.Def(run.Guardian);
            windImg.sprite = TileArt.Face(27 + Mathf.Min(run.Wind, 3));
            titleText.text = RunState.WindNames[Mathf.Min(run.Wind, 3)].ToUpperInvariant() + " WIND";
            subText.text = g != null ? g.Name.ToUpperInvariant() : "HAND " + (run.Hand + 1) + " OF 3";
            subText.color = g != null ? MultCol : GoldLight;
            ruleText.text = g != null ? g.Rule : "";
            targetText.text = run.Target.ToString("N0");
            goldText.text = "$" + run.Gold;
            drawsText.text = run.Draws.ToString();
            bool discarding = arm == Arm.Discard;
            discardImg.sprite = S(discarding ? "btn_gold" : run.Discards > 0 ? "btn_red" : "btn_ink");
            discardText.text = discarding ? "CANCEL" : "DISCARD  " + run.Discards;
            discardText.color = discarding ? Ink : run.Discards > 0 ? Color.white : Muted;
            runText.text = "ROUND " + run.Round + " / " + RunState.TotalRounds;
            jokerCount.text = "JOKERS  " + run.Jokers.Count + " / " + RunState.MaxJokers;
        }

        void RefreshSeals()
        {
            for (int i = 0; i < seals.Count; i++)
            {
                bool has = i < run.Talismans.Count;
                seals[i].Find("Disc").GetComponent<Image>().sprite = S(has ? "seal" : "seal_empty");
                var icon = seals[i].Find("Icon").GetComponent<Image>();
                icon.enabled = has;
                if (has) icon.sprite = S(TalismanIcons[(int)run.Talismans[i]]);
            }
        }

        void SetReadout(int chips, float mult)
        {
            chipsText.text = chips.ToString();
            multText.text = mult % 1f == 0 ? mult.ToString("0") : mult.ToString("0.#");
        }

        static readonly Color[] SlotTints = { Color.white, GameUI.Hex("#8fe3bd"), GameUI.Hex("#f3a46e"), GameUI.Hex("#f3d57c") };

        void BuildSlots()
        {
            foreach (Transform c in slotRow) Destroy(c.gameObject);
            slotFrames.Clear(); slotBg.Clear(); slotTiles.Clear(); slotEnh.Clear();
            int n = run.Capacity;
            const float gap = 6f;
            float w = Mathf.Min(50f, (392f - (n - 1) * gap) / n), h = Mathf.Min(68f, w * 1.32f);
            float x0 = -((n - 1) * (w + gap)) / 2f;
            rack.sizeDelta = new Vector2(Mathf.Max(300f, n * (w + gap) - gap + 48f), rack.sizeDelta.y);   // the rack grows with its slots
            for (int i = 0; i < n; i++)
            {
                var f = R("Slot" + i, slotRow, Center, new Vector2(x0 + i * (w + gap), 0), new Vector2(w, h));
                var bg = Sp(f, "slot"); bg.raycastTarget = true;
                var kind = run.SlotAt(i);
                if (kind != SlotKind.Plain)
                {
                    // special slot: a coloured rim + a gem so it reads even when a tile sits in it
                    var rim = R("Rim", f, Center, Vector2.zero, new Vector2(w + 4, h + 4));
                    var ri = Sp(rim, "card_select", SlotTints[(int)kind]); ri.raycastTarget = false;
                    var gem = R("Gem", f, new Vector2(0.5f, 0), new Vector2(0, -4), new Vector2(11, 11));
                    Sp(gem, "gem", SlotTints[(int)kind], false);
                }
                var tile = R("Tile", f, Center, new Vector2(0, 1), new Vector2(w * 0.94f, h * 0.94f));
                var img = tile.gameObject.AddComponent<Image>(); img.preserveAspect = true; img.raycastTarget = false; img.enabled = false;
                var enh = R("Enh", f, Center, new Vector2(0, 1), new Vector2(w * 0.94f, h * 0.94f));
                var eimg = enh.gameObject.AddComponent<Image>(); eimg.sprite = TileArt.TileTint; eimg.preserveAspect = true; eimg.raycastTarget = false; eimg.enabled = false;
                int k = i; GameUI.Clickable(f, () => OnSlotTapped(k));
                var btn = f.GetComponent<Button>(); if (btn != null) btn.transition = Selectable.Transition.None;
                slotFrames.Add(f); slotBg.Add(bg); slotTiles.Add(img); slotEnh.Add(eimg);
            }
            DrawTray();
        }

        void DrawTray()
        {
            for (int i = 0; i < slotFrames.Count; i++)
            {
                var img = slotTiles[i];
                img.rectTransform.localScale = Vector3.one;
                img.color = Color.white;
                img.enabled = i < shown.Count;
                if (img.enabled) img.sprite = TileArt.Face(shown[i]);
                Enh e = i < shownEnh.Count ? shownEnh[i] : Enh.None;
                slotEnh[i].enabled = img.enabled && e != Enh.None;
                if (slotEnh[i].enabled) slotEnh[i].color = EnhTints[(int)e];
            }
        }

        /// <summary>The Joker grid: 2 columns x 3 rows, read left-to-right, top-to-bottom (that is the firing order).
        /// The sixth cell holds the two Talisman seals.</summary>
        void BuildShelf()
        {
            foreach (Transform c in shelf) Destroy(c.gameObject);
            jokerViews.Clear(); seals.Clear();
            const float w = 76f, h = 96f, gx = 10f, gy = 6f;
            for (int i = 0; i < 6; i++)
            {
                int col = i % 2, row = i / 2;
                var pos = new Vector2((col == 0 ? -1 : 1) * (w + gx) / 2f, -h / 2f - row * (h + gy));
                if (i == 5) { BuildSealCell(pos, new Vector2(w, h)); continue; }
                if (i >= run.Jokers.Count)
                {
                    var e = R("Empty", shelf, new Vector2(0.5f, 1), pos, new Vector2(w, h)); Sp(e, "card_empty");
                    T(e, (i + 1).ToString(), TileArt.CinzelBold, 18, new Color(0.89f, 0.74f, 0.38f, 0.3f), Center, Vector2.zero, new Vector2(40, 30));
                    continue;
                }
                var j = run.Jokers[i];
                var card = JokerCard(shelf, j, pos, new Vector2(w, h), false, new Vector2(0.5f, 1));
                string msg = JokerBlurb(j);
                GameUI.Clickable(card, () => Toast(msg, 3.5f));
                jokerViews.Add(card);
            }
            RefreshSeals();
            ResonancePills(resRow, 178f, 3);
        }

        /// <summary>A row of tappable pills for the active resonances (strongest first), or a hint when there are none.</summary>
        void ResonancePills(RectTransform row, float width, int max)
        {
            if (row == null) return;
            foreach (Transform c in row) Destroy(c.gameObject);
            var act = run.ActiveResonances();
            if (act.Count == 0)
            {
                var hint = T(row, "Match Joker tags to Resonate", TileArt.InterSemi, 8.5f, Muted, Center, Vector2.zero, new Vector2(width, 14));
                GameUI.Clickable(hint.rectTransform, () => Toast("Resonance: Jokers that share a tag power each other up. 2 of a tag = II, 3 = III.", 4f));
                return;
            }
            int n = Mathf.Min(max, act.Count);
            float pw = Mathf.Min(64f, (width - (n - 1) * 4f) / n);
            float x0 = -((n - 1) * (pw + 4f)) / 2f;
            for (int i = 0; i < n; i++)
            {
                string tag = act[i].Key; int lv = act[i].Value;
                var pill = R("Res" + tag, row, Center, new Vector2(x0 + i * (pw + 4f), 0), new Vector2(pw, 18));
                Sp(pill, "tag", ResColor(lv)).raycastTarget = true;
                var tt = T(pill, tag + " " + RunState.ResLabel(lv), TileArt.InterBold, 8, Ink, Center, Vector2.zero, new Vector2(pw - 4, 14));
                tt.resizeTextForBestFit = true; tt.resizeTextMinSize = 6; tt.resizeTextMaxSize = 8;
                string msg = tag + " " + RunState.ResLabel(lv) + ": " + RunState.ResDesc(tag, lv) + (lv < 3 ? "   (III: " + RunState.ResIII[System.Array.IndexOf(RunState.ResTags, tag)].TrimStart('.').Trim() + ")" : "");
                GameUI.Clickable(pill, () => Toast(msg, 4f));
            }
            if (act.Count > max)
            {
                string all = string.Join("  ·  ", act.ConvertAll(a => a.Key + " " + RunState.ResLabel(a.Value)).ToArray());
                var more = T(row, "+" + (act.Count - max), TileArt.InterBold, 9, GoldLight, Center, new Vector2(width / 2f + 6, 0), new Vector2(20, 14));
                GameUI.Clickable(more.rectTransform, () => Toast(all, 4f));
            }
        }

        void BuildSealCell(Vector2 pos, Vector2 size)
        {
            var cell = R("Talismans", shelf, new Vector2(0.5f, 1), pos, size);
            Sp(cell, "inset");
            T(cell, "TALISMANS", TileArt.InterBold, 7, Muted, new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(size.x, 10));
            int slots = run.TalismanSlots;
            float d = slots >= 3 ? 28f : 38f, step = slots >= 3 ? 29f : 40f, top = slots >= 3 ? 23f : 12f;
            for (int i = 0; i < slots; i++)
            {
                var s = R("Seal" + i, cell, Center, Vector2.zero, new Vector2(d, d));
                s.anchoredPosition = new Vector2(0, top - i * step);
                var glow = R("Glow", s, Center, Vector2.zero, new Vector2(d * 1.5f, d * 1.5f));
                Sp(glow, "seal_glow", null, false); glow.gameObject.SetActive(false);
                Sp(R("Disc", s, Center, Vector2.zero, new Vector2(d, d)), "seal", null, false);
                Sp(R("Icon", s, Center, Vector2.zero, new Vector2(d * 0.47f, d * 0.47f)), "icon_bomb", null, false);
                int k = i; GameUI.Clickable(s, () => OnSeal(k));
                seals.Add(s);
            }
        }

        // ================================================================ card widgets
        /// <summary>A Joker card: rarity frame, art (a tile face or a glyph medallion), name, live value, edition sheen.</summary>
        RectTransform JokerCard(Transform parent, Joker j, Vector2 pos, Vector2 size, bool selected, Vector2? anchor = null)
        {
            var def = j.Def;
            var an = anchor ?? Center;
            if (selected) Sp(R("Select", parent, an, pos, size + new Vector2(22, 22)), "card_select");
            var card = R("Joker", parent, an, pos, size);
            Sp(card, CardSprites[(int)def.Rarity]).raycastTarget = true;
            if (j.Edition != Mahjong.Edition.None) EditionSheen(card, j.Edition, size);
            float art = Mathf.Min(size.x * 0.56f, size.y * 0.42f);
            JokerArt(card, j.Id, new Vector2(0, size.y * 0.06f), art, RarityCol[(int)def.Rarity]);
            Fit(T(card, def.Name, TileArt.CinzelBold, 10, Ivory, new Vector2(0.5f, 0), new Vector2(0, 15), new Vector2(size.x - 10, 22)), 6, 10);
            string v = run.JokerValue(j);
            if (v.Length > 0)
            {
                bool ed = j.Edition != Mahjong.Edition.None;
                float pw = size.x - (ed ? 30f : 12f);
                var pill = R("Value", card, new Vector2(0.5f, 1), new Vector2(ed ? -8f : 0f, -11), new Vector2(pw, 14));
                Sp(pill, "pill_dark");
                Fit(T(pill, v, TileArt.InterBold, 8.5f, GoldLight, Center, Vector2.zero, new Vector2(pw - 4, 12)), 5, 9);
            }
            return card;
        }

        /// <summary>Edition: a soft sheen over the card plus a lettered badge in its top-right corner (F / H / P).</summary>
        void EditionSheen(RectTransform card, Edition e, Vector2 size)
        {
            var sh = R("Sheen", card, Center, Vector2.zero, size - new Vector2(6, 6));
            var im = Sp(sh, e == Mahjong.Edition.Foil ? "sheen_foil" : e == Mahjong.Edition.Holo ? "sheen_holo" : "sheen_poly", null, false);
            im.raycastTarget = false; im.color = new Color(1, 1, 1, 0.38f);   // a sheen, not a curtain: text must stay readable
            var badge = R("Edition", card, new Vector2(1, 1), new Vector2(-10, -10), new Vector2(17, 17));
            Sp(badge, "gem", EditionCol[(int)e], false).raycastTarget = false;
            T(badge, e == Mahjong.Edition.Foil ? "F" : e == Mahjong.Edition.Holo ? "H" : "P", TileArt.InterBold, 9, Ink, Center, new Vector2(0, 0), new Vector2(16, 14));
        }

        /// <summary>Card art: suit/honour Jokers show their tile; the rest a medallion with their glyph.</summary>
        void JokerArt(RectTransform card, JokerId id, Vector2 pos, float width, Color rim)
        {
            int tile = ArtTile(id);
            if (tile >= 0)
            {
                var t = R("Art", card, Center, pos, new Vector2(width * 0.8f, width * 1.04f));
                var im = t.gameObject.AddComponent<Image>(); im.sprite = TileArt.Face(tile); im.preserveAspect = true; im.raycastTarget = false;
                return;
            }
            var m = R("Art", card, Center, pos, new Vector2(width, width));
            Sp(m, "medal", null, false).raycastTarget = false;
            var g = T(m, Glyph(id), TileArt.CinzelBold, width * 0.36f, rim, Center, new Vector2(0, 1), new Vector2(width * 0.9f, width * 0.6f));
            g.resizeTextForBestFit = true; g.resizeTextMinSize = 8; g.resizeTextMaxSize = Mathf.RoundToInt(width * 0.36f);
        }

        static int ArtTile(JokerId id)
        {
            switch (id)
            {
                case JokerId.BambooGrove: return 17;
                case JokerId.FullMoon: return 0;
                case JokerId.TenThousand: return 18;
                case JokerId.TwinPines: return 10;
                case JokerId.LuckySevens: return 24;
                case JokerId.Abacus: return 8;
                case JokerId.FourWinds: return 27;
                case JokerId.DragonsEye: return 31;
                case JokerId.FengShui: return 28;
                case JokerId.AncestralShrine: return 32;
                case JokerId.Chowhound: return 13;
                case JokerId.PaperTiger: return 22;
                case JokerId.GappedBridge: return 4;
                case JokerId.MixedBlessing: return 21;
                case JokerId.HungryGhost: return 33;
                default: return -1;
            }
        }

        static string Glyph(JokerId id)
        {
            switch (id)
            {
                case JokerId.GoldenToad: return "$3";
                case JokerId.Lantern: return "+1";
                case JokerId.Gambler: return "+M";
                case JokerId.CleanSweep: return "x2";
                case JokerId.Momentum: return ">>";
                case JokerId.JadeRack: return "+1";
                case JokerId.Pressure: return "x3";
                case JokerId.PuristsBrush: return "x1.5";
                case JokerId.EchoChamber: return "x2!";
                case JokerId.EmperorsSeal: return "x1.5";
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
                case JokerId.InkStone: return "LV+";
                case JokerId.LuckyCat: return "$1";
                case JokerId.PatientMonk: return "+3";
                case JokerId.ThirdHand: return "+4";
                case JokerId.Scavenger: return "$1";
                case JokerId.BurningIncense: return "+C";
                case JokerId.Thrifty: return "$$";
                case JokerId.LastGasp: return "x3";
                case JokerId.Mirror: return "=>";
                case JokerId.LacquerCabinet: return "+3";
                case JokerId.Kiln: return "+M";
                case JokerId.TempleBell: return "+1D";
                case JokerId.KiteMaker: return "3:1";
                case JokerId.WindChime: return "+T";
                case JokerId.CharmCollector: return "xT";
                case JokerId.TeaMaster: return "+M";
                case JokerId.EmptyBowl: return "+12";
                case JokerId.SweptCourtyard: return "0:1";
                case JokerId.BountyHunter: return "$6";
                case JokerId.TrophyWall: return "+5";
                case JokerId.Gallery: return "x.4";
                case JokerId.JadeMerchant: return "$J";
                default: return "?";
            }
        }

        /// <summary>A shop card: type tag, archetype tags, art, name, description, flavor.</summary>
        RectTransform ItemCard(Transform parent, ShopItem item, Vector2 pos, Vector2 size, Vector2? anchor = null)
        {
            string tag, name, desc, flavor, tags = "", frame; Color tagCol;
            var card = R("Item", parent, anchor ?? Center, pos, size);
            if (item.IsRack)
            {
                frame = "card_uncommon"; tag = "RACK UPGRADE"; tagCol = GoldTitle; tags = "PERMANENT";
                name = RunState.RackUpNames[(int)item.Rack]; desc = RunState.RackUpDescs[(int)item.Rack];
                flavor = item.Rack == RackUp.AddSlot ? "Room for one more." : "Fills from the right.";
            }
            else if (item.IsTalisman)
            {
                int t = (int)item.Talisman;
                frame = "card_talisman"; tag = "TALISMAN"; tagCol = TalismanCol; tags = "ONE USE";
                name = RunState.TalismanNames[t]; desc = RunState.TalismanDescs[t]; flavor = TalismanFlavors[t];
            }
            else if (item.IsScroll)
            {
                int m = (int)item.Meld, lv = run.MeldLevel[m] + 1;
                frame = "card_scroll"; tag = "SCROLL"; tagCol = ChipsCol; tags = "LEVEL " + lv;
                name = RunState.MeldNames[m];
                desc = "Becomes " + RunState.MeldChipsAt(item.Meld, lv) + " Chips x " + RunState.MeldMultAt(item.Meld, lv) + " Mult";
                flavor = "Permanent for this run.";
            }
            else
            {
                var def = RunState.Def(item.Joker);
                frame = CardSprites[(int)def.Rarity]; tag = RarityNames[(int)def.Rarity] + " JOKER"; tagCol = RarityCol[(int)def.Rarity]; tags = def.Tags;
                name = def.Name; desc = def.Desc; flavor = def.Flavor;
            }
            Sp(card, frame).raycastTarget = true;
            Fit(T(card, tag, TileArt.InterBold, 8, tagCol, new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(size.x - 26, 12)), 6, 8);
            if (tags.Length > 0)
            {
                var tp = R("Tags", card, new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(Mathf.Min(size.x - 14, 12 + tags.Length * 5.2f), 13));
                Sp(tp, "pill_dark");
                Fit(T(tp, tags, TileArt.InterBold, 7.5f, TagColor(tags, tagCol), Center, Vector2.zero, new Vector2(tp.sizeDelta.x - 6, 11)), 5, 8);
            }
            if (item.IsRack)
            {
                var sl = R("Slot", card, new Vector2(0.5f, 1), new Vector2(0, -62), new Vector2(34, 44));
                Sp(sl, "slot");
                if (item.Rack == RackUp.AddSlot) T(sl, "+1", TileArt.CinzelBold, 16, GoldTitle, Center, Vector2.zero, new Vector2(34, 30));
                else
                {
                    Sp(R("Rim", sl, Center, Vector2.zero, new Vector2(38, 48)), "card_select", SlotTints[(int)item.Rack]);
                    Sp(R("Gem", sl, Center, Vector2.zero, new Vector2(14, 14)), "gem", SlotTints[(int)item.Rack], false);
                }
            }
            else if (item.IsTalisman)
            {
                var s = R("Seal", card, new Vector2(0.5f, 1), new Vector2(0, -62), new Vector2(46, 46));
                Sp(s, "seal", null, false);
                Sp(R("Icon", s, Center, Vector2.zero, new Vector2(22, 22)), TalismanIcons[(int)item.Talisman], null, false);
            }
            else if (item.IsScroll)
            {
                var row = R("Example", card, new Vector2(0.5f, 1), new Vector2(0, -62), new Vector2(80, 40));
                int[][] ex = { new[] { 13, 13 }, new[] { 2, 3, 4 }, new[] { 27, 28, 29 }, new[] { 31, 32, 33 } };
                var tiles = ex[(int)item.Meld];
                for (int k = 0; k < tiles.Length; k++)
                {
                    var ti = R("Tile", row, Center, new Vector2((k - (tiles.Length - 1) / 2f) * 24f, 0), new Vector2(24, 32));
                    var im = ti.gameObject.AddComponent<Image>(); im.sprite = TileArt.Face(tiles[k]); im.preserveAspect = true; im.raycastTarget = false;
                }
            }
            else JokerArt(card, item.Joker, new Vector2(0, size.y / 2f - 62), 42f, RarityCol[(int)RunState.Def(item.Joker).Rarity]);
            Fit(T(card, name, TileArt.CinzelBold, 13, Ivory, new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(size.x - 10, 17)), 8, 13);
            Fit(T(card, desc, TileArt.InterSemi, 9.5f, Ivory, new Vector2(0.5f, 1), new Vector2(0, -127), new Vector2(size.x - 12, 34)), 7, 10);
            bool ed = !item.IsScroll && !item.IsTalisman && !item.IsRack && item.Edition != Mahjong.Edition.None;
            if (ed) flavor = "";   // the edition bonus takes the flavour line
            var ft = Fit(T(card, flavor, TileArt.InterSemi, 8.5f, Muted, new Vector2(0.5f, 1), new Vector2(0, -159), new Vector2(size.x - 14, 22)), 6, 8);
            ft.fontStyle = FontStyle.Italic;
            if (ed)
            {
                EditionSheen(card, item.Edition, size);
                var et = T(card, RunState.EditionNames[(int)item.Edition] + ": " + RunState.EditionDescs[(int)item.Edition], TileArt.InterBold, 9, EditionCol[(int)item.Edition], new Vector2(0.5f, 1), new Vector2(0, -159), new Vector2(size.x - 10, 14));
                Fit(et, 6, 9); et.gameObject.AddComponent<Shadow>();
            }
            return card;
        }

        /// <summary>Text colour for a tag line. Tags share one style; only the item-type labels get their family colour.</summary>
        static Color TagColor(string tags, Color fallback)
        {
            if (tags.StartsWith("ONE USE")) return TalismanCol;
            if (tags.StartsWith("LEVEL")) return ChipsCol;
            if (tags.StartsWith("PERMANENT")) return GoldTitle;
            return GoldLight;
        }

        /// <summary>Resonance pill: gold leaf, brighter at III.</summary>
        static Color ResColor(int level) => level >= 3 ? GameUI.Hex("#f3d57c") : GameUI.Hex("#c9a24e");

        string JokerBlurb(Joker j)
        {
            string v = run.JokerValue(j);
            string ed = j.Edition != Mahjong.Edition.None ? "  [" + RunState.EditionNames[(int)j.Edition] + ": " + RunState.EditionDescs[(int)j.Edition] + "]" : "";
            string tg = j.Def.Tags.Length > 0 ? "  [" + j.Def.Tags + "]" : "";
            return j.Def.Name + ": " + j.Def.Desc + (v.Length > 0 ? "  (now " + v + ")" : "") + ed + tg;
        }

        // ================================================================ fx
        IEnumerator FloatText(string s, Vector2 at, Color color, float size, float rise)
        {
            var t = T(fly, s, TileArt.CinzelBold, size, color, Center, at, new Vector2(260, 40));
            var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.75f); o.effectDistance = new Vector2(1.5f, -1.5f);
            var rt = t.rectTransform;
            const float dur = 0.85f;
            for (float k = 0; k < dur; k += Time.deltaTime)
            {
                float e = k / dur;
                rt.anchoredPosition = at + Vector2.up * rise * (1 - (1 - e) * (1 - e));
                rt.localScale = Vector3.one * (e < 0.12f ? Mathf.Lerp(0.6f, 1.1f, e / 0.12f) : Mathf.Lerp(1.1f, 1f, Mathf.Clamp01((e - 0.12f) / 0.2f)));
                t.color = new Color(color.r, color.g, color.b, e < 0.65f ? 1 : 1 - (e - 0.65f) / 0.35f);
                yield return null;
            }
            Destroy(t.gameObject);
        }

        IEnumerator Callout(string s, Vector2 at, Color color, float size, float hold)
        {
            var t = T(fly, s, TileArt.CinzelBold, size, color, Center, at, new Vector2(380, 60));
            var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.1f, 0.02f, 0.02f, 0.85f); o.effectDistance = new Vector2(2, -2);
            t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -4);
            var rt = t.rectTransform;
            float total = hold + 0.4f;
            for (float k = 0; k < total; k += Time.deltaTime)
            {
                float pop = k < 0.12f ? Mathf.Lerp(0.4f, 1.18f, k / 0.12f) : k < 0.24f ? Mathf.Lerp(1.18f, 1f, (k - 0.12f) / 0.12f) : 1f;
                rt.localScale = Vector3.one * pop;
                rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(k * 9f) * 2.5f * Mathf.Clamp01(1 - k / total));
                t.color = new Color(color.r, color.g, color.b, k < hold ? 1 : 1 - (k - hold) / 0.4f);
                rt.anchoredPosition = at + Vector2.up * 10f * k;
                yield return null;
            }
            Destroy(t.gameObject);
        }

        IEnumerator Burst(Vector2 at, Color color, int n)
        {
            var parts = new List<(RectTransform rt, Vector2 v)>();
            for (int i = 0; i < n; i++)
            {
                var p = R("Spark", fly, Center, at, new Vector2(10, 10));
                var im = p.gameObject.AddComponent<Image>(); im.sprite = TileArt.Spark; im.color = color; im.raycastTarget = false;
                parts.Add((p, Random.insideUnitCircle.normalized * Random.Range(120f, 260f)));
            }
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                foreach (var (rt, v) in parts) { rt.anchoredPosition += v * Time.deltaTime * (1 - t * 1.6f); rt.localScale = Vector3.one * (1.6f - 2.6f * t); }
                yield return null;
            }
            foreach (var (rt, _) in parts) Destroy(rt.gameObject);
        }

        IEnumerator Pop(RectTransform rt)
        {
            var img = rt.GetComponent<Image>();
            const float dur = 0.24f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                rt.localScale = Vector3.one * (1f + 0.45f * k);
                img.color = new Color(1, 1, 1, 1 - k);
                yield return null;
            }
            rt.localScale = Vector3.one;
            img.color = Color.white;
        }

        IEnumerator PopIn(RectTransform rt, float delay)
        {
            if (rt == null) yield break;
            rt.localScale = Vector3.zero;
            for (float t = 0; t < delay; t += Time.deltaTime) yield return null;
            for (float t = 0; t < 0.2f; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                float k = t / 0.2f;
                rt.localScale = Vector3.one * (k < 0.7f ? Mathf.Lerp(0f, 1.08f, k / 0.7f) : Mathf.Lerp(1.08f, 1f, (k - 0.7f) / 0.3f));
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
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

        IEnumerator Wiggle(RectTransform rt)
        {
            const float dur = 0.25f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                if (rt == null) yield break;
                rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 50f) * 7f * (1 - t / dur));
                yield return null;
            }
            if (rt != null) rt.localRotation = Quaternion.identity;
        }

        IEnumerator Shake(float dur)
        {
            float amp = cam.orthographicSize * 0.025f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                cam.transform.position = camBase + (Vector3)(Random.insideUnitCircle * amp * (1 - t / dur));
                yield return null;
            }
            cam.transform.position = camBase;
        }

        // ================================================================ tiny UI helpers
        static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        static Sprite S(string name) => TileArt.Get("run/" + name);

        static RectTransform R(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        static Image Sp(RectTransform rt, string sprite, Color? color = null, bool sliced = true)
        {
            var img = rt.gameObject.GetComponent<Image>();
            if (img == null) img = rt.gameObject.AddComponent<Image>();
            if (sprite != null) img.sprite = S(sprite);
            img.type = sliced && img.sprite != null && img.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            if (!sliced) img.preserveAspect = true;
            img.color = color ?? Color.white;
            img.raycastTarget = false;
            return img;
        }

        static Text T(Transform parent, string text, Font font, float size, Color color, Vector2 anchor, Vector2 pos, Vector2 box, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var t = GameUI.Label(parent, text, font, size, color, anchor, pos, box);
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        RectTransform Btn(Transform parent, string label, string sprite, Color textColor, Vector2 anchor, Vector2 pos, Vector2 size, Action act)
        {
            var b = R("Button", parent, anchor, pos, size);
            Sp(b, sprite).raycastTarget = true;
            Fit(T(b, label, TileArt.CinzelBold, size.y >= 46 ? 15 : 13, textColor, Center, new Vector2(0, 2), size - new Vector2(14, 8)), 8, size.y >= 46 ? 15 : 13);
            if (act != null) GameUI.Clickable(b, act);
            return b;
        }

        static Vector2 Scr(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.position);

        Vector2 ToFly(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(fly, screen, null, out Vector2 local);
            return local;
        }
    }
}
