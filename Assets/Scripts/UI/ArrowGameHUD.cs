using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowEscape.UI
{
    /// <summary>
    /// Top-bar HUD: level / arrows / lives text, warning text, and the Hint / Restart / Skip buttons.
    /// Every reference is optional, so wire only what your layout has. Text uses string.Format patterns.
    /// </summary>
    public class ArrowGameHUD : MonoBehaviour
    {
        public ArrowGameController controller;

        [Header("Texts (optional)")]
        public TMP_Text levelText;
        [Tooltip("{0} = level number")]
        public string levelFormat = "Level {0}";

        public TMP_Text arrowsText;
        [Tooltip("{0} = arrows left, {1} = arrows at start, {2} = arrows cleared")]
        public string arrowsFormat = "{0}";

        public TMP_Text livesText;
        [Tooltip("{0} = lives left, {1} = max lives")]
        public string livesFormat = "{0}/{1}";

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

        void Awake()
        {
            if (controller == null) controller = FindFirstObjectByType<ArrowGameController>();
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
        }

        void OnHint()
        {
            if (Time.time < _hintReadyAt) return;
            if (controller.Hint()) _hintReadyAt = Time.time + hintCooldown;
        }

        void OnLevelStarted(int level)
        {
            if (levelText) levelText.text = string.Format(levelFormat, level);
            SetButtons(true);
        }

        void OnArrowsChanged(int left, int start)
        {
            if (arrowsText) arrowsText.text = string.Format(arrowsFormat, left, start, start - left);
            if (progressFill) progressFill.fillAmount = start > 0 ? (start - left) / (float)start : 0f;
        }

        void OnLivesChanged(int left, int max)
        {
            if (livesText) livesText.text = string.Format(livesFormat, left, max);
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
