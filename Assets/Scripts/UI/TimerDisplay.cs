using TMPro;
using UnityEngine;

namespace ArrowEscape.UI
{
    /// <summary>
    /// Shows the controller's level timer as M:SS. Put it on a TextMeshPro object; it writes the whole text itself.
    /// The text is hidden while the controller's timer is off.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class TimerDisplay : MonoBehaviour
    {
        public ArrowGameController controller;

        TMP_Text _text;
        int _shown = -1;

        void Awake()
        {
            _text = GetComponent<TMP_Text>();
            if (controller == null) controller = FindAnyObjectByType<ArrowGameController>();
        }

        void OnEnable() => _shown = -1;

        void Update()
        {
            bool on = controller != null && controller.useTimer;
            // toggle the text component, not the GameObject, so this script keeps running
            if (_text.enabled != on) _text.enabled = on;
            if (!on) return;

            int secs = Mathf.CeilToInt(controller.TimeLeft);
            if (secs == _shown) return;
            _shown = secs;
            _text.text = $"{secs / 60}:{secs % 60:00}";
        }
    }
}
