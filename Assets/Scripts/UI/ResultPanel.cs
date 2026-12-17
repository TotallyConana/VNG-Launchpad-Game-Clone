using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowEscape.UI
{
    /// <summary>
    /// End-of-level panel. Use one for "Cleared!" (Show On = Won) and one for "Out of lives" (Show On = Lost),
    /// or a single panel with Show On = Both and the texts filled in per result.
    /// Put this script on an always-active object (e.g. the Canvas) and point Panel Root at the child to show.
    /// The panel root starts hidden and fades in through an optional CanvasGroup.
    /// </summary>
    public class ResultPanel : MonoBehaviour
    {
        public enum ShowOn { Won, Lost, Both }

        public ArrowGameController controller;
        public ShowOn showOn = ShowOn.Both;

        [Tooltip("Object to show/hide. Must be a CHILD of this object (this script has to stay active to hear the result).")]
        public GameObject panelRoot;
        [Tooltip("Optional: fades the panel in.")]
        public CanvasGroup canvasGroup;
        public float fadeDuration = 0.25f;
        [Tooltip("Seconds to wait after the result before showing (lets the last arrow fly out).")]
        public float showDelay = 0.2f;

        [Header("Texts (optional)")]
        public TMP_Text titleText;
        public string wonTitle = "Cleared!";
        public string lostTitle = "Out of lives";
        public TMP_Text detailText;
        [Tooltip("{0} = level number, {1} = lives left, {2} = max lives")]
        public string wonDetail = "Level {0} complete";
        public string lostDetail = "Level {0}";

        [Header("Buttons (optional)")]
        [Tooltip("Won: next level. Lost: retry.")]
        public Button continueButton;
        public TMP_Text continueLabel;
        public string wonContinue = "Next level";
        public string lostContinue = "Try again";
        public Button restartButton;

        bool _lastWon;

        void Awake()
        {
            if (controller == null) controller = FindFirstObjectByType<ArrowGameController>();
            if (panelRoot == null) Debug.LogWarning("[ResultPanel] Assign Panel Root.", this);
            else if (panelRoot == gameObject || transform.IsChildOf(panelRoot.transform))
                Debug.LogError("[ResultPanel] Panel Root must be a child of the ResultPanel object, not the object itself or a parent: hiding it would disable this script.", this);
            Hide();
        }

        void OnEnable()
        {
            if (controller == null) return;
            controller.Won += OnWon;
            controller.Lost += OnLost;
            controller.LevelStarted += OnLevelStarted;
            if (continueButton) continueButton.onClick.AddListener(OnContinue);
            if (restartButton) restartButton.onClick.AddListener(controller.Restart);
        }

        void OnDisable()
        {
            if (controller == null) return;
            controller.Won -= OnWon;
            controller.Lost -= OnLost;
            controller.LevelStarted -= OnLevelStarted;
            if (continueButton) continueButton.onClick.RemoveListener(OnContinue);
            if (restartButton) restartButton.onClick.RemoveListener(controller.Restart);
        }

        void OnWon() { if (showOn != ShowOn.Lost) Show(true); }
        void OnLost() { if (showOn != ShowOn.Won) Show(false); }
        void OnLevelStarted(int _) => Hide();

        void OnContinue()
        {
            if (_lastWon) controller.NextLevel();
            else controller.Restart();
        }

        public void Show(bool won)
        {
            _lastWon = won;
            var args = new object[] { controller.LevelNumber, controller.LivesLeft, controller.lives };
            if (titleText) titleText.text = won ? wonTitle : lostTitle;
            if (detailText) detailText.text = string.Format(won ? wonDetail : lostDetail, args);
            if (continueLabel) continueLabel.text = won ? wonContinue : lostContinue;
            StopAllCoroutines();
            StartCoroutine(FadeIn());
        }

        public void Hide()
        {
            StopAllCoroutines();
            if (panelRoot) panelRoot.SetActive(false);
            if (canvasGroup) { canvasGroup.alpha = 0; canvasGroup.interactable = canvasGroup.blocksRaycasts = false; }
        }

        IEnumerator FadeIn()
        {
            if (showDelay > 0) yield return new WaitForSecondsRealtime(showDelay);
            if (panelRoot) panelRoot.SetActive(true);
            if (canvasGroup)
            {
                for (float t = 0; t < fadeDuration; t += Time.unscaledDeltaTime)
                {
                    canvasGroup.alpha = t / fadeDuration;
                    yield return null;
                }
                canvasGroup.alpha = 1;
                canvasGroup.interactable = canvasGroup.blocksRaycasts = true;
            }
        }
    }
}
