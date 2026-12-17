using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ArrowEscape.UI
{
    /// <summary>
    /// End-of-level screens: a Victory panel (Continue / Retry / Quit), a Failure panel (Skip / Retry / Quit) for running
    /// out of lives, and a Time Out panel (Skip / Retry / Quit) for running out of time. With no Time Out root assigned,
    /// a time-out shows the Failure panel instead.
    /// Put this script on an always-active object (e.g. the Canvas) and point each panel's Root at a CHILD object.
    /// Both panels start hidden; the matching one fades in (through its optional CanvasGroup) when the level ends,
    /// and both hide again when a level starts. The texts on the panels are yours: this script never changes them.
    /// </summary>
    public class ResultPanel : MonoBehaviour
    {
        [Serializable]
        public class Panel
        {
            [Tooltip("Object to show/hide. Must be a CHILD of the ResultPanel object.")]
            public GameObject root;
            [Tooltip("Optional: fades the panel in and blocks clicks until it is fully shown.")]
            public CanvasGroup canvasGroup;
        }

        public ArrowGameController controller;

        [Tooltip("Seconds to wait after the result before showing (lets the last arrow fly out).")]
        public float showDelay = 0.2f;
        public float fadeDuration = 0.25f;

        [Header("Victory")]
        public Panel victory = new Panel();
        [Tooltip("Goes to the next level.")]
        public Button continueButton;
        [Tooltip("Replays the level just cleared.")]
        public Button victoryRetryButton;
        public Button victoryQuitButton;

        [Header("Failure")]
        public Panel failure = new Panel();
        [Tooltip("Skips to the next level.")]
        public Button skipButton;
        [Tooltip("Replays the level.")]
        public Button failureRetryButton;
        public Button failureQuitButton;

        [Header("Time Out (timer reached 0)")]
        [Tooltip("Leave Root empty to show the Failure panel on a time-out.")]
        public Panel timeOut = new Panel();
        [Tooltip("Skips to the next level.")]
        public Button timeOutSkipButton;
        [Tooltip("Replays the level.")]
        public Button timeOutRetryButton;
        public Button timeOutQuitButton;

        [Header("Quit")]
        [Tooltip("Scene to load on Quit (e.g. your main menu). Leave empty to use On Quit, or to close the app when On Quit has no listeners.")]
        public string quitSceneName = "";
        public UnityEvent onQuit;

        void Awake()
        {
            if (controller == null) controller = FindAnyObjectByType<ArrowGameController>();
            Validate(victory, "Victory");
            Validate(failure, "Failure");
            if (timeOut.root != null) Validate(timeOut, "Time Out");
            HideAll();
        }

        void Validate(Panel p, string label)
        {
            if (p.root == null) Debug.LogWarning($"[ResultPanel] Assign the {label} panel root.", this);
            else if (p.root == gameObject || transform.IsChildOf(p.root.transform))
                Debug.LogError($"[ResultPanel] The {label} root must be a child of the ResultPanel object, not the object itself or a parent: hiding it would disable this script.", this);
        }

        void OnEnable()
        {
            if (controller == null) return;
            controller.Won += OnWon;
            controller.Lost += OnLost;
            controller.LevelStarted += OnLevelStarted;
            Bind(continueButton, controller.NextLevel);
            Bind(skipButton, controller.NextLevel);
            Bind(victoryRetryButton, controller.Restart);
            Bind(failureRetryButton, controller.Restart);
            Bind(victoryQuitButton, Quit);
            Bind(failureQuitButton, Quit);
            Bind(timeOutSkipButton, controller.NextLevel);
            Bind(timeOutRetryButton, controller.Restart);
            Bind(timeOutQuitButton, Quit);
        }

        void OnDisable()
        {
            if (controller == null) return;
            controller.Won -= OnWon;
            controller.Lost -= OnLost;
            controller.LevelStarted -= OnLevelStarted;
            Unbind(continueButton, controller.NextLevel);
            Unbind(skipButton, controller.NextLevel);
            Unbind(victoryRetryButton, controller.Restart);
            Unbind(failureRetryButton, controller.Restart);
            Unbind(victoryQuitButton, Quit);
            Unbind(failureQuitButton, Quit);
            Unbind(timeOutSkipButton, controller.NextLevel);
            Unbind(timeOutRetryButton, controller.Restart);
            Unbind(timeOutQuitButton, Quit);
        }

        static void Bind(Button b, UnityAction a) { if (b) b.onClick.AddListener(a); }
        static void Unbind(Button b, UnityAction a) { if (b) b.onClick.RemoveListener(a); }

        void OnWon() => Show(victory);
        void OnLost() => Show(controller.TimedOut && timeOut.root != null ? timeOut : failure);
        void OnLevelStarted(int _) => HideAll();

        public void ShowVictory() => Show(victory);
        public void ShowFailure() => Show(failure);
        public void ShowTimeOut() => Show(timeOut.root != null ? timeOut : failure);

        public void HideAll()
        {
            StopAllCoroutines();
            SetVisible(victory, false);
            SetVisible(failure, false);
            SetVisible(timeOut, false);
        }

        /// <summary>Quit button: plays the button sound, raises On Quit, then loads Quit Scene Name or closes the app.</summary>
        public void Quit()
        {
            if (controller != null) controller.PlayButtonSound();
            onQuit?.Invoke();
            if (!string.IsNullOrEmpty(quitSceneName)) { SceneManager.LoadScene(quitSceneName); return; }
            if (onQuit != null && onQuit.GetPersistentEventCount() > 0) return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Show(Panel p)
        {
            HideAll();
            StartCoroutine(FadeIn(p));
        }

        static void SetVisible(Panel p, bool visible)
        {
            if (p.root) p.root.SetActive(visible);
            if (p.canvasGroup)
            {
                p.canvasGroup.alpha = visible ? 1 : 0;
                p.canvasGroup.interactable = p.canvasGroup.blocksRaycasts = visible;
            }
        }

        IEnumerator FadeIn(Panel p)
        {
            if (showDelay > 0) yield return new WaitForSecondsRealtime(showDelay);
            if (p.root) p.root.SetActive(true);
            if (p.canvasGroup)
            {
                for (float t = 0; t < fadeDuration; t += Time.unscaledDeltaTime)
                {
                    p.canvasGroup.alpha = t / fadeDuration;
                    yield return null;
                }
                SetVisible(p, true);
            }
        }
    }
}
