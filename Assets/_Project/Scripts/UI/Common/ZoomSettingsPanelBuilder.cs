using System;
using UnityEngine;
using UnityEngine.UI;
using Panahon.V2.Core;
using Panahon.V2.Data;

namespace Panahon.V2.UI
{
    /// <summary>Builds the shared controls, audio, graphics, and camera settings screen.</summary>
    public static class ZoomSettingsPanelBuilder
    {
        public static GameObject Build(Transform parent, SaveSettingsService settings, Action onClose)
        {
            var overlay = DuelystUiPrimitives.CreateStretchPanel("SettingsOverlay", parent, new Color(0.015f, 0.025f, 0.035f, 0.88f));
            var panel = DuelystUiPrimitives.CreateRect("SettingsPanel", overlay.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(820, 920), Vector2.zero);
            DuelystUiPrimitives.AddFrame(panel, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldAccent);
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Title", panel.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(760, 48), new Vector2(0, -34)),
                "<b>EXPEDITION SETTINGS</b>", 20, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter);

            PlayerSettingsData data = settings != null ? settings.Current : new PlayerSettingsData();
            const float viewHeight = 760f;
            var viewportObject = DuelystUiPrimitives.CreateRect("SettingsViewport", panel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(770, viewHeight), new Vector2(0, -4));
            var viewportImage = viewportObject.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0.03f);
            viewportImage.raycastTarget = true;
            var mask = viewportObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            var scroll = viewportObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 35f;

            var contentObject = DuelystUiPrimitives.CreateRect("SettingsContent", viewportObject.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0, 1320), Vector2.zero);
            var content = contentObject.GetComponent<RectTransform>();
            content.pivot = new Vector2(0.5f, 1f);
            scroll.viewport = viewportObject.GetComponent<RectTransform>();
            scroll.content = content;

            AddSection(content, "AUDIO", 20);
            AddSliderRow(content, "MASTER VOLUME", 64, 0f, 1f, data.MasterVolume, value =>
            {
                data.MasterVolume = value;
                Save(settings);
            }, percent: true);
            AddSliderRow(content, "MUSIC VOLUME", 112, 0f, 1f, data.MusicVolume, value =>
            {
                data.MusicVolume = value;
                Save(settings);
            }, percent: true);
            AddSliderRow(content, "SOUND EFFECTS", 160, 0f, 1f, data.SfxVolume, value =>
            {
                data.SfxVolume = value;
                Save(settings);
            }, percent: true);
            AddToggleRow(content, "MUTE ALL SOUND", 208, data.Muted, value =>
            {
                data.Muted = value;
                Save(settings);
            });

            AddSection(content, "DISPLAY", 268);
            string[] qualities = QualitySettings.names.Length > 0 ? QualitySettings.names : new[] { "Low", "Medium", "High" };
            int selectedQuality = Mathf.Clamp(data.QualityLevel, 0, qualities.Length - 1);
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("QualityLabel", content,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(300, 34), new Vector2(-210, -312)),
                "GRAPHICS QUALITY", 12, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            var quality = DuelystUiPrimitives.CreateDropdown("GraphicsQuality", content, new Vector2(235, -312), 240, 36, qualities);
            var qualityRect = quality.GetComponent<RectTransform>();
            qualityRect.anchorMin = new Vector2(0.5f, 1f);
            qualityRect.anchorMax = new Vector2(0.5f, 1f);
            quality.value = selectedQuality;
            quality.RefreshShownValue();
            quality.onValueChanged.AddListener(index =>
            {
                data.QualityLevel = index;
                QualitySettings.SetQualityLevel(index, true);
                Save(settings);
            });
            AddToggleRow(content, "FULLSCREEN", 364, data.Fullscreen, value =>
            {
                data.Fullscreen = value;
                Screen.fullScreen = value;
                Save(settings);
            });

            AddSection(content, "CAMERA", 424);
            AddSliderRow(content, "ZOOM SENSITIVITY", 468, 0.25f, 4f,
                data.ZoomSensitivity > 0f ? data.ZoomSensitivity : 1.5f, value =>
                {
                    data.ZoomSensitivity = value;
                    Save(settings);
                }, multiplier: true);
            AddToggleRow(content, "INVERT MOUSE WHEEL ZOOM", 516, data.InvertZoomScroll, value =>
            {
                data.InvertZoomScroll = value;
                Save(settings);
            });

            AddSection(content, "KEYBINDS · CAMERA", 576);
            AddKeybindRow(content, "PAN UP", "MoveForwardKey", data.MoveForwardKey, settings, -622);
            AddKeybindRow(content, "PAN DOWN", "MoveBackwardKey", data.MoveBackwardKey, settings, -662);
            AddKeybindRow(content, "PAN LEFT", "MoveLeftKey", data.MoveLeftKey, settings, -702);
            AddKeybindRow(content, "PAN RIGHT", "MoveRightKey", data.MoveRightKey, settings, -742);
            AddKeybindRow(content, "ROTATE LEFT", "RotateLeftKey", data.RotateLeftKey, settings, -782);
            AddKeybindRow(content, "ROTATE RIGHT", "RotateRightKey", data.RotateRightKey, settings, -822);
            AddKeybindRow(content, "FOCUS OPERATIVE", "FocusKey", data.FocusKey, settings, -862);
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("AlternatePanKeys", content,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(560, 28), new Vector2(0, -902)),
                "Arrow keys also pan the map. Middle mouse drag and touch gestures remain available.",
                10, DuelystUiPrimitives.TextSecondary, TextAnchor.MiddleCenter);

            AddSection(content, "KEYBINDS · TURN ACTIONS", 946);
            AddKeybindRow(content, "ROLL DICE", "RollKey", data.RollKey, settings, -982);
            AddKeybindRow(content, "STEP", "StepKey", data.StepKey, settings, -1022);
            AddKeybindRow(content, "REST", "RestKey", data.RestKey, settings, -1062);
            AddKeybindRow(content, "END TURN", "EndTurnKey", data.EndTurnKey, settings, -1102);
            AddKeybindRow(content, "ROLE ABILITY", "AbilityKey", data.AbilityKey, settings, -1142);

            var done = DuelystUiPrimitives.CreateButton("CloseSettings", "DONE", panel.transform,
                new Vector2(0, -434), 180, 42, DuelystUiPrimitives.BtnDark,
                DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.GoldAccent, 12);
            done.onClick.AddListener(() =>
            {
                overlay.SetActive(false);
                onClose?.Invoke();
            });

            overlay.SetActive(false);
            return overlay;
        }

        private static void AddSection(Transform content, string title, float offset)
        {
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect(title.Replace(' ', '_'), content,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(700, 32), new Vector2(0, -offset)),
                $"<b>{title}</b>", 13, DuelystUiPrimitives.CyanAccent, TextAnchor.MiddleLeft);
        }

        private static void AddSliderRow(Transform parent, string label, float offset, float min, float max,
            float initial, Action<float> onChanged, bool percent = false, bool multiplier = false)
        {
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect(label.Replace(' ', '_') + "Label", parent,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(285, 30), new Vector2(-215, -offset)),
                label, 11, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            var valueText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect(label.Replace(' ', '_') + "Value", parent,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(90, 30), new Vector2(326, -offset)),
                string.Empty, 11, DuelystUiPrimitives.CyanAccent, TextAnchor.MiddleRight, FontStyle.Bold);

            var sliderRoot = DuelystUiPrimitives.CreateRect(label.Replace(' ', '_') + "Slider", parent,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(340, 28), new Vector2(100, -offset));
            var track = DuelystUiPrimitives.CreateStretchPanel("Track", sliderRoot.transform, new Color(0.12f, 0.17f, 0.16f, 1f));
            var trackRect = track.GetComponent<RectTransform>();
            trackRect.offsetMin = new Vector2(12, 10);
            trackRect.offsetMax = new Vector2(-12, -10);
            var fill = DuelystUiPrimitives.CreateStretchPanel("Fill", track.transform, DuelystUiPrimitives.CyanAccent);
            var handle = DuelystUiPrimitives.CreateRect("Handle", sliderRoot.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(20, 26), Vector2.zero);
            var handleImage = handle.AddComponent<Image>();
            handleImage.color = DuelystUiPrimitives.GoldAccent;
            var slider = sliderRoot.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.direction = Slider.Direction.LeftToRight;
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handleImage;
            slider.value = Mathf.Clamp(initial, min, max);

            string Format(float value) => percent ? $"{Mathf.RoundToInt(value * 100f)}%" : multiplier ? $"{value:0.00}x" : value.ToString("0.00");
            valueText.text = Format(slider.value);
            slider.onValueChanged.AddListener(value =>
            {
                valueText.text = Format(value);
                onChanged?.Invoke(value);
            });
        }

        private static void AddToggleRow(Transform parent, string label, float offset, bool initial, Action<bool> onChanged)
        {
            var toggleRoot = DuelystUiPrimitives.CreateRect(label.Replace(' ', '_') + "Toggle", parent,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(600, 34), new Vector2(0, -offset));
            var box = DuelystUiPrimitives.CreateRect("Box", toggleRoot.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22, 22), new Vector2(18, 0));
            var boxImage = box.AddComponent<Image>();
            boxImage.color = new Color(0.12f, 0.17f, 0.16f, 1f);
            var check = DuelystUiPrimitives.CreateStretchPanel("Check", box.transform, DuelystUiPrimitives.CyanAccent);
            var checkRect = check.GetComponent<RectTransform>();
            checkRect.offsetMin = new Vector2(4, 4);
            checkRect.offsetMax = new Vector2(-4, -4);
            var toggle = toggleRoot.AddComponent<Toggle>();
            toggle.targetGraphic = boxImage;
            toggle.graphic = check.GetComponent<Image>();
            toggle.isOn = initial;
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Label", toggleRoot.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(470, 32), new Vector2(56, 0)),
                label, 11, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleLeft);
            toggle.onValueChanged.AddListener(value => onChanged?.Invoke(value));
        }

        private static void AddKeybindRow(Transform parent, string label, string settingsField, string value,
            SaveSettingsService settings, float y)
        {
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect(label.Replace(' ', '_') + "Label", parent,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(350, 32), new Vector2(-155, y)),
                label, 11, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            var button = DuelystUiPrimitives.CreateButton(label.Replace(' ', '_') + "Key", value,
                parent, new Vector2(250, y), 150, 32, DuelystUiPrimitives.BtnDark,
                DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.GoldAccent, 11);
            var buttonRect = button.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 1f);
            buttonRect.anchorMax = new Vector2(0.5f, 1f);
            var capture = button.gameObject.AddComponent<KeyboardRebindCapture>();
            capture.Initialize(settingsField, settings, button.GetComponentInChildren<Text>());
        }

        private static void Save(SaveSettingsService settings)
        {
            settings?.Save();
        }
    }
}
