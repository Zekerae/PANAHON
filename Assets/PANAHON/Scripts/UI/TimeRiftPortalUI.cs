using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Panahon.Data;
using Panahon.Board;

namespace Panahon.UI
{
    /// <summary>
    /// Time Rift Portal UI — displays 4 era quadrants as animated Time Rift portals.
    /// Clicking a portal triggers a zoom + white flash transition, then reveals the 
    /// full map for that specific timeline era.
    /// </summary>
    public class TimeRiftPortalUI : MonoBehaviour
    {
        [Header("Portal References")]
        [SerializeField] private GameObject portalContainer;
        [SerializeField] private List<RectTransform> portalFrames = new List<RectTransform>();
        [SerializeField] private List<Image> portalGlowRings = new List<Image>();
        [SerializeField] private List<Image> portalCoreImages = new List<Image>();
        [SerializeField] private List<Text> portalLabels = new List<Text>();
        [SerializeField] private List<Button> portalButtons = new List<Button>();

        [Header("Transition Overlay")]
        [SerializeField] private Image whiteFlashOverlay;
        [SerializeField] private CanvasGroup transitionCanvasGroup;
        [SerializeField] private Text eraRevealTitleText;

        [Header("Full Map View")]
        [SerializeField] private GameObject fullMapPanel;
        [SerializeField] private Text fullMapEraTitle;
        [SerializeField] private Text fullMapEraSubtitle;
        [SerializeField] private Button backToPortalsButton;

        [Header("Animation Settings")]
        [SerializeField] private float portalPulseSpeed = 1.5f;
        [SerializeField] private float portalRotationSpeed = 30f;
        [SerializeField] private float zoomDuration = 0.8f;
        [SerializeField] private float flashDuration = 0.3f;
        [SerializeField] private float flashHoldDuration = 0.15f;

        private EraType? currentlyViewedEra = null;
        private bool isTransitioning = false;
        private Coroutine pulseCoroutine;

        // Camera references for world-space zoom
        private Camera mainCamera;
        private Vector3 originalCameraPos;
        private float originalCameraSize;
        private Quaternion originalCameraRot;

        // Era quadrant world positions (matching board layout)
        private static readonly Dictionary<EraType, Vector3> eraWorldPositions = new Dictionary<EraType, Vector3>
        {
            { EraType.SpanishEra, new Vector3(8f, 22f, -6f) },
            { EraType.AmericanEra, new Vector3(8f, 22f, -22f) },
            { EraType.JapaneseEra, new Vector3(-8f, 22f, -22f) },
            { EraType.MythLegendEra, new Vector3(-8f, 22f, -6f) }
        };

        private static readonly Dictionary<EraType, float> eraZoomSizes = new Dictionary<EraType, float>
        {
            { EraType.SpanishEra, 7.5f },
            { EraType.AmericanEra, 7.5f },
            { EraType.JapaneseEra, 7.5f },
            { EraType.MythLegendEra, 7.5f }
        };

        public event Action<EraType> OnPortalEntered;
        public event Action OnReturnedToOverview;

        private void Start()
        {
            EnsureCameraReference();

            // Bind portal buttons
            for (int i = 0; i < portalButtons.Count && i < 4; i++)
            {
                int index = i;
                EraType era = (EraType)index;
                if (portalButtons[i] != null)
                {
                    portalButtons[i].onClick.AddListener(() => OnPortalClicked(era));
                }
            }

            // Bind back button
            if (backToPortalsButton != null)
            {
                backToPortalsButton.onClick.AddListener(ReturnToPortalOverview);
            }

            // Start pulse animation
            pulseCoroutine = StartCoroutine(AnimatePortals());

            // Initialize state
            if (fullMapPanel != null) fullMapPanel.SetActive(false);
            if (whiteFlashOverlay != null)
            {
                whiteFlashOverlay.color = new Color(1, 1, 1, 0);
                whiteFlashOverlay.raycastTarget = false;
            }
        }

        private void Update()
        {
            // Allow quick escape from full map view back to overview
            if (currentlyViewedEra.HasValue && !isTransitioning && Input.GetKeyDown(KeyCode.Escape))
            {
                ReturnToPortalOverview();
            }
        }

        private void EnsureCameraReference()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
                if (mainCamera != null)
                {
                    originalCameraPos = mainCamera.transform.position;
                    originalCameraSize = mainCamera.orthographicSize;
                    originalCameraRot = mainCamera.transform.rotation;
                }
            }
        }

        private void OnDestroy()
        {
            if (pulseCoroutine != null)
                StopCoroutine(pulseCoroutine);
        }

        /// <summary>
        /// Animate the portal glow rings with pulsing and rotation effects.
        /// </summary>
        private IEnumerator AnimatePortals()
        {
            float time = 0f;
            while (true)
            {
                time += Time.deltaTime;
                for (int i = 0; i < portalGlowRings.Count; i++)
                {
                    if (portalGlowRings[i] == null) continue;

                    // Pulsing glow alpha
                    float pulse = 0.5f + 0.5f * Mathf.Sin(time * portalPulseSpeed + i * 1.2f);
                    Color c = portalGlowRings[i].color;
                    c.a = 0.3f + pulse * 0.7f;
                    portalGlowRings[i].color = c;

                    // Rotation effect on the glow ring
                    portalGlowRings[i].transform.Rotate(0, 0, portalRotationSpeed * Time.deltaTime * (i % 2 == 0 ? 1 : -1));
                }

                // Portal core shimmer
                for (int i = 0; i < portalCoreImages.Count; i++)
                {
                    if (portalCoreImages[i] == null) continue;
                    float shimmer = 0.6f + 0.4f * Mathf.Sin(time * portalPulseSpeed * 1.3f + i * 0.8f);
                    Color core = portalCoreImages[i].color;
                    core.a = shimmer;
                    portalCoreImages[i].color = core;
                }

                yield return null;
            }
        }

        /// <summary>
        /// Called when a Time Rift portal is clicked.
        /// Triggers zoom + white flash transition.
        /// </summary>
        public void OnPortalClicked(EraType era)
        {
            if (isTransitioning) return;
            EnsureCameraReference();
            StartCoroutine(PortalTransitionRoutine(era));
        }

        private IEnumerator PortalTransitionRoutine(EraType era)
        {
            isTransitioning = true;
            if (Panahon.Core.CameraController.Instance != null)
                Panahon.Core.CameraController.Instance.IsExternalControlled = true;

            // Disable portal button interaction during transition
            foreach (var btn in portalButtons)
                if (btn != null) btn.interactable = false;

            // Get the portal index
            int portalIndex = (int)era;

            // Phase 1: Zoom into the portal (scale up the clicked portal frame)
            float elapsed = 0f;
            Vector3 originalScale = Vector3.one;
            RectTransform targetPortal = (portalIndex < portalFrames.Count) ? portalFrames[portalIndex] : null;

            // Simultaneously zoom camera toward the era quadrant
            Vector3 targetCamPos = eraWorldPositions.ContainsKey(era) ? eraWorldPositions[era] : originalCameraPos;
            float targetCamSize = eraZoomSizes.ContainsKey(era) ? eraZoomSizes[era] : originalCameraSize;

            // Show era reveal title
            if (eraRevealTitleText != null)
            {
                eraRevealTitleText.text = GetEraPortalTitle(era);
                eraRevealTitleText.gameObject.SetActive(true);
                Color tc = eraRevealTitleText.color;
                tc.a = 0f;
                eraRevealTitleText.color = tc;
            }

            while (elapsed < zoomDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = elapsed / zoomDuration;
                float eased = EaseInOutCubic(t);

                // Scale the portal frame up
                if (targetPortal != null)
                {
                    targetPortal.localScale = Vector3.Lerp(originalScale, originalScale * 2.5f, eased);
                }

                // Fade out other portals
                for (int i = 0; i < portalFrames.Count; i++)
                {
                    if (i == portalIndex) continue;
                    if (portalFrames[i] != null)
                    {
                        CanvasGroup cg = portalFrames[i].GetComponent<CanvasGroup>();
                        if (cg == null) cg = portalFrames[i].gameObject.AddComponent<CanvasGroup>();
                        cg.alpha = Mathf.Lerp(1f, 0f, eased);
                    }
                }

                // Camera zoom
                if (mainCamera != null)
                {
                    mainCamera.transform.position = Vector3.Lerp(originalCameraPos, targetCamPos, eased);
                    mainCamera.orthographicSize = Mathf.Lerp(originalCameraSize, targetCamSize, eased);
                }

                // Fade in era title
                if (eraRevealTitleText != null)
                {
                    Color tc = eraRevealTitleText.color;
                    tc.a = eased;
                    eraRevealTitleText.color = tc;
                }

                yield return null;
            }

            // Phase 2: White flash
            if (whiteFlashOverlay != null)
            {
                whiteFlashOverlay.raycastTarget = true;

                // Flash in
                elapsed = 0f;
                while (elapsed < flashDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = elapsed / flashDuration;
                    whiteFlashOverlay.color = new Color(1, 1, 1, EaseInQuad(t));
                    yield return null;
                }

                whiteFlashOverlay.color = Color.white;

                // Hold the flash
                yield return new WaitForSecondsRealtime(flashHoldDuration);

                // During the flash, set up the full map view
                currentlyViewedEra = era;
                if (portalContainer != null) portalContainer.SetActive(false);
                if (fullMapPanel != null)
                {
                    fullMapPanel.SetActive(true);
                    UpdateFullMapView(era);
                }
                if (eraRevealTitleText != null) eraRevealTitleText.gameObject.SetActive(false);

                // Notify BoardManager of era focus
                BoardManager.Instance?.FocusEra(era);

                // Flash out
                elapsed = 0f;
                while (elapsed < flashDuration * 1.5f)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = elapsed / (flashDuration * 1.5f);
                    whiteFlashOverlay.color = new Color(1, 1, 1, 1f - EaseOutQuad(t));
                    yield return null;
                }

                whiteFlashOverlay.color = new Color(1, 1, 1, 0);
                whiteFlashOverlay.raycastTarget = false;
            }

            OnPortalEntered?.Invoke(era);

            isTransitioning = false;
        }

        /// <summary>
        /// Return from full map view back to the 4-portal overview with a reverse flash.
        /// </summary>
        public void ReturnToPortalOverview()
        {
            if (isTransitioning) return;
            EnsureCameraReference();
            StartCoroutine(ReturnTransitionRoutine());
        }

        private IEnumerator ReturnTransitionRoutine()
        {
            isTransitioning = true;

            // Flash in
            if (whiteFlashOverlay != null)
            {
                whiteFlashOverlay.raycastTarget = true;
                float elapsed = 0f;
                while (elapsed < flashDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = elapsed / flashDuration;
                    whiteFlashOverlay.color = new Color(1, 1, 1, EaseInQuad(t));
                    yield return null;
                }
                whiteFlashOverlay.color = Color.white;
                yield return new WaitForSecondsRealtime(flashHoldDuration);
            }

            // Switch panels
            if (fullMapPanel != null) fullMapPanel.SetActive(false);
            if (portalContainer != null) portalContainer.SetActive(true);

            // Reset portal transforms
            for (int i = 0; i < portalFrames.Count; i++)
            {
                if (portalFrames[i] != null)
                {
                    portalFrames[i].localScale = Vector3.one;
                    CanvasGroup cg = portalFrames[i].GetComponent<CanvasGroup>();
                    if (cg != null) cg.alpha = 1f;
                }
            }

            // Reset camera
            if (mainCamera != null)
            {
                mainCamera.transform.position = originalCameraPos;
                mainCamera.orthographicSize = originalCameraSize;
                mainCamera.transform.rotation = originalCameraRot;
            }

            // Notify BoardManager that we've returned to overview
            BoardManager.Instance?.ResetToOverview();

            // Flash out
            if (whiteFlashOverlay != null)
            {
                float elapsed = 0f;
                while (elapsed < flashDuration * 1.5f)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = elapsed / (flashDuration * 1.5f);
                    whiteFlashOverlay.color = new Color(1, 1, 1, 1f - EaseOutQuad(t));
                    yield return null;
                }
                whiteFlashOverlay.color = new Color(1, 1, 1, 0);
                whiteFlashOverlay.raycastTarget = false;
            }

            // Re-enable buttons
            foreach (var btn in portalButtons)
                if (btn != null) btn.interactable = true;

            currentlyViewedEra = null;
            if (Panahon.Core.CameraController.Instance != null)
            {
                Panahon.Core.CameraController.Instance.IsExternalControlled = false;
                Panahon.Core.CameraController.Instance.ResetToOverview();
            }

            OnReturnedToOverview?.Invoke();

            isTransitioning = false;
        }

        private void UpdateFullMapView(EraType era)
        {
            Color c = era.GetEraColor();
            string colorHex = ColorUtility.ToHtmlStringRGB(c);
            if (fullMapEraTitle != null)
            {
                fullMapEraTitle.text = $"<b><color=#{colorHex}>{era.GetDisplayName().ToUpper()}</color></b> — FULL TIMELINE MAP";
            }

            if (fullMapEraSubtitle != null)
            {
                fullMapEraSubtitle.text = $"{GetEraThemeDescription(era)} • Active Sector View";
            }
        }

        // --- Helpers ---

        private static string GetEraPortalTitle(EraType era)
        {
            switch (era)
            {
                case EraType.SpanishEra: return "⊕ ENTERING TIME RIFT ⊕\nSpanish Era — 1521‑1898";
                case EraType.AmericanEra: return "⊕ ENTERING TIME RIFT ⊕\nAmerican Era — 1898‑1946";
                case EraType.JapaneseEra: return "⊕ ENTERING TIME RIFT ⊕\nJapanese Era — 1942‑1945";
                case EraType.MythLegendEra: return "⊕ ENTERING TIME RIFT ⊕\nMyth & Legend — Pre‑Colonial";
                default: return "⊕ TIME RIFT ⊕";
            }
        }

        private static string GetEraThemeDescription(EraType era)
        {
            switch (era)
            {
                case EraType.SpanishEra: return "Galleon Trade • Intramuros • Ecclesiastical Relics";
                case EraType.AmericanEra: return "Commonwealth • Telegraphs • Industrial Modernization";
                case EraType.JapaneseEra: return "Guerrilla Resistance • Wartime Intelligence";
                case EraType.MythLegendEra: return "Bathala • Bakunawa • Ancient Gold & Folklore";
                default: return "";
            }
        }

        private static float EaseInOutCubic(float t)
        {
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        }

        private static float EaseInQuad(float t) => t * t;
        private static float EaseOutQuad(float t) => 1f - (1f - t) * (1f - t);

        /// <summary>
        /// Get the currently viewed era, or null if in the portal overview.
        /// </summary>
        public EraType? CurrentEra => currentlyViewedEra;
        public bool IsInFullMapView => currentlyViewedEra.HasValue;
    }
}
