using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Mahjong
{
    /// <summary>
    /// Runs a level: selection and matching, move limit, the 7 abilities, win / out-of-moves / stuck states.
    /// Moves: every match costs 1 move. Undo does NOT refund moves. Magnet clears 2 pairs for 1 move.
    /// </summary>
    public class GameController : MonoBehaviour
    {
        const float StepX = TileArt.FaceWorldW / 2f, StepY = TileArt.FaceWorldH / 2f, LayerOffset = 0.15f;
        const float XRaySeconds = 4f, HintSeconds = 3f;
        static readonly Color Selected = new Color(1f, 0.85f, 0.35f);
        static readonly Color SwapPick = new Color(0.55f, 0.85f, 1f);
        static readonly Color HintCol = new Color(0.55f, 1f, 0.55f);
        static readonly Color Blocked = new Color(0.74f, 0.74f, 0.72f);

        Camera cam;
        GameUI ui;
        Transform boardRoot;
        SpriteRenderer traySlot;
        readonly List<TileView> views = new List<TileView>();

        Board board;
        LevelConfig level;
        Vector3[] boardPos;
        Vector3 trayPos;
        Vector2 contentMin, contentMax;
        int lastW, lastH;

        int pairs, movesUsed, moveLimit;
        int[] charges = new int[7];
        readonly Stack<Board.Snapshot> history = new Stack<Board.Snapshot>();
        int selected = -1, swapFirst = -1, hintA = -1, hintB = -1;
        Ability? armed;
        bool magnetArmed, finished;
        float xrayUntil, hintUntil;
        System.Random rng;

        public bool InLevel { get; private set; }
        public Board Board => board;
        public int MovesLeft => moveLimit - movesUsed;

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
            traySlot = new GameObject("TraySlot").AddComponent<SpriteRenderer>();
            traySlot.sprite = TileArt.TraySlot();
            traySlot.sortingOrder = -1;
            traySlot.gameObject.SetActive(false);

            ui = GameUI.Create(this);
            OpenMenu();
        }

        // ---------------- flow ----------------
        public void OpenMenu()
        {
            InLevel = false;
            ui.HidePanel();
            ui.ShowHud(false);
            boardRoot.gameObject.SetActive(false);
            traySlot.gameObject.SetActive(false);
            ui.ShowLevelSelect(Unlocked, StarsOf);
        }

        public void RestartLevel() { if (level != null) StartLevel(level.Number); }

        public void StartLevel(int number)
        {
            level = LevelDatabase.Get(number);
            board = new Board(LayoutLibrary.Get(level.LayoutId));
            rng = new System.Random(level.Seed);
            pairs = board.Count / 2;
            var all = new List<int>();
            for (int i = 0; i < board.Count; i++) all.Add(i);
            if (!DealGenerator.Deal(board, all, DealGenerator.MakeKindPairs(pairs, rng), rng))
                Debug.LogError("Could not generate a solvable deal for level " + number);

            moveLimit = pairs + level.MoveSlack;
            movesUsed = 0;
            charges = (int[])level.Charges.Clone();
            history.Clear();
            selected = swapFirst = hintA = hintB = -1;
            armed = null; magnetArmed = false; finished = false;
            xrayUntil = hintUntil = 0;

            BuildViews();
            InLevel = true;
            ui.HideLevelSelect();
            ui.HidePanel();
            ui.ShowHud(true);
            boardRoot.gameObject.SetActive(true);
            FitCamera();
            Refresh(false);
            if (level.MoveSlack < 0) ui.Toast("Tight on moves! Magnet clears 2 pairs for 1 move.", 3.5f);
            else if (number == 1) ui.Toast("Match two free tiles of the same kind.", 3f);
        }

        void BuildViews()
        {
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
            var center = new Vector3((minX + maxX) / 2f, maxY, 0);
            for (int i = 0; i < board.Count; i++) boardPos[i] -= center;
            float boardH = maxY - minY;
            trayPos = new Vector3(0, -boardH - 0.45f - StepY, 0);
            contentMin = new Vector2(minX - center.x, trayPos.y - StepY - 0.1f);
            contentMax = new Vector2(maxX - center.x, 0);
            traySlot.transform.position = trayPos;
            traySlot.gameObject.SetActive(true);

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
            Slot s = board.Slots[i];
            return s.z * 10000 + s.y * 100 + s.x;
        }

        void FitCamera()
        {
            lastW = Screen.width; lastH = Screen.height;
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float w = contentMax.x - contentMin.x, h = contentMax.y - contentMin.y;
            const float usableH = 0.68f, usableW = 0.94f, centerY = 0.515f;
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
            if (xrayUntil > 0 && Time.time > xrayUntil) { xrayUntil = 0; Refresh(); }
            if (hintA >= 0)
            {
                if (Time.time > hintUntil) { hintA = hintB = -1; Refresh(); }
                else Refresh();
            }
            if (finished || ui.PanelOpen) return;
            if (Input.GetMouseButtonDown(0) && !PointerOverUI())
            {
                Vector3 wp = cam.ScreenToWorldPoint(Input.mousePosition);
                OnTileTapped(HitTest(wp));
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
            for (int i = 0; i < board.Count; i++)
            {
                bool inTray = board.TrayTile == i;
                if (!board.Present[i] && !inTray) continue;
                Vector3 p = inTray ? trayPos : boardPos[i];
                if (Mathf.Abs(wp.x - p.x) > StepX || Mathf.Abs(wp.y - p.y) > StepY) continue;
                int order = inTray ? 1000000 : SortOrder(i);
                if (order > bestOrder) { bestOrder = order; best = i; }
            }
            return best;
        }

        /// <summary>Public so tests / automation can simulate taps by tile index (-1 = empty space).</summary>
        public void OnTileTapped(int i)
        {
            if (!InLevel || finished) return;
            if (i < 0) { selected = -1; swapFirst = -1; Refresh(); return; }

            if (armed == Ability.Lift)
            {
                if (i == board.TrayTile) return;
                PushHistory();
                if (selected == i) selected = -1;
                board.Present[i] = false;
                board.TrayTile = i;
                Spend(Ability.Lift);
                armed = null;
                ui.Toast("Lifted! Match it with any free tile of the same kind.");
                Refresh();
                AfterAction();
                return;
            }

            if (armed == Ability.Swap)
            {
                if (swapFirst < 0) { swapFirst = i; ui.Toast("Now tap the tile to swap with."); Refresh(); return; }
                if (swapFirst == i) { swapFirst = -1; Refresh(); return; }
                PushHistory();
                (board.Kinds[swapFirst], board.Kinds[i]) = (board.Kinds[i], board.Kinds[swapFirst]);
                views[swapFirst].Renderer.sprite = TileArt.Face(board.Kinds[swapFirst]);
                views[i].Renderer.sprite = TileArt.Face(board.Kinds[i]);
                Spend(Ability.Swap);
                swapFirst = -1; armed = null; selected = -1;
                Refresh();
                AfterAction();
                return;
            }

            if (!board.IsSelectable(i)) { views[i].Shake(); return; }
            if (selected < 0 || selected == i) { selected = selected == i ? -1 : i; Refresh(); return; }
            if (board.Kinds[selected] == board.Kinds[i]) DoMatch(selected, i);
            else { selected = i; Refresh(); }
        }

        void DoMatch(int a, int b)
        {
            PushHistory();
            int kind = board.Kinds[a];
            RemoveTile(a); RemoveTile(b);
            if (magnetArmed)
            {
                int extra = 0;
                for (int j = 0; j < board.Count; j++)
                    if (board.Kinds[j] == kind && (board.Present[j] || board.TrayTile == j)) { RemoveTile(j); extra++; }
                if (extra > 0) { Spend(Ability.Magnet); magnetArmed = false; ui.Toast("Magnet pulled " + extra + " more tiles!"); }
                else ui.Toast("No other tiles of that kind left. Magnet is still ready.");
            }
            movesUsed++;
            selected = -1; hintA = hintB = -1;
            Refresh();
            AfterAction();
        }

        void RemoveTile(int j)
        {
            if (board.TrayTile == j) board.TrayTile = -1;
            board.Present[j] = false;
        }

        void AfterAction()
        {
            if (board.Remaining == 0) { Win(); return; }
            if (movesUsed >= moveLimit) { Lose("Out of moves", "You used all " + moveLimit + " moves."); return; }
            if (!board.FindPair(out _, out _)) Stuck();
        }

        // ---------------- abilities ----------------
        public void UseAbility(Ability a)
        {
            if (!InLevel || finished) return;
            int idx = (int)a;
            bool toggleOff = (armed == a) || (a == Ability.Magnet && magnetArmed);
            if (!toggleOff && charges[idx] <= 0) { ui.Toast("No " + GameUI.AbilityNames[idx] + " charges left."); return; }

            switch (a)
            {
                case Ability.Hint:
                    if (board.FindPair(out hintA, out hintB)) { hintUntil = Time.time + HintSeconds; Spend(a); }
                    else ui.Toast("No matches available. Try Shuffle.");
                    break;

                case Ability.Undo:
                    if (history.Count == 0) { ui.Toast("Nothing to undo."); break; }
                    board.Load(history.Pop());
                    for (int i = 0; i < board.Count; i++) views[i].Renderer.sprite = TileArt.Face(board.Kinds[i]);
                    selected = swapFirst = -1; armed = null;
                    Spend(a);
                    ui.Toast("Undone. (Moves are not refunded.)");
                    break;

                case Ability.Shuffle:
                    PushHistory();
                    if (DoShuffle()) { Spend(a); ui.Toast("Shuffled. A solution is guaranteed."); }
                    else { board.Load(history.Pop()); ui.Toast("These tiles can't be shuffled."); }
                    break;

                case Ability.XRay:
                    xrayUntil = Time.time + XRaySeconds;
                    Spend(a);
                    ui.Toast("X-Ray: peek at the tiles underneath.");
                    break;

                case Ability.Lift:
                    if (armed == a) { armed = null; break; }
                    if (board.TrayTile >= 0) { ui.Toast("The tray is full. Match the lifted tile first."); break; }
                    armed = a; swapFirst = -1;
                    ui.Toast("Tap any tile to lift it into the tray.");
                    break;

                case Ability.Swap:
                    if (armed == a) { armed = null; swapFirst = -1; break; }
                    armed = a; swapFirst = -1;
                    ui.Toast("Tap two tiles to swap them.");
                    break;

                case Ability.Magnet:
                    magnetArmed = !magnetArmed;
                    if (magnetArmed) ui.Toast("Magnet ready: your next match also pulls the other tiles of that kind.");
                    break;
            }
            Refresh();
            if (a == Ability.Undo || a == Ability.Shuffle || a == Ability.Swap) CheckStuckOnly();
        }

        void CheckStuckOnly()
        {
            if (!finished && board.Remaining > 0 && !board.FindPair(out _, out _)) Stuck();
        }

        bool DoShuffle()
        {
            if (board.TrayTile >= 0) { board.Present[board.TrayTile] = true; board.TrayTile = -1; }
            var indices = new List<int>();
            var counts = new Dictionary<int, int>();
            for (int i = 0; i < board.Count; i++)
            {
                if (!board.Present[i]) continue;
                indices.Add(i);
                counts.TryGetValue(board.Kinds[i], out int c);
                counts[board.Kinds[i]] = c + 1;
            }
            var kindPairs = new List<int>();
            foreach (var kv in counts)
            {
                if (kv.Value % 2 != 0) return false;
                for (int p = 0; p < kv.Value / 2; p++) kindPairs.Add(kv.Key);
            }
            if (!DealGenerator.Deal(board, indices, kindPairs, new System.Random(rng.Next()))) return false;
            for (int i = 0; i < board.Count; i++) views[i].Renderer.sprite = TileArt.Face(board.Kinds[i]);
            selected = swapFirst = hintA = hintB = -1;
            return true;
        }

        void Spend(Ability a) => charges[(int)a] = Mathf.Max(0, charges[(int)a] - 1);
        void PushHistory() => history.Push(board.Save());

        // ---------------- end states ----------------
        void Win()
        {
            finished = true;
            int movesLeft = MovesLeft;
            int bestLeft = moveLimit - Mathf.Max(1, pairs - level.Charges[(int)Ability.Magnet]);
            int stars = movesLeft >= bestLeft - 1 ? 3 : movesLeft >= bestLeft - 3 ? 2 : 1;
            int n = level.Number;
            if (stars > StarsOf(n)) PlayerPrefs.SetInt("stars_" + n, stars);
            if (n + 1 > Unlocked) PlayerPrefs.SetInt("unlocked", Mathf.Min(n + 1, LevelDatabase.Count));
            PlayerPrefs.Save();
            lastStars = stars;
            Invoke(nameof(ShowWin), 0.35f);
        }

        int lastStars;
        void ShowWin()
        {
            int n = level.Number;
            bool hasNext = n < LevelDatabase.Count;
            ui.ShowPanel(hasNext ? "Level cleared!" : "All levels cleared!", "Finished with " + MovesLeft + " moves to spare.", lastStars,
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
            bool canShuffle = charges[(int)Ability.Shuffle] > 0;
            bool canUndo = charges[(int)Ability.Undo] > 0 && history.Count > 0;
            bool canSwap = charges[(int)Ability.Swap] > 0;
            bool canLift = charges[(int)Ability.Lift] > 0 && board.TrayTile < 0;
            if (!canShuffle && !canUndo && !canSwap && !canLift) { Lose("No more matches", "No free pairs left and no abilities to help."); return; }
            ui.ShowPanel("No matches left", "Use an ability to get unstuck.", -1,
                ("Shuffle (" + charges[(int)Ability.Shuffle] + ")", () => { ui.HidePanel(); UseAbility(Ability.Shuffle); }, canShuffle),
                ("Undo (" + charges[(int)Ability.Undo] + ")", () => { ui.HidePanel(); UseAbility(Ability.Undo); }, canUndo),
                ("Use Swap / Lift", () => ui.HidePanel(), canSwap || canLift),
                ("Restart", () => StartLevel(level.Number), true));
        }

        // ---------------- visuals ----------------
        void Refresh(bool animate = true)
        {
            bool xray = xrayUntil > 0;
            bool hintOn = hintA >= 0 && Mathf.Repeat(Time.time * 3f, 1f) < 0.6f;
            for (int i = 0; i < board.Count; i++)
            {
                var v = views[i];
                bool inTray = board.TrayTile == i;
                bool visible = board.Present[i] || inTray;
                if (!visible) { v.Vanish(animate); continue; }
                if (!v.gameObject.activeSelf || v.Vanishing) v.Appear();
                v.Place(inTray ? trayPos : boardPos[i], inTray ? 1000000 : SortOrder(i));
                Color tint = board.IsSelectable(i) ? Color.white : Blocked;
                if (hintOn && (i == hintA || i == hintB)) tint = HintCol;
                if (i == swapFirst) tint = SwapPick;
                if (i == selected) tint = Selected;
                float alpha = xray && !inTray && board.CoversSomething(i) ? 0.25f : 1f;
                v.SetLook(tint, alpha);
            }
            ui.SetHud(level.Number, MovesLeft, board.Remaining, charges, armed, magnetArmed);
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
