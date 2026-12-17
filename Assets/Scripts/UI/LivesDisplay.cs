using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowEscape.UI
{
    /// <summary>
    /// Shows lives as icons (e.g. hearts). Put one Image per life in <see cref="icons"/>; a spent life
    /// swaps to <see cref="emptySprite"/> (or is hidden / tinted when no sprite is given) and gets a small punch.
    /// </summary>
    public class LivesDisplay : MonoBehaviour
    {
        public ArrowGameController controller;

        [Tooltip("One icon per life, left to right. Extra icons beyond the controller's lives are hidden.")]
        public Image[] icons;
        public Sprite fullSprite;
        [Tooltip("Sprite for a lost life. Leave empty to tint (or hide) the icon instead.")]
        public Sprite emptySprite;
        public Color fullColor = Color.white;
        public Color emptyColor = new Color(1, 1, 1, 0.25f);
        [Tooltip("Hide lost lives instead of showing them empty.")]
        public bool hideLostLives = false;

        [Header("Feedback")]
        public float punchScale = 1.4f;
        public float punchDuration = 0.25f;

        int _shown = -1;

        void Awake()
        {
            if (controller == null) controller = FindFirstObjectByType<ArrowGameController>();
        }

        void OnEnable()
        {
            if (controller == null) return;
            controller.LivesChanged += Show;
            _shown = -1;
            if (controller.board != null && controller.board.Grid != null) Show(controller.LivesLeft, controller.lives);
        }

        void OnDisable()
        {
            if (controller != null) controller.LivesChanged -= Show;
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
                icon.gameObject.SetActive(exists && (full || !hideLostLives));
                if (!exists) continue;

                if (full && fullSprite) icon.sprite = fullSprite;
                if (!full && emptySprite) icon.sprite = emptySprite;
                icon.color = full || emptySprite ? fullColor : emptyColor;

                // punch the life that was just lost
                if (_shown >= 0 && i == left && left < _shown && isActiveAndEnabled)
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
