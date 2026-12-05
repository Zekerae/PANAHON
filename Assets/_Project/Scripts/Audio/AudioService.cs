using UnityEngine;
using Panahon.V2.Core;
using Panahon.V2.Data;

namespace Panahon.V2.Audio
{
    /// <summary>
    /// Persistent audio manager attached to DontDestroyOnLoad ServiceContainer.
    /// Reads AudioCatalogSO cues and persists volume/mute settings via SaveSettingsService.
    /// </summary>
    public class AudioService : MonoBehaviour
    {
        private AudioSource musicSource;
        private AudioSource sfxSource;
        private AudioCatalogSO catalog;
        private SaveSettingsService settingsService;

        public bool IsMuted => settingsService != null && settingsService.Current.Muted;

        public event System.Action<bool> OnMuteChanged;

        public void Initialize(AudioCatalogSO audioCatalog, SaveSettingsService settings)
        {
            catalog = audioCatalog;
            settingsService = settings;

            if (musicSource == null)
            {
                musicSource = gameObject.AddComponent<AudioSource>();
                musicSource.loop = true;
                musicSource.playOnAwake = false;
            }

            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.loop = false;
                sfxSource.playOnAwake = false;
            }

            if (settingsService != null)
            {
                settingsService.OnSettingsChanged -= ApplySettings;
                settingsService.OnSettingsChanged += ApplySettings;
                ApplySettings(settingsService.Current);
            }

            if (catalog != null && catalog.BgMusic != null && musicSource.clip != catalog.BgMusic)
            {
                musicSource.clip = catalog.BgMusic;
                if (!IsMuted && !musicSource.isPlaying)
                {
                    musicSource.Play();
                }
            }
        }

        private void OnDestroy()
        {
            if (settingsService != null)
            {
                settingsService.OnSettingsChanged -= ApplySettings;
            }
        }

        public void ApplySettings(PlayerSettingsData data)
        {
            if (data == null) return;
            float master = data.Muted ? 0f : Mathf.Clamp01(data.MasterVolume);
            if (musicSource != null)
            {
                musicSource.volume = master * Mathf.Clamp01(data.MusicVolume);
                musicSource.mute = data.Muted;
            }
            if (sfxSource != null)
            {
                sfxSource.volume = master * Mathf.Clamp01(data.SfxVolume);
                sfxSource.mute = data.Muted;
            }
            OnMuteChanged?.Invoke(data.Muted);
        }

        public void ToggleMute()
        {
            if (settingsService == null) return;
            settingsService.Current.Muted = !settingsService.Current.Muted;
            settingsService.Save();
        }

        public void PlayCue(string cueId)
        {
            if (IsMuted || sfxSource == null || catalog == null) return;
            if (catalog.TryGetCue(cueId, out var entry) && entry.Clip != null)
            {
                sfxSource.PlayOneShot(entry.Clip, Mathf.Clamp01(entry.DefaultVolume));
            }
        }

        public void PlayButtonClick() => PlayCue("btnClick");
    }
}
