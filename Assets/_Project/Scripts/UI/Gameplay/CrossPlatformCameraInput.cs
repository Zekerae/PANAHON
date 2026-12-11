using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using System;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Camera;

namespace Panahon.V2.UI.Gameplay
{
    /// <summary>
    /// RTS camera controls for keyboard, mouse, and touch: pan, rotate, focus, and zoom.
    /// </summary>
    public class CrossPlatformCameraInput : MonoBehaviour
    {
        [SerializeField] private float twoFingerZoomScale = 120f;
        [SerializeField] private float edgePanPixels = 18f;

        private PerspectiveCameraRig cameraRig;
        private SaveSettingsService settingsService;
        private bool invertZoomScroll = true;
        private Key panUpKey = Key.W;
        private Key panDownKey = Key.S;
        private Key panLeftKey = Key.A;
        private Key panRightKey = Key.D;
        private Key rotateLeftKey = Key.Q;
        private Key rotateRightKey = Key.E;
        private Key focusKey = Key.F;
        private bool draggingMap;
        private Vector2 lastMousePosition;
        private bool trackingTwoFingerGesture;
        private bool inputBlocked;
        private Vector2 lastTouchMidpoint;
        private float lastTouchDistance;

        public event Action FocusRequested;

        public void SetInputBlocked(bool blocked)
        {
            inputBlocked = blocked;
            draggingMap = false;
            trackingTwoFingerGesture = false;
        }

        public void Bind(PerspectiveCameraRig rig, SaveSettingsService settings)
        {
            cameraRig = rig;
            if (settingsService != null) settingsService.OnSettingsChanged -= ApplyZoomSettings;
            settingsService = settings;
            if (settingsService != null)
            {
                ApplyZoomSettings(settingsService.Current);
                settingsService.OnSettingsChanged += ApplyZoomSettings;
            }
        }

        private void OnDestroy()
        {
            if (settingsService != null) settingsService.OnSettingsChanged -= ApplyZoomSettings;
        }

        private void ApplyZoomSettings(PlayerSettingsData settings)
        {
            if (settings == null) return;
            invertZoomScroll = settings.InvertZoomScroll;
            if (cameraRig != null) cameraRig.ZoomSensitivity = settings.ZoomSensitivity;
            panUpKey = ParseKey(settings.MoveForwardKey, Key.W);
            panDownKey = ParseKey(settings.MoveBackwardKey, Key.S);
            panLeftKey = ParseKey(settings.MoveLeftKey, Key.A);
            panRightKey = ParseKey(settings.MoveRightKey, Key.D);
            rotateLeftKey = ParseKey(settings.RotateLeftKey, Key.Q);
            rotateRightKey = ParseKey(settings.RotateRightKey, Key.E);
            focusKey = ParseKey(settings.FocusKey, Key.F);
        }

        private static Key ParseKey(string value, Key fallback)
        {
            return Enum.TryParse(value, true, out Key parsed) && parsed != Key.None ? parsed : fallback;
        }

        private void Update()
        {
            if (cameraRig == null || cameraRig.IsRotating || inputBlocked) return;

            HandleKeyboardInput();
            HandleMouseInput();
            HandleEdgePan();
            HandleTouchPanAndZoom();
        }

        private void HandleKeyboardInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            Vector2 pan = Vector2.zero;
            if (kb[panUpKey].isPressed || kb.upArrowKey.isPressed) pan.y += 1f;
            if (kb[panDownKey].isPressed || kb.downArrowKey.isPressed) pan.y -= 1f;
            if (kb[panRightKey].isPressed || kb.rightArrowKey.isPressed) pan.x += 1f;
            if (kb[panLeftKey].isPressed || kb.leftArrowKey.isPressed) pan.x -= 1f;
            cameraRig.Pan(pan, Time.unscaledDeltaTime);

            if (kb[rotateLeftKey].wasPressedThisFrame)
            {
                cameraRig.RotateLeft();
            }
            else if (kb[rotateRightKey].wasPressedThisFrame)
            {
                cameraRig.RotateRight();
            }

            if (kb[focusKey].wasPressedThisFrame) FocusRequested?.Invoke();
        }

        private void HandleMouseInput()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            if (mouse.middleButton.wasPressedThisFrame)
            {
                draggingMap = EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject();
                lastMousePosition = mouse.position.ReadValue();
            }

            if (mouse.middleButton.isPressed && draggingMap)
            {
                Vector2 current = mouse.position.ReadValue();
                cameraRig.PanByScreenDelta(current - lastMousePosition);
                lastMousePosition = current;
            }

            if (mouse.middleButton.wasReleasedThisFrame) draggingMap = false;
            float scroll = mouse.scroll.ReadValue().y;
            if ((EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
                && Mathf.Abs(scroll) > 0.01f)
            {
                // Unity reports scroll as either notch units or 120-unit mouse ticks depending on platform.
                float steps = Mathf.Abs(scroll) >= 20f ? scroll / 120f : scroll;
                cameraRig.ZoomBy(invertZoomScroll ? -steps : steps);
            }
        }

        private void HandleEdgePan()
        {
            var mouse = Mouse.current;
            if (mouse == null || mouse.middleButton.isPressed
                || EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            Vector2 position = mouse.position.ReadValue();
            Vector2 direction = Vector2.zero;
            if (position.x <= edgePanPixels) direction.x -= 1f;
            else if (position.x >= Screen.width - edgePanPixels) direction.x += 1f;
            if (position.y <= edgePanPixels) direction.y -= 1f;
            else if (position.y >= Screen.height - edgePanPixels) direction.y += 1f;
            cameraRig.Pan(direction, Time.unscaledDeltaTime);
        }

        private void HandleTouchPanAndZoom()
        {
            var ts = Touchscreen.current;
            if (ts == null) return;

            int activeCount = 0;
            Vector2 midpoint = Vector2.zero;
            Vector2 first = Vector2.zero;
            Vector2 second = Vector2.zero;
            var touches = ts.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                if (touches[i].press.isPressed)
                {
                    Vector2 position = touches[i].position.ReadValue();
                    if (activeCount == 0) first = position;
                    else if (activeCount == 1) second = position;
                    midpoint += position;
                    activeCount++;
                }
            }

            if (activeCount < 2)
            {
                trackingTwoFingerGesture = false;
                return;
            }

            midpoint /= activeCount;
            float distance = Vector2.Distance(first, second);
            if (!trackingTwoFingerGesture)
            {
                trackingTwoFingerGesture = true;
                lastTouchMidpoint = midpoint;
                lastTouchDistance = distance;
                return;
            }

            cameraRig.PanByScreenDelta(midpoint - lastTouchMidpoint);
            cameraRig.ZoomBy((lastTouchDistance - distance) / twoFingerZoomScale);
            lastTouchMidpoint = midpoint;
            lastTouchDistance = distance;
        }
    }
}
