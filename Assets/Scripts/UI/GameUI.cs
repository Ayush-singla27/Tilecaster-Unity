using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mahjong
{
    /// <summary>All UI is built in code: HUD, ability bar, toast, panels and level select.</summary>
    public class GameUI : MonoBehaviour
    {
        public static readonly string[] AbilityNames = { "Hint", "Undo", "Shuffle", "X-Ray", "Lift", "Swap", "Magnet" };
        static readonly Color[] AbilityColors =
        {
            new Color(0.95f, 0.70f, 0.20f), new Color(0.55f, 0.60f, 0.70f), new Color(0.35f, 0.65f, 0.95f),
            new Color(0.60f, 0.45f, 0.90f), new Color(0.30f, 0.75f, 0.60f), new Color(0.95f, 0.50f, 0.35f),
            new Color(0.90f, 0.30f, 0.45f),
        };
        static readonly Color Bar = new Color(0.04f, 0.12f, 0.10f, 0.92f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.25f);

        GameController game;
        Font font;
        RectTransform safe, hud, levelSelect, panel, grid;
        Text levelText, movesText, tilesText, toastText;
        CanvasGroup toastGroup;
        float toastUntil;
        readonly Image[] abilityBg = new Image[7];
        readonly Text[] abilityCount = new Text[7];
        readonly Outline[] abilityOutline = new Outline[7];
        Rect lastSafe;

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
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            safe = Stretch("Safe", transform);
            BuildHud();
            BuildLevelSelect();
            BuildPanel();
            ApplySafeArea();
        }

        void Update()
        {
            if (Screen.safeArea != lastSafe) ApplySafeArea();
            if (toastGroup != null)
            {
                float left = toastUntil - Time.unscaledTime;
                toastGroup.alpha = Mathf.Clamp01(left / 0.3f);
            }
        }

        void ApplySafeArea()
        {
            lastSafe = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            safe.anchorMin = new Vector2(lastSafe.xMin / Screen.width, lastSafe.yMin / Screen.height);
            safe.anchorMax = new Vector2(lastSafe.xMax / Screen.width, lastSafe.yMax / Screen.height);
        }

        // ---------- HUD ----------
        void BuildHud()
        {
            hud = Stretch("HUD", safe);

            var top = Box("TopBar", hud, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 190), Bar, false);
            MakeButton(top, "Menu", new Color(0.25f, 0.35f, 0.32f), new Vector2(0, 0.5f), new Vector2(110, 0), new Vector2(180, 100), () => game.OpenMenu(), 34);
            MakeButton(top, "Restart", new Color(0.25f, 0.35f, 0.32f), new Vector2(1, 0.5f), new Vector2(-110, 0), new Vector2(180, 100), () => game.RestartLevel(), 34);
            levelText = Label(top, "Level 1", 34, new Color(1, 1, 1, 0.75f), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(500, 50));
            movesText = Label(top, "Moves", 54, Color.white, new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(560, 70), FontStyle.Bold);
            tilesText = Label(top, "", 28, new Color(1, 1, 1, 0.6f), new Vector2(0.5f, 1), new Vector2(0, -155), new Vector2(500, 40));

            var bottom = Box("AbilityBar", hud, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 250), Bar, false);
            for (int i = 0; i < 7; i++)
            {
                int idx = i;
                float x = (i + 0.5f) / 7f;
                var b = Box("Ability_" + AbilityNames[i], bottom, new Vector2(x, 0.5f), new Vector2(x, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(140, 170), AbilityColors[i], true);
                var btn = b.gameObject.AddComponent<Button>();
                btn.onClick.AddListener(() => game.UseAbility((Ability)idx));
                abilityBg[i] = b.GetComponent<Image>();
                abilityOutline[i] = b.gameObject.AddComponent<Outline>();
                abilityOutline[i].effectColor = Color.white;
                abilityOutline[i].effectDistance = new Vector2(5, -5);
                abilityOutline[i].enabled = false;
                Label(b, AbilityNames[i], 27, Color.white, new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(150, 40), FontStyle.Bold);
                var badge = Box("Badge", b, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(76, 76), new Color(0, 0, 0, 0.30f), false);
                abilityCount[i] = Label(badge, "0", 46, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76, 76), FontStyle.Bold);
            }

            var toast = Box("Toast", hud, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -205), new Vector2(940, 100), new Color(0, 0, 0, 0.75f), false);
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0; toastGroup.blocksRaycasts = false;
            toastText = Label(toast, "", 36, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 100));
        }

        public void ShowHud(bool on) => hud.gameObject.SetActive(on);

        public void SetHud(int level, int movesLeft, int tilesLeft, int[] charges, Ability? armed, bool magnetArmed)
        {
            levelText.text = "Level " + level;
            movesText.text = movesLeft + (movesLeft == 1 ? " move left" : " moves left");
            movesText.color = movesLeft <= 3 ? new Color(1f, 0.45f, 0.40f) : Color.white;
            tilesText.text = tilesLeft + " tiles";
            for (int i = 0; i < 7; i++)
            {
                abilityCount[i].text = charges[i].ToString();
                bool on = (armed.HasValue && (int)armed.Value == i) || (i == (int)Ability.Magnet && magnetArmed);
                abilityOutline[i].enabled = on;
                Color c = AbilityColors[i];
                abilityBg[i].color = charges[i] > 0 || on ? (on ? Color.Lerp(c, Color.white, 0.35f) : c) : new Color(0.3f, 0.3f, 0.3f);
            }
        }

        public void Toast(string msg, float seconds = 2.2f)
        {
            toastText.text = msg;
            toastUntil = Time.unscaledTime + seconds;
        }

        // ---------- panel ----------
        void BuildPanel()
        {
            panel = Stretch("Panel", safe);
            var dim = panel.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.6f);
            panel.gameObject.SetActive(false);
        }

        public bool PanelOpen => panel.gameObject.activeSelf;

        public void ShowPanel(string title, string body, int stars, params (string label, Action action, bool enabled)[] buttons)
        {
            foreach (Transform c in panel) Destroy(c.gameObject);
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();
            float h = 330 + (stars >= 0 ? 130 : 0) + buttons.Length * 130;
            var card = Box("Card", panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, h), new Color(0.97f, 0.95f, 0.88f), true);
            float y = -70;
            Label(card, title, 64, new Color(0.10f, 0.20f, 0.17f), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(800, 90), FontStyle.Bold);
            y -= 90;
            Label(card, body, 36, new Color(0.25f, 0.30f, 0.28f), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(780, 110));
            y -= 100;
            if (stars >= 0)
            {
                for (int i = 0; i < 3; i++)
                {
                    var s = Box("Star", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 130, y - 40), new Vector2(110, 110), i < stars ? Gold : new Color(0.75f, 0.73f, 0.68f), false);
                    s.GetComponent<Image>().sprite = TileArt.Star();
                    s.GetComponent<Image>().type = Image.Type.Simple;
                }
                y -= 130;
            }
            foreach (var b in buttons)
            {
                var btn = MakeButton(card, b.label, b.enabled ? new Color(0.13f, 0.45f, 0.36f) : new Color(0.6f, 0.6f, 0.6f), new Vector2(0.5f, 1), new Vector2(0, y - 60), new Vector2(560, 110), b.action, 42);
                btn.interactable = b.enabled;
                y -= 130;
            }
        }

        public void HidePanel() => panel.gameObject.SetActive(false);

        // ---------- level select ----------
        void BuildLevelSelect()
        {
            levelSelect = Stretch("LevelSelect", safe);
            var bg = levelSelect.gameObject.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.24f, 0.20f);
            Label(levelSelect, "Mahjong", 110, new Color(1f, 0.92f, 0.70f), new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(1000, 140), FontStyle.Bold);
            Label(levelSelect, "ABILITIES", 54, new Color(1f, 0.80f, 0.35f), new Vector2(0.5f, 1), new Vector2(0, -275), new Vector2(1000, 80), FontStyle.Bold);
            grid = Box("Grid", levelSelect, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -400), new Vector2(900, 1200), new Color(0, 0, 0, 0), false);
            MakeButton(levelSelect, "Reset progress", new Color(0.25f, 0.35f, 0.32f), new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(420, 90), () => game.ResetProgress(), 30);
        }

        public void ShowLevelSelect(int unlocked, Func<int, int> starsOf)
        {
            levelSelect.gameObject.SetActive(true);
            levelSelect.SetAsFirstSibling();
            foreach (Transform c in grid) Destroy(c.gameObject);
            for (int i = 0; i < LevelDatabase.Count; i++)
            {
                int n = i + 1;
                bool open = n <= unlocked;
                int col = i % 3, row = i / 3;
                var btn = MakeButton(grid, open ? n.ToString() : "", open ? new Color(0.97f, 0.93f, 0.82f) : new Color(0.20f, 0.32f, 0.28f),
                    new Vector2(0.5f, 1), new Vector2((col - 1) * 290, -110 - row * 250), new Vector2(250, 220), () => game.StartLevel(n), 80);
                btn.interactable = open;
                var t = btn.GetComponentInChildren<Text>();
                t.color = new Color(0.10f, 0.25f, 0.20f);
                t.rectTransform.anchoredPosition = new Vector2(0, 20);
                if (!open)
                {
                    Label(btn.transform, "Locked", 34, new Color(1, 1, 1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240, 60));
                    continue;
                }
                int stars = starsOf(n);
                for (int s = 0; s < 3; s++)
                {
                    var st = Box("Star", btn.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2((s - 1) * 58, 40), new Vector2(52, 52), s < stars ? Gold : new Color(0.75f, 0.72f, 0.65f), false);
                    st.GetComponent<Image>().sprite = TileArt.Star();
                    st.GetComponent<Image>().type = Image.Type.Simple;
                }
            }
        }

        public void HideLevelSelect() => levelSelect.gameObject.SetActive(false);

        // ---------- factory helpers ----------
        static RectTransform Stretch(string name, Transform parent)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return rt;
        }

        static RectTransform Box(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color, bool raycast)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = TileArt.Rounded();
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = raycast;
            return rt;
        }

        Text Label(Transform parent, string text, int size, Color color, Vector2 anchor, Vector2 pos, Vector2 box, FontStyle style = FontStyle.Normal)
        {
            var rt = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = color; t.fontStyle = style;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        Button MakeButton(Transform parent, string text, Color color, Vector2 anchor, Vector2 pos, Vector2 size, Action onClick, int fontSize)
        {
            var rt = Box("Button_" + text, parent, anchor, anchor, new Vector2(0.5f, 0.5f), pos, size, color, true);
            var b = rt.gameObject.AddComponent<Button>();
            if (onClick != null) b.onClick.AddListener(() => onClick());
            Label(rt, text, fontSize, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, size, FontStyle.Bold);
            return b;
        }
    }
}
