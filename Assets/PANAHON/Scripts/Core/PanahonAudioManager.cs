using System;
using UnityEngine;

namespace Panahon.Core
{
    /// <summary>
    /// Manages PANAHON background music (BgMusic.mp3) and synthesized UI sound effects.
    /// </summary>
    public class PanahonAudioManager : MonoBehaviour
    {
        public static PanahonAudioManager Instance { get; private set; }

        [Header("Audio Clips")]
        [SerializeField] private AudioClip bgMusicClip;

        [Header("Volume Settings")]
        [Range(0f, 1f)][SerializeField] private float defaultMusicScale = 0.35f;

        private AudioSource musicSource;
        private AudioSource sfxSource;

        private AudioClip clickClip;
        private AudioClip portalClip;
        private AudioClip chirpClip;

        private float masterVolume = 0.8f;
        private float musicVolume = 0.7f;
        private float sfxVolume = 0.9f;
        private bool isMuted;

        private const string PrefMaster = "Setting_MasterVol";
        private const string PrefMusic = "Setting_MusicVol";
        private const string PrefSfx = "Setting_SFXVol";
        private const string PrefMute = "Setting_Mute";

        public bool IsMuted => isMuted;
        public float MasterVolume => masterVolume;
        public float MusicVolume => musicVolume;
        public float SfxVolume => sfxVolume;

        public event Action<bool> OnMuteChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            SetupSources();
            GenerateSynthSfx();
            LoadPreferences();
        }

        private void Start()
        {
            StartBgMusic();
        }

        private void SetupSources()
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.loop = true;
            musicSource.playOnAwake = false;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
        }

        private void LoadPreferences()
        {
            masterVolume = PlayerPrefs.GetFloat(PrefMaster, 0.8f);
            musicVolume = PlayerPrefs.GetFloat(PrefMusic, 0.7f);
            sfxVolume = PlayerPrefs.GetFloat(PrefSfx, 0.9f);
            isMuted = PlayerPrefs.GetInt(PrefMute, 0) == 1;
            ApplyVolumes();
        }

        public void SetBgMusicClip(AudioClip clip)
        {
            bgMusicClip = clip;
            if (musicSource != null && clip != null && musicSource.clip != clip)
            {
                musicSource.clip = clip;
                StartBgMusic();
            }
        }

        public void StartBgMusic()
        {
            if (musicSource == null || bgMusicClip == null) return;
            if (musicSource.clip != bgMusicClip)
            {
                musicSource.clip = bgMusicClip;
            }

            if (!isMuted && !musicSource.isPlaying)
            {
                musicSource.Play();
            }
        }

        public void StopBgMusic()
        {
            if (musicSource != null && musicSource.isPlaying)
            {
                musicSource.Stop();
            }
        }

        public bool ToggleMute()
        {
            SetMute(!isMuted);
            return isMuted;
        }

        public void SetMute(bool muted)
        {
            isMuted = muted;
            PlayerPrefs.SetInt(PrefMute, muted ? 1 : 0);
            ApplyVolumes();

            if (muted)
            {
                if (musicSource != null && musicSource.isPlaying) musicSource.Pause();
            }
            else
            {
                if (musicSource != null && bgMusicClip != null)
                {
                    if (musicSource.clip != bgMusicClip) musicSource.clip = bgMusicClip;
                    musicSource.Play();
                }
            }

            OnMuteChanged?.Invoke(isMuted);
        }

        public void SetVolumes(float master, float music, float sfx)
        {
            masterVolume = Mathf.Clamp01(master);
            musicVolume = Mathf.Clamp01(music);
            sfxVolume = Mathf.Clamp01(sfx);
            ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            AudioListener.volume = isMuted ? 0f : masterVolume;
            if (musicSource != null)
            {
                musicSource.volume = isMuted ? 0f : (musicVolume * defaultMusicScale);
            }
            if (sfxSource != null)
            {
                sfxSource.volume = isMuted ? 0f : sfxVolume;
            }
        }

        public void PlayButtonClick()
        {
            if (isMuted || sfxSource == null || clickClip == null) return;
            sfxSource.PlayOneShot(clickClip, 0.35f * sfxVolume);
        }

        public void PlayPortalWhoosh()
        {
            if (isMuted || sfxSource == null || portalClip == null) return;
            sfxSource.PlayOneShot(portalClip, 0.45f * sfxVolume);
        }

        public void PlayNotificationChirp()
        {
            if (isMuted || sfxSource == null || chirpClip == null) return;
            sfxSource.PlayOneShot(chirpClip, 0.35f * sfxVolume);
        }

        private void GenerateSynthSfx()
        {
            const int sampleRate = 22050;

            // Button click (480Hz -> 720Hz sine chirp, 70ms)
            int clickSamples = (int)(sampleRate * 0.07f);
            float[] clickData = new float[clickSamples];
            float phase = 0f;
            for (int i = 0; i < clickSamples; i++)
            {
                float t = i / (float)clickSamples;
                float freq = Mathf.Lerp(480f, 720f, t);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float env = (1f - t) * (1f - t);
                clickData[i] = Mathf.Sin(phase) * env * 0.45f;
            }
            clickClip = AudioClip.Create("SFX_ButtonClick", clickSamples, 1, sampleRate, false);
            clickClip.SetData(clickData, 0);

            // Portal warp (150Hz -> 750Hz -> 400Hz sweep, 550ms)
            int portalSamples = (int)(sampleRate * 0.55f);
            float[] portalData = new float[portalSamples];
            phase = 0f;
            for (int i = 0; i < portalSamples; i++)
            {
                float t = i / (float)portalSamples;
                float freq = t < 0.5f
                    ? Mathf.Lerp(150f, 760f, t * 2f)
                    : Mathf.Lerp(760f, 380f, (t - 0.5f) * 2f);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float env = Mathf.Sin(t * Mathf.PI);
                portalData[i] = (Mathf.Sin(phase) * 0.6f + Mathf.Sin(phase * 1.5f) * 0.25f) * env * 0.4f;
            }
            portalClip = AudioClip.Create("SFX_Portal", portalSamples, 1, sampleRate, false);
            portalClip.SetData(portalData, 0);

            // Notification chirp (523Hz -> 659Hz -> 784Hz arpeggio, 240ms)
            int chirpSamples = (int)(sampleRate * 0.24f);
            float[] chirpData = new float[chirpSamples];
            phase = 0f;
            float[] notes = { 523.25f, 659.25f, 783.99f };
            for (int i = 0; i < chirpSamples; i++)
            {
                float t = i / (float)chirpSamples;
                int noteIdx = Mathf.Min(2, (int)(t * 3f));
                phase += 2f * Mathf.PI * notes[noteIdx] / sampleRate;
                float localT = (t * 3f) - noteIdx;
                float env = 1f - localT * 0.7f;
                chirpData[i] = Mathf.Sin(phase) * env * 0.35f;
            }
            chirpClip = AudioClip.Create("SFX_Chirp", chirpSamples, 1, sampleRate, false);
            chirpClip.SetData(chirpData, 0);
        }
    }
}
