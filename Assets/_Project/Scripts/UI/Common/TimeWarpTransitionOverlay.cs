using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Panahon.V2.Audio;
using Panahon.V2.Core;
using Panahon.V2.Data;

namespace Panahon.V2.UI
{
    /// <summary>
    /// Persistent DontDestroyOnLoad full-screen Chrono-Warp transition effect played when
    /// an operative warps through a Time Gate to another historical Era scene.
    /// Features spinning concentric vortex rings, radial warp streaks, camera FOV tunnel kick,
    /// era-tinted chronal flash, and an animated timeline year-roll counter.
    /// </summary>
    public class TimeWarpTransitionOverlay : MonoBehaviour
    {
        private Canvas overlayCanvas;
        private CanvasGroup rootGroup;
        private Image backdropImage;
        private Image flashImage;
        private RectTransform outerRingRect;
        private Image outerRingImage;
        private RectTransform innerRingRect;
        private Image innerRingImage;
        private RectTransform streakContainer;
        private Text headlineText;
        private Text yearRollText;
        private Text subtitleText;

        private bool isPlaying;
        private Sprite cachedRingSprite;
        private Sprite cachedGlowSprite;

        public bool IsPlaying => isPlaying;

        private void Awake()
        {
            BuildOverlayHierarchy();
            SetVisible(false);
        }

        public void PlayTimeGateWarp(
            EraDefinitionSO fromEra,
            EraDefinitionSO toEra,
            SceneLoader sceneLoader,
            AudioService audioService,
            Action triggerSceneLoad)
        {
            if (isPlaying)
            {
                triggerSceneLoad?.Invoke();
                return;
            }
            StartCoroutine(WarpRoutine(fromEra, toEra, sceneLoader, audioService, triggerSceneLoad));
        }

        private IEnumerator WarpRoutine(
            EraDefinitionSO fromEra,
            EraDefinitionSO toEra,
            SceneLoader sceneLoader,
            AudioService audioService,
            Action triggerSceneLoad)
        {
            isPlaying = true;
            SetVisible(true);
            audioService?.PlayCue("portal");

            Color fromColor = fromEra != null ? fromEra.PrimaryAccentColor : DuelystUiPrimitives.CyanAccent;
            Color toColor = toEra != null ? toEra.PrimaryAccentColor : DuelystUiPrimitives.GoldAccent;
            int fromYear = GetRepresentativeYear(fromEra != null ? fromEra.EraId : EraId.Spanish);
            int toYear = GetRepresentativeYear(toEra != null ? toEra.EraId : EraId.American);
            string destTitle = toEra != null ? toEra.DisplayName.ToUpperInvariant() : "TARGET TIMELINE";
            string destSpan = toEra != null ? toEra.YearSpan : "";

            headlineText.text = "C H R O N O   W A R P   E N G A G E D";
            subtitleText.text = $"DEST: {destTitle}  ({destSpan})";

            Camera startCam = Camera.main;
            float baseFov = startCam != null ? startCam.fieldOfView : 42f;

            // Stage 1: Vortex Spin-Up, Camera Tunnel Kick & Year Roll (0.48s)
            float t = 0f;
            const float chargeDuration = 0.48f;
            while (t < chargeDuration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / chargeDuration);
                float eased = Mathf.SmoothStep(0f, 1f, u);

                rootGroup.alpha = eased;
                Color blend = Color.Lerp(fromColor, toColor, eased);
                backdropImage.color = new Color(blend.r * 0.14f, blend.g * 0.14f, blend.b * 0.18f, 0.92f * eased);
                outerRingImage.color = new Color(blend.r, blend.g, blend.b, 0.85f);
                innerRingImage.color = Color.Lerp(DuelystUiPrimitives.CyanAccent, DuelystUiPrimitives.GoldAccent, eased);
                flashImage.color = new Color(blend.r, blend.g, blend.b, Mathf.Pow(u, 3f) * 0.85f);

                outerRingRect.Rotate(0f, 0f, -240f * Time.unscaledDeltaTime);
                innerRingRect.Rotate(0f, 0f, 380f * Time.unscaledDeltaTime);
                streakContainer.Rotate(0f, 0f, 160f * Time.unscaledDeltaTime);

                float ringScale = Mathf.Lerp(1.65f, 0.85f, eased);
                outerRingRect.localScale = Vector3.one * ringScale;
                innerRingRect.localScale = Vector3.one * (ringScale * 0.72f);
                streakContainer.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.35f, eased);

                int displayYear = Mathf.RoundToInt(Mathf.Lerp(fromYear, toYear, eased));
                yearRollText.text = FormatTimelineYear(displayYear, toEra != null ? toEra.EraId : EraId.Spanish, u >= 0.92f);

                if (startCam != null && !startCam.orthographic)
                {
                    startCam.fieldOfView = Mathf.Lerp(baseFov, 68f, eased);
                }
                yield return null;
            }

            // Stage 2: Peak Chronal Flash & Scene Handoff
            flashImage.color = new Color(1f, 0.96f, 0.86f, 0.96f);
            rootGroup.alpha = 1f;
            yearRollText.text = FormatTimelineYear(toYear, toEra != null ? toEra.EraId : EraId.Spanish, true);
            headlineText.text = $"ARRIVING:  {destTitle}";

            triggerSceneLoad?.Invoke();

            // Stage 3: Hold vortex briefly while destination Era scene finishes loading
            float hold = 0f;
            while ((sceneLoader != null && sceneLoader.IsLoading) || hold < 0.18f)
            {
                hold += Time.unscaledDeltaTime;
                outerRingRect.Rotate(0f, 0f, -320f * Time.unscaledDeltaTime);
                innerRingRect.Rotate(0f, 0f, 440f * Time.unscaledDeltaTime);
                streakContainer.Rotate(0f, 0f, 220f * Time.unscaledDeltaTime);
                yield return null;
            }

            // Stage 4: Materialization Shockwave & Fade Out (0.45s)
            Camera destCam = Camera.main;
            float destBaseFov = destCam != null ? destCam.fieldOfView : 42f;
            if (destCam != null && !destCam.orthographic)
            {
                destCam.fieldOfView = 58f;
            }

            t = 0f;
            const float exitDuration = 0.45f;
            while (t < exitDuration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / exitDuration);
                float eased = Mathf.SmoothStep(0f, 1f, u);

                rootGroup.alpha = 1f - eased;
                flashImage.color = new Color(1f, 0.96f, 0.86f, Mathf.Max(0f, (1f - u * 2.2f) * 0.9f));
                outerRingRect.Rotate(0f, 0f, -180f * Time.unscaledDeltaTime);
                innerRingRect.Rotate(0f, 0f, 260f * Time.unscaledDeltaTime);
                outerRingRect.localScale = Vector3.one * Mathf.Lerp(0.95f, 2.1f, eased);
                innerRingRect.localScale = Vector3.one * Mathf.Lerp(0.75f, 1.8f, eased);

                if (destCam != null && !destCam.orthographic)
                {
                    destCam.fieldOfView = Mathf.Lerp(58f, destBaseFov, eased);
                }
                yield return null;
            }

            if (destCam != null && !destCam.orthographic)
            {
                destCam.fieldOfView = destBaseFov;
            }

            SetVisible(false);
            isPlaying = false;
        }

        private void SetVisible(bool visible)
        {
            if (overlayCanvas != null) overlayCanvas.gameObject.SetActive(visible);
        }

        private void BuildOverlayHierarchy()
        {
            var canvasObj = new GameObject("TimeWarpOverlayCanvas");
            canvasObj.transform.SetParent(transform, false);
            overlayCanvas = canvasObj.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = 999;

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            rootGroup = canvasObj.AddComponent<CanvasGroup>();
            rootGroup.blocksRaycasts = true;
            rootGroup.interactable = false;

            backdropImage = DuelystUiPrimitives.CreateStretchPanel("WarpBackdrop", canvasObj.transform, new Color(0.03f, 0.04f, 0.08f, 0.92f)).GetComponent<Image>();

            cachedRingSprite = CreateRingSprite(256, 0.80f, 0.96f);
            cachedGlowSprite = CreateRadialGlowSprite(256);

            // Radial streak lines
            var streaksObj = DuelystUiPrimitives.CreateRect("WarpStreaks", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(900, 900), Vector2.zero);
            streakContainer = streaksObj.GetComponent<RectTransform>();
            for (int i = 0; i < 16; i++)
            {
                float angle = i * (360f / 16f);
                var ray = DuelystUiPrimitives.CreateRect($"Ray_{i}", streakContainer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(6f, 360f), Vector2.zero);
                ray.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, angle);
                ray.GetComponent<RectTransform>().anchoredPosition = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * 230f;
                var rImg = ray.AddComponent<Image>();
                rImg.color = new Color(0.55f, 0.88f, 1f, 0.35f);
                rImg.raycastTarget = false;
            }

            // Center glow
            var glowObj = DuelystUiPrimitives.CreateRect("CenterGlow", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(560, 560), Vector2.zero);
            var glowImg = glowObj.AddComponent<Image>();
            glowImg.sprite = cachedGlowSprite;
            glowImg.color = new Color(0.35f, 0.78f, 1f, 0.45f);
            glowImg.raycastTarget = false;

            // Outer & Inner rotating rings
            var outerObj = DuelystUiPrimitives.CreateRect("OuterVortexRing", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(460, 460), Vector2.zero);
            outerRingRect = outerObj.GetComponent<RectTransform>();
            outerRingImage = outerObj.AddComponent<Image>();
            outerRingImage.sprite = cachedRingSprite;
            outerRingImage.color = DuelystUiPrimitives.CyanAccent;
            outerRingImage.raycastTarget = false;

            var innerObj = DuelystUiPrimitives.CreateRect("InnerVortexRing", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(320, 320), Vector2.zero);
            innerRingRect = innerObj.GetComponent<RectTransform>();
            innerRingImage = innerObj.AddComponent<Image>();
            innerRingImage.sprite = cachedRingSprite;
            innerRingImage.color = DuelystUiPrimitives.GoldAccent;
            innerRingImage.raycastTarget = false;

            // Chronal telemetry labels
            headlineText = DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("WarpHeadline", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(820, 46), new Vector2(0, 96)),
                "C H R O N O   W A R P", 22, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);

            yearRollText = DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("YearRoll", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(640, 88), Vector2.zero),
                "1521", 62, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);

            subtitleText = DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("WarpSubtitle", canvasObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(820, 36), new Vector2(0, -96)),
                "SHIFTING TIMELINE...", 16, DuelystUiPrimitives.CyanAccent, TextAnchor.MiddleCenter, FontStyle.Bold);

            flashImage = DuelystUiPrimitives.CreateStretchPanel("ChronalFlash", canvasObj.transform, Color.clear).GetComponent<Image>();
            flashImage.raycastTarget = false;
        }

        private static int GetRepresentativeYear(EraId era)
        {
            switch (era)
            {
                case EraId.Spanish: return 1521;
                case EraId.American: return 1898;
                case EraId.Japanese: return 1942;
                case EraId.Myth: return 900;
                default: return 1521;
            }
        }

        private static string FormatTimelineYear(int year, EraId destEra, bool settled)
        {
            if (settled && destEra == EraId.Myth) return "ANCIENT";
            return year.ToString();
        }

        private static Sprite CreateRingSprite(int size, float innerR, float outerR)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - half) / half;
                    float ny = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01((outerR - d) * 28f) * Mathf.Clamp01((d - innerR) * 28f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateRadialGlowSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - half) / half;
                    float ny = (y + 0.5f - half) / half;
                    float d = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Pow(1f - d, 2.1f));
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
