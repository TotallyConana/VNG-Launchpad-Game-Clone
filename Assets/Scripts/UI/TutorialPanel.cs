using System.Collections;
using AudioSystem;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ArrowEscape.UI
{
    /// <summary>
    /// A tutorial panel that is shown when the scene starts and closes when the player clicks the left mouse button
    /// (or taps the screen). While it's open the game is paused behind it: the timer and arrow spawner stop
    /// (<see cref="pauseTime"/>) and taps and the reverse key are ignored, so the closing click never hits an arrow.
    /// Put this on any always-active object (e.g. your Canvas) and point <see cref="panel"/> at the panel's root.
    /// </summary>
    public class TutorialPanel : MonoBehaviour
    {
        public ArrowGameController controller;

        [Tooltip("The panel's root object. It's shown on start and hidden when closed.")]
        public GameObject panel;
        [Tooltip("Optional. Fades the panel in and out.")]
        public CanvasGroup canvasGroup;
        [Min(0f)] public float fadeDuration = 0.2f;

        [Header("Behaviour")]
        public bool showOnStart = true;
        [Tooltip("Seconds the panel stays up before a click can close it, so an early click doesn't skip it by accident.")]
        [Min(0f)] public float minShowTime = 0.3f;
        [Tooltip("Freeze game time while the panel is open (stops the timer and the arrow spawner).")]
        public bool pauseTime = true;
        [Tooltip("Only show the panel the first time this scene is played (remembered between sessions).")]
        public bool showOnlyOnce = false;

        [Header("Sound")]
        [Tooltip("Played when the panel closes. Leave the clip empty for silence.")]
        public SoundData closeSound = new SoundData();

        [Header("Events")]
        public UnityEvent onShown;
        public UnityEvent onClosed;

        public bool IsOpen { get; private set; }

        float _openedAt;
        float _timeScaleBefore = 1f;

        string PrefsKey => "ArrowEscape.TutorialSeen." + gameObject.scene.name;

        void Awake()
        {
            if (controller == null) controller = FindAnyObjectByType<ArrowGameController>();
            if (panel != null && !IsOpen) panel.SetActive(false);
        }

        void Start()
        {
            if (!showOnStart) return;
            if (showOnlyOnce && PlayerPrefs.GetInt(PrefsKey, 0) == 1) return;
            Show();
        }

        /// <summary>Opens the panel and pauses the game behind it.</summary>
        public void Show()
        {
            if (IsOpen) return;
            IsOpen = true;
            _openedAt = Time.unscaledTime;
            if (panel != null) panel.SetActive(true);
            if (controller != null) controller.InputLocked = true;
            if (pauseTime) { _timeScaleBefore = Time.timeScale; Time.timeScale = 0f; }
            StopAllCoroutines();
            if (canvasGroup != null) StartCoroutine(Fade(0f, 1f, null));
            onShown?.Invoke();
        }

        /// <summary>Closes the panel and resumes the game.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (showOnlyOnce) { PlayerPrefs.SetInt(PrefsKey, 1); PlayerPrefs.Save(); }
            if (pauseTime) Time.timeScale = _timeScaleBefore;
            PlaySound();

            StopAllCoroutines();
            if (canvasGroup != null && fadeDuration > 0f) StartCoroutine(Fade(canvasGroup.alpha, 0f, HidePanel));
            else HidePanel();
            // unlock next frame, so the click that closed the panel isn't also read as a tap on an arrow
            StartCoroutine(UnlockNextFrame());
            onClosed?.Invoke();
        }

        void Update()
        {
            if (!IsOpen || Time.unscaledTime - _openedAt < minShowTime) return;
            if (ClickedThisFrame()) Close();
        }

        void OnDisable()
        {
            // never leave the game frozen or locked if this object goes away while open
            if (!IsOpen) return;
            IsOpen = false;
            if (pauseTime) Time.timeScale = _timeScaleBefore;
            if (controller != null) controller.InputLocked = false;
        }

        void HidePanel() { if (panel != null) panel.SetActive(false); }

        IEnumerator UnlockNextFrame()
        {
            yield return null;
            if (controller != null && !IsOpen) controller.InputLocked = false;
        }

        IEnumerator Fade(float from, float to, System.Action done)
        {
            canvasGroup.alpha = from;
            for (float t = 0; t < fadeDuration; t += Time.unscaledDeltaTime)
            {
                canvasGroup.alpha = Mathf.Lerp(from, to, t / fadeDuration);
                yield return null;
            }
            canvasGroup.alpha = to;
            done?.Invoke();
        }

        static bool ClickedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
            return false;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        void PlaySound()
        {
            if (closeSound == null || closeSound.clip == null || SoundManager.Instance == null) return;
            var pos = Camera.main != null ? Camera.main.transform.position : transform.position;
            SoundManager.Instance.CreateSound().WithSoundData(closeSound).WithPosition(pos).Play();
        }
    }
}
