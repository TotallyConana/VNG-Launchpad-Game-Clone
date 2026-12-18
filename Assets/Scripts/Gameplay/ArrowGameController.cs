using System;
using System.Collections.Generic;
using AudioSystem;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ArrowEscape
{
    /// <summary>
    /// Game loop: tap an arrow, it slides out along its head direction if nothing is on its ray;
    /// otherwise it bumps the blocker and you lose a life. Clear every arrow to win.
    /// Levels come from <see cref="levels"/>; when that runs out (or is empty) a random solvable level is generated.
    ///
    /// The controller draws no UI. It exposes its state through C# events (for scripts such as
    /// <see cref="UI.ArrowGameHUD"/>) and UnityEvents (for wiring in the Inspector), and public methods
    /// (<see cref="Hint"/>, <see cref="Restart"/>, <see cref="NextLevel"/>) that UI buttons can call.
    /// </summary>
    public class ArrowGameController : MonoBehaviour
    {
        public enum GameState { Playing, Won, Lost }

        public GridBoard board;
        public Camera cam;

        [Header("Levels")]
        public List<ArrowLevel> levels = new List<ArrowLevel>();
        [Tooltip("Start with the level assigned to the GridBoard. If it's in Levels, play continues from there; " +
                 "if not, it's added to the end of the list. Turn off to always start at the first entry of Levels.")]
        public bool startFromBoardLevel = true;
        public Vector2Int generatedSize = new Vector2Int(8, 11);
        public int randomSeed = 0;

        [Header("Scenes")]
        [Tooltip("When Continue / Skip runs past the end of Levels, load the next scene instead of generating a random level.")]
        public bool loadNextSceneWhenListEnds = true;
        [Tooltip("Scene Continue / Skip loads next. Empty = the current scene's name with its number + 1 " +
                 "(\"Level 1\" -> \"Level 2\"), else the next scene in the build's Scene List.")]
        public string nextSceneName = "";
        [Tooltip("Scene loaded after the last level scene (e.g. \"Main Menu\"). Empty = keep playing generated levels.")]
        public string afterLastLevelScene = "";
        [Tooltip("Number the HUD shows for this scene's first level. 0 = the number at the end of the scene name " +
                 "(\"Level 3\" -> 3), or 1 if it has none.")]
        [Min(0)] public int firstLevelNumber = 0;

        [Header("Rules")]
        [Min(1)] public int lives = 3;

        [Header("Timer")]
        [Tooltip("Count down while playing. Each mistake costs Mistake Penalty seconds; reaching 0 loses the level.")]
        public bool useTimer = false;
        [Tooltip("Seconds available for each level (restarts on every load).")]
        [Min(1f)] public float timeLimit = 120f;
        [Tooltip("Seconds taken off the timer when the player taps a blocked arrow.")]
        [Min(0f)] public float mistakePenalty = 15f;

        [Header("Reversing")]
        [Tooltip("Let the player flip an arrow end to end by pressing the reverse key with the cursor over it. Uses per level: GridBoard > Max Reversals.")]
        public bool allowReversing = true;
#if ENABLE_INPUT_SYSTEM
        public Key reverseKey = Key.E;
#else
        public KeyCode reverseKey = KeyCode.E;
#endif
        [Tooltip("A reversal that would make the board unsolvable is refused; the arrow flips to its inverted colour this many times instead (no life, time or reversal spent).")]
        [Min(1)] public int reverseWarningPulses = 3;
        [Min(0.05f)] public float reverseWarningPulseDuration = 0.35f;

        [Header("Feel")]
        public float escapeSpeed = 12f;
        public float escapeAcceleration = 60f;
        public float bumpSpeed = 14f;
        public Color blockedColor = new Color(0.95f, 0.25f, 0.25f);
        [Tooltip("Hint: how many times the arrow flips to its inverted colour.")]
        [Min(1)] public int hintPulses = 3;
        [Tooltip("Seconds per hint pulse (colour -> inverted -> colour).")]
        [Min(0.05f)] public float hintPulseDuration = 0.35f;

        [Header("Camera")]
        public bool fitCamera = true;
        public Color backgroundColor = new Color(0.96f, 0.96f, 0.98f);
        [Tooltip("Fraction of the screen height kept free at the top / bottom for your UI.")]
        [Range(0f, 0.4f)] public float topScreenMargin = 0.08f;
        [Range(0f, 0.4f)] public float bottomScreenMargin = 0.04f;

        [Header("Sounds (played through AudioSystem.SoundManager; leave a clip empty for silence)")]
        public SoundData levelStartedSound = new SoundData();
        public SoundData arrowEscapedSound = new SoundData();
        public SoundData arrowBlockedSound = new SoundData();
        public SoundData wonSound = new SoundData();
        public SoundData lostSound = new SoundData();
        public SoundData reverseSound = new SoundData();
        [Tooltip("Played instead of Reverse Sound when a reversal is refused.")]
        public SoundData reverseWarningSound = new SoundData();
        [Tooltip("Shared by Hint, Restart, NextLevel, PreviousLevel and LoadLevel.")]
        public SoundData buttonSound = new SoundData();

        [Header("Input")]
        [Tooltip("Ignore taps that land on UI (anything an EventSystem raycaster hits).")]
        public bool blockTapsOverUI = true;

        [Header("Events (optional Inspector wiring)")]
        public UnityEvent<int> onLevelStarted;          // level number, 1-based
        public UnityEvent<int, int> onLivesChanged;     // lives left, max lives
        public UnityEvent<int, int> onArrowsChanged;    // arrows left, arrows at start
        public UnityEvent onArrowEscaped;
        public UnityEvent onArrowBlocked;
        public UnityEvent onWon;
        public UnityEvent onLost;
        public UnityEvent<string> onWarning;            // empty string = no warning
        public UnityEvent<float> onTimePenalty;         // seconds removed
        public UnityEvent onArrowSpawned;
        public UnityEvent onArrowReversed;
        public UnityEvent onReverseRefused;             // the reversal would have made the board unsolvable
        public UnityEvent<int, int> onReversalsChanged; // reversals left, max per level

        // C# events for UI scripts
        public event Action<int> LevelStarted;
        public event Action<int, int> LivesChanged;
        public event Action<int, int> ArrowsChanged;
        public event Action ArrowEscaped;
        public event Action ArrowBlocked;
        public event Action Won;
        public event Action Lost;
        public event Action<string> WarningChanged;
        public event Action<float> TimePenalty;
        /// <summary>Arrow id that was added during play (see <see cref="ArrowSpawner"/>).</summary>
        public event Action<int> ArrowSpawned;
        /// <summary>Arrow id that was reversed.</summary>
        public event Action<int> ArrowReversed;
        /// <summary>Arrow id whose reversal was refused (it would have made the board unsolvable).</summary>
        public event Action<int> ReverseRefused;
        /// <summary>Reversals left, max per level.</summary>
        public event Action<int, int> ReversalsChanged;

        public GameState State { get; private set; }
        public int LevelIndex { get; private set; }
        /// <summary>Level number for the UI: this scene's first level number (see <see cref="firstLevelNumber"/>) plus the list position.</summary>
        public int LevelNumber => (firstLevelNumber > 0 ? firstLevelNumber : SceneNumber(SceneManager.GetActiveScene().name, 1)) + LevelIndex;
        public int LivesLeft { get; private set; }
        public int ArrowsAtStart { get; private set; }
        /// <summary>While true, taps and the reverse key are ignored (e.g. while a tutorial panel is open).</summary>
        public bool InputLocked { get; set; }
        /// <summary>True while any arrow is flying out or bumping.</summary>
        public bool AnyArrowMoving => _busy.Count > 0;
        public int ArrowsLeft => board != null && board.Grid != null ? board.Grid.ArrowCount : 0;
        public string Warning { get; private set; } = "";
        public GridScanner.Report LastScan { get; private set; }
        /// <summary>Seconds left on the timer (equals <see cref="timeLimit"/> before it starts; unused when the timer is off).</summary>
        public float TimeLeft { get; private set; }
        /// <summary>True while the timer is counting down (timer on, level in play, arrows left).</summary>
        public bool TimerRunning { get; private set; }
        /// <summary>Reversals the player can still use on this level (see <see cref="GridBoard.maxReversals"/>).</summary>
        public int ReversalsLeft { get; private set; }
        public int MaxReversals => allowReversing && board != null ? board.maxReversals : 0;
        /// <summary>True if the last loss came from the timer running out rather than lives.</summary>
        public bool TimedOut { get; private set; }

        readonly HashSet<int> _busy = new HashSet<int>();
        bool _warnedNoSoundManager;
        readonly List<RaycastResult> _uiHits = new List<RaycastResult>();

        void Start()
        {
            if (board == null) board = FindAnyObjectByType<GridBoard>();
            if (cam == null) cam = Camera.main;
            if (board == null) { Debug.LogError("[ArrowGame] No GridBoard in the scene."); enabled = false; return; }
            int start = 0;
            if (board.level != null && (startFromBoardLevel || levels.Count == 0))
            {
                start = levels.IndexOf(board.level);
                if (start < 0) { levels.Add(board.level); start = levels.Count - 1; }
            }
            Load(start);   // first load isn't a player action, so no button sound (the level-start sound still plays)
        }

        // ------------------------------------------------------------------ public API (hook UI buttons here)

        public void LoadLevel(int index)
        {
            PlaySound(buttonSound);
            Load(index);
        }

        public void Restart() { PlaySound(buttonSound); Load(LevelIndex); }
        /// <summary>
        /// Next level: the next entry in <see cref="levels"/> if there is one; otherwise (with
        /// <see cref="loadNextSceneWhenListEnds"/>) the next level scene, then <see cref="afterLastLevelScene"/>;
        /// otherwise a generated level in this scene.
        /// </summary>
        public void NextLevel()
        {
            PlaySound(buttonSound);
            int next = LevelIndex + 1;
            if (next < levels.Count && levels[next] != null) { Load(next); return; }
            if (loadNextSceneWhenListEnds && TryLoadNextScene()) return;
            Load(next);
        }

        bool TryLoadNextScene()
        {
            var current = SceneManager.GetActiveScene();
            var tried = new List<string>();

            if (!string.IsNullOrEmpty(nextSceneName))
            {
                if (CanLoad(nextSceneName)) { SceneManager.LoadScene(nextSceneName); return true; }
                tried.Add(nextSceneName);
            }
            else
            {
                // "Level 1" -> "Level 2"
                int n = SceneNumber(current.name, -1);
                if (n >= 0)
                {
                    int digits = 0;
                    while (digits < current.name.Length && char.IsDigit(current.name[current.name.Length - 1 - digits])) digits++;
                    var name = current.name.Substring(0, current.name.Length - digits) + (n + 1).ToString().PadLeft(digits, '0');
                    if (CanLoad(name)) { SceneManager.LoadScene(name); return true; }
                    tried.Add(name);
                }
                else if (current.buildIndex >= 0 && current.buildIndex + 1 < SceneManager.sceneCountInBuildSettings)
                {
                    SceneManager.LoadScene(current.buildIndex + 1);
                    return true;
                }
            }

            if (!string.IsNullOrEmpty(afterLastLevelScene))
            {
                if (CanLoad(afterLastLevelScene)) { SceneManager.LoadScene(afterLastLevelScene); return true; }
                tried.Add(afterLastLevelScene);
            }

            if (tried.Count > 0)
                Debug.LogWarning($"[ArrowGame] Couldn't load {string.Join(" or ", tried.ConvertAll(t => $"'{t}'"))}: " +
                                 "it's missing or not in Build Profiles > Scene List. Playing a generated level instead.", this);
            return false;
        }

        static bool CanLoad(string sceneName) => Application.CanStreamedLevelBeLoaded(sceneName);

        /// <summary>The number at the end of a scene name ("Level 12" -> 12), or <paramref name="fallback"/>.</summary>
        static int SceneNumber(string sceneName, int fallback)
        {
            int i = sceneName.Length;
            while (i > 0 && char.IsDigit(sceneName[i - 1])) i--;
            return i < sceneName.Length && int.TryParse(sceneName.Substring(i), out int n) ? n : fallback;
        }
        public void PreviousLevel() { PlaySound(buttonSound); Load(LevelIndex - 1); }

        /// <summary>Plays the shared button sound (for buttons that don't call a controller method, e.g. Quit).</summary>
        public void PlayButtonSound() => PlaySound(buttonSound);

        void Load(int index)
        {
            _busy.Clear();
            LevelIndex = Mathf.Max(0, index);
            LivesLeft = lives;
            State = GameState.Playing;
            TimeLeft = timeLimit;
            TimerRunning = useTimer;
            TimedOut = false;
            ReversalsLeft = MaxReversals;

            if (LevelIndex < levels.Count && levels[LevelIndex] != null)
                board.LoadLevel(levels[LevelIndex]);
            else
            {
                int seed = randomSeed != 0 ? randomSeed + LevelIndex : Environment.TickCount;
                var gs = LevelGenerator.Settings.FromProjectSettings(generatedSize.x, generatedSize.y, seed);
                gs.colorSlots = board.palette != null && board.palette.Length > 0 ? board.palette.Length : 1;
                board.Load(LevelGenerator.Generate(gs));
            }
            ArrowsAtStart = board.Grid.ArrowCount;

            LastScan = GridScanner.Scan(board.Grid);
            Warning = LastScan.IsSolvable ? "" : "This level cannot be fully cleared.\n" + LastScan.Summary();
            if (!LastScan.IsSolvable) Debug.LogWarning("[ArrowGame] " + LastScan.Summary());
            if (fitCamera) FitCamera();

            PlaySound(levelStartedSound);
            LevelStarted?.Invoke(LevelNumber); onLevelStarted?.Invoke(LevelNumber);
            RaiseLives();
            RaiseArrows();
            WarningChanged?.Invoke(Warning); onWarning?.Invoke(Warning);
            RaiseReversals();
        }


        /// <summary>Flashes one arrow that can escape right now. Returns false if none.</summary>
        public bool Hint()
        {
            if (State != GameState.Playing) return false;
            PlaySound(buttonSound);
            foreach (var id in GridScanner.FindFreeArrows(board.Grid))
            {
                if (_busy.Contains(id)) continue;
                var v = board.GetView(id);
                if (v != null) { v.HintPulse(hintPulses, hintPulseDuration); return true; }
            }
            return false;
        }

        /// <summary>
        /// Flips an arrow end to end: the tip moves to its old tail cell, pointing the way the body leads out of it.
        /// Limited to <see cref="GridBoard.maxReversals"/> per level. A reversal that would leave a clearable board
        /// unclearable is refused: the arrow stays as it is, pulses its inverted colour, and no use is spent.
        /// Returns true only if the arrow was reversed.
        /// </summary>
        public bool ReverseArrow(int id)
        {
            if (State != GameState.Playing || _busy.Contains(id) || !board.Grid.HasArrow(id) || ReversalsLeft <= 0) return false;
            var grid = board.Grid;
            var headWorld = board.CellToWorld(grid.GetHead(id));

            bool wasSolvable = LastScan == null || LastScan.IsSolvable;
            grid.ReverseArrow(id);
            var scan = GridScanner.Scan(grid);
            if (wasSolvable && !scan.IsSolvable)
            {
                grid.ReverseArrow(id);   // undo: the tip never moves
                PlaySound(reverseWarningSound != null && reverseWarningSound.clip != null ? reverseWarningSound : reverseSound, headWorld);
                var v = board.GetView(id);
                if (v != null) v.HintPulse(reverseWarningPulses, reverseWarningPulseDuration);
                ReverseRefused?.Invoke(id); onReverseRefused?.Invoke();
                return false;
            }

            LastScan = scan;
            board.RefreshView(id);
            ReversalsLeft--;
            PlaySound(reverseSound, board.CellToWorld(grid.GetHead(id)));
            ArrowReversed?.Invoke(id); onArrowReversed?.Invoke();
            RaiseReversals();
            return true;
        }

        /// <summary>
        /// Adds one random arrow during play, if one fits: any free spot, length in [minLength, maxLength] (shorter
        /// when space is tight, never below minLength), all placement rules, and only if the board stays clearable.
        /// Nothing spawns once the board has been cleared (the level is being won) or the level has ended.
        /// Returns false, changing nothing, when no arrow fits right now.
        /// </summary>
        public bool TrySpawnArrow(int minLength, int maxLength, System.Random rng, int attempts, float fadeIn, out int id)
        {
            id = ArrowGrid.Empty;
            if (State != GameState.Playing || board.Grid.ArrowCount == 0) return false;
            int slots = board.palette != null && board.palette.Length > 0 ? board.palette.Length : 1;
            if (!LevelGenerator.TryAddRandomArrow(board.Grid, minLength, maxLength, slots, rng, attempts, out id)) return false;

            var view = board.RefreshView(id);
            if (view != null && fadeIn > 0f) view.FadeIn(fadeIn);
            ArrowsAtStart++;                     // "arrows this level" now includes the new one (progress bars stay right)
            LastScan = GridScanner.Scan(board.Grid);
            ArrowSpawned?.Invoke(id); onArrowSpawned?.Invoke();
            RaiseArrows();
            return true;
        }

        /// <summary>Reverses the arrow at <paramref name="cell"/>, if any.</summary>
        public bool ReverseArrowAt(Vector2Int cell)
        {
            int id = board.Grid.GetArrowAt(cell);
            return id != ArrowGrid.Empty && ReverseArrow(id);
        }

        /// <summary>Same as tapping the arrow at <paramref name="cell"/>.</summary>
        public void TapCell(Vector2Int cell)
        {
            int id = board.Grid.GetArrowAt(cell);
            if (id != ArrowGrid.Empty) Tap(id);
        }

        // ------------------------------------------------------------------ gameplay

        void Update()
        {
            if (State != GameState.Playing) return;
            TickTimer(Time.deltaTime);
            if (State != GameState.Playing || InputLocked) return;

            if (allowReversing && TryGetReverse(out var pointer) && !(blockTapsOverUI && IsOverUI(pointer)))
                ReverseArrowAt(ScreenToCell(pointer));

            if (!TryGetTap(out var screen)) return;
            if (blockTapsOverUI && IsOverUI(screen)) return;

            TapCell(ScreenToCell(screen));
        }

        Vector2Int ScreenToCell(Vector2 screen)
        {
            var world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
            return board.WorldToCell(world);
        }

        void Tap(int id)
        {
            if (State != GameState.Playing || _busy.Contains(id)) return;
            var view = board.GetView(id);
            var grid = board.Grid;

            if (grid.TryGetBlocker(id, out int blocker, out int steps))
            {
                _busy.Add(id);
                LivesLeft = Mathf.Max(0, LivesLeft - 1);
                RaiseLives();
                PlaySound(arrowBlockedSound, board.CellToWorld(grid.GetHead(id)));
                ArrowBlocked?.Invoke(); onArrowBlocked?.Invoke();
                if (TimerRunning && mistakePenalty > 0)
                {
                    TimePenalty?.Invoke(mistakePenalty); onTimePenalty?.Invoke(mistakePenalty);
                    TickTimer(mistakePenalty);
                }
                view.StartCoroutine(view.Bump(steps, bumpSpeed, blockedColor, () =>
                {
                    _busy.Remove(id);
                    if (LivesLeft <= 0 && State == GameState.Playing) SetState(GameState.Lost);
                }));
                var bv = blocker != id ? board.GetView(blocker) : null;
                if (bv != null && !_busy.Contains(blocker)) bv.Flash(blockedColor, 0.5f);
                return;
            }

            var headWorld = board.CellToWorld(grid.GetHead(id));
            // Free the cells immediately so the player can chain taps while this one is still flying.
            _busy.Add(id);
            grid.RemoveArrow(id);
            board.ForgetView(id);
            if (grid.ArrowCount == 0) TimerRunning = false;   // board cleared: the timer stops even while the last arrow flies out
            RaiseArrows();
            PlaySound(arrowEscapedSound, headWorld);
            ArrowEscaped?.Invoke(); onArrowEscaped?.Invoke();
            view.StartCoroutine(view.Escape(escapeSpeed, escapeAcceleration, () =>
            {
                _busy.Remove(id);
                Destroy(view.gameObject);
                if (board.Grid.ArrowCount == 0 && _busy.Count == 0 && State == GameState.Playing) SetState(GameState.Won);
            }));
        }

        /// <summary>Takes <paramref name="seconds"/> off the timer; at 0 the level is lost.</summary>
        void TickTimer(float seconds)
        {
            if (!TimerRunning) return;
            TimeLeft = Mathf.Max(0f, TimeLeft - seconds);
            if (TimeLeft > 0f) return;
            TimerRunning = false;
            TimedOut = true;
            if (State == GameState.Playing) SetState(GameState.Lost);
        }

        // ------------------------------------------------------------------ debug

        /// <summary>Debug: wins the level at once (shows the Victory panel). Does nothing unless the level is being played.</summary>
        public void ForceWin()
        {
            if (State != GameState.Playing) return;
            SetState(GameState.Won);
        }

        /// <summary>Debug: loses the level at once as if lives ran out (shows the Failure panel).</summary>
        public void ForceLose()
        {
            if (State != GameState.Playing) return;
            TimedOut = false;
            SetState(GameState.Lost);
        }

        /// <summary>Debug: loses the level at once as if the timer ran out (shows the Time Out panel, if assigned).</summary>
        public void ForceTimeOut()
        {
            if (State != GameState.Playing) return;
            TimedOut = true;
            SetState(GameState.Lost);
        }

        void SetState(GameState s)
        {
            State = s;
            if (s != GameState.Playing) TimerRunning = false;
            if (s == GameState.Won) { PlaySound(wonSound); Won?.Invoke(); onWon?.Invoke(); }
            if (s == GameState.Lost) { PlaySound(lostSound); Lost?.Invoke(); onLost?.Invoke(); }
        }

        /// <summary>Plays a one-shot through the SoundManager. Silently skipped if there's no manager or no clip.</summary>
        void PlaySound(SoundData data) => PlaySound(data, cam != null ? cam.transform.position : transform.position);

        void PlaySound(SoundData data, Vector3 position)
        {
            if (data == null || data.clip == null) return;
            var manager = SoundManager.Instance;
            if (manager == null)
            {
                if (!_warnedNoSoundManager) Debug.LogWarning("[ArrowGame] No SoundManager in the scene; sounds are skipped.", this);
                _warnedNoSoundManager = true;
                return;
            }
            manager.CreateSound().WithSoundData(data).WithPosition(position).Play();
        }

        void RaiseLives() { LivesChanged?.Invoke(LivesLeft, lives); onLivesChanged?.Invoke(LivesLeft, lives); }
        void RaiseReversals() { ReversalsChanged?.Invoke(ReversalsLeft, MaxReversals); onReversalsChanged?.Invoke(ReversalsLeft, MaxReversals); }
        void RaiseArrows() { ArrowsChanged?.Invoke(ArrowsLeft, ArrowsAtStart); onArrowsChanged?.Invoke(ArrowsLeft, ArrowsAtStart); }

        // ------------------------------------------------------------------ input / camera

        static bool TryGetTap(out Vector2 position)
        {
#if ENABLE_INPUT_SYSTEM
            var p = Pointer.current;
            if (p != null && p.press.wasPressedThisFrame) { position = p.position.ReadValue(); return true; }
#else
            if (Input.GetMouseButtonDown(0)) { position = Input.mousePosition; return true; }
#endif
            position = default;
            return false;
        }

        // Reverse key pressed this frame; the arrow under the cursor is the target.
        bool TryGetReverse(out Vector2 position)
        {
            position = default;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var p = Pointer.current;
            if (kb == null || p == null || reverseKey == Key.None || !kb[reverseKey].wasPressedThisFrame) return false;
            position = p.position.ReadValue();
            return true;
#else
            if (!Input.GetKeyDown(reverseKey)) return false;
            position = Input.mousePosition;
            return true;
#endif
        }

        bool IsOverUI(Vector2 screen)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            _uiHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screen }, _uiHits);
            return _uiHits.Count > 0;
        }

        public void FitCamera()
        {
            if (cam == null) return;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = backgroundColor;
            var b = board.WorldBounds;
            float pad = board.cellSize;
            float usable = Mathf.Max(0.2f, 1f - topScreenMargin - bottomScreenMargin);
            float halfH = (b.extents.y + pad) / usable;
            float halfW = (b.extents.x + pad) / Mathf.Max(0.01f, cam.aspect);
            float size = Mathf.Max(halfH, halfW);
            cam.orthographicSize = size;
            // shift so the board sits in the middle of the area between the margins
            float shift = (topScreenMargin - bottomScreenMargin) * size;
            cam.transform.position = new Vector3(b.center.x, b.center.y + shift, -10f);
        }
    }
}
