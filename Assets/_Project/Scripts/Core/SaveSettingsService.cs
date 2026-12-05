using System;
using System.IO;
using UnityEngine;
using Panahon.V2.Data;

namespace Panahon.V2.Core
{
    /// <summary>
    /// Cross-platform settings persistence using Application.persistentDataPath (Windows, Linux, Android).
    /// </summary>
    public class SaveSettingsService
    {
        private const string SettingsFileName = "panahon_settings.json";
        private readonly string settingsPath;

        public PlayerSettingsData Current { get; private set; }

        public event Action<PlayerSettingsData> OnSettingsChanged;

        public SaveSettingsService(string overridePath = null)
        {
            settingsPath = string.IsNullOrEmpty(overridePath)
                ? Path.Combine(Application.persistentDataPath, SettingsFileName)
                : overridePath;
            Current = Load();
        }

        public PlayerSettingsData Load()
        {
            try
            {
                if (File.Exists(settingsPath))
                {
                    string json = File.ReadAllText(settingsPath);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        var loaded = JsonUtility.FromJson<PlayerSettingsData>(json);
                        if (loaded != null)
                        {
                            Current = loaded;
                            return Current;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSettingsService] Failed to read settings ({ex.Message}); using defaults.");
            }

            Current = new PlayerSettingsData();
            return Current;
        }

        public void Save(PlayerSettingsData updated = null)
        {
            if (updated != null) Current = updated;
            try
            {
                string dir = Path.GetDirectoryName(settingsPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(settingsPath, JsonUtility.ToJson(Current, true));
                OnSettingsChanged?.Invoke(Current);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveSettingsService] Failed to write settings: {ex.Message}");
            }
        }

        public void ResetToDefaults()
        {
            Save(new PlayerSettingsData());
        }
    }
}
