using AudioSystem;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ArrowEscape.UI
{
    /// <summary>
    /// Main menu: Play loads the first level scene, Settings opens a panel with an SFX volume slider, Quit closes the app.
    ///
    /// SFX volume: assign an AudioMixer with an exposed parameter (default name "SFXVolume") on the group your
    /// SoundData entries use as their Mixer Group. With no mixer assigned, the slider sets the global AudioListener volume.
    /// The value is saved in PlayerPrefs and applied again when the menu loads.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        public const string VolumePrefKey = "ArrowEscape.SfxVolume";

        [Header("Buttons")]
        public Button playButton;
        public Button settingsButton;
        public Button quitButton;

        [Header("Play")]
        [Tooltip("Scene loaded by Play. It must be in Build Profiles > Scene List.")]
        public string firstLevelScene = "Level 1";

        [Header("Settings panel")]
        [Tooltip("Panel opened by Settings. Starts hidden.")]
        public GameObject settingsPanel;
        [Tooltip("Optional: closes the settings panel.")]
        public Button closeSettingsButton;
        public Slider sfxSlider;

        [Header("Volume")]
        [Tooltip("Optional. Leave empty to control the global AudioListener volume instead.")]
        public AudioMixer mixer;
        [Tooltip("Exposed mixer parameter for the SFX group's volume (in dB).")]
        public string sfxVolumeParameter = "SFXVolume";
        [Range(0f, 1f)] public float defaultVolume = 1f;

        [Header("Sound (optional)")]
        public SoundData buttonSound = new SoundData();

        void Awake()
        {
            if (settingsPanel) settingsPanel.SetActive(false);
        }

        void Start()
        {
            // AudioMixer.SetFloat is ignored in Awake, so apply the saved volume here.
            float v = PlayerPrefs.GetFloat(VolumePrefKey, defaultVolume);
            if (sfxSlider)
            {
                sfxSlider.minValue = 0f;
                sfxSlider.maxValue = 1f;
                sfxSlider.SetValueWithoutNotify(v);
            }
            ApplyVolume(v);
        }

        void OnEnable()
        {
            if (playButton) playButton.onClick.AddListener(Play);
            if (settingsButton) settingsButton.onClick.AddListener(OpenSettings);
            if (quitButton) quitButton.onClick.AddListener(Quit);
            if (closeSettingsButton) closeSettingsButton.onClick.AddListener(CloseSettings);
            if (sfxSlider) sfxSlider.onValueChanged.AddListener(SetSfxVolume);
        }

        void OnDisable()
        {
            if (playButton) playButton.onClick.RemoveListener(Play);
            if (settingsButton) settingsButton.onClick.RemoveListener(OpenSettings);
            if (quitButton) quitButton.onClick.RemoveListener(Quit);
            if (closeSettingsButton) closeSettingsButton.onClick.RemoveListener(CloseSettings);
            if (sfxSlider) sfxSlider.onValueChanged.RemoveListener(SetSfxVolume);
        }

        public void Play()
        {
            Click();
            SceneManager.LoadScene(firstLevelScene);
        }

        public void OpenSettings()
        {
            Click();
            if (settingsPanel) settingsPanel.SetActive(true);
        }

        public void CloseSettings()
        {
            Click();
            if (settingsPanel) settingsPanel.SetActive(false);
            PlayerPrefs.Save();
        }

        public void ToggleSettings()
        {
            if (settingsPanel && settingsPanel.activeSelf) CloseSettings();
            else OpenSettings();
        }

        public void Quit()
        {
            Click();
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Slider callback: 0 = silent, 1 = full volume. Saved to PlayerPrefs.</summary>
        public void SetSfxVolume(float value)
        {
            PlayerPrefs.SetFloat(VolumePrefKey, value);
            ApplyVolume(value);
        }

        void ApplyVolume(float value)
        {
            value = Mathf.Clamp01(value);
            if (mixer != null)
            {
                // linear 0..1 to decibels; -80 dB is silent
                float db = value <= 0.0001f ? -80f : Mathf.Log10(value) * 20f;
                if (!mixer.SetFloat(sfxVolumeParameter, db))
                    Debug.LogWarning($"[MainMenu] The mixer has no exposed parameter named '{sfxVolumeParameter}'.", this);
            }
            else AudioListener.volume = value;
        }

        void Click()
        {
            if (buttonSound == null || buttonSound.clip == null || SoundManager.Instance == null) return;
            SoundManager.Instance.CreateSound().WithSoundData(buttonSound).Play();
        }
    }
}
