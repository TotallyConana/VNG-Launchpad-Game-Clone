using UnityEngine;

namespace ArrowEscape
{
    /// <summary>
    /// Project-wide defaults. Lives at Assets/Resources/ArrowEscapeSettings.asset
    /// (Tools ▸ Arrow Escape ▸ Settings creates it). Without the asset, built-in defaults are used.
    /// Whether a specific level uses diagonals is decided by that level's own "Allow Diagonals" checkbox.
    /// </summary>
    [CreateAssetMenu(menuName = "Arrow Escape/Settings", fileName = ResourceName)]
    public class ArrowEscapeSettings : ScriptableObject
    {
        public const string ResourceName = "ArrowEscapeSettings";

        [Header("Diagonals (45-degree steps)")]
        [Tooltip("Initial value of 'Allow Diagonals' on newly created level assets.")]
        public bool newLevelsAllowDiagonals = false;

        [Tooltip("Whether randomly generated runtime levels use diagonals. (The editor Generate button follows each level's own checkbox.)")]
        public bool generatedLevelsAllowDiagonals = false;

        [Tooltip("When generating with diagonals: how strongly the walk prefers 45-degree turns / diagonal starts.")]
        [Range(0f, 1f)] public float generatedDiagonalChance = 0.35f;

        static ArrowEscapeSettings s_instance;
        static bool s_isFallback;

        public static ArrowEscapeSettings Instance
        {
            get
            {
                // keep looking for the real asset while only the in-memory fallback is cached (it may be created later)
                if (s_instance == null || s_isFallback)
                {
                    var loaded = Resources.Load<ArrowEscapeSettings>(ResourceName);
                    if (loaded != null) { s_instance = loaded; s_isFallback = false; }
                }
                if (s_instance == null)
                {
                    s_instance = CreateInstance<ArrowEscapeSettings>();
                    s_instance.hideFlags = HideFlags.DontSave;
                    s_isFallback = true;
                }
                return s_instance;
            }
        }
    }
}
