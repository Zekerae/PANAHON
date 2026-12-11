using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Panahon.V2.Core;
using Panahon.V2.Data;

namespace Panahon.V2.UI
{
    /// <summary>Captures one keyboard key and stores it in the shared player settings.</summary>
    public sealed class KeyboardRebindCapture : MonoBehaviour
    {
        private static readonly string[] BindingFields =
        {
            "MoveForwardKey", "MoveBackwardKey", "MoveLeftKey", "MoveRightKey",
            "RotateLeftKey", "RotateRightKey", "FocusKey", "RollKey", "StepKey",
            "RestKey", "EndTurnKey", "AbilityKey"
        };

        private string settingsField;
        private string originalLabel;
        private SaveSettingsService settings;
        private Text label;
        private bool listening;

        public void Initialize(string fieldName, SaveSettingsService saveSettings, Text buttonLabel)
        {
            settingsField = fieldName;
            settings = saveSettings;
            label = buttonLabel;
            originalLabel = label != null ? label.text : string.Empty;
            var button = GetComponent<Button>();
            if (button != null) button.onClick.AddListener(BeginCapture);
        }

        private void BeginCapture()
        {
            listening = true;
            if (label != null) label.text = "PRESS KEY";
        }

        private void Update()
        {
            if (!listening) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (label != null && label.text == "ALREADY USED" && keyboard.anyKey.wasReleasedThisFrame)
                label.text = "PRESS KEY";
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                listening = false;
                if (label != null) label.text = originalLabel;
                return;
            }

            foreach (var keyControl in keyboard.allKeys)
            {
                if (keyControl == null || keyControl.keyCode == Key.None || !keyControl.wasPressedThisFrame) continue;
                if (IsAlreadyBound(keyControl.keyCode))
                {
                    if (label != null) label.text = "ALREADY USED";
                    return;
                }

                FieldInfo field = typeof(PlayerSettingsData).GetField(settingsField);
                if (field != null && settings != null)
                {
                    field.SetValue(settings.Current, keyControl.keyCode.ToString());
                    settings.Save();
                    originalLabel = keyControl.keyCode.ToString();
                }
                listening = false;
                if (label != null) label.text = originalLabel;
                return;
            }
        }

        private bool IsAlreadyBound(Key key)
        {
            if (settings == null || settings.Current == null) return false;
            string candidate = key.ToString();
            foreach (string fieldName in BindingFields)
            {
                if (fieldName == settingsField) continue;
                FieldInfo field = typeof(PlayerSettingsData).GetField(fieldName);
                if (field != null && (field.GetValue(settings.Current) as string) == candidate) return true;
            }
            return false;
        }
    }
}
