using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowEscape.UI
{
    /// <summary>
    /// Top-bar HUD: level / arrows / lives numbers, warning text, and the Hint / Restart / Skip buttons.
    /// Every reference is optional, so wire only what your layout has.
    /// Number texts use what you typed in the TMP component as the template: write e.g. "Level {0}" there and
    /// {0} is filled in at runtime. Text without any {n} placeholder is replaced by the number alone.
    /// </summary>
    public class ArrowGameHUD : MonoBehaviour
    {
        public ArrowGameController controller;

        [Header("Number texts (optional; the text you write is the template)")]
        [Tooltip("{0} = level number")]
        public TMP_Text levelText;
        [Tooltip("{0} = arrows left, {1} = arrows at start, {2} = arrows cleared")]
        public TMP_Text arrowsText;
        [Tooltip("{0} = lives left, {1} = max lives")]
        public TMP_Text livesText;
        [Tooltip("{0} = time left as m:ss, {1} = whole seconds left")]
        public TMP_Text timerText;
        [Tooltip("Optional object shown only when the controller's timer is on (e.g. the timer's background).")]
        public GameObject timerRoot;

        [Tooltip("Shown when the loaded level can't be fully cleared (editor/debug aid).")]
        public TMP_Text warningText;
        [Tooltip("Optional object toggled together with the warning (e.g. its background).")]
        public GameObject warningRoot;

        [Header("Progress (optional)")]
        [Tooltip("Filled Image or Slider-like bar: fillAmount = cleared / start.")]
        public Image progressFill;

        [Header("Buttons (optional)")]
        public Button hintButton;
        public Button restartButton;
        public Button skipButton;
        [Tooltip("Hint button stays disabled for this many seconds after use (0 = none).")]
        public float hintCooldown = 0f;

        float _hintReadyAt;
        string _levelTemplate, _arrowsTemplate, _livesTemplate, _timerTemplate;
        int _shownSeconds = -1;

        void Awake()
        {
            if (controller == null) controller = FindAnyObjectByType<ArrowGameController>();
            _levelTemplate = levelText ? levelText.text : null;
            _arrowsTemplate = arrowsText ? arrowsText.text : null;
            _livesTemplate = livesText ? livesText.text : null;
            _timerTemplate = timerText ? timerText.text : null;
        }

        /// <summary>Fills {0}, {1}… in the template; a template without placeholders shows just the first value.</summary>
        static void Fill(TMP_Text text, string template, params object[] values)
        {
            if (!text) return;
            if (string.IsNullOrEmpty(template) || template.IndexOf('{') < 0) { text.text = values[0].ToString(); return; }
            try { text.text = string.Format(template, values); }
            catch (System.FormatException) { text.text = values[0].ToString(); }
        }

        void OnEnable()
        {
            if (controller == null) return;
            controller.LevelStarted += OnLevelStarted;
            controller.ArrowsChanged += OnArrowsChanged;
            controller.LivesChanged += OnLivesChanged;
            controller.WarningChanged += OnWarning;
            controller.Won += OnEnded;
            controller.Lost += OnEnded;

            if (hintButton) hintButton.onClick.AddListener(OnHint);
            if (restartButton) restartButton.onClick.AddListener(controller.Restart);
            if (skipButton) skipButton.onClick.AddListener(controller.NextLevel);

            Refresh();
        }

        void OnDisable()
        {
            if (controller == null) return;
            controller.LevelStarted -= OnLevelStarted;
            controller.ArrowsChanged -= OnArrowsChanged;
            controller.LivesChanged -= OnLivesChanged;
            controller.WarningChanged -= OnWarning;
            controller.Won -= OnEnded;
            controller.Lost -= OnEnded;

            if (hintButton) hintButton.onClick.RemoveListener(OnHint);
            if (restartButton) restartButton.onClick.RemoveListener(controller.Restart);
            if (skipButton) skipButton.onClick.RemoveListener(controller.NextLevel);
        }

        void Update()
        {
            UpdateTimer();
            if (controller != null && hintButton && hintCooldown > 0)
                hintButton.interactable = controller.State == ArrowGameController.GameState.Playing && Time.time >= _hintReadyAt;
        }

        /// <summary>Pulls the current state from the controller (used when the HUD is enabled mid-game).</summary>
        public void Refresh()
        {
            if (controller.board == null || controller.board.Grid == null) return;
            OnLevelStarted(controller.LevelNumber);
            OnArrowsChanged(controller.ArrowsLeft, controller.ArrowsAtStart);
            OnLivesChanged(controller.LivesLeft, controller.lives);
            OnWarning(controller.Warning);
            _shownSeconds = -1;
            UpdateTimer();
        }

        // Never hide this HUD's own object or a parent of it, or Update would stop running.
        void SetActiveSafe(GameObject go, bool on)
        {
            if (go == null || go.activeSelf == on || go == gameObject || transform.IsChildOf(go.transform)) return;
            go.SetActive(on);
        }

        void UpdateTimer()
        {
            if (controller == null) return;
            bool on = controller.useTimer;
            SetActiveSafe(timerRoot, on);
            if (!timerText) return;
            SetActiveSafe(timerText.gameObject, on);
            if (!on) return;
            int secs = Mathf.CeilToInt(controller.TimeLeft);
            if (secs == _shownSeconds) return;
            _shownSeconds = secs;
            Fill(timerText, _timerTemplate, $"{secs / 60}:{secs % 60:00}", secs);
        }

        void OnHint()
        {
            if (Time.time < _hintReadyAt) return;
            if (controller.Hint()) _hintReadyAt = Time.time + hintCooldown;
        }

        void OnLevelStarted(int level)
        {
            Fill(levelText, _levelTemplate, level);
            SetButtons(true);
        }

        void OnArrowsChanged(int left, int start)
        {
            Fill(arrowsText, _arrowsTemplate, left, start, start - left);
            if (progressFill) progressFill.fillAmount = start > 0 ? (start - left) / (float)start : 0f;
        }

        void OnLivesChanged(int left, int max)
        {
            Fill(livesText, _livesTemplate, left, max);
        }

        void OnWarning(string warning)
        {
            bool show = !string.IsNullOrEmpty(warning);
            if (warningText) { warningText.text = warning; warningText.gameObject.SetActive(show); }
            if (warningRoot) warningRoot.SetActive(show);
        }

        void OnEnded() => SetButtons(false);

        void SetButtons(bool playing)
        {
            if (hintButton) hintButton.interactable = playing;
            if (skipButton) skipButton.interactable = playing;
        }
    }
}
