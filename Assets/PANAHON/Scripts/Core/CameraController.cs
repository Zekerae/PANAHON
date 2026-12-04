using System;
using UnityEngine;
using UnityEngine.EventSystems;
using Panahon.UI;
using Panahon.Player;

namespace Panahon.Core
{
    /// <summary>
    /// Smooth 2.5D Tabletop Camera Controller.
    /// Provides WASD / Arrow key panning, Mouse Right-Click / Middle-Click dragging,
    /// Mouse Scroll-Wheel zooming, and Spacebar reset to center / F to focus active player.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraController : MonoBehaviour
    {
        public static CameraController Instance { get; private set; }

        [Header("Movement / Pan Settings")]
        [SerializeField] private float panSpeed = 18f;
        [SerializeField] private float fastPanMultiplier = 2f;
        [SerializeField] private float panSmoothTime = 0.12f;
        [SerializeField] private bool enableEdgePanning = false;
        [SerializeField] private float edgePanBorder = 15f;

        [Header("Mouse Drag Pan")]
        [SerializeField] private bool enableMouseDrag = true;
        [SerializeField] private float mouseDragSensitivity = 1.2f;

        [Header("Zoom Settings")]
        [SerializeField] private float zoomSpeed = 8f;
        [SerializeField] private float minZoom = 4.5f;
        [SerializeField] private float maxZoom = 20f;
        [SerializeField] private float zoomSmoothTime = 0.1f;

        [Header("Board Boundaries")]
        [SerializeField] private Vector2 xBounds = new Vector2(-22f, 22f);
        [SerializeField] private Vector2 zBounds = new Vector2(-36f, 16f);

        [Header("Overview Defaults")]
        [SerializeField] private Vector3 defaultPosition = new Vector3(0, 22f, -14f);
        [SerializeField] private float defaultZoom = 13.5f;

        private Camera cam;
        private Vector3 targetPosition;
        private Vector3 currentVelocity;
        private float targetZoom;
        private float zoomVelocity;
        private bool isMouseDragging = false;
        private Vector3 lastMousePosition;
        private bool isExternalControlled = false;

        public bool IsExternalControlled
        {
            get => isExternalControlled;
            set => isExternalControlled = value;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            cam = GetComponent<Camera>();
            if (cam == null) cam = Camera.main;

            targetPosition = transform.position;
            targetZoom = cam != null ? cam.orthographicSize : defaultZoom;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttachToMainCamera()
        {
            if (Camera.main != null && Camera.main.GetComponent<CameraController>() == null)
            {
                Camera.main.gameObject.AddComponent<CameraController>();
            }
        }

        private void Start()
        {
            defaultPosition = transform.position;
            if (cam != null)
            {
                defaultZoom = cam.orthographicSize;
            }
        }

        private void Update()
        {
            // If Time Rift portal transition or cutscene is controlling camera, yield control
            var riftUI = FindAnyObjectByType<TimeRiftPortalUI>();
            if (isExternalControlled) return;

            HandleKeyboardPan();
            HandleMouseDrag();
            HandleZoom();
            HandleShortcuts();

            ApplySmoothMovement();
        }

        private void HandleKeyboardPan()
        {
            float horizontal = Input.GetAxisRaw("Horizontal"); // A/D or Left/Right
            float vertical = Input.GetAxisRaw("Vertical");     // W/S or Up/Down

            // Optional screen-edge pan
            if (enableEdgePanning && !isMouseDragging)
            {
                if (Input.mousePosition.x >= Screen.width - edgePanBorder) horizontal = 1f;
                if (Input.mousePosition.x <= edgePanBorder) horizontal = -1f;
                if (Input.mousePosition.y >= Screen.height - edgePanBorder) vertical = 1f;
                if (Input.mousePosition.y <= edgePanBorder) vertical = -1f;
            }

            if (Mathf.Abs(horizontal) > 0.01f || Mathf.Abs(vertical) > 0.01f)
            {
                float speed = panSpeed * (Input.GetKey(KeyCode.LeftShift) ? fastPanMultiplier : 1f);
                Vector3 move = new Vector3(horizontal, 0, vertical).normalized;

                // Move along tabletop ground plane (X and Z)
                targetPosition.x += move.x * speed * Time.unscaledDeltaTime;
                targetPosition.z += move.z * speed * Time.unscaledDeltaTime;

                ClampTargetPosition();
            }
        }

        private void HandleMouseDrag()
        {
            if (!enableMouseDrag) return;

            // Start drag on Right Mouse Button (1) or Middle Mouse Button (2)
            if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                // Check if not clicking on UI
                if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
                {
                    isMouseDragging = true;
                    lastMousePosition = Input.mousePosition;
                }
            }

            if (Input.GetMouseButtonUp(1) || Input.GetMouseButtonUp(2))
            {
                isMouseDragging = false;
            }

            if (isMouseDragging)
            {
                Vector3 delta = Input.mousePosition - lastMousePosition;
                lastMousePosition = Input.mousePosition;

                // Convert screen delta to tabletop world delta based on current zoom
                float zoomFactor = (cam != null ? cam.orthographicSize : defaultZoom) / 10f;
                float factor = (mouseDragSensitivity * zoomFactor * 0.035f);

                targetPosition.x -= delta.x * factor;
                targetPosition.z -= delta.y * factor;

                ClampTargetPosition();
            }
        }

        private void HandleZoom()
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
            {
                // Ignore scroll if hovering over scrollable UI elements
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                {
                    return;
                }

                targetZoom -= scroll * zoomSpeed * 3f;
                targetZoom = Mathf.Clamp(targetZoom, minZoom, maxZoom);
            }

            // Keyboard zoom keys Q / E
            if (Input.GetKey(KeyCode.Q))
            {
                targetZoom += zoomSpeed * Time.unscaledDeltaTime;
                targetZoom = Mathf.Clamp(targetZoom, minZoom, maxZoom);
            }
            if (Input.GetKey(KeyCode.E))
            {
                targetZoom -= zoomSpeed * Time.unscaledDeltaTime;
                targetZoom = Mathf.Clamp(targetZoom, minZoom, maxZoom);
            }
        }

        private void HandleShortcuts()
        {
            // Spacebar: Reset to full board overview
            if (Input.GetKeyDown(KeyCode.Space))
            {
                ResetToOverview();
            }

            // F key: Focus on current active player
            if (Input.GetKeyDown(KeyCode.F))
            {
                FocusOnCurrentPlayer();
            }
        }

        public void ResetToOverview()
        {
            targetPosition = defaultPosition;
            targetZoom = defaultZoom;
        }

        public void FocusOnPosition(Vector3 worldPos, float? zoomSize = null)
        {
            // Keep the standard camera Y and tilt offset
            targetPosition = new Vector3(worldPos.x, defaultPosition.y, worldPos.z - 14f);
            if (zoomSize.HasValue)
            {
                targetZoom = zoomSize.Value;
            }
            ClampTargetPosition();
        }

        public void FocusOnCurrentPlayer()
        {
            var turnMgr = TurnManager.Instance;
            if (turnMgr != null && turnMgr.ActivePlayer != null)
            {
                Vector3 playerPos = turnMgr.ActivePlayer.transform.position;
                FocusOnPosition(playerPos, 7.5f);
            }
        }

        private void ClampTargetPosition()
        {
            targetPosition.x = Mathf.Clamp(targetPosition.x, xBounds.x, xBounds.y);
            targetPosition.z = Mathf.Clamp(targetPosition.z, zBounds.x, zBounds.y);
        }

        private void ApplySmoothMovement()
        {
            // Smooth position
            transform.position = Vector3.SmoothDamp(transform.position, targetPosition, ref currentVelocity, panSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

            // Smooth orthographic zoom
            if (cam != null && cam.orthographic)
            {
                cam.orthographicSize = Mathf.SmoothDamp(cam.orthographicSize, targetZoom, ref zoomVelocity, zoomSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            }
        }
    }
}
