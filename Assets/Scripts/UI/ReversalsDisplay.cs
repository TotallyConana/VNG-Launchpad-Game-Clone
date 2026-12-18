using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowEscape.UI
{
    /// <summary>
    /// Shows the reversals left as icons, like <see cref="LivesDisplay"/> does for lives. Put one Image per reversal
    /// in <see cref="icons"/>. Unused reversals show <see cref="fullSprite"/>; each one used swaps to
    /// <see cref="emptySprite"/> (or is tinted / hidden when no empty sprite is given) and gets a small punch.
    /// The number of icons shown follows GridBoard > Max Reversals; extra icons are hidden.
    /// </summary>
    public class ReversalsDisplay : MonoBehaviour
    {
        public ArrowGameController controller;

        [Tooltip("One icon per reversal, left to right. Icons beyond the board's Max Reversals are hidden.")]
        public Image[] icons;
        [Tooltip("Sprite for a reversal still available.")]
        public Sprite fullSprite;
        [Tooltip("Sprite for a used reversal. Leave empty to tint (or hide) the icon instead.")]
        public Sprite emptySprite;
        public Color fullColor = Color.white;
        [Tooltip("Tint for a used reversal when no Empty Sprite is set.")]
        public Color emptyColor = new Color(1, 1, 1, 0.25f);
        [Tooltip("Hide used reversals instead of showing them empty.")]
        public bool hideUsed = false;

        [Header("Feedback")]
        public float punchScale = 1.4f;
        public float punchDuration = 0.25f;

        int _shown = -1;

        void Awake()
        {
            if (controller == null) controller = FindAnyObjectByType<ArrowGameController>();
        }

        void OnEnable()
        {
            if (controller == null) return;
            controller.ReversalsChanged += Show;
            _shown = -1;
            if (controller.board != null && controller.board.Grid != null) Show(controller.ReversalsLeft, controller.MaxReversals);
        }

        void OnDisable()
        {
            if (controller != null) controller.ReversalsChanged -= Show;
        }

        public void Show(int left, int max)
        {
            if (icons == null) return;
            for (int i = 0; i < icons.Length; i++)
            {
                var icon = icons[i];
                if (icon == null) continue;
                bool exists = i < max;
                bool full = i < left;
                icon.gameObject.SetActive(exists && (full || !hideUsed));
                if (!exists) continue;

                if (full && fullSprite) icon.sprite = fullSprite;
                if (!full && emptySprite) icon.sprite = emptySprite;
                icon.color = full || emptySprite ? fullColor : emptyColor;

                // punch the reversal that was just used
                if (_shown >= 0 && i == left && left < _shown && icon.gameObject.activeInHierarchy && isActiveAndEnabled)
                    StartCoroutine(Punch(icon.rectTransform));
            }
            _shown = left;
        }

        IEnumerator Punch(RectTransform t)
        {
            for (float e = 0; e < punchDuration; e += Time.unscaledDeltaTime)
            {
                float k = e / punchDuration;
                t.localScale = Vector3.one * Mathf.Lerp(punchScale, 1f, k * k);
                yield return null;
            }
            t.localScale = Vector3.one;
        }
    }
}
