using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mahjong
{
    /// <summary>
    /// Premium-classic UI built in code on a 390x844 reference layout (same units as the design mockup).
    /// HUD on top, ability-tile tray at the bottom with Undo / Shuffle at its ends, armed banner, toasts,
    /// end-of-level panels and the level select screen.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        public static readonly Color Gold = Hex("#e2bd62"), GoldLight = Hex("#f5e3b0"), GoldTitle = Hex("#f5d06b");
        public static readonly Color Ivory = Hex("#fbf3df"), Muted = Hex("#d9cba6"), Ink = Hex("#2a1d05"), TileInk = Hex("#17181c");
        const float TrayInner = 366f;

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        GameController game;
        RectTransform safe, hud, levelSelect, mainMenu, panel, toast, banner, scrollContent;
        ScrollRect scroll;
        Text menuPlayText, menuStarsText, levelsStarsText;
        Text levelText, movesText, toastText, bannerText, goalText, scoreText;
        RectTransform goal;
        readonly Image[] goalStars = new Image[3];
        Image barFill, bannerIcon, bannerBg;
        CanvasGroup toastGroup;
        float toastUntil;
        Rect lastSafe;
        int lastSafeW, lastSafeH;

        class Slot
        {
            public RectTransform holder;
            public Image card, glow, back1, back2;
            public GameObject countChip, boardChip, adChip;
            public Text count, label, board;
            public float baseY;
        }
        readonly Slot[] slots = new Slot[GameState.AbilityCount];
        Text undoCount, shuffleCount, hintCount;
        Image hintImg;
        GameObject hintChip;
        RectTransform lastCombo;
        Image undoImg, shuffleImg;

        public static GameUI Current { get; private set; }

        public static GameUI Create(GameController game)
        {
            var go = new GameObject("UI", typeof(RectTransform));
            var ui = go.AddComponent<GameUI>();
            Current = ui;
            ui.game = game;
            ui.Build();
            return ui;
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(390, 844);
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100;
            gameObject.AddComponent<GraphicRaycaster>();
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            safe = Stretch("Safe", transform);
            BuildMainMenu();
            BuildLevelSelect();
            BuildHud();
            BuildPanel();
            ApplySafeArea();
        }

        void Update()
        {
            if (Screen.safeArea != lastSafe || Screen.width != lastSafeW || Screen.height != lastSafeH) ApplySafeArea();
            if (toastGroup != null) toastGroup.alpha = Mathf.Clamp01((toastUntil - Time.unscaledTime) / 0.3f);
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

        // ================= HUD =================
        void BuildHud()
        {
            hud = Stretch("HUD", safe);

            var top = Rect("TopBar", hud, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(-32, 84));
            Img(top, "hud_panel", Color.white, true, true);
            var menu = Rect("Menu", top, V(0, 0.5f), V(0, 0.5f), V(0.5f, 0.5f), V(37, 0), V(46, 46));
            Img(menu, "hud_menu"); Clickable(menu, () => game.Pause());
            var hint = Rect("Hint", top, V(1, 0.5f), V(1, 0.5f), V(0.5f, 0.5f), V(-37, 0), V(46, 46));
            hintImg = Img(hint, "hud_hint"); Clickable(hint, () => game.UseHint());
            var hchip = Rect("Count", hint, V(1, 1), V(1, 1), V(0.5f, 0.5f), V(-3, -3), V(20, 18));
            Img(hchip, "chip_gold", Color.white, true);
            hintCount = Label(hchip, "3", TileArt.CinzelBold, 11, Ink, V(0.5f, 0.5f), V(0, 0.5f), V(20, 18));
            hintChip = hchip.gameObject;
            levelText = Label(top, "L E V E L  1", TileArt.CinzelSemi, 11, Gold, V(0.5f, 1), V(0, -17), V(220, 16));
            movesText = Label(top, "", TileArt.CinzelBold, 28, Ivory, V(0.5f, 0.5f), V(0, 1), V(240, 36));
            var track = Rect("Track", top, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 13), V(150, 5));
            scoreText = Label(hud, "", TileArt.CinzelBold, 24, Gold, V(0.5f, 1), V(0, -168), V(300, 34));
            scoreText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            Img(track, "bar_track", Color.white, true);
            var fill = Rect("Fill", track, V(0, 0), V(0, 1), V(0, 0.5f), Vector2.zero, V(60, 0));
            barFill = Img(fill, "bar_fill", Color.white, true);

            // star goal chip
            goal = Rect("Goal", hud, V(0.5f, 1), V(0.5f, 1), V(0.5f, 1), V(0, -110), V(260, 26));
            Img(goal, "toast", new Color(1, 1, 1, 0.85f), true);
            for (int i = 0; i < 3; i++)
                goalStars[i] = Img(Rect("Star", goal, V(0, 0.5f), V(0, 0.5f), V(0.5f, 0.5f), V(18 + i * 15, 0), V(14, 14)), "star_full");
            goalText = Label(goal, "", TileArt.InterSemi, 11, GoldLight, V(0, 0.5f), V(0, 0), V(200, 24));
            goalText.alignment = TextAnchor.MiddleLeft;

            // toast + armed banner
            toast = Rect("Toast", hud, V(0.5f, 1), V(0.5f, 1), V(0.5f, 1), V(0, -148), V(280, 34));
            Img(toast, "toast", Color.white, true);
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0; toastGroup.blocksRaycasts = false;
            toastText = Label(toast, "", TileArt.InterSemi, 13, GoldLight, V(0.5f, 0.5f), Vector2.zero, V(360, 30));

            banner = Rect("Banner", hud, V(0.5f, 1), V(0.5f, 1), V(0.5f, 1), V(0, -114), V(342, 44));
            bannerBg = Img(banner, "banner", Color.white);
            var icon = Rect("Icon", banner, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), Vector2.zero, V(26, 26));
            bannerIcon = icon.gameObject.AddComponent<Image>();
            bannerIcon.raycastTarget = false;
            bannerText = Label(banner, "", TileArt.InterSemi, 13, Color.white, V(0.5f, 0.5f), Vector2.zero, V(260, 30));
            bannerText.alignment = TextAnchor.MiddleLeft;
            var cancel = Rect("Cancel", banner, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(120, 0), V(62, 26));
            Img(cancel, "btn_dark", Color.white, true, true);
            Label(cancel, "Cancel", TileArt.InterSemi, 11, GoldLight, V(0.5f, 0.5f), Vector2.zero, V(62, 26));
            Clickable(cancel, () => game.CancelArmed());
            banner.gameObject.SetActive(false);

            BuildTray();
        }

        void BuildTray()
        {
            var tray = Rect("Tray", hud, V(0, 0), V(1, 0), V(0.5f, 0), V(0, 16), V(-24, 150));
            Img(tray, "tray_panel", Color.white, true, true);
            var inner = Rect("Inner", tray, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), Vector2.zero, V(TrayInner, 150));

            (undoImg, undoCount) = Tool(inner, "undo", "UNDO", -152, () => game.UseUndo());
            (shuffleImg, shuffleCount) = Tool(inner, "shuffle", "SHUFFLE", 152, () => game.UseShuffle());
            foreach (float x in new[] { -119f, 119f })
            {
                var d = Rect("Divider", inner, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(x, 4), V(4, 96));
                Img(d, "divider");
            }
            float[] xs = { -84, -28, 28, 84 };
            for (int i = 0; i < GameState.AbilityCount; i++) slots[i] = AbilitySlot(inner, (Ability)i, xs[i]);
        }

        (Image, Text) Tool(RectTransform parent, string key, string label, float x, Action onClick)
        {
            var root = Rect("Tool_" + key, parent, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(x, 0), V(56, 110));
            var btn = Rect("Button", root, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, 12), V(46, 46));
            var img = Img(btn, "tool_" + key, Color.white, false, true);
            Clickable(btn, onClick);
            var chip = Rect("Count", btn, V(1, 1), V(1, 1), V(0.5f, 0.5f), V(-4, -4), V(20, 18));
            Img(chip, "chip_gold", Color.white, true);
            var count = Label(chip, "0", TileArt.CinzelBold, 11, Ink, V(0.5f, 0.5f), V(0, 0.5f), V(20, 18));
            Label(root, label, TileArt.CinzelSemi, 8.5f, new Color(Gold.r, Gold.g, Gold.b, 0.85f), V(0.5f, 0.5f), V(0, -27), V(70, 14));
            return (img, count);
        }

        Slot AbilitySlot(RectTransform parent, Ability a, float x)
        {
            var s = new Slot();
            var root = Rect("Ability_" + a, parent, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(x, 0), V(56, 140));
            root.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);   // hit area
            Clickable(root, () => game.UseAbility(a));
            s.baseY = 12;
            s.holder = Rect("Holder", root, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, s.baseY), V(54, 71));
            s.glow = Img(Rect("Glow", s.holder, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(-2.5f, 3.4f), V(83, 98)), "card_glow", TileArt.AbilityColors[(int)a]);
            s.back2 = Img(Rect("Back2", s.holder, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(6, 6), V(54, 71)), "card_back");
            s.back1 = Img(Rect("Back1", s.holder, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(3, 3), V(54, 71)), "card_back");
            s.card = Img(Rect("Card", s.holder, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), Vector2.zero, V(54, 71)), "card_" + TileArt.Key(a));
            var chip = Rect("Count", s.holder, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(21, -30), V(28, 20));
            Img(chip, "chip_gold", Color.white, true);
            s.count = Label(chip, "×0", TileArt.CinzelBold, 11, Ink, V(0.5f, 0.5f), V(0, 0.5f), V(28, 20));
            s.countChip = chip.gameObject;
            var bchip = Rect("OnBoard", s.holder, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(-2, -33), V(46, 14));
            Img(bchip, "chip_dark", Color.white, true);
            s.board = Label(bchip, "", TileArt.InterSemi, 7, new Color(Gold.r, Gold.g, Gold.b, 0.95f), V(0.5f, 0.5f), V(0, 0.5f), V(60, 14));
            s.boardChip = bchip.gameObject;
            var achip = Rect("AdBadge", s.holder, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(21, 29), V(24, 24));
            Img(achip, "btn_round_gold", Color.white);
            Img(Rect("Icon", achip, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), Vector2.zero, V(16, 16)), "icon_ad");
            s.adChip = achip.gameObject;
            s.label = Label(root, GameState.AbilityNames[(int)a].ToUpperInvariant(), TileArt.CinzelSemi, 9.5f, Gold, V(0.5f, 0.5f), V(0, -44), V(70, 14));
            return s;
        }

        public void ShowHud(bool on) => hud.gameObject.SetActive(on);

        public void SetHud(int level, int movesLeft, int tilesLeft, int totalTiles, int[] charges, int[] onBoard, int shuffles, int undos, Ability? armed)
        {
            levelText.text = Spaced("LEVEL") + "  " + level;
            string col = movesLeft <= 3 ? "#ff8a6b" : "#fbf3df";
            movesText.text = "<color=" + col + ">" + movesLeft + "</color> <size=15><color=#d9cba6>" + (movesLeft == 1 ? "MOVE" : "MOVES") + "</color></size>";
            float frac = totalTiles > 0 ? 1f - tilesLeft / (float)totalTiles : 0f;
            barFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(5f, 150f * frac), 0);

            for (int i = 0; i < GameState.AbilityCount; i++)
            {
                var s = slots[i];
                int n = charges[i];
                bool on = armed.HasValue && (int)armed.Value == i;
                s.card.sprite = TileArt.UI(n > 0 ? "card_" + TileArt.Key((Ability)i) : "card_empty_" + TileArt.Key((Ability)i));
                s.back1.enabled = n >= 2;
                s.back2.enabled = n >= 3;
                s.countChip.SetActive(n > 0);
                s.count.text = "×" + n;
                s.boardChip.SetActive(n == 0 && onBoard[i] > 0);
                s.adChip.SetActive(n == 0 && Ads.Enabled);
                s.board.text = onBoard[i] + " on board";
                s.glow.enabled = on;
                s.holder.anchoredPosition = new Vector2(0, s.baseY + (on ? 12 : 0));
                s.label.color = n > 0 || on ? (on ? GoldTitle : Gold) : new Color(Gold.r, Gold.g, Gold.b, 0.5f);
            }
            undoCount.text = undos.ToString();
            shuffleCount.text = shuffles.ToString();
            undoImg.color = undos > 0 ? Color.white : new Color(1, 1, 1, 0.4f);
            shuffleImg.color = shuffles > 0 ? Color.white : new Color(1, 1, 1, 0.4f);
        }

        public void SetHints(int n)
        {
            hintCount.text = n.ToString();
            hintChip.SetActive(n > 0);
            hintImg.color = n > 0 ? Color.white : new Color(1, 1, 1, 0.4f);
        }

        /// <summary>Demo roguelike-mode HUD: Chips x Mult combo score (see ComboScorer).</summary>
        public void SetScore(long score, float mult)
        {
            if (scoreText != null) scoreText.text = "SCORE " + score + "  \u00d7" + mult.ToString("0.0");
        }

        /// <summary>Floating "Combo xN" text at a screen position.</summary>
        public void Combo(int n, Vector3 screenPos)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(hud, screenPos, null, out local);
            float half = hud.rect.width / 2f - 115f;
            local.x = Mathf.Clamp(local.x, -half, half);
            if (lastCombo != null) Destroy(lastCombo.gameObject);
            var rt = Rect("Combo", hud, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), local + V(0, 40), V(220, 40));
            string col = n >= 5 ? "#ffb25c" : n >= 3 ? "#ffe08a" : "#fbf3df";
            var t = Label(rt, "<color=" + col + ">COMBO ×" + n + "</color>", TileArt.CinzelBold, n >= 5 ? 24 : 20, Ivory, V(0.5f, 0.5f), Vector2.zero, V(220, 40));
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.6f); sh.effectDistance = new Vector2(1.5f, -2f);
            var cg = rt.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false; t.raycastTarget = false;
            lastCombo = rt;
            StartCoroutine(ComboRoutine(rt, cg));
        }

        System.Collections.IEnumerator ComboRoutine(RectTransform rt, CanvasGroup cg)
        {
            Vector2 start = rt.anchoredPosition;
            const float dur = 0.9f;
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
            {
                if (rt == null) yield break;
                float k = t / dur;
                rt.anchoredPosition = start + V(0, 50 * (1 - (1 - k) * (1 - k)));
                float pop = k < 0.15f ? Mathf.Lerp(0.6f, 1.15f, k / 0.15f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((k - 0.15f) / 0.2f));
                rt.localScale = Vector3.one * pop;
                cg.alpha = k < 0.65f ? 1 : 1 - (k - 0.65f) / 0.35f;
                yield return null;
            }
            if (rt != null) Destroy(rt.gameObject);
        }

        public void SetGoal(int stars, string text)
        {
            for (int i = 0; i < 3; i++) goalStars[i].sprite = TileArt.UI(i < stars ? "star_full" : "star_empty");
            goalText.text = text;
            float tw = goalText.preferredWidth;
            float w = 18 + 3 * 15 + 6 + tw + 16;
            goal.sizeDelta = V(w, 26);
            goalText.rectTransform.sizeDelta = V(tw + 4, 24);
            goalText.rectTransform.anchoredPosition = V(18 + 3 * 15 + 2 + tw / 2f, 0);
        }

        public void Toast(string msg, float seconds = 2.2f)
        {
            toast.anchoredPosition = V(0, banner.gameObject.activeSelf ? -164 : -148);
            toastText.text = msg;
            toast.sizeDelta = V(Mathf.Min(370, toastText.preferredWidth + 40), 34);
            toastUntil = Time.unscaledTime + seconds;
        }

        public void ShowBanner(Ability a, string text)
        {
            banner.gameObject.SetActive(true);
            goal.gameObject.SetActive(false);
            bannerBg.color = new Color(TileArt.AbilityColors[(int)a].r * 0.85f, TileArt.AbilityColors[(int)a].g * 0.6f, TileArt.AbilityColors[(int)a].b * 0.5f, 0.95f);
            bannerIcon.sprite = TileArt.Badge(a);
            bannerText.text = text;
            float tw = Mathf.Min(220, bannerText.preferredWidth);
            float total = 26 + 8 + tw + 12 + 62;
            float x0 = -total / 2f;
            bannerIcon.rectTransform.anchoredPosition = V(x0 + 13, 0);
            bannerText.rectTransform.sizeDelta = V(tw + 4, 30);
            bannerText.rectTransform.anchoredPosition = V(x0 + 34 + tw / 2f, 0);
            ((RectTransform)banner.Find("Cancel")).anchoredPosition = V(x0 + 34 + tw + 12 + 31, 0);
            toastUntil = 0;
        }

        public void HideBanner()
        {
            if (banner != null) banner.gameObject.SetActive(false);
            if (goal != null) goal.gameObject.SetActive(true);
        }

        public void Punch(Ability a) => StartCoroutine(PunchRoutine(slots[(int)a].holder));

        IEnumerator PunchRoutine(RectTransform rt)
        {
            const float dur = 0.5f;
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
            {
                rt.localScale = Vector3.one * (1f + 0.28f * Mathf.Sin(t / dur * Mathf.PI));
                yield return null;
            }
            rt.localScale = Vector3.one;
        }

        // ================= panels =================
        void BuildPanel()
        {
            panel = Stretch("Panel", safe);
            var dim = panel.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.62f);
            panel.gameObject.SetActive(false);
        }

        public bool PanelOpen => panel.gameObject.activeSelf;

        RectTransform OpenCard(float w, float h)
        {
            foreach (Transform c in panel) Destroy(c.gameObject);
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();
            var card = Rect("Card", panel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), Vector2.zero, V(w, h));
            Img(card, "panel_card", Color.white, true, true);
            StartCoroutine(PopIn(card));
            lastCard = card;
            return card;
        }

        IEnumerator PopIn(RectTransform rt)
        {
            const float dur = 0.22f;
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
            {
                if (rt == null) yield break;   // panel was replaced mid-animation
                float k = t / dur;
                rt.localScale = Vector3.one * (0.86f + 0.14f * (1 - (1 - k) * (1 - k)) + 0.04f * Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
        }

        float Title(RectTransform card, string title, float y)
        {
            // Long titles shrink to fit inside the card (keeps a 24 px margin each side).
            float maxW = Mathf.Max(180f, card.sizeDelta.x - 48f);
            var t = Label(card, title.ToUpperInvariant(), TileArt.CinzelBold, 24, GoldTitle, V(0.5f, 1), V(0, y), V(maxW, 34));
            while (t.fontSize > 15 && t.preferredWidth > maxW) t.fontSize--;
            Img(Rect("Ornament", card, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, y - 28), V(200, 13)), "ornament");
            return y - 28;
        }

        Text PanelButton(RectTransform card, string label, bool primary, float y, Action action, bool enabled = true, float width = 240)
        {
            var r = Rect("Button", card, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, y), V(width, 48));
            var img = Img(r, primary ? "btn_gold" : "btn_dark", Color.white, true, true);
            bool ad = label.StartsWith("@ad ");
            if (ad) label = label.Substring(4);
            var t = Label(r, label, primary ? TileArt.CinzelBold : TileArt.CinzelSemi, primary ? 16 : 14, primary ? Ink : GoldLight, V(0.5f, 0.5f), V(0, 1), V(width, 48));
            if (ad)
            {
                float tw = t.preferredWidth;
                t.rectTransform.anchoredPosition = V(14, 1);
                Img(Rect("AdIcon", r, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(14 - tw / 2f - 18, 0), V(22, 22)), primary ? "icon_ad" : "icon_ad_light");
            }
            if (enabled) Clickable(r, action);
            else { img.color = new Color(1, 1, 1, 0.35f); t.color = new Color(t.color.r, t.color.g, t.color.b, 0.45f); }
            return t;
        }

        public void ShowPanel(string title, string body, int stars, params (string label, Action action, bool enabled)[] buttons)
        {
            float h = 160 + (stars >= 0 ? 84 : 0) + buttons.Length * 60;
            var card = OpenCard(320, h);
            float y = Title(card, title, -44) - 32;
            var b = Label(card, body, TileArt.InterSemi, 14, Muted, V(0.5f, 1), V(0, y), V(280, 40));
            b.horizontalOverflow = HorizontalWrapMode.Wrap;
            y -= 34;
            if (stars >= 0)
            {
                for (int i = 0; i < 3; i++)
                {
                    float size = i == 1 ? 62 : 50;
                    var st = Rect("Star", card, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V((i - 1) * 64, y - 30 + (i == 1 ? 6 : 0)), V(size, size));
                    Img(st, i < stars ? "star_full" : "star_empty");
                    if (i < stars) StartCoroutine(StarPop(st, 0.25f + i * 0.22f));
                }
                y -= 84;
            }
            for (int i = 0; i < buttons.Length; i++)
            {
                PanelButton(card, buttons[i].label, i == 0, y - 26, buttons[i].action, buttons[i].enabled);
                y -= 60;
            }
        }

        IEnumerator StarPop(RectTransform rt, float delay)
        {
            rt.localScale = Vector3.zero;
            for (float t = 0; t < delay; t += Time.unscaledDeltaTime) yield return null;
            if (rt == null) yield break;   // panel closed before the star appeared
            AudioManager.Play(Sfx.Star, 0f);
            const float dur = 0.3f;
            for (float t = 0; t < dur; t += Time.unscaledDeltaTime)
            {
                if (rt == null) yield break;
                float k = t / dur;
                rt.localScale = Vector3.one * (k < 0.7f ? Mathf.Lerp(0, 1.25f, k / 0.7f) : Mathf.Lerp(1.25f, 1f, (k - 0.7f) / 0.3f));
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one;
        }

        public void HidePanel() => panel.gameObject.SetActive(false);

        RectTransform lastCard;

        /// <summary>A small underlined text link at the bottom of the panel that's showing.</summary>
        public void AddPanelLink(string text, Action onClick)
        {
            if (lastCard == null) return;
            lastCard.sizeDelta += V(0, 34);
            var link = Rect("Link", lastCard, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 38), V(220, 30));
            var t = Label(link, "<i>" + text + "</i>", TileArt.InterSemi, 13, new Color(GoldLight.r, GoldLight.g, GoldLight.b, 0.85f), V(0.5f, 0.5f), Vector2.zero, V(220, 30));
            var line = Rect("Underline", link, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, -9), V(t.preferredWidth, 1));
            line.gameObject.AddComponent<Image>().color = new Color(Gold.r, Gold.g, Gold.b, 0.5f);
            Clickable(link, onClick);
        }

        public void ShowReport(string email, Action writeEmail, Action back)
        {
            var card = OpenCard(320, 490);
            float y = Title(card, "Report a problem", -44) - 30;
            var body = Label(card, "Something wrong with a puzzle or the game? Tell us what happened.\n\nYour email app opens with a message to us. It includes the level, board number and phone model so we can recreate your board. Nothing is sent until you tap Send.",
                TileArt.InterSemi, 13, Muted, V(0.5f, 1), V(0, y - 62), V(270, 130));
            body.horizontalOverflow = HorizontalWrapMode.Wrap; body.lineSpacing = 1.1f;
            Label(card, email, TileArt.InterSemi, 13, GoldLight, V(0.5f, 1), V(0, y - 146), V(290, 22));
            y -= 196;
            PanelButton(card, "Write email", true, y, () => writeEmail(), true, 250); y -= 58;
            Text copyLabel = null;
            copyLabel = PanelButton(card, "Copy address", false, y, () => { GUIUtility.systemCopyBuffer = email; copyLabel.text = "Copied!"; }, true, 250); y -= 58;
            PanelButton(card, "Back", false, y, back, true, 250);
        }

        // ---------- simulated rewarded ad (editor / until a real ad network is installed) ----------
        public void ShowSimulatedAd(float seconds, Action<bool> onDone) => StartCoroutine(SimulatedAd(seconds, onDone));

        IEnumerator SimulatedAd(float seconds, Action<bool> onDone)
        {
            var root = Stretch("SimAd", transform);
            root.SetAsLastSibling();
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0.02f, 0.05f, 0.04f, 0.97f);
            Label(root, Spaced("TEST AD"), TileArt.CinzelSemi, 13, Gold, V(0.5f, 1), V(0, -70), V(300, 20));
            var box = Rect("Box", root, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, 30), V(300, 260));
            Img(box, "panel_card", Color.white, true, true);
            Img(Rect("Icon", box, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(0, 40), V(84, 84)), "icon_ad_light");
            var msg = Label(box, "A real video ad plays here on a phone.", TileArt.InterSemi, 14, Ivory, V(0.5f, 0.5f), V(0, -40), V(250, 44));
            msg.horizontalOverflow = HorizontalWrapMode.Wrap;
            var count = Label(root, "", TileArt.CinzelBold, 18, GoldLight, V(0.5f, 0), V(0, 150), V(300, 30));
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                count.text = "Reward in " + Mathf.CeilToInt(seconds - t);
                yield return null;
            }
            count.text = "Reward earned!";
            bool closed = false;
            var close = Rect("Close", root, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 96), V(200, 46));
            Img(close, "btn_gold", Color.white, true, true);
            Label(close, "Collect", TileArt.CinzelBold, 16, Ink, V(0.5f, 0.5f), V(0, 1), V(200, 46));
            Clickable(close, () => closed = true);
            float auto = Time.unscaledTime + 8f;   // automation / unattended runs
            while (!closed && Time.unscaledTime < auto) yield return null;
            Destroy(root.gameObject);
            onDone?.Invoke(true);
        }

        // ---------- settings ----------
        public void ShowSettings(Action onBack)
        {
            var card = OpenCard(320, 576 + (AdConfig.HasPrivacyPolicy ? 56 : 0));
            float y = Title(card, "Settings", -44) - 44;
            SettingRow(card, y, "music", "Music", () => Settings.Music, v => Settings.Music = v); y -= 60;
            SettingRow(card, y, "sound", "Sound effects", () => Settings.Sound, v => Settings.Sound = v); y -= 60;
            SettingRow(card, y, "vibrate", "Vibration", () => Settings.Vibration, v => Settings.Vibration = v); y -= 70;
            PanelButton(card, "How to play", false, y, () => ShowHowTo(() => ShowSettings(onBack)), true, 260); y -= 56;
            PanelButton(card, "Credits", false, y, () => ShowCredits(() => ShowSettings(onBack)), true, 260); y -= 56;
            PanelButton(card, "Report a problem", false, y, () => game.ReportProblem(() => ShowSettings(onBack)), true, 260); y -= 56;
            if (AdConfig.HasPrivacyPolicy) { PanelButton(card, "Privacy policy", false, y, () => Application.OpenURL(AdConfig.PrivacyPolicyUrl), true, 260); y -= 56; }
            PanelButton(card, "Reset progress", false, y, () => game.ResetProgress(), true, 260); y -= 56;
            PanelButton(card, "Done", true, y - 6, onBack, true, 260);
        }

        void SettingRow(RectTransform card, float y, string icon, string label, Func<bool> get, Action<bool> set)
        {
            var row = Rect("Row_" + icon, card, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, y), V(272, 50));
            Img(row, "row_bg", Color.white, true, true);
            Img(Rect("Icon", row, V(0, 0.5f), V(0, 0.5f), V(0.5f, 0.5f), V(28, 0), V(22, 22)), "icon_" + icon, Gold);
            var t = Label(row, label, TileArt.InterSemi, 15, Ivory, V(0, 0.5f), V(130, 0), V(160, 30));
            t.alignment = TextAnchor.MiddleLeft;
            var tog = Rect("Toggle", row, V(1, 0.5f), V(1, 0.5f), V(0.5f, 0.5f), V(-38, 0), V(52, 30));
            var bg = Img(tog, get() ? "toggle_on" : "toggle_off", Color.white, false, true);
            var knob = Rect("Knob", tog, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(get() ? 11 : -11, 0), V(26, 26));
            Img(knob, "toggle_knob");
            Clickable(row, () =>
            {
                bool v = !get();
                set(v);
                bg.sprite = TileArt.UI(v ? "toggle_on" : "toggle_off");
                knob.anchoredPosition = V(v ? 11 : -11, 0);
            });
        }

        // ---------- how to play ----------
        static readonly string[,] HowPages =
        {
            { "Match free tiles", "Tap two matching tiles that are free: nothing on top, and an open left or right side.", "tut_free" },
            { "Fewer moves, more stars", "Every match and every ability costs 1 move. Finish within the move limit, and use abilities to save moves for 3 stars.", "tut_stack" },
            { "Earn abilities", "Glowing tiles hold abilities. Clear a glowing tile and its power is yours to use.", "abilities" },
            { "Frozen tiles", "Iced tiles can't be picked. Clear a tile right beside, on top of or under one to thaw it. Bomb and Seeker break ice too.", "tut_ice" },
            { "Use them well", "", "list" },
        };

        public void ShowHowTo(Action onDone, int page = 0)
        {
            var card = OpenCard(330, 500);
            float y = Title(card, HowPages[page, 0], -44) - 24;
            string art = HowPages[page, 2];
            if (art == "list")
            {
                string[] lines = { "Clears the top tiles in a + shape, plus their partners", "Clears any tile, even a buried or frozen one, with its twin", "Matches any two free tiles", "Clears up to 3 free pairs at once" };
                for (int i = 0; i < 4; i++)
                {
                    var row = Rect("Ab", card, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, y - 34 - i * 66), V(290, 58));
                    Img(row, "row_bg", Color.white, true);
                    Img(Rect("Badge", row, V(0, 0.5f), V(0, 0.5f), V(0.5f, 0.5f), V(30, 0), V(38, 38)), "card_" + TileArt.Key((Ability)i));
                    var n = Label(row, GameState.AbilityNames[i].ToUpperInvariant(), TileArt.CinzelBold, 12, GoldTitle, V(0, 1), V(150, -14), V(190, 18)); n.alignment = TextAnchor.MiddleLeft;
                    var d = Label(row, lines[i], TileArt.InterSemi, 11, Muted, V(0, 0), V(150, 19), V(190, 30)); d.alignment = TextAnchor.UpperLeft; d.horizontalOverflow = HorizontalWrapMode.Wrap;
                }
            }
            else
            {
                if (art == "abilities")
                {
                    for (int i = 0; i < 4; i++)
                        Img(Rect("Card", card, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V((i - 1.5f) * 64, y - 72), V(54, 71)), "card_" + TileArt.Key((Ability)i));
                }
                else
                {
                    var sp = TileArt.UI(art);
                    float w = art == "tut_free" ? 260 : 200;
                    float h = sp != null ? w * sp.rect.height / sp.rect.width : 120;
                    Img(Rect("Art", card, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, y - 80), V(w, h)), art);
                }
                var body = Label(card, HowPages[page, 1], TileArt.InterSemi, 15, Ivory, V(0.5f, 1), V(0, y - 210), V(280, 90));
                body.horizontalOverflow = HorizontalWrapMode.Wrap;
                body.lineSpacing = 1.15f;
            }
            int count = HowPages.GetLength(0);
            for (int i = 0; i < count; i++)
                Img(Rect("Dot", card, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V((i - (count - 1) / 2f) * 16, 92), V(8, 8)), "page_dot", i == page ? GoldTitle : new Color(1, 1, 1, 0.25f));
            bool last = page == count - 1;
            var next = Rect("Next", card, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(page > 0 ? 50 : 0, 48), V(page > 0 ? 160 : 240, 46));
            Img(next, "btn_gold", Color.white, true, true);
            Label(next, last ? "Let's play" : "Next", TileArt.CinzelBold, 16, Ink, V(0.5f, 0.5f), V(0, 1), V(200, 46));
            Clickable(next, () => { if (last) onDone(); else ShowHowTo(onDone, page + 1); });
            if (page > 0)
            {
                var back = Rect("Back", card, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(-90, 48), V(70, 46));
                Img(back, "btn_dark", Color.white, true, true);
                Img(Rect("Icon", back, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), Vector2.zero, V(20, 20)), "icon_back", GoldLight);
                Clickable(back, () => ShowHowTo(onDone, page - 1));
            }
        }

        // ---------- credits ----------
        public void ShowCredits(Action onBack)
        {
            var card = OpenCard(320, 370);
            float y = Title(card, "Credits", -44) - 40;
            string text =
                "<b>Tilecaster</b>\nA Mahjong Solitaire adventure\n\n" +
                "<color=#e2bd62>Tile art & interface</color>\nOriginal\n\n" +
                "<color=#e2bd62>Music & sound effects</color>\nOriginal";
            var t = Label(card, text, TileArt.InterSemi, 13, Ivory, V(0.5f, 1), V(0, y - 70), V(280, 150));
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.lineSpacing = 1.1f;
            PanelButton(card, "Back", true, -312, onBack);
            if (Ads.CanLaunchTestSuite) AddPanelLink("Ad test suite (dev build)", Ads.LaunchTestSuite);
        }

        // ================= main menu =================
        // ================= main menu ("Journey") =================
        RectTransform menuBackdrop;
        Text menuChapterText, menuProgressText;
        Image menuProgressFill;

        void BuildMainMenu()
        {
            // full-screen scenic backdrop (outside the safe area so it fills behind notches)
            menuBackdrop = Stretch("MenuBackdrop", transform);
            menuBackdrop.SetAsFirstSibling();
            var bgImg = menuBackdrop.gameObject.AddComponent<Image>();
            bgImg.sprite = TileArt.UI("menu_bg"); bgImg.raycastTarget = false; bgImg.preserveAspect = false;
            var fitter = menuBackdrop.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fitter.aspectRatio = 390f / 844f;
            var amb = menuBackdrop.gameObject.AddComponent<MenuAmbience>();
            amb.Build(menuBackdrop);

            mainMenu = Stretch("MainMenu", safe);

            // logo: three tiles that float gently, then the wordmark
            var fan = Rect("Fan", mainMenu, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, -150), V(10, 10));
            (int kind, float x, float y, float rot)[] tiles = { (27, -70, -6, 13), (32, 66, -4, -11), (31, -2, 6, 0) };
            foreach (var t in tiles)
            {
                var r = Rect("Tile", fan, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(t.x, t.y), V(74, 96));
                r.localRotation = Quaternion.Euler(0, 0, t.rot);
                var img = r.gameObject.AddComponent<Image>();
                img.sprite = TileArt.Face(t.kind); img.raycastTarget = false;
                amb.Bob(r);
            }
            var badge = Rect("Badge", fan, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(30, 46), V(36, 36));
            Img(badge, "card_bomb").sprite = TileArt.Badge(Ability.Bomb);
            amb.Bob(badge);

            var logo = Rect("Logo", mainMenu, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, -262), V(372, 80));
            Img(logo, "logo_tilecaster");
            Label(mainMenu, Spaced("MAHJONG SOLITAIRE"), TileArt.CinzelSemi, 12, GoldLight, V(0.5f, 1), V(0, -306), V(390, 20));

            // roguelike run (experiment)
            var run = Rect("Run", mainMenu, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 470), V(270, 52));
            Img(run, "btn_dark", Color.white, true, true);
            Label(run, "ROGUE RUN", TileArt.CinzelBold, 17, GoldTitle, V(0.5f, 0.5f), V(-18, 1), V(200, 50));
            Label(run, "BETA", TileArt.InterBold, 10, Muted, V(0.5f, 0.5f), V(84, 1), V(50, 20));
            Clickable(run, () => game.StartRun());

            // journey card: chapter, progress and the big play button
            var card = Rect("Journey", mainMenu, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 330), V(330, 192));
            Img(card, "menu_card", Color.white, true);
            Label(card, Spaced("CONTINUE YOUR JOURNEY"), TileArt.InterSemi, 9.5f, new Color(Gold.r, Gold.g, Gold.b, 0.85f), V(0.5f, 1), V(0, -24), V(300, 16));
            menuChapterText = Label(card, "", TileArt.CinzelBold, 19, Ivory, V(0.5f, 1), V(0, -50), V(310, 28));
            var track = Rect("Track", card, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(-26, -82), V(206, 8));
            Img(track, "bar_track", Color.white, true);
            var fill = Rect("Fill", track, V(0, 0), V(0, 1), V(0, 0.5f), Vector2.zero, V(60, 0));
            menuProgressFill = Img(fill, "bar_fill", Color.white, true);
            Img(Rect("Star", card, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(96, -82), V(16, 16)), "star_full");
            menuProgressText = Label(card, "", TileArt.CinzelBold, 12, GoldLight, V(0.5f, 1), V(126, -82), V(50, 18));

            var glow = Rect("Glow", card, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 46), V(340, 120));
            Img(glow, "glow_gold");
            amb.Pulse(glow);
            var play = Rect("Play", card, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 46), V(270, 62));
            Img(play, "btn_gold", Color.white, true, true);
            Img(Rect("Icon", play, V(0, 0.5f), V(0, 0.5f), V(0.5f, 0.5f), V(42, 0), V(24, 24)), "icon_play", Ink);
            menuPlayText = Label(play, "PLAY", TileArt.CinzelBold, 20, Ink, V(0.5f, 0.5f), V(14, 1), V(220, 60));
            Clickable(play, () => game.PlayContinue());

            // levels + total stars
            var levels = Rect("Levels", mainMenu, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(-46, 196), V(196, 50));
            Img(levels, "btn_dark", Color.white, true, true);
            Img(Rect("Icon", levels, V(0, 0.5f), V(0, 0.5f), V(0.5f, 0.5f), V(34, 0), V(20, 20)), "icon_levels", Gold);
            Label(levels, "LEVELS", TileArt.CinzelSemi, 15, GoldLight, V(0.5f, 0.5f), V(12, 1), V(160, 50));
            Clickable(levels, () => game.ShowLevels());

            var starPill = Rect("Stars", mainMenu, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(110, 196), V(110, 50));
            Img(starPill, "btn_dark", new Color(1, 1, 1, 0.9f), true);
            Img(Rect("Star", starPill, V(0, 0.5f), V(0, 0.5f), V(0.5f, 0.5f), V(24, 1), V(20, 20)), "star_full");
            menuStarsText = Label(starPill, "0", TileArt.CinzelBold, 14, GoldLight, V(0.5f, 0.5f), V(12, 1), V(90, 40));

            float[] xs = { -70, 0, 70 };
            string[] icons = { "gear", "help", "info" };
            Action[] actions = { () => game.OpenSettings(), () => ShowHowTo(HidePanel), () => ShowCredits(HidePanel) };
            for (int i = 0; i < 3; i++)
            {
                var b = Rect("Round_" + icons[i], mainMenu, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(xs[i], 92), V(50, 50));
                Img(b, "btn_round", Color.white, false, true);
                Img(Rect("Icon", b, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), Vector2.zero, V(22, 22)), "icon_" + icons[i], Gold);
                int k = i; Clickable(b, actions[k]);
            }
            mainMenu.gameObject.SetActive(false);
            menuBackdrop.gameObject.SetActive(false);
        }

        public void ShowMainMenu(int continueLevel, bool allDone, int stars, int maxStars)
        {
            HideMenus();
            mainMenu.gameObject.SetActive(true);
            menuBackdrop.gameObject.SetActive(true);
            int lv = Mathf.Clamp(continueLevel, 1, LevelDatabase.Count);
            var ch = LevelDatabase.Chapters[LevelDatabase.Get(lv).Chapter];
            int chStars = 0;
            for (int n = ch.First; n <= ch.Last; n++) chStars += PlayerPrefs.GetInt("stars_" + n, 0);
            int chMax = (ch.Last - ch.First + 1) * 3;
            menuChapterText.text = allDone ? "Every board cleared!" : ch.Name;
            menuProgressText.text = chStars + "/" + chMax;
            menuProgressFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(6f, 206f * chStars / Mathf.Max(1, chMax)), 0);
            menuPlayText.text = allDone ? "PLAY AGAIN" : continueLevel <= 1 ? "PLAY" : "LEVEL " + continueLevel;
            menuStarsText.text = stars + "/" + maxStars;
        }

        public void HideMenus()
        {
            mainMenu.gameObject.SetActive(false);
            if (menuBackdrop != null) menuBackdrop.gameObject.SetActive(false);
            levelSelect.gameObject.SetActive(false);
        }

        // ================= level select =================
        void BuildLevelSelect()
        {
            levelSelect = Stretch("LevelSelect", safe);
            var top = Rect("Top", levelSelect, V(0, 1), V(1, 1), V(0.5f, 1), V(0, 0), V(0, 96));
            Img(top, "vignette_top", Color.white);
            var back = Rect("Back", top, V(0, 0.5f), V(0, 0.5f), V(0.5f, 0.5f), V(40, -4), V(46, 46));
            Img(back, "btn_round", Color.white, false, true);
            Img(Rect("Icon", back, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), Vector2.zero, V(20, 20)), "icon_back", Gold);
            Clickable(back, () => game.ShowMainMenu());
            Label(top, "LEVELS", TileArt.CinzelBold, 26, Ivory, V(0.5f, 0.5f), V(0, -4), V(200, 36));
            var stars = Rect("Stars", top, V(1, 0.5f), V(1, 0.5f), V(0.5f, 0.5f), V(-58, -4), V(90, 26));
            Img(Rect("Star", stars, V(0, 0.5f), V(0, 0.5f), V(0.5f, 0.5f), V(10, 0), V(20, 20)), "star_full");
            levelsStarsText = Label(stars, "0", TileArt.CinzelBold, 14, GoldLight, V(0.5f, 0.5f), V(12, 0), V(70, 26));

            var view = Rect("Viewport", levelSelect, V(0, 0), V(1, 1), V(0.5f, 1), V(0, -92), V(0, -92));
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            scrollContent = Rect("Content", view, V(0, 1), V(1, 1), V(0.5f, 1), Vector2.zero, V(0, 1500));
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = scrollContent; scroll.viewport = view;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30;
            levelSelect.gameObject.SetActive(false);
        }

        public void ShowLevelSelect(int unlocked, Func<int, int> starsOf)
        {
            HideMenus();
            levelSelect.gameObject.SetActive(true);
            foreach (Transform c in scrollContent) Destroy(c.gameObject);
            float y = -12, focusY = 0;
            int total = 0;
            foreach (var ch in LevelDatabase.Chapters)
            {
                int chStars = 0;
                for (int n = ch.First; n <= ch.Last; n++) chStars += starsOf(n);
                total += chStars;
                int chIndex = System.Array.IndexOf(LevelDatabase.Chapters, ch);
                bool chOpen = false;
                for (int n = ch.First; n <= ch.Last && !chOpen; n++) chOpen = GameController.IsOpen(n);
                bool chLocked = !GameController.ChapterFullyOpen(chIndex);
                var plaque = Rect("Chapter", scrollContent, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, y - 22), V(330, 42));
                Img(plaque, "plaque", Color.white, true);
                var name = Label(plaque, ch.Name.ToUpperInvariant(), TileArt.CinzelBold, 14, chOpen ? GoldTitle : new Color(Gold.r, Gold.g, Gold.b, 0.5f), V(0, 0.5f), V(120, 0), V(200, 30));
                name.alignment = TextAnchor.MiddleLeft;
                var cs = Label(plaque, chStars + " / " + (ch.Last - ch.First + 1) * 3, TileArt.CinzelSemi, 12, GoldLight, V(1, 0.5f), V(-76, 0), V(80, 30));
                cs.alignment = TextAnchor.MiddleRight;
                Img(Rect("Star", plaque, V(1, 0.5f), V(1, 0.5f), V(0.5f, 0.5f), V(-20, 0), V(16, 16)), "star_full");
                if (chLocked) Clickable(plaque, () => game.OfferUnlockChapter(chIndex));   // tap the chapter heading to unlock it with ads
                y -= 58;
                if (unlocked >= ch.First && unlocked <= ch.Last) focusY = -y - 60;
                for (int n = ch.First; n <= ch.Last; n++)
                {
                    int idx = n - ch.First, col = idx % 4, row = idx / 4;
                    bool open = GameController.IsOpen(n);
                    var cell = Rect("Level" + n, scrollContent, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V((col - 1.5f) * 80, y - 46 - row * 100), V(68, 84));
                    Img(cell, open ? "level_tile" : "level_tile_locked", Color.white, false, true);
                    int lv = n;
                    if (!open)
                    {
                        Clickable(cell, () => game.OfferUnlockLevel(lv));
                        continue;
                    }
                    Clickable(cell, () => game.StartLevel(lv));
                    var num = Label(cell, n.ToString(), TileArt.CinzelBold, n >= 10 ? 22 : 26, TileInk, V(0.5f, 0.5f), V(-2, 10), V(64, 36));
                    if (n == unlocked && starsOf(n) == 0)
                    {
                        var ring = Rect("Current", cell, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(-2, 3), V(80, 96));
                        Img(ring, "card_glow", GoldTitle).transform.SetAsFirstSibling();
                    }
                    int st = starsOf(n);
                    for (int s = 0; s < 3; s++)
                        Img(Rect("Star", cell, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(-2 + (s - 1) * 15, -20), V(14, 14)), s < st ? "star_full" : "star_empty", s < st ? Color.white : new Color(1, 1, 1, 0.3f));
                }
                int rows = (ch.Last - ch.First) / 4 + 1;
                y -= rows * 100 + 20;
            }
            scrollContent.sizeDelta = V(0, -y + 40);
            levelsStarsText.text = total.ToString();
            Canvas.ForceUpdateCanvases();
            float viewH = ((RectTransform)scroll.viewport).rect.height;
            scrollContent.anchoredPosition = V(0, Mathf.Clamp(focusY - 40, 0, Mathf.Max(0, -y + 40 - viewH)));
        }

        public void HideLevelSelect() => levelSelect.gameObject.SetActive(false);

        // ================= helpers =================
        public static Vector2 V(float x, float y) => new Vector2(x, y);

        public static string Spaced(string s) => string.Join(" ", s.ToCharArray());

        public static RectTransform Stretch(string name, Transform parent)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public static Image Img(RectTransform rt, string sprite, Color? color = null, bool sliced = false, bool raycast = false)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = TileArt.UI(sprite);
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color ?? Color.white;
            img.raycastTarget = raycast;
            return img;
        }

        public static void Clickable(RectTransform rt, Action onClick)
        {
            // A button only receives taps if its own graphic is a raycast target.
            var graphic = rt.gameObject.GetComponent<Graphic>();
            if (graphic == null) { var hit = rt.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0); graphic = hit; }
            graphic.raycastTarget = true;
            var b = rt.gameObject.GetComponent<Button>();
            if (b == null) b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = graphic;
            b.transition = Selectable.Transition.ColorTint;
            var colors = b.colors;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            b.colors = colors;
            b.onClick.AddListener(() => { AudioManager.Play(Sfx.Button, 0f); onClick(); });
        }

        public static Text Label(Transform parent, string text, Font font, float size, Color color, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var rt = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = Mathf.RoundToInt(size);
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }
    }

    /// <summary>Main menu atmosphere: rising lanterns, falling petals, floating logo tiles, a pulsing glow.</summary>
    public class MenuAmbience : MonoBehaviour
    {
        struct Lantern { public RectTransform rt, glow; public Image glowImg; public float x, speed, phase, scale; }
        struct Petal { public RectTransform rt; public float x, speed, drift, phase, spin; }
        readonly List<Lantern> lanterns = new List<Lantern>();
        readonly List<Petal> petals = new List<Petal>();
        readonly List<(RectTransform rt, Vector2 basePos, float phase)> bobs = new List<(RectTransform, Vector2, float)>();
        readonly List<RectTransform> pulses = new List<RectTransform>();
        RectTransform root;
        const float W = 390f, H = 844f;

        public void Build(RectTransform parent)
        {
            root = parent;
            var rnd = new System.Random(5);
            float[] xs = { -150, 140, -95, 165, 30 };
            for (int i = 0; i < xs.Length; i++)
            {
                float sc = 0.45f + 0.55f * (float)rnd.NextDouble();
                var glow = Make("LanternGlow", "lantern_glow", 80 * sc * 1.4f, 80 * sc * 1.4f);
                var body = Make("Lantern", "lantern", 36 * sc, 54 * sc);
                var l = new Lantern { rt = body, glow = glow, glowImg = glow.GetComponent<Image>(), x = xs[i], speed = 9f + 10f * sc, phase = (float)rnd.NextDouble() * 6.28f, scale = sc };
                float y = -H / 2 + (float)rnd.NextDouble() * H;
                body.anchoredPosition = new Vector2(l.x, y);
                body.GetComponent<Image>().color = new Color(1, 1, 1, 0.55f + 0.45f * sc);
                lanterns.Add(l);
            }
            for (int i = 0; i < 14; i++)
            {
                var rt = Make("Petal", "petal", 12, 9);
                var p = new Petal { rt = rt, x = -W / 2 + (float)rnd.NextDouble() * W, speed = 22f + 26f * (float)rnd.NextDouble(), drift = 10f + 18f * (float)rnd.NextDouble(), phase = (float)rnd.NextDouble() * 6.28f, spin = 40f + 120f * (float)rnd.NextDouble() };
                rt.anchoredPosition = new Vector2(p.x, H / 2 - (float)rnd.NextDouble() * H);
                rt.localScale = Vector3.one * (0.7f + 0.6f * (float)rnd.NextDouble());
                petals.Add(p);
            }
        }

        RectTransform Make(string name, string sprite, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(root, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            var img = go.AddComponent<Image>();
            img.sprite = TileArt.UI(sprite); img.raycastTarget = false;
            return rt;
        }

        public void Bob(RectTransform rt) => bobs.Add((rt, rt.anchoredPosition, bobs.Count * 1.7f));
        public void Pulse(RectTransform rt) => pulses.Add(rt);

        void Update()
        {
            float t = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            // the backdrop is scaled to fill the screen; work in its own 390x844 space
            float sx = root.rect.width / W, sy = root.rect.height / H;
            for (int i = 0; i < lanterns.Count; i++)
            {
                var l = lanterns[i];
                var p = l.rt.anchoredPosition;
                p.y += l.speed * dt * sy;
                if (p.y > root.rect.height / 2 + 60) p.y = -root.rect.height / 2 - 60;
                p.x = (l.x + Mathf.Sin(t * 0.35f + l.phase) * 14f) * sx;
                l.rt.anchoredPosition = p;
                l.rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 0.7f + l.phase) * 4f);
                l.glow.anchoredPosition = p + new Vector2(0, -2);
                float a = 0.55f + 0.25f * Mathf.Sin(t * 2.1f + l.phase * 3f);
                l.glowImg.color = new Color(1, 1, 1, a * (0.5f + 0.5f * l.scale));
            }
            for (int i = 0; i < petals.Count; i++)
            {
                var pe = petals[i];
                var p = pe.rt.anchoredPosition;
                p.y -= pe.speed * dt * sy;
                p.x += (Mathf.Sin(t * 0.9f + pe.phase) * pe.drift + 14f) * dt * sx;
                if (p.y < -root.rect.height / 2 - 20) { p.y = root.rect.height / 2 + 20; p.x = (-W / 2 + UnityEngine.Random.value * W) * sx; }
                if (p.x > root.rect.width / 2 + 20) p.x = -root.rect.width / 2 - 20;
                pe.rt.anchoredPosition = p;
                pe.rt.localRotation = Quaternion.Euler(0, 0, t * pe.spin + pe.phase * 57f);
            }
            foreach (var b in bobs)
                if (b.rt != null) b.rt.anchoredPosition = b.basePos + new Vector2(0, Mathf.Sin(t * 1.3f + b.phase) * 4f);
            foreach (var g in pulses)
                if (g != null) { float k = 0.5f + 0.5f * Mathf.Sin(t * 2.4f); g.localScale = new Vector3(0.92f + 0.1f * k, 0.85f + 0.15f * k, 1); g.GetComponent<Image>().color = new Color(1, 1, 1, 0.45f + 0.4f * k); }
        }
    }
}
