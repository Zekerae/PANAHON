using UnityEngine;
using UnityEngine.InputSystem;
using Panahon.V2.Gameplay.Camera;

namespace Panahon.V2.UI.Gameplay
{
    /// <summary>
    /// Unified Windows/Linux keyboard (Q/E) and Android 2-finger horizontal swipe input driver for 90-degree camera rotation.
    /// </summary>
    public class CrossPlatformCameraInput : MonoBehaviour
    {
        [SerializeField] private float twoFingerSwipeThresholdPixels = 90f;
        [SerializeField] private float swipeCooldownSeconds = 0.35f;

        private PerspectiveCameraRig cameraRig;
        private bool trackingTwoFingerSwipe;
        private Vector2 swipeStartMidpoint;
        private float lastSwipeTime = -10f;

        public void Bind(PerspectiveCameraRig rig)
        {
            cameraRig = rig;
        }

        private void Update()
        {
            if (cameraRig == null || cameraRig.IsRotating) return;

            HandleKeyboardInput();
            HandleTouchSwipeInput();
        }

        private void HandleKeyboardInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.qKey.wasPressedThisFrame)
            {
                cameraRig.RotateLeft();
            }
            else if (kb.eKey.wasPressedThisFrame)
            {
                cameraRig.RotateRight();
            }
        }

        private void HandleTouchSwipeInput()
        {
            var ts = Touchscreen.current;
            if (ts == null) return;

            int activeCount = 0;
            Vector2 midpoint = Vector2.zero;
            var touches = ts.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                if (touches[i].press.isPressed)
                {
                    midpoint += touches[i].position.ReadValue();
                    activeCount++;
                }
            }

            if (activeCount < 2)
            {
                trackingTwoFingerSwipe = false;
                return;
            }

            midpoint /= activeCount;
            if (!trackingTwoFingerSwipe)
            {
                trackingTwoFingerSwipe = true;
                swipeStartMidpoint = midpoint;
                return;
            }

            if (Time.unscaledTime - lastSwipeTime < swipeCooldownSeconds) return;

            float deltaX = midpoint.x - swipeStartMidpoint.x;
            if (Mathf.Abs(deltaX) >= twoFingerSwipeThresholdPixels)
            {
                lastSwipeTime = Time.unscaledTime;
                trackingTwoFingerSwipe = false;
                if (deltaX > 0f) cameraRig.RotateRight();
                else cameraRig.RotateLeft();
            }
        }
    }
}
