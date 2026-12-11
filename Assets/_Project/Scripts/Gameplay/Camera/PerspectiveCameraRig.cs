using System;
using System.Collections;
using UnityEngine;
using Panahon.V2.Core;
using Panahon.V2.Data;

namespace Panahon.V2.Gameplay.Camera
{
    /// <summary>
    /// Smooth discrete 90-degree 2.5D camera rig synchronized with GameStateMachine's CameraRotating lock.
    /// </summary>
    public class PerspectiveCameraRig : MonoBehaviour
    {
        [SerializeField] private float rotationDuration = 0.28f;
        [SerializeField] private Vector3 localCameraOffset = new Vector3(0f, 17f, -22f);
        [SerializeField] private float minimumZoomDistance = 14f;
        [SerializeField] private float maximumZoomDistance = 40f;
        [SerializeField] private float panSpeed = 18f;
        [SerializeField] private Vector2 panBounds = new Vector2(11f, 8f);
        [SerializeField, Range(0.25f, 4f)] private float zoomSensitivity = 1.5f;

        private GameStateMachine stateMachine;
        private Transform pivotTransform;
        private Transform targetCameraTransform;
        private CardinalView activeView = CardinalView.North;
        private Coroutine activeRotationRoutine;
        private float zoomDistance;

        public CardinalView ActiveView => activeView;
        public bool IsRotating => activeRotationRoutine != null;
        public float ZoomDistance => zoomDistance;
        public float ZoomSensitivity
        {
            get => zoomSensitivity;
            set => zoomSensitivity = Mathf.Clamp(value, 0.25f, 4f);
        }

        public event Action<CardinalView> OnRotationCompleted;

        public void Initialize(GameStateMachine sm, UnityEngine.Camera targetCamera, CardinalView initialView = CardinalView.North)
        {
            stateMachine = sm;
            pivotTransform = transform;
            activeView = initialView;
            pivotTransform.position = Vector3.zero;
            pivotTransform.rotation = Quaternion.Euler(0f, (int)activeView, 0f);

            if (targetCamera != null)
            {
                targetCamera.transform.SetParent(pivotTransform, false);
                targetCameraTransform = targetCamera.transform;
                targetCamera.orthographic = false;
                targetCamera.fieldOfView = 40f;
                zoomDistance = localCameraOffset.magnitude;
                targetCameraTransform.localPosition = localCameraOffset;
                targetCameraTransform.LookAt(pivotTransform.position);
            }
        }

        public void Pan(Vector2 direction, float deltaTime)
        {
            if (pivotTransform == null || direction.sqrMagnitude < 0.001f) return;
            Vector3 planarDirection = pivotTransform.right * direction.x + pivotTransform.forward * direction.y;
            planarDirection.y = 0f;
            if (planarDirection.sqrMagnitude < 0.001f) return;
            Vector3 next = pivotTransform.position + planarDirection.normalized * (panSpeed * zoomDistance / 28f * deltaTime);
            SetPanPosition(next);
        }

        public void PanByScreenDelta(Vector2 screenDelta)
        {
            if (pivotTransform == null || Screen.height <= 0) return;
            Vector3 right = targetCameraTransform != null ? targetCameraTransform.right : pivotTransform.right;
            Vector3 forward = targetCameraTransform != null ? targetCameraTransform.forward : pivotTransform.forward;
            right.y = 0f;
            forward.y = 0f;
            Vector3 movement = (-right * screenDelta.x - forward * screenDelta.y)
                               * (zoomDistance * 1.7f / Screen.height);
            SetPanPosition(pivotTransform.position + movement);
        }

        public void ZoomBy(float steps, bool applySensitivity = true)
        {
            if (targetCameraTransform == null || Mathf.Abs(steps) < 0.001f) return;
            float sensitivity = applySensitivity ? zoomSensitivity : 1f;
            zoomDistance = Mathf.Clamp(zoomDistance + steps * 2.6f * sensitivity, minimumZoomDistance, maximumZoomDistance);
            localCameraOffset = localCameraOffset.normalized * zoomDistance;
            targetCameraTransform.localPosition = localCameraOffset;
        }

        public void FocusOn(Vector3 worldPosition)
        {
            if (pivotTransform == null) return;
            SetPanPosition(new Vector3(worldPosition.x, pivotTransform.position.y, worldPosition.z));
        }

        public void CenterMap()
        {
            if (pivotTransform != null) pivotTransform.position = Vector3.zero;
        }

        private void SetPanPosition(Vector3 position)
        {
            position.x = Mathf.Clamp(position.x, -panBounds.x, panBounds.x);
            position.z = Mathf.Clamp(position.z, -panBounds.y, panBounds.y);
            position.y = 0f;
            pivotTransform.position = position;
        }

        public bool RotateLeft() => RequestRotate(-1);
        public bool RotateRight() => RequestRotate(1);

        private void OnDestroy()
        {
            if (stateMachine != null && stateMachine.CurrentState == GameState.CameraRotating)
                stateMachine.TryTransitionTo(GameState.Exploring, "Camera rig destroyed mid-rotation");
        }

        public void SetViewImmediate(CardinalView view)
        {
            if (activeRotationRoutine != null)
            {
                StopCoroutine(activeRotationRoutine);
                activeRotationRoutine = null;
            }
            activeView = view;
            if (pivotTransform != null)
            {
                pivotTransform.rotation = Quaternion.Euler(0f, (int)activeView, 0f);
            }
        }

        private bool RequestRotate(int deltaSteps)
        {
            if (activeRotationRoutine != null) return false;
            if (stateMachine != null && !stateMachine.TryTransitionTo(GameState.CameraRotating, $"Rotate {deltaSteps * 90} deg"))
            {
                return false;
            }

            CardinalView targetView = PerspectiveCameraMath.RotateView(activeView, deltaSteps);
            activeRotationRoutine = StartCoroutine(RotateRoutine(targetView));
            return true;
        }

        private IEnumerator RotateRoutine(CardinalView targetView)
        {
            Quaternion startRot = pivotTransform.rotation;
            Quaternion endRot = Quaternion.Euler(0f, (int)targetView, 0f);
            float elapsed = 0f;
            float duration = Mathf.Max(0.05f, rotationDuration);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                pivotTransform.rotation = Quaternion.Slerp(startRot, endRot, t);
                yield return null;
            }

            pivotTransform.rotation = endRot;
            activeView = targetView;
            activeRotationRoutine = null;

            OnRotationCompleted?.Invoke(activeView);
            if (stateMachine != null)
            {
                stateMachine.TryTransitionTo(GameState.Exploring, $"Camera aligned to {activeView}");
            }
        }
    }
}
