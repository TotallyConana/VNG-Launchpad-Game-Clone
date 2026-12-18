using UnityEngine;
using UnityEngine.UI;

namespace ArrowEscape.UI
{
    /// <summary>
    /// Debug buttons that end the level at once: Win shows the Victory panel, Lose the Failure panel and
    /// Time Out the Time Out panel, exactly as if it happened in play (same sounds and events).
    /// Assign any of the buttons; empty ones are ignored. With <see cref="editorAndDevBuildsOnly"/> the
    /// buttons hide themselves in release builds.
    /// </summary>
    public class DebugButtons : MonoBehaviour
    {
        public ArrowGameController controller;

        public Button winButton;
        public Button loseButton;
        [Tooltip("Optional. Loses as if the timer ran out.")]
        public Button timeOutButton;

        [Tooltip("Hide the buttons in release builds (they still show in the Editor and in Development Builds).")]
        public bool editorAndDevBuildsOnly = true;

        void Awake()
        {
            if (controller == null) controller = FindAnyObjectByType<ArrowGameController>();

            if (editorAndDevBuildsOnly && !Application.isEditor && !Debug.isDebugBuild)
            {
                Hide(winButton); Hide(loseButton); Hide(timeOutButton);
                return;
            }

            if (winButton) winButton.onClick.AddListener(Win);
            if (loseButton) loseButton.onClick.AddListener(Lose);
            if (timeOutButton) timeOutButton.onClick.AddListener(TimeOut);
        }

        public void Win() { if (controller) controller.ForceWin(); }
        public void Lose() { if (controller) controller.ForceLose(); }
        public void TimeOut() { if (controller) controller.ForceTimeOut(); }

        static void Hide(Button b) { if (b) b.gameObject.SetActive(false); }
    }
}
