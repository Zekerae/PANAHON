using UnityEngine;
using UnityEngine.UI;
using Panahon.Core;
using Panahon.Networking;

namespace Panahon.UI.MainMenu
{
    public class SettingsManager : MonoBehaviour
    {
        [Header("Audio Controls")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private Toggle muteToggle;
        [SerializeField] private Text masterValueText;
        [SerializeField] private Text musicValueText;
        [SerializeField] private Text sfxValueText;

        [Header("Graphics Controls")]
        [SerializeField] private Dropdown resolutionDropdown;
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private Dropdown qualityDropdown;

        [Header("Photon Fusion Server Controls")]
        [SerializeField] private InputField photonAppIdInput;
        [SerializeField] private Dropdown photonRegionDropdown;
        [SerializeField] private Button testPhotonButton;
        [SerializeField] private Text photonStatusText;

        [Header("Navigation")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button resetDefaultsButton;

        private const string PREF_MASTER_VOL = "Setting_MasterVol";
        private const string PREF_MUSIC_VOL = "Setting_MusicVol";
        private const string PREF_SFX_VOL = "Setting_SFXVol";
        private const string PREF_MUTE = "Setting_Mute";
        private const string PREF_FULLSCREEN = "Setting_Fullscreen";
        private const string PREF_QUALITY = "Setting_Quality";

        private bool isLoading;

        private void Start()
        {
            PopulateQualityOptions();
            LoadSettings();
            BindListeners();
        }

        private void PopulateQualityOptions()
        {
            if (qualityDropdown != null && qualityDropdown.options.Count == 0 && QualitySettings.names.Length > 0)
            {
                qualityDropdown.ClearOptions();
                qualityDropdown.AddOptions(new System.Collections.Generic.List<string>(QualitySettings.names));
            }
        }

        private void BindListeners()
        {
            if (masterVolumeSlider != null) masterVolumeSlider.onValueChanged.AddListener(SetMasterVolume);
            if (musicVolumeSlider != null) musicVolumeSlider.onValueChanged.AddListener(SetMusicVolume);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.AddListener(SetSFXVolume);
            if (muteToggle != null) muteToggle.onValueChanged.AddListener(SetMute);

            if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(SetFullscreen);
            if (qualityDropdown != null) qualityDropdown.onValueChanged.AddListener(SetQualityLevel);

            if (testPhotonButton != null) testPhotonButton.onClick.AddListener(TestPhotonConnection);
            if (photonAppIdInput != null) photonAppIdInput.onEndEdit.AddListener(OnAppIdChanged);
            if (photonRegionDropdown != null) photonRegionDropdown.onValueChanged.AddListener(OnRegionChanged);

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(() =>
                {
                    PanahonAudioManager.Instance?.PlayButtonClick();
                    PlayerPrefs.Save();
                    gameObject.SetActive(false);
                });
            }

            if (resetDefaultsButton != null)
            {
                resetDefaultsButton.onClick.AddListener(() =>
                {
                    PanahonAudioManager.Instance?.PlayButtonClick();
                    ResetToDefaults();
                });
            }
        }

        public void LoadSettings()
        {
            isLoading = true;
            float master = PlayerPrefs.GetFloat(PREF_MASTER_VOL, 0.8f);
            float music = PlayerPrefs.GetFloat(PREF_MUSIC_VOL, 0.7f);
            float sfx = PlayerPrefs.GetFloat(PREF_SFX_VOL, 0.9f);
            bool isMuted = PlayerPrefs.GetInt(PREF_MUTE, 0) == 1;

            if (masterVolumeSlider != null) masterVolumeSlider.value = master;
            if (musicVolumeSlider != null) musicVolumeSlider.value = music;
            if (sfxVolumeSlider != null) sfxVolumeSlider.value = sfx;
            if (muteToggle != null) muteToggle.isOn = isMuted;

            UpdateVolumeLabels(master, music, sfx);
            SyncAudioManager(master, music, sfx, isMuted);

            bool fs = PlayerPrefs.GetInt(PREF_FULLSCREEN, Screen.fullScreen ? 1 : 0) == 1;
            if (fullscreenToggle != null) fullscreenToggle.isOn = fs;

            int quality = Mathf.Clamp(PlayerPrefs.GetInt(PREF_QUALITY, QualitySettings.GetQualityLevel()), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            if (qualityDropdown != null) qualityDropdown.value = quality;

            if (NetworkManager.Instance != null && NetworkManager.Instance.Config != null)
            {
                var cfg = NetworkManager.Instance.Config;
                if (photonAppIdInput != null) photonAppIdInput.text = cfg.FusionAppId;
                if (photonStatusText != null)
                {
                    photonStatusText.text = cfg.HasValidAppId
                        ? $"<color=#2ECC71>Configured ({cfg.Region.ToUpper()}): {cfg.FusionAppId.Substring(0, Mathf.Min(8, cfg.FusionAppId.Length))}...</color>"
                        : "<color=#F39C12>App ID Not Set (Local / Relay Fallback)</color>";
                }
            }
            isLoading = false;
        }

        public void SetMasterVolume(float val)
        {
            if (isLoading) return;
            PlayerPrefs.SetFloat(PREF_MASTER_VOL, val);
            float music = musicVolumeSlider != null ? musicVolumeSlider.value : 0.7f;
            float sfx = sfxVolumeSlider != null ? sfxVolumeSlider.value : 0.9f;
            bool muted = muteToggle != null && muteToggle.isOn;
            UpdateVolumeLabels(val, music, sfx);
            SyncAudioManager(val, music, sfx, muted);
        }

        public void SetMusicVolume(float val)
        {
            if (isLoading) return;
            PlayerPrefs.SetFloat(PREF_MUSIC_VOL, val);
            float master = masterVolumeSlider != null ? masterVolumeSlider.value : 0.8f;
            float sfx = sfxVolumeSlider != null ? sfxVolumeSlider.value : 0.9f;
            bool muted = muteToggle != null && muteToggle.isOn;
            UpdateVolumeLabels(master, val, sfx);
            SyncAudioManager(master, val, sfx, muted);
        }

        public void SetSFXVolume(float val)
        {
            if (isLoading) return;
            PlayerPrefs.SetFloat(PREF_SFX_VOL, val);
            float master = masterVolumeSlider != null ? masterVolumeSlider.value : 0.8f;
            float music = musicVolumeSlider != null ? musicVolumeSlider.value : 0.7f;
            bool muted = muteToggle != null && muteToggle.isOn;
            UpdateVolumeLabels(master, music, val);
            SyncAudioManager(master, music, val, muted);
        }

        public void SetMute(bool isMuted)
        {
            if (isLoading) return;
            PlayerPrefs.SetInt(PREF_MUTE, isMuted ? 1 : 0);
            if (PanahonAudioManager.Instance != null)
            {
                PanahonAudioManager.Instance.SetMute(isMuted);
            }
            else
            {
                AudioListener.volume = isMuted ? 0f : (masterVolumeSlider != null ? masterVolumeSlider.value : 0.8f);
            }
        }

        private void UpdateVolumeLabels(float master, float music, float sfx)
        {
            if (masterValueText != null) masterValueText.text = $"{Mathf.RoundToInt(master * 100f)}%";
            if (musicValueText != null) musicValueText.text = $"{Mathf.RoundToInt(music * 100f)}%";
            if (sfxValueText != null) sfxValueText.text = $"{Mathf.RoundToInt(sfx * 100f)}%";
        }

        private static void SyncAudioManager(float master, float music, float sfx, bool muted)
        {
            if (PanahonAudioManager.Instance != null)
            {
                PanahonAudioManager.Instance.SetVolumes(master, music, sfx);
                if (PanahonAudioManager.Instance.IsMuted != muted)
                {
                    PanahonAudioManager.Instance.SetMute(muted);
                }
            }
            else
            {
                AudioListener.volume = muted ? 0f : master;
            }
        }

        public void SetFullscreen(bool fs)
        {
            if (isLoading) return;
            Screen.fullScreen = fs;
            PlayerPrefs.SetInt(PREF_FULLSCREEN, fs ? 1 : 0);
        }

        public void SetQualityLevel(int index)
        {
            if (isLoading) return;
            QualitySettings.SetQualityLevel(index);
            PlayerPrefs.SetInt(PREF_QUALITY, index);
        }

        private void OnAppIdChanged(string newAppId)
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.UpdateAppId(newAppId.Trim());
                if (photonStatusText != null)
                {
                    photonStatusText.text = string.IsNullOrWhiteSpace(newAppId)
                        ? "<color=#F39C12>App ID Cleared</color>"
                        : $"<color=#2ECC71>App ID Saved: {newAppId.Substring(0, Mathf.Min(8, newAppId.Length))}...</color>";
                }
            }
        }

        private void OnRegionChanged(int regionIndex)
        {
            string[] regions = { "asia", "us", "eu", "jp", "kr" };
            if (regionIndex >= 0 && regionIndex < regions.Length && NetworkManager.Instance != null)
            {
                NetworkManager.Instance.UpdateRegion(regions[regionIndex]);
            }
        }

        public void TestPhotonConnection()
        {
            PanahonAudioManager.Instance?.PlayButtonClick();
            if (photonStatusText != null)
            {
                photonStatusText.text = "<color=#8be9fd>Pinging Photon Cloud...</color>";
            }
            NetworkManager.Instance?.ConnectToPhotonCloud();
        }

        public void ResetToDefaults()
        {
            PlayerPrefs.DeleteKey(PREF_MASTER_VOL);
            PlayerPrefs.DeleteKey(PREF_MUSIC_VOL);
            PlayerPrefs.DeleteKey(PREF_SFX_VOL);
            PlayerPrefs.DeleteKey(PREF_MUTE);
            PlayerPrefs.DeleteKey(PREF_FULLSCREEN);
            PlayerPrefs.DeleteKey(PREF_QUALITY);
            LoadSettings();
        }
    }
}
