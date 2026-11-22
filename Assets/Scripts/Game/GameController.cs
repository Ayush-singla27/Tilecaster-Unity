using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Mahjong
{
    /// <summary>Unity side of a level: input, visuals and flow. All rules live in GameState.</summary>
    public class GameController : MonoBehaviour
    {
        const float StepX = TileArt.FaceWorldW / 2f, StepY = TileArt.FaceWorldH / 2f, LayerOffset = 0.15f;
        static readonly Color Selected = new Color(1f, 0.85f, 0.35f);
        static readonly Color WildPick = new Color(1f, 0.75f, 0.30f);
        static readonly Color BombPreview = new Color(1f, 0.55f, 0.45f);
        static readonly Color Blocked = new Color(0.74f, 0.74f, 0.72f);

        Camera cam;
        GameUI ui;
        Transform boardRoot;
        readonly List<TileView> views = new List<TileView>();

        GameState state;
        LevelConfig level;
        Vector3[] boardPos;
        Vector2 contentMin, contentMax;
        int lastW, lastH;

        int selected = -1, wildFirst = -1, lastStars;
        Ability? armed;
        bool finished;

        public bool InLevel { get; private set; }
        public GameState State => state;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.29f, 0.23f);
            cam.transform.position = new Vector3(0, 0, -10);
            boardRoot = new GameObject("Board").transform;
            ui = GameUI.Create(this);
            OpenMenu();
        }

        // ---------------- flow ----------------
        public void OpenMenu()
        {
            InLevel = false;
            CancelInvoke();
            ui.HidePanel();
            ui.ShowHud(false);
            boardRoot.gameObject.SetActive(false);
            ui.ShowLevelSelect(Unlocked, StarsOf);
        }

        public void RestartLevel() { if (level != null) StartLevel(level.Number); }

        public void StartLevel(int number)
        {
            CancelInvoke();
            level = LevelDatabase.Get(number);
            state = new GameState(level, level.Seed);
            selected = wildFirst = -1;
            armed = null;
            finished = false;
            BuildViews();
            InLevel = true;
            ui.HideLevelSelect();
            ui.HidePanel();
            ui.ShowHud(true);
            boardRoot.gameObject.SetActive(true);
            FitCamera();
            Refresh(false);
            if (!string.IsNullOrEmpty(level.Intro)) ui.Toast(level.Intro, 4f);
            else if (state.MoveLimit < state.Pairs) ui.Toast("Only " + state.MoveLimit + " moves for " + state.Pairs + " pairs. You'll need abilities!", 4f);
        }

        void BuildViews()
        {
            var board = state.Board;
            while (views.Count < board.Count) views.Add(TileView.Create(boardRoot));
            boardPos = new Vector3[board.Count];
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < board.Count; i++)
            {
                Slot s = board.Slots[i];
                var p = new Vector3(s.x * StepX - s.z * LayerOffset, -s.y * StepY + s.z * LayerOffset, 0);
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
                v.Place(boardPos[i], SortOrder(i));
                v.Appear();
            }
        }

        int SortOrder(int i)
        {
            Slot s = state.Board.Slots[i];
            return (s.z * 1000 + s.y * 30 + s.x) * 3;
        }

        void FitCamera()
        {
            lastW = Screen.width; lastH = Screen.height;
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float w = contentMax.x - contentMin.x, h = contentMax.y - contentMin.y;
            const float usableH = 0.62f, usableW = 0.94f, centerY = 0.52f;
            float size = Mathf.Max(h / usableH / 2f, w / usableW / 2f / aspect);
            cam.orthographicSize = size;
            float cx = (contentMin.x + contentMax.x) / 2f, cy = (contentMin.y + contentMax.y) / 2f;
            cam.transform.position = new Vector3(cx, cy - (centerY - 0.5f) * 2f * size, -10);
        }

        // ---------------- input ----------------
        void Update()
        {
            if (!InLevel) return;
            if (Screen.width != lastW || Screen.height != lastH) FitCamera();
            if (finished || ui.PanelOpen) return;
            if (Input.GetMouseButtonDown(0) && !PointerOverUI())
                OnTileTapped(HitTest(cam.ScreenToWorldPoint(Input.mousePosition)));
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
            var board = state.Board;
            for (int i = 0; i < board.Count; i++)
            {
                if (!board.Present[i]) continue;
                Vector3 p = boardPos[i];
                if (Mathf.Abs(wp.x - p.x) > StepX || Mathf.Abs(wp.y - p.y) > StepY) continue;
                int order = SortOrder(i);
                if (order > bestOrder) { bestOrder = order; best = i; }
            }
            return best;
        }

        /// <summary>Public so automation can simulate taps by tile index (-1 = empty space).</summary>
        public void OnTileTapped(int i)
        {
            if (!InLevel || finished) return;
            var board = state.Board;
            if (i < 0) { selected = -1; wildFirst = -1; Refresh(); return; }

            switch (armed)
            {
                case Ability.Bomb:
                    armed = null;
                    Apply(state.Bomb(i), boardPos[i]);
                    return;
                case Ability.Seeker:
                    armed = null;
                    Apply(state.Seek(i), null);
                    return;
                case Ability.Wild:
                    if (!board.IsFree(i)) { views[i].Shake(); return; }
                    if (wildFirst < 0) { wildFirst = i; ui.Toast("Now tap any other free tile."); Refresh(); return; }
                    if (wildFirst == i) { wildFirst = -1; Refresh(); return; }
                    int first = wildFirst;
                    wildFirst = -1; armed = null;
                    Apply(state.Wild(first, i), null);
                    return;
            }

            if (!board.IsFree(i)) { views[i].Shake(); return; }
            if (selected < 0 || selected == i) { selected = selected == i ? -1 : i; Refresh(); return; }
            if (board.Kinds[selected] == board.Kinds[i]) { int a = selected; selected = -1; Apply(state.Match(a, i), null); }
            else { selected = i; Refresh(); }
        }

        bool Apply(ActionResult r, Vector3? blastAt)
        {
            if (!r.Ok) { ui.Toast(r.Message); Refresh(); return false; }
            if (blastAt.HasValue) StartCoroutine(BlastFx(blastAt.Value, r.Removed.Count));
            foreach (int c in r.Changed)
            {
                views[c].Renderer.sprite = TileArt.Face(state.Board.Kinds[c]);
                if (state.Board.Present[c] && r.Changed.Count < 5) views[c].Pop();
            }
            if (!string.IsNullOrEmpty(r.Message)) ui.Toast(r.Message);
            foreach (var g in r.Granted)
            {
                ui.Toast("+1 " + GameState.AbilityNames[(int)g] + "!", 1.6f);
                ui.Punch(g);
            }
            selected = -1;
            Refresh();
            AfterAction();
            return true;
        }

        void AfterAction()
        {
            var board = state.Board;
            if (board.Remaining == 0) { Win(); return; }
            if (state.MovesLeft <= 0) { Lose("Out of moves", "You used all " + state.MoveLimit + " moves."); return; }
            if (!state.HasFreePair) Stuck();
        }

        // ---------------- abilities & tools (UI buttons) ----------------
        public void UseAbility(Ability a)
        {
            if (!InLevel || finished) return;
            ui.HidePanel();
            if (armed == a) { armed = null; wildFirst = -1; Refresh(); return; }
            if (state.Charges[(int)a] <= 0)
            {
                ui.Toast("No " + GameState.AbilityNames[(int)a] + " yet. Clear a glowing " + GameState.AbilityNames[(int)a] + " tile to earn one.");
                return;
            }
            selected = wildFirst = -1;
            switch (a)
            {
                case Ability.Bomb: armed = a; ui.Toast("Tap where to drop the Bomb."); break;
                case Ability.Seeker: armed = a; ui.Toast("Tap ANY tile, even a blocked one. Its twin gets pulled out."); break;
                case Ability.Wild: armed = a; ui.Toast("Tap any two free tiles. They don't need to match."); break;
                case Ability.Sweep: armed = null; Apply(state.Sweep(), null); return;
            }
            Refresh();
        }

        public void UseShuffle() { if (InLevel && !finished) { ui.HidePanel(); armed = null; Apply(state.Shuffle(), null); } }
        public void UseUndo() { if (InLevel && !finished) { ui.HidePanel(); armed = null; Apply(state.Undo(), null); } }

        // ---------------- end states ----------------
        void Win()
        {
            finished = true;
            int left = state.MovesLeft;
            lastStars = left >= 3 ? 3 : left >= 1 ? 2 : 1;
            int n = level.Number;
            if (lastStars > StarsOf(n)) PlayerPrefs.SetInt("stars_" + n, lastStars);
            if (n + 1 > Unlocked) PlayerPrefs.SetInt("unlocked", Mathf.Min(n + 1, LevelDatabase.Count));
            PlayerPrefs.Save();
            Invoke(nameof(ShowWin), 0.4f);
        }

        void ShowWin()
        {
            int n = level.Number;
            bool hasNext = n < LevelDatabase.Count;
            ui.ShowPanel(hasNext ? "Level cleared!" : "All levels cleared!", "Finished with " + state.MovesLeft + " moves to spare.", lastStars,
                ("Next level", () => StartLevel(n + 1), hasNext),
                ("Replay", () => StartLevel(n), true),
                ("Levels", OpenMenu, true));
        }

        void Lose(string title, string body)
        {
            finished = true;
            ui.ShowPanel(title, body, -1,
                ("Try again", () => StartLevel(level.Number), true),
                ("Levels", OpenMenu, true));
        }

        void Stuck()
        {
            if (!state.CanRecoverFromStuck) { Lose("No more matches", "No free pairs left and nothing to get you out."); return; }
            bool hasAbility = state.Charges[(int)Ability.Seeker] > 0 || state.Charges[(int)Ability.Bomb] > 0 || state.Charges[(int)Ability.Wild] > 0;
            ui.ShowPanel("No free pairs", "Use an ability, shuffle or undo.", -1,
                ("Use an ability", () => ui.HidePanel(), hasAbility),
                ("Shuffle (" + state.Shuffles + ")", UseShuffle, state.Shuffles > 0),
                ("Undo (" + state.Undos + ")", UseUndo, state.CanUndo),
                ("Restart", () => StartLevel(level.Number), true));
        }

        // ---------------- visuals ----------------
        void Refresh(bool animate = true)
        {
            var board = state.Board;
            HashSet<int> preview = null;
            for (int i = 0; i < board.Count; i++)
            {
                var v = views[i];
                if (!board.Present[i]) { v.Vanish(animate); continue; }
                if (!v.gameObject.activeSelf || v.Vanishing) v.Appear();
                v.Place(boardPos[i], SortOrder(i));
                Color tint = board.IsFree(i) || armed == Ability.Seeker || armed == Ability.Bomb ? Color.white : Blocked;
                if (i == wildFirst) tint = WildPick;
                if (i == selected) tint = Selected;
                if (preview != null && preview.Contains(i)) tint = BombPreview;
                v.SetLook(tint, 1f, !board.IsFree(i));
                v.SetPower(state.HasPower(i) ? state.Power[i] : -1);
            }
            ui.SetHud(level.Number, state.MovesLeft, board.Remaining, state.Charges, state.Shuffles, state.Undos, armed);
        }

        IEnumerator BlastFx(Vector3 pos, int count)
        {
            var go = new GameObject("BlastFx");
            go.transform.SetParent(boardRoot, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = TileArt.FxRing();
            sr.sortingOrder = 32000;
            Color c = TileArt.AbilityColors[(int)Ability.Bomb];
            const float dur = 0.45f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                go.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 4.5f, k);
                sr.color = new Color(1f, 0.62f, 0.18f, 1 - k);
                yield return null;
            }
            Destroy(go);
            ui.Toast("Boom! " + count + " tiles cleared.", 1.6f);
        }

        // ---------------- progress ----------------
        static int Unlocked => Mathf.Clamp(PlayerPrefs.GetInt("unlocked", 1), 1, LevelDatabase.Count);
        static int StarsOf(int n) => PlayerPrefs.GetInt("stars_" + n, 0);

        public void ResetProgress()
        {
            PlayerPrefs.DeleteAll();
            OpenMenu();
        }
    }
}
