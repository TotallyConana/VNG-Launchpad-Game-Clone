using System;
using System.Collections.Generic;
using AudioSystem;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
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

        [Header("Rules")]
        [Min(1)] public int lives = 3;

        [Header("Timer")]
        [Tooltip("Count down while playing. Each mistake costs Mistake Penalty seconds; reaching 0 loses the level.")]
        public bool useTimer = false;
        [Tooltip("Seconds available for each level (restarts on every load).")]
        [Min(1f)] public float timeLimit = 120f;
        [Tooltip("Seconds taken off the timer when the player taps a blocked arrow.")]
        [Min(0f)] public float mistakePenalty = 15f;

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

        public GameState State { get; private set; }
        public int LevelIndex { get; private set; }
        public int LevelNumber => LevelIndex + 1;
        public int LivesLeft { get; private set; }
        public int ArrowsAtStart { get; private set; }
        public int ArrowsLeft => board != null && board.Grid != null ? board.Grid.ArrowCount : 0;
        public string Warning { get; private set; } = "";
        public GridScanner.Report LastScan { get; private set; }
        /// <summary>Seconds left on the timer (equals <see cref="timeLimit"/> before it starts; unused when the timer is off).</summary>
        public float TimeLeft { get; private set; }
        /// <summary>True while the timer is counting down (timer on, level in play, arrows left).</summary>
        public bool TimerRunning { get; private set; }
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
        public void NextLevel() { PlaySound(buttonSound); Load(LevelIndex + 1); }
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

            if (LevelIndex < levels.Count && levels[LevelIndex] != null)
                board.LoadLevel(levels[LevelIndex]);
            else
            {
                int seed = randomSeed != 0 ? randomSeed + LevelIndex : Environment.TickCount;
                board.Load(LevelGenerator.Generate(LevelGenerator.Settings.FromProjectSettings(generatedSize.x, generatedSize.y, seed)));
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
            if (State != GameState.Playing) return;
            if (!TryGetTap(out var screen)) return;
            if (blockTapsOverUI && IsOverUI(screen)) return;

            var world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
            TapCell(board.WorldToCell(world));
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
