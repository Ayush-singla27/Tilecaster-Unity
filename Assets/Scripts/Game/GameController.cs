using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Mahjong
{
    /// <summary>Unity side of a level: input, visuals and flow. All rules live in GameState.</summary>
    public class GameController : MonoBehaviour
    {
        const float StepX = TileArt.FaceWorldW / 2f, StepY = TileArt.FaceWorldH / 2f;
        static readonly Color SelectGlow = new Color(1f, 0.84f, 0.42f);
        static readonly Color BlastGlow = new Color(1f, 0.48f, 0.27f);
        static readonly Color HintGlow = new Color(0.55f, 1f, 0.75f);
        static readonly Color BlastTint = new Color(1f, 0.45f, 0.2f, 0.32f);
        static readonly Color Blocked = new Color(0.80f, 0.78f, 0.74f);

        Camera cam;
        GameUI ui;
        Transform boardRoot;
        SpriteRenderer background;
        readonly List<TileView> views = new List<TileView>();

        GameState state;
        LevelConfig level;
        public readonly ComboScorer scorer = new ComboScorer();
        Vector3[] boardPos;
        Vector2 contentMin, contentMax;
        int lastW, lastH;

        int selected = -1, wildFirst = -1, bombCenter = -1, lastStars;
        HashSet<int> bombPreview;
        Ability? armed;
        bool finished, dealing, adShuffleUsed;
        int adContinues;
        int hintA = -1, hintB = -1, combo, slideA = -1, slideB = -1;
        float lastMatchAt = -10f;

        public bool InLevel { get; private set; }
        public GameState State => state;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;   // Classic is portrait; Rogue Run switches to landscape itself
            Application.runInBackground = true;
            cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.29f, 0.23f);
            cam.transform.position = new Vector3(0, 0, -10);
            boardRoot = new GameObject("Board").transform;
            background = new GameObject("Background").AddComponent<SpriteRenderer>();
            background.sprite = TileArt.UI("bg");
            background.sortingOrder = -32000;
            AudioManager.Ensure();
            Ads.Init();
            ui = GameUI.Create(this);
            ShowMainMenu();
        }

        // ---------------- flow ----------------
        void EnterMenus()
        {
            InLevel = false; AudioManager.Music(AudioManager.Track.Menu);
            CancelInvoke();
            StopAllCoroutines();
            ui.HidePanel();
            ui.HideBanner();
            ui.ShowHud(false);
            boardRoot.gameObject.SetActive(false);
            cam.orthographicSize = 5f;
            cam.transform.position = new Vector3(0, 0, -10);
            FitBackground();
        }

        public void ShowMainMenu()
        {
            RunController.StopIfRunning();
            EnterMenus();
            ui.ShowMainMenu(ContinueLevel, AllCleared, TotalStars, LevelDatabase.Count * 3);
        }

        /// <summary>Roguelike run (experiment branch): tray-and-pairs mode with charms. Classic flow untouched.</summary>
        public void StartRun()
        {
            EnterMenus();
            ui.HideMenus();
            AudioManager.Music(AudioManager.Track.Game);
            RunController.Begin(this, cam);
        }

        public void ShowLevels()
        {
            EnterMenus();
            ui.ShowLevelSelect(Unlocked, StarsOf);
        }

        /// <summary>Kept for older callers: opens the level list.</summary>
        public void OpenMenu() => ShowLevels();

        public void PlayContinue()
        {
            int n = ContinueLevel;
            if (PlayerPrefs.GetInt("tutorial_seen", 0) == 0)
            {
                PlayerPrefs.SetInt("tutorial_seen", 1); PlayerPrefs.Save();
                ui.ShowHowTo(() => StartLevel(n));
                return;
            }
            StartLevel(n);
        }

        public void Pause()
        {
            if (!InLevel || finished) return;
            CancelArmed();
            ui.ShowPanel("Paused", "Level " + level.Number + " · " + LevelDatabase.Chapters[level.Chapter].Name + "\n3 stars: " + Par3 + " moves or fewer", -1,
                ("Resume", () => ui.HidePanel(), true),
                ("Restart", () => StartLevel(level.Number), true),
                ("Settings", () => OpenSettings(), true),
                ("Levels", ShowLevels, true),
                ("Main menu", ShowMainMenu, true));
            ui.AddPanelLink("Report a problem", () => ReportProblem(Pause));
        }

        /// <summary>Report screen; back returns to wherever the player came from.</summary>
        public void ReportProblem(System.Action back)
        {
            var lv = InLevel ? level : null;
            var st = InLevel ? state : null;
            ui.ShowReport(Report.Email, () => Report.OpenEmail(lv, st), back);
        }

        public void OpenSettings()
        {
            if (InLevel && !finished) ui.ShowSettings(Pause);
            else ui.ShowSettings(ui.HidePanel);
        }

        static int ContinueLevel
        {
            get
            {
                for (int n = 1; n <= LevelDatabase.Count; n++) if (StarsOf(n) == 0) return Mathf.Min(n, Unlocked);
                return 1;
            }
        }

        static bool AllCleared => StarsOf(LevelDatabase.Count) > 0;

        static int TotalStars
        {
            get { int t = 0; for (int n = 1; n <= LevelDatabase.Count; n++) t += StarsOf(n); return t; }
        }

        public void RestartLevel() { if (level != null) StartLevel(level.Number); }

        public void StartLevel(int number)
        {
            CancelInvoke();
            level = LevelDatabase.Get(number);
            state = new GameState(level, level.Seed);
            scorer.Reset();
            ui.SetScore(scorer.Score, scorer.Mult);
            selected = wildFirst = bombCenter = -1;
            hintA = hintB = slideA = slideB = -1;
            combo = 0; lastMatchAt = -10f;
            adContinues = 0; adShuffleUsed = false;
            bombPreview = null;
            armed = null;
            finished = false;
            ui.HideBanner();
            BuildViews();
            InLevel = true; AudioManager.Music(AudioManager.Track.Game);
            ui.HideMenus();
            ui.HidePanel();
            ui.ShowHud(true);
            boardRoot.gameObject.SetActive(true);
            FitCamera();
            Refresh(false);
            StartCoroutine(DealIn());
            if (!string.IsNullOrEmpty(level.Intro)) ui.Toast(level.Intro, 4f);
            else ui.Toast("3 stars: finish in " + Par3 + " moves or fewer", 3.5f);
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
                v.Place(boardPos[i], SortOrder(i), LayerBase(i));
                v.Appear();
            }
        }

        IEnumerator DealIn()
        {
            dealing = true;
            var board = state.Board;
            float maxDelay = 0;
            float span = Mathf.Min(0.9f, 0.012f * board.Count + 0.25f);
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

        int LayerBase(int i) => state.Board.Slots[i].z * 3000;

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
            const float usableH = 0.56f, usableW = 0.92f, centerY = 0.505f;
            float size = Mathf.Max(h / usableH / 2f, w / usableW / 2f / aspect);
            cam.orthographicSize = size;
            float cx = (contentMin.x + contentMax.x) / 2f, cy = (contentMin.y + contentMax.y) / 2f;
            cam.transform.position = new Vector3(cx, cy - (centerY - 0.5f) * 2f * size, -10);
            FitBackground();
        }

        public void FitBackground()
        {
            if (background.sprite == null) return;
            float h = cam.orthographicSize * 2f, w = h * cam.aspect;
            Vector2 sz = background.sprite.bounds.size;
            float k = Mathf.Max(w / sz.x, h / sz.y);
            background.transform.localScale = new Vector3(k, k, 1);
            background.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 5);
        }

        // ---------------- input ----------------
        void Update()
        {
            if (!InLevel) return;
            if (Screen.width != lastW || Screen.height != lastH) FitCamera();
            if (finished || ui.PanelOpen || dealing) return;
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
            if (i < 0) { selected = -1; if (armed == null) wildFirst = -1; Refresh(); return; }

            switch (armed)
            {
                case Ability.Bomb:
                    if (bombCenter != i)
                    {
                        bombCenter = i;
                        bombPreview = state.BombTargets(i);
                        ui.ShowBanner(Ability.Bomb, "Tap again to detonate (" + bombPreview.Count + " tiles)");
                        AudioManager.Play(Sfx.Tap);
                        Refresh();
                        return;
                    }
                    Vector3 at = boardPos[i];
                    CancelArmed();
                    if (Apply(state.Bomb(i), at)) { AudioManager.Play(Sfx.Bomb, 0f); AudioManager.Vibrate(); }
                    return;
                case Ability.Seeker:
                    CancelArmed();
                    if (Apply(state.Seek(i), null)) AudioManager.Play(Sfx.Seeker);
                    return;
                case Ability.Wild:
                    if (!board.IsFree(i)) { views[i].Shake(); AudioManager.Play(Sfx.Blocked); return; }
                    if (board.Frozen[i]) { FrozenTap(i); return; }
                    if (wildFirst < 0) { wildFirst = i; ui.ShowBanner(Ability.Wild, "Now tap any other free tile"); Refresh(); return; }
                    if (wildFirst == i) { wildFirst = -1; ui.ShowBanner(Ability.Wild, "Tap any two free tiles"); Refresh(); return; }
                    int first = wildFirst;
                    CancelArmed();
                    if (Apply(state.Wild(first, i), null)) AudioManager.Play(Sfx.Wild);
                    return;
            }

            if (!board.IsFree(i)) { views[i].Shake(); AudioManager.Play(Sfx.Blocked); return; }
            if (board.Frozen[i]) { FrozenTap(i); return; }
            if (selected < 0 || selected == i) { selected = selected == i ? -1 : i; AudioManager.Play(Sfx.Tap, 0.06f); Refresh(); return; }
            if (board.Kinds[selected] == board.Kinds[i])
            {
                int a = selected; selected = -1;
                slideA = a; slideB = i;
                if (Apply(state.Match(a, i), null, manual: true)) OnMatched((boardPos[a] + boardPos[i]) / 2f);
                slideA = slideB = -1;
            }
            else { selected = i; AudioManager.Play(Sfx.Tap, 0.06f); Refresh(); }
        }

        void FrozenTap(int i)
        {
            views[i].Shake();
            AudioManager.Play(Sfx.Blocked);
            ui.Toast("Frozen! Clear a tile touching it to thaw it.");
        }

        void OnMatched(Vector3 at)
        {
            combo = Time.time - lastMatchAt < 2.6f ? combo + 1 : 1;
            lastMatchAt = Time.time;
            AudioManager.PlayPitch(Sfx.Match, 1f + 0.07f * Mathf.Min(combo - 1, 7) + Random.Range(-0.02f, 0.02f));
            if (combo >= 2) ui.Combo(combo, cam.WorldToScreenPoint(boardRoot.TransformPoint(at)));
        }

        public void UseHint()
        {
            if (!InLevel || finished || dealing) return;
            ui.HidePanel();
            if (armed != null) CancelArmed();
            if (state.Hints <= 0) { ui.Toast("No hints left on this level."); AudioManager.Play(Sfx.Blocked); return; }
            if (!state.UseHint(out int a, out int b)) { ui.Toast("No free pairs. Try an ability, shuffle or undo."); return; }
            scorer.BreakStreak();
            ui.SetScore(scorer.Score, scorer.Mult);
            hintA = a; hintB = b; selected = -1;
            views[a].Pop(); views[b].Pop();
            AudioManager.Play(Sfx.Hint, 0f);
            CancelInvoke(nameof(ClearHint));
            Invoke(nameof(ClearHint), 3f);
            Refresh();
        }

        void ClearHint() { hintA = hintB = -1; if (InLevel && state != null) Refresh(); }

        bool Apply(ActionResult r, Vector3? blastAt, bool manual = false, bool isShuffle = false)
        {
            if (!r.Ok) { ui.Toast(r.Message); Refresh(); return false; }
            if (isShuffle) scorer.BreakStreak();
            else if (manual && r.Removed.Count >= 2)
                scorer.OnManualMatch(state.Board.Kinds[r.Removed[0]], state.Board.Kinds[r.Removed[1]]);
            else if (!manual && r.Removed.Count > 0)
            {
                var kinds = new List<int>();
                foreach (int t in r.Removed) kinds.Add(state.Board.Kinds[t]);
                scorer.OnAbilityMatch(kinds);
            }
            ui.SetScore(scorer.Score, scorer.Mult);
            if (blastAt.HasValue) StartCoroutine(BlastFx(blastAt.Value, r.Removed.Count));
            int sparks = r.Removed.Count > 6 ? 2 : 6;
            foreach (int t in r.Removed) StartCoroutine(SparkFx(boardPos[t], sparks));
            foreach (int t in r.Thawed) { views[t].Thaw(); StartCoroutine(ShardFx(boardPos[t])); }
            if (r.Thawed.Count > 0) AudioManager.Play(Sfx.Thaw, 0.05f);
            if (r.Removed.Contains(hintA) || r.Removed.Contains(hintB) || r.Changed.Count > 0) hintA = hintB = -1;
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
            if (r.Granted.Count > 0) Invoke(nameof(PlayEarn), 0.25f);
            selected = -1;
            Refresh();
            AfterAction();
            return true;
        }

        void PlayEarn() => AudioManager.Play(Sfx.Earn, 0f);

        void AfterAction()
        {
            var board = state.Board;
            if (board.Remaining == 0) { Win(); return; }
            if (state.MovesLeft <= 0) { OutOfMoves(); return; }
            if (!state.HasFreePair) Stuck();
        }

        // ---------------- abilities & tools (UI buttons) ----------------
        public void UseAbility(Ability a)
        {
            if (!InLevel || finished) return;
            ui.HidePanel();
            if (armed == a) { CancelArmed(); Refresh(); return; }
            if (state.Charges[(int)a] <= 0)
            {
                if (Ads.Enabled) { CancelArmed(); OfferAbilityAd(a); }
                else ui.Toast("No " + GameState.AbilityNames[(int)a] + " yet. Clear a glowing " + GameState.AbilityNames[(int)a] + " tile to earn one.");
                return;
            }
            CancelArmed();
            selected = -1;
            switch (a)
            {
                case Ability.Bomb: armed = a; ui.ShowBanner(a, "Tap where to drop the Bomb"); AudioManager.Play(Sfx.Arm); break;
                case Ability.Seeker: armed = a; ui.ShowBanner(a, "Tap any tile, even a buried one"); AudioManager.Play(Sfx.Arm); break;
                case Ability.Wild: armed = a; ui.ShowBanner(a, "Tap any two free tiles"); AudioManager.Play(Sfx.Arm); break;
                case Ability.Sweep: if (Apply(state.Sweep(), null)) AudioManager.Play(Sfx.Sweep); return;
            }
            Refresh();
        }

        public void CancelArmed()
        {
            armed = null;
            wildFirst = bombCenter = -1;
            bombPreview = null;
            ui.HideBanner();
            if (state != null && InLevel) Refresh();
        }

        public void UseShuffle() { if (InLevel && !finished) { ui.HidePanel(); CancelArmed(); if (Apply(state.Shuffle(), null, isShuffle: true)) AudioManager.Play(Sfx.Shuffle); } }
        public void UseUndo() { if (InLevel && !finished) { ui.HidePanel(); CancelArmed(); if (Apply(state.Undo(), null)) AudioManager.Play(Sfx.Undo); } }

        // ---------------- end states ----------------
        void Win()
        {
            finished = true;
            lastStars = StarsFor(state.MovesUsed);
            int n = level.Number;
            if (lastStars > StarsOf(n)) PlayerPrefs.SetInt("stars_" + n, lastStars);
            if (n == Unlocked) PlayerPrefs.SetInt("unlocked", Mathf.Min(n + 1, LevelDatabase.Count));
            else if (n > Unlocked && n < LevelDatabase.Count) PlayerPrefs.SetInt("open_" + (n + 1), 1);   // beat an ad-unlocked level: open just the next one
            PlayerPrefs.Save();
            AudioManager.Duck(4f);
            Invoke(nameof(PlayWin), 0.25f);
            Invoke(nameof(ShowWin), 0.6f);
        }

        void PlayWin() { AudioManager.Play(Sfx.Win, 0f); AudioManager.Vibrate(); }

        void ShowWin()
        {
            int n = level.Number;
            bool hasNext = n < LevelDatabase.Count;
            var ch = LevelDatabase.Chapters[level.Chapter];
            string title = !hasNext ? "All levels cleared!" : n == ch.Last ? "Chapter complete!" : "Level cleared!";
            string body = !hasNext ? "You conquered the " + LevelDatabase.Chapters[LevelDatabase.Chapters.Length - 1].Name + ". Every board, cleared!" :
                n == ch.Last ? "Next: " + LevelDatabase.Chapters[level.Chapter + 1].Name :
                "Finished in " + state.MovesUsed + " moves." + (lastStars < 3 ? " 3 stars: " + Par3 + " or fewer." : " Perfect!");
            if (hasNext)
                ui.ShowPanel(title, body, lastStars,
                    ("Next level", () => StartLevel(n + 1), true),
                    ("Replay", () => StartLevel(n), true),
                    ("Levels", ShowLevels, true));
            else
                ui.ShowPanel(title, body, lastStars,
                    ("Main menu", ShowMainMenu, true),
                    ("Replay", () => StartLevel(n), true),
                    ("Levels", ShowLevels, true));
        }

        void Lose(string title, string body)
        {
            finished = true;
            AudioManager.Duck(3f);
            AudioManager.Play(Sfx.Lose, 0f);
            System.Action show = null;
            show = () =>
            {
                ui.ShowPanel(title, body, -1,
                    ("Try again", () => StartLevel(level.Number), true),
                    ("Levels", ShowLevels, true));
                ui.AddPanelLink("Report a problem", () => ReportProblem(show));
            };
            show();
        }

        void Stuck()
        {
            if (!state.CanRecoverFromStuck)
            {
                if (!Ads.Enabled) { Lose("No more matches", "No free pairs left and nothing to get you out."); return; }
                finished = true;
                AudioManager.Duck(3f);
                AudioManager.Play(Sfx.Lose, 0f);
                System.Action show = null;
                show = () =>
                {
                    if (!adShuffleUsed)
                        ui.ShowPanel("No more matches", "No free pairs left. Watch a short ad for a free shuffle, or for a Seeker to clear any tile with its twin?", -1,
                            ("@ad Free shuffle", WatchAdForShuffle, true),
                            ("@ad Get a Seeker", () => WatchAdForAbility(Ability.Seeker, true), true),
                            ("Try again", () => StartLevel(level.Number), true),
                            ("Levels", ShowLevels, true));
                    else
                        ui.ShowPanel("No more matches", "No free pairs left. Watch a short ad for a Seeker? It clears any tile, even a buried one, with its twin.", -1,
                            ("@ad Get a Seeker", () => WatchAdForAbility(Ability.Seeker, true), true),
                            ("Try again", () => StartLevel(level.Number), true),
                            ("Levels", ShowLevels, true));
                    ui.AddPanelLink("Report a problem", () => ReportProblem(show));
                };
                show();
                return;
            }
            bool hasAbility = state.Charges[(int)Ability.Seeker] > 0 || state.Charges[(int)Ability.Bomb] > 0 || state.Charges[(int)Ability.Wild] > 0;
            bool adShuffle = state.Shuffles == 0 && !adShuffleUsed && Ads.Enabled;
            ui.ShowPanel("No free pairs", "Use an ability, shuffle or undo.", -1,
                ("Use an ability", () => ui.HidePanel(), hasAbility),
                adShuffle ? ("@ad Free shuffle", (System.Action)WatchAdForShuffle, true) : ("Shuffle (" + state.Shuffles + ")", (System.Action)UseShuffle, state.Shuffles > 0),
                ("Undo (" + state.Undos + ")", UseUndo, state.CanUndo),
                ("Restart", () => StartLevel(level.Number), true));
        }

        // ---------------- rewarded ads (always opt-in: out of moves, stuck, abilities, unlocks) ----------------
        void OutOfMoves()
        {
            if (adContinues >= Ads.MaxContinuesPerLevel || !Ads.Enabled)
            {
                Lose("Out of moves", adContinues > 0 ? "You used all your moves, including the bonus ones." : "You used all " + state.MoveLimit + " moves.");
                return;
            }
            finished = true;
            AudioManager.Duck(3f);
            AudioManager.Play(Sfx.Lose, 0f);
            int left = state.Board.Remaining;
            System.Action show = null;
            show = () =>
            {
                ui.ShowPanel("Out of moves", left + " tiles left. Watch a short ad for +" + Ads.ContinueMoves + " moves?", -1,
                    ("@ad +" + Ads.ContinueMoves + " moves", WatchAdForMoves, true),
                    ("Try again", () => StartLevel(level.Number), true),
                    ("Levels", ShowLevels, true));
                ui.AddPanelLink("Report a problem", () => ReportProblem(show));
            };
            show();
        }

        void WatchAdForMoves()
        {
            Ads.ShowRewarded(Ads.PlacementMoves, () =>
            {
                adContinues++;
                state.MoveLimit += Ads.ContinueMoves;
                Resume("+" + Ads.ContinueMoves + " moves!");
                AfterAction();
            }, msg => ui.Toast(msg));
        }

        void WatchAdForShuffle()
        {
            Ads.ShowRewarded(Ads.PlacementShuffle, () =>
            {
                adShuffleUsed = true;
                state.Shuffles++;
                Resume(null);
                UseShuffle();
            }, msg => ui.Toast(msg));
        }

        // ---------------- ability ads (any time, unlimited; stars unaffected) ----------------
        static readonly string[] AbilityBlurbs =
        {
            "Clears the top tiles in a + shape, plus their partners.",
            "Clears any tile, even a buried or frozen one, with its twin.",
            "Matches any two free tiles.",
            "Clears up to 3 free pairs at once.",
        };

        void OfferAbilityAd(Ability a)
        {
            string n = GameState.AbilityNames[(int)a];
            ui.ShowPanel("Get a " + n + "?", AbilityBlurbs[(int)a] + "\nWatch a short ad to get one now.", -1,
                ("@ad Get " + n, () => WatchAdForAbility(a, false), true),
                ("Not now", () => ui.HidePanel(), true));
        }

        void WatchAdForAbility(Ability a, bool fromStuck)
        {
            Ads.ShowRewarded(Ads.PlacementAbility, () =>
            {
                state.GrantCharge(a);
                string msg = "+1 " + GameState.AbilityNames[(int)a] + "!";
                if (fromStuck) Resume(msg);
                else { ui.HidePanel(); AudioManager.Play(Sfx.Earn, 0f); Refresh(); ui.Toast(msg, 1.8f); }
            }, msg => ui.Toast(msg));
        }

        void Resume(string toast)
        {
            finished = false;
            ui.HidePanel();
            AudioManager.Play(Sfx.Earn, 0f);
            Refresh();
            if (toast != null) ui.Toast(toast, 1.8f);
        }

        // ---------------- visuals ----------------
        void Refresh(bool animate = true)
        {
            var board = state.Board;
            var onBoard = new int[GameState.AbilityCount];
            for (int i = 0; i < board.Count; i++)
            {
                var v = views[i];
                if (!board.Present[i])
                {
                    if (animate && (i == slideA || i == slideB)) v.VanishToward(boardPos[i == slideA ? slideB : slideA]);
                    else v.Vanish(animate);
                    continue;
                }
                if (!v.gameObject.activeSelf || v.Vanishing) v.Appear();
                v.Place(boardPos[i], SortOrder(i), LayerBase(i));
                bool free = board.IsFree(i);
                Color face = free || armed == Ability.Seeker || armed == Ability.Bomb ? Color.white : Blocked;
                Color? glow = null, tint = null;
                if (i == hintA || i == hintB) glow = HintGlow;
                if (i == selected || i == wildFirst) glow = SelectGlow;
                if (bombPreview != null && bombPreview.Contains(i)) { glow = BlastGlow; tint = BlastTint; }
                int power = state.HasPower(i) ? state.Power[i] : -1;
                if (power >= 0) onBoard[power]++;
                v.SetLook(face, glow, tint, power, !free, board.Frozen[i], armed == Ability.Seeker);
            }
            ui.SetHud(level.Number, state.MovesLeft, board.Remaining, board.Count, state.Charges, onBoard, state.Shuffles, state.Undos, armed);
            ui.SetHints(state.Hints);
            int tier = StarsFor(state.MovesUsed + 1);
            ui.SetGoal(tier, tier == 3 ? "3 stars: finish within " + Par3 + " moves" : tier == 2 ? "2 stars: finish within " + Par2 + " moves" : "Clear the board for 1 star");
        }

        SpriteRenderer Fx(Sprite s, Vector3 pos, int order)
        {
            var sr = new GameObject("Fx").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(boardRoot, false);
            sr.transform.localPosition = pos;
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        IEnumerator BlastFx(Vector3 pos, int count)
        {
            var flash = Fx(TileArt.Flash, pos, 32001);
            var ring = Fx(TileArt.Ring, pos, 32002);
            const float dur = 0.55f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                ring.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 3.2f, 1 - (1 - k) * (1 - k));
                ring.color = new Color(1, 1, 1, 1 - k);
                flash.transform.localScale = Vector3.one * Mathf.Lerp(1.2f, 3.5f, k);
                flash.color = new Color(1, 1, 1, Mathf.Clamp01(1.4f - k * 2f));
                yield return null;
            }
            Destroy(flash.gameObject); Destroy(ring.gameObject);
            ui.Toast("Boom! " + count + " tiles cleared", 1.6f);
        }

        IEnumerator ShardFx(Vector3 pos)
        {
            const int n = 7;
            var parts = new SpriteRenderer[n];
            var vel = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                parts[k] = Fx(TileArt.Shard ?? TileArt.Spark, pos + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.4f, 0.4f), 0), 32000);
                float ang = (k + Random.value * 0.7f) / n * Mathf.PI * 2f;
                vel[k] = new Vector3(Mathf.Cos(ang) * 1.6f, Mathf.Sin(ang) * 1.2f + 1.2f, 0) * Random.Range(0.6f, 1.1f);
                parts[k].transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0, 360f));
            }
            const float dur = 0.6f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                for (int j = 0; j < n; j++)
                {
                    vel[j] += Vector3.down * 6f * Time.deltaTime;
                    parts[j].transform.localPosition += vel[j] * Time.deltaTime;
                    parts[j].transform.localRotation *= Quaternion.Euler(0, 0, 360f * Time.deltaTime);
                    parts[j].transform.localScale = Vector3.one * (0.9f - 0.5f * k);
                    parts[j].color = new Color(1, 1, 1, 1 - k * k);
                }
                yield return null;
            }
            foreach (var p in parts) Destroy(p.gameObject);
        }

        IEnumerator SparkFx(Vector3 pos, int n)
        {
            var parts = new SpriteRenderer[n];
            var dirs = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                parts[k] = Fx(TileArt.Spark, pos, 32000);
                float ang = (k + Random.value * 0.6f) / n * Mathf.PI * 2f;
                dirs[k] = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0) * Random.Range(0.6f, 1.1f);
            }
            const float dur = 0.5f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                for (int j = 0; j < n; j++)
                {
                    parts[j].transform.localPosition = pos + dirs[j] * (1 - (1 - k) * (1 - k));
                    parts[j].transform.localScale = Vector3.one * (1.2f - k) * 0.9f;
                    parts[j].transform.localRotation = Quaternion.Euler(0, 0, k * 180f);
                    parts[j].color = new Color(1, 1, 1, 1 - k);
                }
                yield return null;
            }
            foreach (var p in parts) Destroy(p.gameObject);
        }

        // ---------------- stars ----------------
        /// <summary>Star targets: finish in Par3 moves for 3 stars, Par2 for 2 stars (tuned per level by the bot).</summary>
        int Par3 => level.Par3 > 0 ? level.Par3 : state.Pairs;
        int Par2 => level.Par2 > 0 ? level.Par2 : state.Pairs + 1;
        int StarsFor(int movesUsed) => movesUsed <= Par3 ? 3 : movesUsed <= Par2 ? 2 : 1;

        // ---------------- progress ----------------
        static int Unlocked => Mathf.Clamp(PlayerPrefs.GetInt("unlocked", 1), 1, LevelDatabase.Count);
        static int StarsOf(int n) => PlayerPrefs.GetInt("stars_" + n, 0);

        /// <summary>Open by normal progress, or unlocked with an ad (single level or whole chapter).</summary>
        public static bool IsOpen(int n) => n <= Unlocked || PlayerPrefs.GetInt("open_" + n, 0) == 1;
        public static int ChapterAdsWatched(int ch) => PlayerPrefs.GetInt("chapter_ads_" + ch, 0);
        public static bool ChapterFullyOpen(int ch)
        {
            var c = LevelDatabase.Chapters[ch];
            for (int n = c.First; n <= c.Last; n++) if (!IsOpen(n)) return false;
            return true;
        }

        public void OfferUnlockLevel(int n)
        {
            if (IsOpen(n)) { StartLevel(n); return; }
            if (!Ads.Enabled) { ui.Toast("Clear level " + Unlocked + " to keep going."); return; }
            ui.ShowPanel("Unlock level " + n + "?", "Watch a short ad to open level " + n + " now.", -1,
                ("@ad Unlock level", () => Ads.ShowRewarded(Ads.PlacementUnlock, () =>
                {
                    PlayerPrefs.SetInt("open_" + n, 1); PlayerPrefs.Save();
                    AudioManager.Play(Sfx.Earn, 0f);
                    StartLevel(n);
                    ui.Toast("Level " + n + " unlocked!", 1.8f);
                }, msg => ui.Toast(msg)), true),
                ("Not now", () => ui.HidePanel(), true));
        }

        public void OfferUnlockChapter(int ch)
        {
            if (ChapterFullyOpen(ch) || !Ads.Enabled) return;
            var c = LevelDatabase.Chapters[ch];
            int watched = ChapterAdsWatched(ch), need = Ads.ChapterUnlockAds;
            string body = "Watch " + need + " short ads to open all " + (c.Last - c.First + 1) + " levels of " + c.Name + "." +
                          (watched > 0 ? "\n" + watched + " of " + need + " watched. Progress is saved." : "");
            ui.ShowPanel("Unlock " + c.Name + "?", body, -1,
                ("@ad Watch ad " + (watched + 1) + " of " + need, () => Ads.ShowRewarded(Ads.PlacementUnlock, () =>
                {
                    int w = ChapterAdsWatched(ch) + 1;
                    PlayerPrefs.SetInt("chapter_ads_" + ch, w);
                    if (w >= need)
                        for (int n = c.First; n <= c.Last; n++) PlayerPrefs.SetInt("open_" + n, 1);
                    PlayerPrefs.Save();
                    AudioManager.Play(Sfx.Earn, 0f);
                    ui.HidePanel();
                    ui.ShowLevelSelect(Unlocked, StarsOf);
                    if (w >= need) ui.Toast(c.Name + " unlocked!", 2f);
                    else OfferUnlockChapter(ch);
                }, msg => ui.Toast(msg)), true),
                ("Not now", () => ui.HidePanel(), true));
        }

        public void ResetProgress()
        {
            ui.ShowPanel("Reset progress?", "All stars and unlocked levels will be cleared.", -1,
                ("Keep my progress", () => ui.HidePanel(), true),
                ("Reset", () =>
                {
                    PlayerPrefs.DeleteKey("unlocked");
                    PlayerPrefs.DeleteKey("tutorial_seen");
                    for (int n = 1; n <= LevelDatabase.Count; n++) { PlayerPrefs.DeleteKey("stars_" + n); PlayerPrefs.DeleteKey("open_" + n); }
                    for (int c = 0; c < LevelDatabase.Chapters.Length; c++) PlayerPrefs.DeleteKey("chapter_ads_" + c);
                    PlayerPrefs.Save();
                    ShowMainMenu();
                }, true));
        }
    }
}
