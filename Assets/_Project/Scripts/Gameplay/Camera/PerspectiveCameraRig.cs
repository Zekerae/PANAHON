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
        [SerializeField] private Vector3 localCameraOffset = new Vector3(0f, 14f, -18f);

        private GameStateMachine stateMachine;
        private Transform pivotTransform;
        private CardinalView activeView = CardinalView.North;
        private Coroutine activeRotationRoutine;

        public CardinalView ActiveView => activeView;
        public bool IsRotating => activeRotationRoutine != null;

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
                targetCamera.orthographic = false;
                targetCamera.fieldOfView = 42f;
                targetCamera.transform.localPosition = localCameraOffset;
                targetCamera.transform.LookAt(pivotTransform.position);
            }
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
