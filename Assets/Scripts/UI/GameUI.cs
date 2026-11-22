using System;
using System.Collections;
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
        static readonly Color Gold = Hex("#e2bd62"), GoldLight = Hex("#f5e3b0"), GoldTitle = Hex("#f5d06b");
        static readonly Color Ivory = Hex("#fbf3df"), Muted = Hex("#d9cba6"), Ink = Hex("#2a1d05"), TileInk = Hex("#17181c");
        const float TrayInner = 366f;

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        GameController game;
        RectTransform safe, hud, levelSelect, panel, grid, toast, banner;
        Text levelText, movesText, toastText, bannerText;
        Image barFill, bannerIcon, bannerBg;
        CanvasGroup toastGroup;
        float toastUntil;
        Rect lastSafe;

        class Slot
        {
            public RectTransform holder;
            public Image card, glow, back1, back2;
            public GameObject countChip, boardChip;
            public Text count, label, board;
            public float baseY;
        }
        readonly Slot[] slots = new Slot[GameState.AbilityCount];
        Text undoCount, shuffleCount;
        Image undoImg, shuffleImg;

        public static GameUI Create(GameController game)
        {
            var go = new GameObject("UI", typeof(RectTransform));
            var ui = go.AddComponent<GameUI>();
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
            BuildLevelSelect();
            BuildHud();
            BuildPanel();
            ApplySafeArea();
        }

        void Update()
        {
            if (Screen.safeArea != lastSafe) ApplySafeArea();
            if (toastGroup != null) toastGroup.alpha = Mathf.Clamp01((toastUntil - Time.unscaledTime) / 0.3f);
        }

        void ApplySafeArea()
        {
            lastSafe = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            safe.anchorMin = new Vector2(lastSafe.xMin / Screen.width, lastSafe.yMin / Screen.height);
            safe.anchorMax = new Vector2(lastSafe.xMax / Screen.width, lastSafe.yMax / Screen.height);
        }

        // ================= HUD =================
        void BuildHud()
        {
            hud = Stretch("HUD", safe);

            var top = Rect("TopBar", hud, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(-32, 84));
            Img(top, "hud_panel", Color.white, true, true);
            var menu = Rect("Menu", top, V(0, 0.5f), V(0, 0.5f), V(0.5f, 0.5f), V(37, 0), V(46, 46));
            Img(menu, "hud_menu"); Clickable(menu, () => game.OpenMenu());
            var restart = Rect("Restart", top, V(1, 0.5f), V(1, 0.5f), V(0.5f, 0.5f), V(-37, 0), V(46, 46));
            Img(restart, "hud_restart"); Clickable(restart, () => game.RestartLevel());
            levelText = Label(top, "L E V E L  1", TileArt.CinzelSemi, 11, Gold, V(0.5f, 1), V(0, -17), V(220, 16));
            movesText = Label(top, "", TileArt.CinzelBold, 28, Ivory, V(0.5f, 0.5f), V(0, 1), V(240, 36));
            var track = Rect("Track", top, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 13), V(150, 5));
            Img(track, "bar_track", Color.white, true);
            var fill = Rect("Fill", track, V(0, 0), V(0, 1), V(0, 0.5f), Vector2.zero, V(60, 0));
            barFill = Img(fill, "bar_fill", Color.white, true);

            // toast + armed banner
            toast = Rect("Toast", hud, V(0.5f, 1), V(0.5f, 1), V(0.5f, 1), V(0, -116), V(280, 34));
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

        public void Toast(string msg, float seconds = 2.2f)
        {
            if (banner.gameObject.activeSelf) toast.anchoredPosition = V(0, -164);
            else toast.anchoredPosition = V(0, -116);
            toastText.text = msg;
            toast.sizeDelta = V(Mathf.Min(370, toastText.preferredWidth + 40), 34);
            toastUntil = Time.unscaledTime + seconds;
        }

        public void ShowBanner(Ability a, string text)
        {
            banner.gameObject.SetActive(true);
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

        public void HideBanner() { if (banner != null) banner.gameObject.SetActive(false); }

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

        // ================= panel =================
        void BuildPanel()
        {
            panel = Stretch("Panel", safe);
            var dim = panel.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.62f);
            panel.gameObject.SetActive(false);
        }

        public bool PanelOpen => panel.gameObject.activeSelf;

        public void ShowPanel(string title, string body, int stars, params (string label, Action action, bool enabled)[] buttons)
        {
            foreach (Transform c in panel) Destroy(c.gameObject);
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();
            float h = 160 + (stars >= 0 ? 84 : 0) + buttons.Length * 62;
            var card = Rect("Card", panel, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), Vector2.zero, V(320, h));
            Img(card, "panel_card", Color.white, true, true);
            float y = -44;
            Label(card, title.ToUpperInvariant(), TileArt.CinzelBold, 24, GoldTitle, V(0.5f, 1), V(0, y), V(300, 34));
            y -= 28;
            Img(Rect("Ornament", card, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, y), V(200, 13)), "ornament");
            y -= 32;
            var b = Label(card, body, TileArt.InterSemi, 14, Muted, V(0.5f, 1), V(0, y), V(280, 40));
            b.lineSpacing = 1.1f;
            y -= 34;
            if (stars >= 0)
            {
                for (int i = 0; i < 3; i++)
                {
                    float size = i == 1 ? 62 : 50;
                    var st = Rect("Star", card, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V((i - 1) * 64, y - 30 + (i == 1 ? 6 : 0)), V(size, size));
                    Img(st, i < stars ? "star_full" : "star_empty");
                }
                y -= 84;
            }
            for (int i = 0; i < buttons.Length; i++)
            {
                var bt = buttons[i];
                bool primary = i == 0;
                var r = Rect("Button", card, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, y - 28), V(240, 50));
                var img = Img(r, primary ? "btn_gold" : "btn_dark", Color.white, true, true);
                var t = Label(r, bt.label, primary ? TileArt.CinzelBold : TileArt.CinzelSemi, primary ? 16 : 14, primary ? Ink : GoldLight, V(0.5f, 0.5f), V(0, 1), V(240, 50));
                if (bt.enabled) Clickable(r, bt.action);
                else { img.color = new Color(1, 1, 1, 0.35f); t.color = new Color(t.color.r, t.color.g, t.color.b, 0.45f); }
                y -= 62;
            }
        }

        public void HidePanel() => panel.gameObject.SetActive(false);

        // ================= level select =================
        void BuildLevelSelect()
        {
            levelSelect = Stretch("LevelSelect", safe);
            var title = Label(levelSelect, "MAHJONG", TileArt.CinzelBold, 46, Ivory, V(0.5f, 1), V(0, -110), V(380, 60));
            var sh = title.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.5f); sh.effectDistance = new Vector2(0, -3);
            Label(levelSelect, Spaced("ABILITIES"), TileArt.CinzelSemi, 15, Gold, V(0.5f, 1), V(0, -152), V(380, 24));
            Img(Rect("Ornament", levelSelect, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V(0, -178), V(220, 14)), "ornament");
            grid = Rect("Grid", levelSelect, V(0.5f, 1), V(0.5f, 1), V(0.5f, 1), V(0, -214), V(330, 520));
            var reset = Rect("Reset", levelSelect, V(0.5f, 0), V(0.5f, 0), V(0.5f, 0.5f), V(0, 44), V(170, 40));
            Img(reset, "btn_dark", Color.white, true, true);
            Label(reset, "Reset progress", TileArt.InterSemi, 12, GoldLight, V(0.5f, 0.5f), Vector2.zero, V(170, 40));
            Clickable(reset, () => game.ResetProgress());
        }

        public void ShowLevelSelect(int unlocked, Func<int, int> starsOf)
        {
            levelSelect.gameObject.SetActive(true);
            foreach (Transform c in grid) Destroy(c.gameObject);
            for (int i = 0; i < LevelDatabase.Count; i++)
            {
                int n = i + 1;
                bool open = n <= unlocked;
                int col = i % 3, row = i / 3;
                var cell = Rect("Level" + n, grid, V(0.5f, 1), V(0.5f, 1), V(0.5f, 0.5f), V((col - 1) * 104, -56 - row * 124), V(84, 104));
                Img(cell, open ? "level_tile" : "level_tile_locked", Color.white, false, true);
                if (!open) continue;
                Clickable(cell, () => game.StartLevel(n));
                Label(cell, n.ToString(), TileArt.CinzelBold, 32, TileInk, V(0.5f, 0.5f), V(-2, 12), V(76, 44));
                int stars = starsOf(n);
                for (int s = 0; s < 3; s++)
                    Img(Rect("Star", cell, V(0.5f, 0.5f), V(0.5f, 0.5f), V(0.5f, 0.5f), V(-2 + (s - 1) * 19, -24), V(17, 17)), s < stars ? "star_full" : "star_empty", s < stars ? Color.white : new Color(1, 1, 1, 0.3f));
            }
        }

        public void HideLevelSelect() => levelSelect.gameObject.SetActive(false);

        // ================= helpers =================
        static Vector2 V(float x, float y) => new Vector2(x, y);

        static string Spaced(string s) => string.Join(" ", s.ToCharArray());

        static RectTransform Stretch(string name, Transform parent)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return rt;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        static Image Img(RectTransform rt, string sprite, Color? color = null, bool sliced = false, bool raycast = false)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = TileArt.UI(sprite);
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color ?? Color.white;
            img.raycastTarget = raycast;
            return img;
        }

        static void Clickable(RectTransform rt, Action onClick)
        {
            var b = rt.gameObject.GetComponent<Button>();
            if (b == null) b = rt.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.ColorTint;
            var colors = b.colors;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            b.colors = colors;
            b.onClick.AddListener(() => onClick());
        }

        static Text Label(Transform parent, string text, Font font, float size, Color color, Vector2 anchor, Vector2 pos, Vector2 box)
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
}
