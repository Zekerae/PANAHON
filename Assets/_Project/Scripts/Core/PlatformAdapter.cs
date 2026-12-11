using UnityEngine;
using Panahon.V2.Data;

namespace Panahon.V2.Core
{
    /// <summary>
    /// Centralizes Windows, Linux, and Android runtime configuration (orientation lock, frame cap, platform identity).
    /// </summary>
    public class PlatformAdapter
    {
        public bool IsMobilePlatform =>
            Application.platform == RuntimePlatform.Android ||
            Application.platform == RuntimePlatform.IPhonePlayer;

        public bool IsLinuxPlatform =>
            Application.platform == RuntimePlatform.LinuxPlayer ||
            Application.platform == RuntimePlatform.LinuxEditor;

        public bool IsWindowsPlatform =>
            Application.platform == RuntimePlatform.WindowsPlayer ||
            Application.platform == RuntimePlatform.WindowsEditor;

        public string CurrentPlatformTag
        {
            get
            {
                if (Application.platform == RuntimePlatform.Android) return "Android";
                if (IsLinuxPlatform) return "Linux";
                if (IsWindowsPlatform) return "Windows";
                return Application.platform.ToString();
            }
        }

        public void ConfigureRuntime(PlayerSettingsData settings = null)
        {
            if (settings != null && QualitySettings.names.Length > 0)
            {
                int qualityIndex = Mathf.Clamp(settings.QualityLevel, 0, QualitySettings.names.Length - 1);
                QualitySettings.SetQualityLevel(qualityIndex, true);
            }
            if (IsMobilePlatform)
            {
                Screen.autorotateToLandscapeLeft = true;
                Screen.autorotateToLandscapeRight = true;
                Screen.autorotateToPortrait = false;
                Screen.autorotateToPortraitUpsideDown = false;
                Screen.orientation = ScreenOrientation.AutoRotation;
                Application.targetFrameRate = 60;
            }
            else if (settings != null)
            {
                if (Screen.fullScreen != settings.Fullscreen)
                {
                    Screen.fullScreen = settings.Fullscreen;
                }
            }
        }
    }
}
