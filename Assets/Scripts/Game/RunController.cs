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
    /// Rogue Run: Excavation (experiment branch). Each hand is a dig. A gold marker floats over the vault, a tile at
    /// the bottom of the board; tiles with anything on top are face-down until uncovered. Tap a free tile and it flies
    /// into the rack, where two identical tiles clear each other. Reach and tap the vault before the draws run out; a
    /// full rack ends the run. Buried treasure (Gold, Jade, Ember), rubble, Tools (passive), Talismans (one use) and
    /// Guardians that change the dig. Zhong, the Red Dragon tile, hosts and runs the Tea House.
    /// Rules live in RunState; this class owns the board view, the HUD ("lacquer and jade" art in Art/run) and flow.
    /// </summary>
    public class RunController : MonoBehaviour
    {
        // ---------------------------------------------------------------- palette
        const float StepX = TileArt.FaceWorldW / 2f, StepY = TileArt.FaceWorldH / 2f;
        // One family, four roles. Neutrals: jade ink (panels), bone (text). Accent: antique gold (titles, primary
        // buttons, the vault). Lacquer cinnabar (hand card, rack, danger). Functional: jade = Jade tiles / uncommon,
        // ember orange = Ember tiles, gold = Gold tiles, porcelain blue = draws. Rarity: bone, jade, cinnabar.
        static readonly Color Blocked = new Color(0.80f, 0.78f, 0.74f);
        static readonly Color BackDim = new Color(0.72f, 0.74f, 0.72f);
        static readonly Color ClearHint = new Color(1f, 0.84f, 0.42f, 0.7f);
        static readonly Color WayHint = new Color(0.95f, 0.80f, 0.45f, 0.35f);
        static readonly Color TwinHint = new Color(0.58f, 0.76f, 0.95f, 0.6f);
        static readonly Color SeekHint = new Color(0.56f, 0.72f, 0.93f, 0.8f);
        static readonly Color BombHint = new Color(0.94f, 0.57f, 0.35f, 0.8f);
        static readonly Color Gold = GameUI.Hex("#d9b25a"), GoldLight = GameUI.Hex("#f1dfae"), GoldTitle = GameUI.Hex("#f0cd6c");
        static readonly Color Ivory = GameUI.Hex("#f3e9d2"), Muted = GameUI.Hex("#c2b48e"), Ink = GameUI.Hex("#2a1d05"), InkText = GameUI.Hex("#3a2a12");
        static readonly Color DrawCol = GameUI.Hex("#93b9ea"), Danger = GameUI.Hex("#f08f76");
        static readonly Color JadeCol = GameUI.Hex("#7fd3ad"), EmberCol = GameUI.Hex("#f0985e"), TalismanCol = GameUI.Hex("#efc865");
        static readonly Color[] RarityCol = { GameUI.Hex("#e3d3a8"), GameUI.Hex("#7fd3ad"), GameUI.Hex("#f0957a") };
        static readonly Color[] EnhTints = { Color.clear, new Color(0.31f, 0.80f, 0.57f, 0.42f), new Color(0.94f, 0.50f, 0.24f, 0.42f), new Color(0.95f, 0.80f, 0.33f, 0.5f) };
        static readonly Color[] EnhCols = { Color.white, GameUI.Hex("#7fd3ad"), GameUI.Hex("#f0985e"), GameUI.Hex("#f3d57c") };

        /// <summary>Shrink-to-fit text: wraps, never spills out of its box.</summary>
        static Text Fit(Text t, int min, int max)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = min; t.resizeTextMaxSize = max;
            return t;
        }
        static readonly string[] RarityNames = { "COMMON", "UNCOMMON", "RARE" };
        static readonly string[] CardSprites = { "card_common", "card_uncommon", "card_rare" };
        static readonly string[] TalismanIcons = { "icon_bomb", "icon_seek", "icon_flare", "icon_sand", "icon_sweep", "icon_coin" };
        static readonly string[] ToolIcons =
        {
            "tool_lantern", "tool_dowsing", "tool_pickaxe", "tool_pockets", "tool_prospector", "tool_thermos", "tool_compass", "tool_bellows",
            "tool_abacus", "tool_cart", "tool_miner", "tool_seismo", "tool_secondwind", "tool_sieve", "tool_mole", "tool_goldpan",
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
        readonly List<SpriteRenderer> markers = new List<SpriteRenderer>();
        readonly List<int> markerTiles = new List<int>();
        bool[] shownFace = new bool[0];
        Vector3[] boardPos;
        Vector2 contentMin, contentMax;
        int lastW, lastH;

        RunState run;
        bool active, busy, dealing;
        readonly List<int> shown = new List<int>();     // the rack as drawn (catches up with run.Tray after animations)
        float shownWay;
        Arm arm;
        int armedTalisman = -1, selectedSeal = -1;
        bool warnedLastSlot, warnedDraws;

        // ---------------------------------------------------------------- UI refs
        Canvas canvas;
        RectTransform safe, fly, leftPanel, rightPanel, center, shelf, rack, slotRow, discardBtn, host, hostBubble, toast, overlay, resRow;
        Text titleText, subText, ruleText, goldText, targetText, scoreText, drawsText, discardText, runText, jokerCount, hostText, toastText, wayLabel, foundText;
        Image barFill, windImg, hostFace, discardImg;
        CanvasGroup hostGroup, toastGroup;
        Text shopSub; string shopLine;
        float hostUntil, toastUntil, lastSay = -10f;
        Rect lastSafe; int lastSafeW, lastSafeH;
        readonly List<RectTransform> jokerViews = new List<RectTransform>();
        readonly List<RectTransform> slotFrames = new List<RectTransform>();
        readonly List<Image> slotBg = new List<Image>(), slotTiles = new List<Image>();
        readonly List<RectTransform> seals = new List<RectTransform>();
        int shopSelected = -1;
        List<(string label, int amount)> lastPayout;

        // ---------------------------------------------------------------- Zhong's lines
        static readonly string[] LinesRunStart = { "Name's Zhong. Somewhere under all that, there's a vault. Dig.", "Four winds, twelve vaults, one dragon. Me. I'm the dragon.", "Welcome back. Watch your rack this time." };
        static readonly string[] LinesHandStart = { "Fresh dig. Follow the gold marker.", "Deeper this time. Pace yourself.", "What's under that tile? Only one way to know." };
        static readonly string[] LinesLastSlot = { "One slot left. I can't watch.", "Your rack is groaning.", "Discard something. Please." };
        static readonly string[] LinesLowDraws = { "Three draws left. Make them count.", "Running out of picks, friend." };
        static readonly string[] LinesTreasure = { "Ooh, shiny!", "Finders keepers.", "That's the good stuff." };
        static readonly string[] LinesRubble = { "Rubble. Somebody has to haul it.", "A rock. Lovely.", "That one's not going anywhere." };
        static readonly string[] LinesVault = { "THE VAULT! Grab it!", "Gold! Mine! Well. Yours. Mostly mine.", "Cracked it." };
        static readonly string[] LinesLostTray = { "The rack giveth, the rack taketh.", "Too many tiles, not enough twins." };
        static readonly string[] LinesLostDraws = { "Out of draws. So close!", "The vault stays shut. This time." };
        static readonly string[] LinesShop = { "Welcome to my tea house. No refunds.", "Tools for the dig. Tea for the soul.", "Buy something. The tea isn't free either." };
        static readonly string[] LinesBuy = { "Pleasure doing business.", "Ooh, good choice.", "That'll dig nicely." };
        static readonly string[] LinesTalisman = { "Ooh, magic.", "Use it wisely. Or loudly." };
        static readonly string[] LinesSell = { "I'll give it a good home.", "Sold! No take-backs." };
        static readonly string[] LinesBroke = { "Gold first, then tools.", "This is a tea house, not a charity." };
        static readonly string[] LinesDiscard = { "Out you go.", "Tidy rack, tidy mind.", "Bye, tile." };
        static string Any(string[] lines) => lines[Random.Range(0, lines.Length)];

        string RoundTitle => RunState.WindNames[Mathf.Min(run.Wind, 3)] + " Wind  ·  " + (run.IsGuardian ? RunState.GuardianNames[(int)run.Guardian] : "Hand " + (run.Hand + 1));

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
            StartRound(1);
            if (PlayerPrefs.GetInt("run_rules_dig1", 0) == 0) { PlayerPrefs.SetInt("run_rules_dig1", 1); PlayerPrefs.Save(); ShowRules(); }
            else ShowStarter();
        }

        /// <summary>Run start: pick one of three free common Tools.</summary>
        void ShowStarter()
        {
            if (run == null || run.Tools.Count > 0 || run.Round != 1 || run.StarterChoices.Count == 0) { CloseOverlay(); return; }
            var card = OpenOverlay(new Vector2(560, 320), "panel_ink");
            var face = R("Zhong", card, new Vector2(0.5f, 1), new Vector2(0, 4), new Vector2(40, 52));
            var fi = face.gameObject.AddComponent<Image>(); fi.sprite = TileArt.Face(31); fi.preserveAspect = true; fi.raycastTarget = false;
            T(card, "CHOOSE YOUR FIRST TOOL", TileArt.CinzelBold, 20, GoldTitle, new Vector2(0.5f, 1), new Vector2(0, -46), new Vector2(520, 28));
            Fit(T(card, "On the house. Tools work all run long; you can carry five.", TileArt.InterSemi, 11, Muted, new Vector2(0.5f, 1), new Vector2(0, -68), new Vector2(520, 16)), 8, 11);
            int n = run.StarterChoices.Count;
            const float cw = 128f, ch = 180f, gap = 14f;
            float x0 = -((n - 1) * (cw + gap)) / 2f;
            for (int i = 0; i < n; i++)
            {
                var id = run.StarterChoices[i];
                var pos = new Vector2(x0 + i * (cw + gap), -82 - ch / 2f);
                var c = ItemCard(card, new ShopItem { Tool = id }, pos, new Vector2(cw, ch), new Vector2(0.5f, 1));
                Action pick = () =>
                {
                    run.ChooseStarter(id);
                    AudioManager.Play(Sfx.Earn, 0f);
                    BuildShelf(); RefreshHud(); RefreshLooks();
                    CloseOverlay();
                    Say(RunState.Def(id).Name + ". Good pick. Now follow the gold marker down.", Mood.Smug, 3.6f, true);
                };
                GameUI.Clickable(c, pick);
                Btn(card, "TAKE", "btn_gold", Ink, new Vector2(0.5f, 1), new Vector2(pos.x, -82 - ch - 22), new Vector2(cw - 10, 34), pick);
            }
        }

        void StartRound(int round)
        {
            StopAllCoroutines();
            CloseOverlay();
            busy = false;
            warnedLastSlot = warnedDraws = false;
            arm = Arm.None; armedTalisman = -1; selectedSeal = -1;
            run.StartRound(round);
            shown.Clear();
            shownWay = run.StartInTheWay;
            BuildSlots();
            BuildShelf();
            BuildBoard();
            Canvas.ForceUpdateCanvases();
            RefreshHud();
            RefreshSeals();
            FitCamera();
            RefreshLooks();
            StartCoroutine(DealIn());
            StartCoroutine(HandIntro());
        }

        IEnumerator Later(float t, Action a) { yield return new WaitForSeconds(t); a(); }

        // ================================================================ board
        static Sprite FaceSprite(int kind) => kind == RunState.VaultKind ? S("tile_vault") : kind == RunState.RubbleKind ? S("tile_rubble") : TileArt.Face(kind);

        void BuildBoard()
        {
            var board = run.Board;
            while (views.Count < board.Count) views.Add(TileView.Create(boardRoot));
            boardPos = new Vector3[board.Count];
            shownFace = new bool[board.Count];
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < board.Count; i++)
            {
                Slot s = board.Slots[i];
                var p = new Vector3(s.x * StepX - s.z * TileArt.LayerX, -s.y * StepY + s.z * TileArt.LayerY, 0);
                boardPos[i] = p;
                minX = Mathf.Min(minX, p.x - StepX); maxX = Mathf.Max(maxX, p.x + StepX + 0.1f);
                minY = Mathf.Min(minY, p.y - StepY - 0.1f); maxY = Mathf.Max(maxY, p.y + StepY + 0.7f);   // room for the marker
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
                shownFace[i] = run.FaceUp(i);
                v.Renderer.sprite = shownFace[i] ? FaceSprite(board.Kinds[i]) : S("tile_back");
                Slot s = board.Slots[i];
                v.Place(boardPos[i], (s.z * 1000 + s.y * 30 + s.x) * 3, s.z * 3000);
                v.Appear();
                v.transform.localScale = Vector3.one;
            }
            BuildMarkers();
        }

        /// <summary>Gold markers float above the vault (and the Guardian's decoys), on top of everything.</summary>
        void BuildMarkers()
        {
            foreach (var m in markers) if (m != null) Destroy(m.gameObject);
            markers.Clear(); markerTiles.Clear();
            var list = new List<int> { run.VaultTile };
            list.AddRange(run.Decoys);
            foreach (int t in list)
            {
                var go = new GameObject("Marker");
                go.transform.SetParent(boardRoot, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = S("marker");
                sr.sortingOrder = 30000;
                markers.Add(sr); markerTiles.Add(t);
            }
            UpdateMarkers();
        }

        void UpdateMarkers()
        {
            float bob = Mathf.Sin(Time.time * 3f) * 0.06f;
            for (int k = 0; k < markers.Count; k++)
            {
                int t = markerTiles[k];
                bool on = run.Board.Present[t] && run.IsMarker(t);
                markers[k].enabled = on;
                if (!on) continue;
                markers[k].transform.localPosition = boardPos[t] + new Vector3(0, StepY + 0.42f + bob, 0);
                markers[k].transform.localScale = Vector3.one * (2.4f + 0.15f * Mathf.Sin(Time.time * 5f));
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

        /// <summary>Face-down tiles show the jade back; pickable ones are lit; a pick that clears a pair glows gold;
        /// Dowsing Rod lights the vault's way; Twin Compass the twins of rack tiles; aiming a Talisman lights targets.</summary>
        void RefreshLooks()
        {
            var b = run.Board;
            HashSet<int> way = run.Has(ToolId.DowsingRod) ? run.InTheWay() : null;
            for (int i = 0; i < b.Count; i++)
            {
                if (!b.Present[i]) continue;
                bool up = run.FaceUp(i);
                if (up != shownFace[i]) { shownFace[i] = up; if (up) StartCoroutine(Flip(i)); else views[i].Renderer.sprite = S("tile_back"); }
                bool can = run.CanPick(i);
                Color? tint = run.TreasureShown(i) ? EnhTints[(int)run.BoardEnh[i]] : (Color?)null;
                Color? glow = null;
                if (arm == Arm.Seeker) glow = run.CanTarget(Talisman.Seeker, i) ? SeekHint : (Color?)null;
                else if (arm == Arm.Firecracker) glow = run.CanTarget(Talisman.Firecracker, i) ? BombHint : (Color?)null;
                else if (can && run.ClearsNow(i)) glow = ClearHint;
                else if (run.Has(ToolId.TwinCompass) && b.Kinds[i] < RunState.RubbleKind && run.Tray.Contains(b.Kinds[i])) glow = TwinHint;
                else if (way != null && way.Contains(i)) glow = WayHint;
                bool lit = can || arm == Arm.Seeker || arm == Arm.Firecracker;
                Color face = lit ? Color.white : (up ? Blocked : BackDim);
                views[i].SetLook(face, glow, tint, -1, false, b.Frozen[i]);
            }
            UpdateMarkers();
        }

        IEnumerator Flip(int i)
        {
            var v = views[i];
            const float half = 0.11f;
            for (float t = 0; t < half; t += Time.deltaTime) { v.transform.localScale = new Vector3(1 - t / half, 1, 1); yield return null; }
            v.Renderer.sprite = FaceSprite(run.Board.Kinds[i]);
            for (float t = 0; t < half; t += Time.deltaTime) { v.transform.localScale = new Vector3(t / half, 1, 1); yield return null; }
            v.transform.localScale = Vector3.one;
            if (run.Board.Kinds[i] == RunState.VaultKind) { AudioManager.Play(Sfx.Wild, 0f); StartCoroutine(Callout("THE VAULT!", TileScreen(i) + new Vector2(0, 40), GoldTitle, 22, 0.6f)); }
        }

        Vector2 TileScreen(int i) => ToFly(cam.WorldToScreenPoint(boardRoot.TransformPoint(boardPos[i])));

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
            TickWay();
            Pulse();
            UpdateMarkers();
            if (Screen.width != lastW || Screen.height != lastH) FitCamera();
            if (busy || dealing || overlay.gameObject.activeSelf) return;
            if (Input.GetMouseButtonDown(0) && !PointerOverUI())
                TapTile(HitTest(cam.ScreenToWorldPoint(Input.mousePosition)));
        }

        /// <summary>The "in the way" counter counts down smoothly; the bar shows how much of the way is dug.</summary>
        void TickWay()
        {
            int target = run.RoundComplete ? 0 : run.InTheWayCount;
            shownWay = shownWay > target ? Mathf.Max(target, shownWay - Mathf.Max(6f, (shownWay - target) * 8f) * Time.deltaTime) : target;
            bool open = target == 0 && !run.RoundComplete;
            scoreText.text = open ? "OPEN!" : Mathf.CeilToInt(shownWay).ToString();
            scoreText.color = open ? GoldTitle : Ivory;
            float k = run.StartInTheWay <= 0 ? 1f : Mathf.Clamp01(1f - shownWay / run.StartInTheWay);
            barFill.rectTransform.anchorMax = new Vector2(k, 1);
            barFill.enabled = k > 0.01f;
            barFill.sprite = S(k >= 0.999f ? "bar_fill_done" : "bar_fill");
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
            if (arm == Arm.Firecracker) { UseTargeted(i); return; }
            if (arm == Arm.Seeker) { UseTargeted(i); return; }
            if (arm == Arm.Discard) Disarm();
            if (!run.CanPick(i))
            {
                views[i].Shake(); AudioManager.Play(Sfx.Blocked);
                if (i == run.VaultTile || run.Decoys.Contains(i)) Toast("Dig it out first: " + run.InTheWayCount + " tiles in the way", 2f);
                else if (run.Board.Frozen[i]) Toast("Frozen. Free a tile touching it to thaw it.", 2f);
                return;
            }
            var r = run.Pick(i);
            AudioManager.Play(Sfx.Tap, 0.04f);
            RefreshHud();
            StartCoroutine(Resolve(r));
        }

        // ================================================================ a pick: fly, land, clear
        IEnumerator Resolve(PickResult r, bool fromSeeker = false)
        {
            busy = true;
            int tile = r.Tile;
            Vector2 from = TileScreen(tile);
            float pxPerUnit = Screen.height / (2f * cam.orthographicSize);
            Vector2 fromSize = new Vector2(TileArt.FaceWorldW, TileArt.FaceWorldH) * pxPerUnit / canvas.scaleFactor;
            views[tile].gameObject.SetActive(false);

            if (r.Vault)
            {
                // the vault bursts open: gold everywhere, then cash out
                StartCoroutine(Burst(from, GoldTitle, 26));
                StartCoroutine(Callout("VAULT OPEN!", from + new Vector2(0, 30), GoldTitle, 34, 0.8f));
                StartCoroutine(Shake(0.35f));
                AudioManager.Play(Sfx.Win, 0f);
                Say(Any(LinesVault), Mood.Happy, 3f, true);
                RefreshLooks();
                yield return new WaitForSeconds(0.9f);
                RoundWon();
                yield break;
            }

            // treasure pops as it leaves the ground
            if (r.Treasure != Enh.None)
            {
                StartCoroutine(Burst(from, EnhCols[(int)r.Treasure], 12));
                string what = r.Treasure == Enh.Gold ? "+$" + r.GoldEarned : r.Treasure == Enh.Jade ? "+" + r.DrawsRefunded + " DRAW" : "BURN!";
                StartCoroutine(FloatText(what, from + new Vector2(0, 30), EnhCols[(int)r.Treasure], 20, 44f));
                if (r.Treasure == Enh.Gold) GoldPop(0);
                AudioManager.Play(r.Treasure == Enh.Ember ? Sfx.Bomb : Sfx.Earn, 0f);
                if (Random.value < 0.4f) Say(Any(LinesTreasure), Mood.Happy, 2f);
            }
            foreach (int b in r.Burned) { views[b].Vanish(true); StartCoroutine(Burst(TileScreen(b), EmberCol, 8)); }

            // fly to the rack (or off-screen into the cart)
            bool toRack = !r.ToCart;
            int slot = r.Cleared ? r.ClearedSlot : shown.Count;
            RectTransform target = toRack ? slotFrames[Mathf.Clamp(slot, 0, slotFrames.Count - 1)] : null;
            Vector2 to = toRack ? ToFly(Scr(target)) : from + new Vector2(260, -220);
            Vector2 toSize = toRack ? target.rect.size * 0.9f : fromSize * 0.5f;
            var f = R("Flyer", fly, Center, from, fromSize);
            var img = f.gameObject.AddComponent<Image>();
            img.sprite = FaceSprite(r.Kind); img.preserveAspect = true; img.raycastTarget = false;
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

            // burnt twins leave the rack
            var burntSlots = new List<int>(r.BurnedSlots);
            burntSlots.Sort(); burntSlots.Reverse();
            foreach (int s in burntSlots) if (s < shown.Count) shown.RemoveAt(s);

            if (r.Cleared)
            {
                // a twin: both pop out of the rack
                int s = Mathf.Clamp(r.ClearedSlot, 0, slotTiles.Count - 1);
                StartCoroutine(Pop(slotTiles[s].rectTransform));
                StartCoroutine(Burst(ToFly(Scr(slotFrames[s])), GoldLight, 10));
                AudioManager.PlayPitch(Sfx.Match, 1f + 0.05f * Mathf.Min(run.PairsThisHand, 8));
                yield return new WaitForSeconds(0.2f);
                if (r.ClearedSlot < shown.Count) shown.RemoveAt(r.ClearedSlot);
            }
            else if (toRack) shown.Add(r.Kind);
            if (r.SecondWind) { shown.Clear(); StartCoroutine(Callout("SECOND WIND!", ToFly(Scr(rack)) + new Vector2(0, 70), JadeCol, 26, 0.6f)); }
            DrawTray();
            if (toRack && !r.Cleared && shown.Count > 0) StartCoroutine(Bump(slotTiles[shown.Count - 1].rectTransform, 1.14f));
            if (r.Rubble && !r.ToCart) Say(Any(LinesRubble), Mood.Sad, 2.2f);
            if (r.Notes.Count > 0) Toast(string.Join("  ·  ", r.Notes.ToArray()), 2.4f);
            if (r.DrawsRefunded > 0) StartCoroutine(FloatText("+" + r.DrawsRefunded + " DRAW", ToFly(Scr(drawsText.rectTransform)) + Vector2.down * 22f, DrawCol, 15, 40f));
            if (r.GoldEarned > 0) GoldPop(r.GoldEarned);
            RefreshHud();
            RefreshLooks();

            if (r.RackFull || r.OutOfDraws)
            {
                yield return new WaitForSeconds(0.5f);
                RunOver(r.RackFull ? "Rack full!" : "Out of draws");
                yield break;
            }
            if (run.Pickable().Count == 0) { yield return new WaitForSeconds(0.4f); RunOver("Nothing left to pick"); yield break; }
            if (shown.Count == slotFrames.Count - 1 && !warnedLastSlot) { warnedLastSlot = true; Say(Any(LinesLastSlot), Mood.Shock, 2.8f, true); }
            else if (run.Draws <= 3 && !warnedDraws) { warnedDraws = true; Say(Any(LinesLowDraws), Mood.Shock, 2.6f, true); }
            busy = false;
        }

        // ================================================================ discards
        void OnDiscardButton()
        {
            if (!active || busy || dealing) return;
            if (arm == Arm.Discard) { Disarm(); return; }
            if (run.Discards <= 0) { Toast("No discards left this hand", 2f); AudioManager.Play(Sfx.Blocked); return; }
            if (shown.Count == 0) { Toast("Your rack is empty", 1.6f); return; }
            Disarm();
            arm = Arm.Discard;
            AudioManager.Play(Sfx.Arm, 0f);
            Toast("Tap a tile in your rack to throw it away", 3f);
            RefreshHud();
        }

        void OnSlotTapped(int slot)
        {
            if (busy || arm != Arm.Discard || slot >= shown.Count) return;
            if (!run.Discard(slot)) return;
            StartCoroutine(DiscardFx(slot));
        }

        IEnumerator DiscardFx(int slot)
        {
            busy = true;
            arm = Arm.None;
            var src = slotTiles[slot];
            var ghost = R("Discarded", fly, Center, ToFly(Scr(src.rectTransform)), src.rectTransform.rect.size);
            var gi = ghost.gameObject.AddComponent<Image>(); gi.sprite = src.sprite; gi.preserveAspect = true; gi.raycastTarget = false;
            shown.RemoveAt(slot);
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
            if (Random.value < 0.35f) Say(Any(LinesDiscard), Mood.Smug, 1.8f);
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
                if (RunState.NeedsTarget(t))
                {
                    armedTalisman = i; selectedSeal = i;
                    arm = t == Talisman.Seeker ? Arm.Seeker : Arm.Firecracker;
                    AudioManager.Play(Sfx.Arm, 0f);
                    Toast(RunState.TalismanNames[(int)t] + ": " + (t == Talisman.Seeker ? "tap any face-up tile, even a blocked one" : "tap any tile to burn it and its twin"), 4f);
                    RefreshSeals(); RefreshLooks();
                    return;
                }
                selectedSeal = i;
                Toast(RunState.TalismanNames[(int)t] + ": " + RunState.TalismanDescs[(int)t] + ".  Tap again to use.", 3.5f);
                RefreshSeals();
                return;
            }
            var res = new PickResult();
            string err = run.UseTalisman(i, -1, res, out PickResult seek);
            if (err != null) { Toast(err, 2f); AudioManager.Play(Sfx.Blocked); return; }
            AfterTalisman(t, res);
        }

        void UseTargeted(int tile)
        {
            if (tile < 0) return;
            var t = run.Talismans[armedTalisman];
            var res = new PickResult();
            string err = run.UseTalisman(armedTalisman, tile, res, out PickResult seek);
            if (err != null) { Toast(err, 2f); AudioManager.Play(Sfx.Blocked); return; }
            arm = Arm.None; armedTalisman = -1; selectedSeal = -1;
            RefreshSeals();
            if (seek != null) { AudioManager.Play(Sfx.Seeker, 0f); RefreshHud(); StartCoroutine(Resolve(seek)); return; }
            Vector2 at = TileScreen(tile);
            StartCoroutine(Callout("BOOM!", at, Danger, 34, 0.35f));
            StartCoroutine(Burst(at, EmberCol, 14));
            StartCoroutine(Shake(0.3f));
            AudioManager.Play(Sfx.Bomb, 0f);
            AudioManager.Vibrate();
            AfterTalisman(t, res);
        }

        void AfterTalisman(Talisman t, PickResult res)
        {
            arm = Arm.None; armedTalisman = -1; selectedSeal = -1;
            foreach (int b in res.Burned) views[b].Vanish(true);
            shown.Clear(); shown.AddRange(run.Tray);
            DrawTray();
            RefreshLooks();
            RefreshSeals();
            RefreshHud();
            switch (t)
            {
                case Talisman.Firecracker: Say("BOOM! Cleaned that right up.", Mood.Smug, 2f, true); break;
                case Talisman.Flare: AudioManager.Play(Sfx.Wild, 0f); Say("Light! Now you can see what you're digging into.", Mood.Happy, 2.4f, true); break;
                case Talisman.Sweep: AudioManager.Play(Sfx.Sweep, 0f); Say("Clean rack. Fresh start.", Mood.Happy, 2f, true); break;
                case Talisman.GoldenTouch: AudioManager.Play(Sfx.Earn, 0f); Say("Gold tiles! Dig them up, get paid.", Mood.Smug, 2f, true); break;
                case Talisman.HourglassSand:
                    AudioManager.Play(Sfx.Wild, 0f); Say("Five more draws. Don't waste them.", Mood.Happy, 2f, true);
                    StartCoroutine(FloatText("+5 DRAWS", ToFly(Scr(drawsText.rectTransform)) + Vector2.down * 22f, DrawCol, 16, 40f));
                    break;
            }
        }

        // ================================================================ round flow
        IEnumerator HandIntro()
        {
            yield return new WaitForSeconds(0.05f);
            bool g = run.IsGuardian;
            Vector2 mid = ToFly(Scr(center)) + new Vector2(0, 16);
            var card = R("Intro", fly, Center, mid, new Vector2(320, g ? 188 : 150));
            Sp(card, "panel_lacquer");
            var cg = card.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false;
            var wind = R("Wind", card, new Vector2(0, 0.5f), new Vector2(46, g ? 22 : 8), new Vector2(46, 60));
            var wi = wind.gameObject.AddComponent<Image>(); wi.sprite = TileArt.Face(27 + Mathf.Min(run.Wind, 3)); wi.preserveAspect = true; wi.raycastTarget = false;
            T(card, (RunState.WindNames[Mathf.Min(run.Wind, 3)] + " Wind · Hand " + (run.Hand + 1)).ToUpperInvariant(), TileArt.CinzelBold, 16, GoldTitle, new Vector2(0.5f, 1), new Vector2(30, -30), new Vector2(220, 26));
            T(card, "Dig down to the vault", TileArt.InterSemi, 11, Muted, new Vector2(0.5f, 1), new Vector2(30, -56), new Vector2(220, 16));
            T(card, run.StartInTheWay + " tiles in the way", TileArt.CinzelBold, 22, Ivory, new Vector2(0.5f, 1), new Vector2(30, -84), new Vector2(220, 34));
            T(card, run.DrawsPerHand + " draws   ·   " + run.Discards + " discards   ·   " + run.Capacity + " slots", TileArt.InterBold, 10.5f, GoldLight, new Vector2(0.5f, 1), new Vector2(30, -114), new Vector2(230, 16));
            if (g)
            {
                var rib = R("Guardian", card, new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(276, 40));
                Sp(rib, "pill_mult");
                T(rib, RunState.GuardianNames[(int)run.Guardian].ToUpperInvariant(), TileArt.CinzelBold, 12, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, 7), new Vector2(260, 16));
                Fit(T(rib, RunState.GuardianRules[(int)run.Guardian], TileArt.InterBold, 10.5f, GameUI.Hex("#f8dcd2"), new Vector2(0.5f, 0.5f), new Vector2(0, -8), new Vector2(260, 14)), 8, 11);
                Say(RunState.GuardianNames[(int)run.Guardian] + " guards this vault. " + RunState.GuardianRules[(int)run.Guardian] + ".", Mood.Shock, 4f, true);
                AudioManager.Play(Sfx.Arm, 0f);
            }
            else if (run.Round == 1) Say(Any(LinesRunStart), Mood.Happy, 4f, true);
            else Say(Any(LinesHandStart), Mood.Smug, 3f, true);
            for (float t = 0; t < 0.18f; t += Time.deltaTime) { float k = t / 0.18f; card.localScale = Vector3.one * Mathf.Lerp(0.7f, 1f, k); cg.alpha = k; yield return null; }
            card.localScale = Vector3.one; cg.alpha = 1;
            yield return new WaitForSeconds(g ? 2.2f : 1.4f);
            for (float t = 0; t < 0.25f; t += Time.deltaTime) { float k = t / 0.25f; cg.alpha = 1 - k; card.anchoredPosition = mid + new Vector2(0, 30 * k); yield return null; }
            Destroy(card.gameObject);
        }

        void RoundWon()
        {
            AudioManager.Vibrate();
            busy = true;
            foreach (var v in views) if (v.gameObject.activeSelf) v.Vanish(true);
            foreach (var m in markers) m.enabled = false;
            if (run.Round >= RunState.Rounds) { RunWon(); return; }
            StartCoroutine(CashOutScreen());
        }

        /// <summary>Cash out: each payout line ticks in, then on to the Tea House.</summary>
        IEnumerator CashOutScreen()
        {
            yield return new WaitForSeconds(0.6f);
            int found = run.GoldThisHand;
            lastPayout = run.CashOut();
            var card = OpenOverlay(new Vector2(360, 150 + 30 * lastPayout.Count), "panel_lacquer");
            T(card, RoundTitle.ToUpperInvariant(), TileArt.CinzelSemi, 11, GoldLight, new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(290, 16));
            T(card, "VAULT OPENED", TileArt.CinzelBold, 24, GoldTitle, new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(290, 32));
            for (int i = 0; i < lastPayout.Count; i++)
            {
                var (label, amount) = lastPayout[i];
                float y = -92 - 30 * i;
                var row = R("Row", card, new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(276, 26));
                Sp(row, "inset");
                T(row, label, TileArt.InterSemi, 13, Ivory, new Vector2(0, 0.5f), new Vector2(84, 0), new Vector2(150, 22), TextAnchor.MiddleLeft);
                T(row, amount > 0 ? "+$" + amount : "$" + found, TileArt.CinzelBold, 15, GoldTitle, new Vector2(1, 0.5f), new Vector2(-40, 0), new Vector2(70, 22), TextAnchor.MiddleRight);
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
            bool rack = title.StartsWith("Rack");
            Say(Any(rack ? LinesLostTray : LinesLostDraws), Mood.Sad, 6f, true);
            string why = rack ? "No twin for the last tile." : title.StartsWith("Out of draws") ? run.InTheWayCount + " tiles were still in the way." : "No free tiles left on the board.";
            Modal(title, why, Mood.Sad,
                new[] { ("Reached", RoundTitle), ("Vaults opened", run.VaultsOpened + " / " + RunState.Rounds), ("Treasure dug up", "$" + run.TreasureThisRun) },
                ("NEW RUN", "btn_gold", (Action)(() => { CloseOverlay(); NewRun(); })),
                ("MAIN MENU", "btn_ink", (Action)(() => { CloseOverlay(); game.ShowMainMenu(); })));
        }

        void RunWon()
        {
            busy = true;
            AudioManager.Play(Sfx.Win, 0f);
            AudioManager.Vibrate();
            StartCoroutine(Shake(0.5f));
            Say("You cracked the Jade Emperor's vault! I'm... actually impressed.", Mood.Happy, 6f, true);
            Modal("Run complete!", "All twelve vaults opened.", Mood.Happy,
                new[] { ("Vaults opened", run.VaultsOpened.ToString()), ("Treasure dug up", "$" + run.TreasureThisRun), ("Tools", run.Tools.Count.ToString()) },
                ("NEW RUN", "btn_gold", (Action)(() => { CloseOverlay(); NewRun(); })),
                ("MAIN MENU", "btn_ink", (Action)(() => { CloseOverlay(); game.ShowMainMenu(); })));
        }

        public void Pause()
        {
            if (!active || overlay.gameObject.activeSelf) return;
            Disarm();
            Modal("Paused", RoundTitle, Mood.Smug,
                new[] { ("In the way", run.InTheWayCount + " tiles"), ("Draws left", run.Draws.ToString()), ("Discards left", run.Discards.ToString()) },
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
            var sub = Fit(T(top, shopLine ?? "Tools for the dig, Talismans for emergencies.", TileArt.InterSemi, 10.5f, GoldLight, new Vector2(0, 0.5f), new Vector2(56, -11), new Vector2(400, 14), TextAnchor.MiddleLeft), 7, 11);
            shopSub = sub;
            sub.rectTransform.pivot = new Vector2(0, 0.5f);
            Btn(top, "NEXT DIG", "btn_gold", Ink, new Vector2(1, 0.5f), new Vector2(-86, 0), new Vector2(156, 42), NextRound);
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
                bool afford = run.Gold >= item.Price;
                int idx = i;
                Btn(sale, item.Sold ? "SOLD" : "BUY  $" + item.Price, item.Sold || !afford ? "btn_ink" : "btn_gold", item.Sold || !afford ? Muted : Ink,
                    new Vector2(0.5f, 1), new Vector2(pos.x, -38 - ch - 22), new Vector2(cw - 4, 34), item.Sold ? (Action)null : () => BuyItem(idx));
            }
            Btn(sale, "REROLL  $" + run.RerollCost, run.CanReroll ? "btn_jade" : "btn_ink", run.CanReroll ? Color.white : Muted,
                new Vector2(0.5f, 0), new Vector2(0, 21), new Vector2(170, 34), RerollShop);

            // right: your tools, rack, talismans
            var mine = R("Mine", root, new Vector2(1, 1), new Vector2(0, -64), new Vector2(336, 300), new Vector2(1, 1));
            Sp(mine, "panel_ink");
            mine.localScale = Vector3.one * fit;
            T(mine, "YOUR TOOLS  " + run.Tools.Count + "/" + RunState.MaxTools, TileArt.InterBold, 9, Gold, new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(320, 12));
            const float jw = 60f, jh = 84f, jg = 5f;
            float jx0 = -((RunState.MaxTools - 1) * (jw + jg)) / 2f;
            for (int i = 0; i < RunState.MaxTools; i++)
            {
                var pos = new Vector2(jx0 + i * (jw + jg), -34 - jh / 2f);
                if (i >= run.Tools.Count) { Sp(R("Empty", mine, new Vector2(0.5f, 1), pos, new Vector2(jw, jh)), "card_empty"); continue; }
                var card = ToolCard(mine, run.Tools[i], pos, new Vector2(jw, jh), i == shopSelected, new Vector2(0.5f, 1));
                int k = i;
                GameUI.Clickable(card, () => { shopSelected = shopSelected == k ? -1 : k; RefreshShop(); if (shopSelected >= 0) Toast(ToolBlurb(run.Tools[k]), 3.5f); });
            }
            if (shopSelected >= 0 && shopSelected < run.Tools.Count)
                Btn(mine, "SELL  $" + run.Tools[shopSelected].SellValue, "btn_red", Color.white, new Vector2(0.5f, 1), new Vector2(0, -146), new Vector2(160, 34), SellSelected);
            else T(mine, "Tap a tool to read it or sell it", TileArt.InterSemi, 9.5f, Muted, new Vector2(0.5f, 1), new Vector2(0, -144), new Vector2(300, 14));

            T(mine, "YOUR RACK  " + run.RackSlots + " SLOTS", TileArt.InterBold, 9, Gold, new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(320, 12));
            var rk = R("Rack", mine, new Vector2(0.5f, 1), new Vector2(0, -206), new Vector2(312, 52));
            Sp(rk, "rack");
            int slotsShown = run.RackSlots + run.Count(ToolId.DeepPockets);
            float sw = 30, sg = 5, sx0 = -((slotsShown - 1) * (sw + sg)) / 2f;
            for (int i = 0; i < slotsShown; i++)
            {
                var sl = R("Slot", rk, Center, new Vector2(sx0 + i * (sw + sg), 1), new Vector2(sw, 38));
                Sp(sl, "slot", i >= run.RackSlots ? JadeCol : (Color?)null);
            }

            T(mine, "TALISMANS", TileArt.InterBold, 9, Gold, new Vector2(0.5f, 1), new Vector2(0, -248), new Vector2(120, 12));
            for (int i = 0; i < RunState.MaxTalismans; i++)
            {
                var s2 = R("Seal", mine, new Vector2(0.5f, 1), new Vector2(-(RunState.MaxTalismans - 1) * 23 + i * 46, -274), new Vector2(36, 36));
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
            string err = run.Buy(i);
            if (err != null) { Toast(err, 2f); AudioManager.Play(Sfx.Blocked); if (err.StartsWith("Not enough")) Say(Any(LinesBroke), Mood.Sad, 2.4f, true); return; }
            AudioManager.Play(Sfx.Earn, 0f);
            Say(item.IsSlot ? "A bigger rack for a bigger dig." : Any(item.IsTalisman ? LinesTalisman : LinesBuy), Mood.Happy, 2.4f, true);
            BuildShelf(); RefreshSeals(); BuildSlots();
            RefreshShop();
        }

        void SellSelected()
        {
            if (shopSelected < 0 || shopSelected >= run.Tools.Count) return;
            run.Sell(shopSelected);
            shopSelected = -1;
            AudioManager.Play(Sfx.Undo, 0f);
            Say(Any(LinesSell), Mood.Smug, 2.2f, true);
            BuildShelf(); BuildSlots();
            RefreshShop();
        }

        void RerollShop()
        {
            if (!run.CanReroll) { Toast("Not enough gold to reroll", 2f); AudioManager.Play(Sfx.Blocked); Say(Any(LinesBroke), Mood.Sad, 2.4f, true); return; }
            run.Reroll();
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
            T(card, "HOW TO DIG", TileArt.CinzelBold, 20, GoldTitle, new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(300, 28));
            var leftCol = R("Legend", card, new Vector2(0, 1), new Vector2(194, -190), new Vector2(356, 300));
            T(leftCol, "WHAT'S IN THE GROUND", TileArt.InterBold, 10, Gold, new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(340, 14));
            var legend = new (string sprite, int kind, Enh enh, string name, string desc, Color col)[]
            {
                ("tile_vault", -1, Enh.None, "The vault", "Dig to it and tap it to win the hand", GoldTitle),
                ("tile_back", -1, Enh.None, "Face-down", "Something's on top. Flips when uncovered", Ivory),
                ("", 13, Enh.Gold, "Gold / Jade / Ember", "+$1  ·  a draw back  ·  burns a pair nearby", EnhCols[3]),
                ("tile_rubble", -1, Enh.None, "Rubble", "No twin. Clogs the rack: discard it", Muted),
            };
            for (int m = 0; m < legend.Length; m++)
            {
                var L = legend[m];
                var row = R("Row" + m, leftCol, new Vector2(0.5f, 1), new Vector2(0, -44 - m * 50), new Vector2(348, 44));
                Sp(row, "inset");
                if (L.kind >= 0)
                {
                    for (int e = 1; e <= 3; e++)
                    {
                        var ti = R("Tile", row, new Vector2(0, 0.5f), new Vector2(22 + (e - 1) * 25, 0), new Vector2(24, 32));
                        var im = ti.gameObject.AddComponent<Image>(); im.sprite = TileArt.Face(L.kind + e); im.preserveAspect = true; im.raycastTarget = false;
                        var tn = R("Tint", ti, Center, Vector2.zero, new Vector2(24, 32));
                        var tim = tn.gameObject.AddComponent<Image>(); tim.sprite = TileArt.TileTint; tim.preserveAspect = true; tim.color = EnhTints[e]; tim.raycastTarget = false;
                    }
                }
                else
                {
                    var ti = R("Tile", row, new Vector2(0, 0.5f), new Vector2(34, 0), new Vector2(26, 34));
                    var im = ti.gameObject.AddComponent<Image>(); im.sprite = S(L.sprite); im.preserveAspect = true; im.raycastTarget = false;
                }
                T(row, L.name, TileArt.CinzelBold, 13, L.col, new Vector2(0, 0.5f), new Vector2(165, 8), new Vector2(150, 18), TextAnchor.MiddleLeft);
                Fit(T(row, L.desc, TileArt.InterSemi, 10, Muted, new Vector2(0, 0.5f), new Vector2(195, -9), new Vector2(210, 14), TextAnchor.MiddleLeft), 7, 10);
            }
            var rightCol = R("Rules", card, new Vector2(1, 1), new Vector2(-194, -186), new Vector2(356, 300));
            float y = -4;
            Para(rightCol, "A gold <b>marker</b> floats over the <color=#f0cd6c><b>vault</b></color> at the bottom of the board. Dig a way down and tap it before your <b>draws</b> run out.", ref y, 42);
            Para(rightCol, "Tap a free tile: it goes into your <b>rack</b>. Two identical tiles in the rack clear each other. A full rack ends the run.", ref y, 42);
            Para(rightCol, "Plan ahead: only take tiles whose twin you can reach. <b>Discards</b> (2 per hand) throw a rack tile away.", ref y, 30);
            Para(rightCol, "<color=#f0cd6c><b>Tools</b></color> help all run long. <color=#efc865>Talismans</color> are one-use tricks. Both come from Zhong's Tea House.", ref y, 30);
            Para(rightCol, "Every third hand a <color=#f08f76><b>Guardian</b></color> changes the dig: darkness, decoys, ice, rockfalls...", ref y, 30);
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
            if (amount > 0) StartCoroutine(FloatText("+$" + amount, ToFly(Scr(goldText.rectTransform)) + Vector2.down * 22f, GoldTitle, 17, 36f));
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

        /// <summary>Left: the hand (wind, guardian rule, goal), tiles in the vault's way, draws, gold, discard, menu.</summary>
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
            T(blind, "GOAL", TileArt.InterBold, 8.5f, GoldLight, new Vector2(0.5f, 0), new Vector2(0, 36), new Vector2(170, 12));
            targetText = Fit(T(blind, "OPEN THE VAULT", TileArt.CinzelBold, 16, Ivory, new Vector2(0.5f, 0), new Vector2(0, 17), new Vector2(170, 24)), 10, 16);
            targetText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.5f);

            var well = R("Way", leftPanel, new Vector2(0.5f, 1), new Vector2(0, -160), new Vector2(188, 68));
            Sp(well, "inset");
            wayLabel = T(well, "IN THE WAY", TileArt.InterBold, 8.5f, Muted, new Vector2(0.5f, 1), new Vector2(0, -9), new Vector2(170, 12));
            scoreText = Fit(T(well, "0", TileArt.CinzelBold, 26, Ivory, Center, new Vector2(0, 1), new Vector2(180, 32)), 12, 26);
            scoreText.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.6f);
            var track = R("Track", well, new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(170, 9));
            Sp(track, "bar_track");
            var fillRt = R("Fill", track, new Vector2(0, 0), Vector2.zero, Vector2.zero, new Vector2(0, 0.5f));
            fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = new Vector2(0, 1); fillRt.offsetMin = Vector2.zero; fillRt.offsetMax = Vector2.zero;
            barFill = Sp(fillRt, "bar_fill");
            GameUI.Clickable(well, () => Toast(run.InTheWayCount + " tiles still stand between you and the vault", 2.5f));

            var draws = R("Draws", leftPanel, new Vector2(0.5f, 1), new Vector2(-47, -222), new Vector2(88, 44));
            Sp(draws, "pill_dark");
            Sp(R("Icon", draws, new Vector2(0, 0.5f), new Vector2(17, 0), new Vector2(18, 18)), "icon_draw", null, false);
            drawsText = Fit(T(draws, "0", TileArt.CinzelBold, 19, Ivory, Center, new Vector2(10, 6), new Vector2(56, 24)), 10, 19);
            T(draws, "DRAWS", TileArt.InterBold, 7.5f, Muted, Center, new Vector2(10, -12), new Vector2(56, 10));
            var gold = R("Gold", leftPanel, new Vector2(0.5f, 1), new Vector2(47, -222), new Vector2(88, 44));
            Sp(gold, "pill_dark");
            Sp(R("Coin", gold, new Vector2(0, 0.5f), new Vector2(17, 0), new Vector2(20, 20)), "icon_coin", null, false);
            goldText = Fit(T(gold, "$4", TileArt.CinzelBold, 19, GoldTitle, Center, new Vector2(10, 6), new Vector2(56, 24)), 10, 19);
            foundText = Fit(T(gold, "GOLD", TileArt.InterBold, 7.5f, Muted, Center, new Vector2(10, -12), new Vector2(60, 10)), 6, 8);

            discardBtn = R("Discard", leftPanel, new Vector2(0.5f, 1), new Vector2(0, -280), new Vector2(182, 46));
            discardImg = Sp(discardBtn, "btn_red");
            Sp(R("Icon", discardBtn, new Vector2(0, 0.5f), new Vector2(26, 2), new Vector2(18, 18)), "icon_discard", null, false);
            discardText = Fit(T(discardBtn, "DISCARD  2", TileArt.CinzelBold, 13, Color.white, Center, new Vector2(10, 2), new Vector2(140, 26)), 9, 13);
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

        /// <summary>Right: the Tools (2 x 3 grid) and the Talisman seals in the sixth cell.</summary>
        void BuildRightPanel()
        {
            rightPanel = R("Right", safe, new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(196, 374), new Vector2(1, 0.5f));
            Sp(rightPanel, "panel_ink");
            jokerCount = T(rightPanel, "TOOLS", TileArt.InterBold, 9.5f, Gold, new Vector2(0.5f, 1), new Vector2(0, -15), new Vector2(180, 14));
            shelf = R("Tools", rightPanel, new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(170, 310), new Vector2(0.5f, 1));
            resRow = R("Hint", rightPanel, new Vector2(0.5f, 0), new Vector2(0, 21), new Vector2(178, 20));
            T(resRow, "Tap a tool or Talisman to read it", TileArt.InterSemi, 8.5f, Muted, Center, Vector2.zero, new Vector2(178, 14));
        }

        // ================================================================ HUD refresh
        void RefreshHud()
        {
            bool g = run.IsGuardian;
            windImg.sprite = TileArt.Face(27 + Mathf.Min(run.Wind, 3));
            titleText.text = RunState.WindNames[Mathf.Min(run.Wind, 3)].ToUpperInvariant() + " WIND";
            subText.text = g ? RunState.GuardianNames[(int)run.Guardian].ToUpperInvariant() : "HAND " + (run.Hand + 1) + " OF 3";
            subText.color = g ? Danger : GoldLight;
            ruleText.text = g ? RunState.GuardianRules[(int)run.Guardian] : (run.Decoys.Count == 0 ? "Follow the gold marker down" : "");
            goldText.text = "$" + run.Gold;
            foundText.text = run.GoldThisHand > 0 ? "+$" + run.GoldThisHand + " FOUND" : "GOLD";
            drawsText.text = run.Draws.ToString();
            bool discarding = arm == Arm.Discard;
            discardImg.sprite = S(discarding ? "btn_gold" : run.Discards > 0 ? "btn_red" : "btn_ink");
            discardText.text = discarding ? "CANCEL" : "DISCARD  " + run.Discards;
            discardText.color = discarding ? Ink : run.Discards > 0 ? Color.white : Muted;
            runText.text = "VAULT " + run.Round + " / " + RunState.Rounds;
            jokerCount.text = "TOOLS  " + run.Tools.Count + " / " + RunState.MaxTools;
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

        void BuildSlots()
        {
            foreach (Transform c in slotRow) Destroy(c.gameObject);
            slotFrames.Clear(); slotBg.Clear(); slotTiles.Clear();
            int n = run.Capacity;
            const float gap = 6f;
            float w = Mathf.Min(50f, (392f - (n - 1) * gap) / n), h = Mathf.Min(68f, w * 1.32f);
            float x0 = -((n - 1) * (w + gap)) / 2f;
            rack.sizeDelta = new Vector2(Mathf.Max(300f, n * (w + gap) - gap + 48f), rack.sizeDelta.y);   // the rack grows with its slots
            for (int i = 0; i < n; i++)
            {
                var f = R("Slot" + i, slotRow, Center, new Vector2(x0 + i * (w + gap), 0), new Vector2(w, h));
                var bg = Sp(f, "slot"); bg.raycastTarget = true;
                var tile = R("Tile", f, Center, new Vector2(0, 1), new Vector2(w * 0.94f, h * 0.94f));
                var img = tile.gameObject.AddComponent<Image>(); img.preserveAspect = true; img.raycastTarget = false; img.enabled = false;
                int k = i; GameUI.Clickable(f, () => OnSlotTapped(k));
                var btn = f.GetComponent<Button>(); if (btn != null) btn.transition = Selectable.Transition.None;
                slotFrames.Add(f); slotBg.Add(bg); slotTiles.Add(img);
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
                if (img.enabled) img.sprite = FaceSprite(shown[i]);
            }
        }

        /// <summary>The Tool grid: 2 columns x 3 rows; the sixth cell holds the Talisman seals.</summary>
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
                if (i >= run.Tools.Count)
                {
                    var e = R("Empty", shelf, new Vector2(0.5f, 1), pos, new Vector2(w, h)); Sp(e, "card_empty");
                    T(e, (i + 1).ToString(), TileArt.CinzelBold, 18, new Color(0.89f, 0.74f, 0.38f, 0.3f), Center, Vector2.zero, new Vector2(40, 30));
                    continue;
                }
                var j = run.Tools[i];
                var card = ToolCard(shelf, j, pos, new Vector2(w, h), false, new Vector2(0.5f, 1));
                string msg = ToolBlurb(j);
                GameUI.Clickable(card, () => Toast(msg, 3.5f));
                jokerViews.Add(card);
            }
            RefreshSeals();
        }

        void BuildSealCell(Vector2 pos, Vector2 size)
        {
            var cell = R("Talismans", shelf, new Vector2(0.5f, 1), pos, size);
            Sp(cell, "inset");
            T(cell, "TALISMANS", TileArt.InterBold, 7, Muted, new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(size.x, 10));
            const float d = 38f, step = 40f, top = 12f;
            for (int i = 0; i < RunState.MaxTalismans; i++)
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
        /// <summary>A Tool card: rarity frame, icon medallion, name, and a live note for counters.</summary>
        RectTransform ToolCard(Transform parent, Tool j, Vector2 pos, Vector2 size, bool selected, Vector2? anchor = null)
        {
            var def = j.Def;
            var an = anchor ?? Center;
            if (selected) Sp(R("Select", parent, an, pos, size + new Vector2(22, 22)), "card_select");
            var card = R("Tool", parent, an, pos, size);
            Sp(card, CardSprites[(int)def.Rarity]).raycastTarget = true;
            float art = Mathf.Min(size.x * 0.6f, size.y * 0.46f);
            ToolArt(card, j.Id, new Vector2(0, size.y * 0.08f), art);
            Fit(T(card, def.Name, TileArt.CinzelBold, 10, Ivory, new Vector2(0.5f, 0), new Vector2(0, 15), new Vector2(size.x - 10, 22)), 6, 10);
            string v = ToolValue(j);
            if (v.Length > 0)
            {
                var pill = R("Value", card, new Vector2(0.5f, 1), new Vector2(0, -11), new Vector2(size.x - 12, 14));
                Sp(pill, "pill_dark");
                Fit(T(pill, v, TileArt.InterBold, 8.5f, GoldLight, Center, Vector2.zero, new Vector2(size.x - 16, 12)), 5, 9);
            }
            return card;
        }

        void ToolArt(RectTransform card, ToolId id, Vector2 pos, float width)
        {
            var m = R("Art", card, Center, pos, new Vector2(width, width));
            Sp(m, "medal", null, false).raycastTarget = false;
            var ic = R("Icon", m, Center, Vector2.zero, new Vector2(width * 0.56f, width * 0.56f));
            Sp(ic, ToolIcons[(int)id], null, false).raycastTarget = false;
        }

        string ToolValue(Tool t)
        {
            switch (t.Id)
            {
                case ToolId.Pickaxe: return run.PicksThisHand % 4 == 3 ? "NEXT IS FREE" : (3 - run.PicksThisHand % 4) + " to free";
                case ToolId.SecondWind: return run.SecondWindUsed ? "used" : "ready";
                case ToolId.GoldPan: return (run.PairsThisHand % 3) + "/3";
                default: return "";
            }
        }

        string ToolBlurb(Tool t) => t.Def.Name + ": " + t.Def.Desc + ".";

        /// <summary>A shop card: type tag, art, name, description, flavor.</summary>
        RectTransform ItemCard(Transform parent, ShopItem item, Vector2 pos, Vector2 size, Vector2? anchor = null)
        {
            string tag, name, desc, flavor, frame; Color tagCol;
            var card = R("Item", parent, anchor ?? Center, pos, size);
            if (item.IsSlot)
            {
                frame = "card_uncommon"; tag = "RACK UPGRADE"; tagCol = GoldTitle;
                name = "Extra Slot"; desc = "+1 rack slot for the rest of the run"; flavor = "Room for one more.";
            }
            else if (item.IsTalisman)
            {
                int t = (int)item.Talisman;
                frame = "card_talisman"; tag = "TALISMAN · ONE USE"; tagCol = TalismanCol;
                name = RunState.TalismanNames[t]; desc = RunState.TalismanDescs[t]; flavor = RunState.TalismanFlavors[t];
            }
            else
            {
                var def = RunState.Def(item.Tool);
                frame = CardSprites[(int)def.Rarity]; tag = RarityNames[(int)def.Rarity] + " TOOL"; tagCol = RarityCol[(int)def.Rarity];
                name = def.Name; desc = def.Desc; flavor = def.Flavor;
            }
            Sp(card, frame).raycastTarget = true;
            Fit(T(card, tag, TileArt.InterBold, 8, tagCol, new Vector2(0.5f, 1), new Vector2(0, -15), new Vector2(size.x - 20, 12)), 6, 8);
            if (item.IsSlot)
            {
                var sl = R("Slot", card, new Vector2(0.5f, 1), new Vector2(0, -58), new Vector2(34, 44));
                Sp(sl, "slot");
                T(sl, "+1", TileArt.CinzelBold, 16, GoldTitle, Center, Vector2.zero, new Vector2(34, 30));
            }
            else if (item.IsTalisman)
            {
                var s = R("Seal", card, new Vector2(0.5f, 1), new Vector2(0, -58), new Vector2(46, 46));
                Sp(s, "seal", null, false);
                Sp(R("Icon", s, Center, Vector2.zero, new Vector2(22, 22)), TalismanIcons[(int)item.Talisman], null, false);
            }
            else ToolArt(card, item.Tool, new Vector2(0, size.y / 2f - 58), 48f);
            Fit(T(card, name, TileArt.CinzelBold, 13, Ivory, new Vector2(0.5f, 1), new Vector2(0, -98), new Vector2(size.x - 10, 17)), 8, 13);
            Fit(T(card, desc, TileArt.InterSemi, 9.5f, Ivory, new Vector2(0.5f, 1), new Vector2(0, -126), new Vector2(size.x - 12, 38)), 7, 10);
            var ft = Fit(T(card, flavor, TileArt.InterSemi, 8.5f, Muted, new Vector2(0.5f, 1), new Vector2(0, -160), new Vector2(size.x - 14, 22)), 6, 8);
            ft.fontStyle = FontStyle.Italic;
            return card;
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
