using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Panahon.V2.Core;
using Panahon.V2.Data;

namespace Panahon.V2.UI.Boot
{
    /// <summary>
    /// Boot.unity entry point: initializes persistent services, configures platform settings,
    /// and transitions cleanly to MainMenu.unity with Linux-safe splash fallback.
    /// </summary>
    public class BootSceneController : MonoBehaviour
    {
        [SerializeField] private float bootDelaySeconds = 0.6f;

        private ServiceContainer container;
        private Image progressFill;
        private Text statusText;
        private bool skipped;

        private IEnumerator Start()
        {
            container = AppCompositionBootstrap.EnsureInitialized();
            BuildBootCanvas();

            if (container.StateMachine != null)
            {
                container.StateMachine.ResetMatch(ExploringSubPhase.Initiative);
            }

            float elapsed = 0f;
            while (elapsed < bootDelaySeconds && !skipped)
            {
                elapsed += Time.deltaTime;
                float pct = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, bootDelaySeconds));
                if (progressFill != null) progressFill.fillAmount = pct;
                if (statusText != null)
                {
                    statusText.text = pct < 0.5f
                        ? $"Initializing Chrono Core ({container.Platform.CurrentPlatformTag})..."
                        : "Synchronizing Historical Registries...";
                }
                yield return null;
            }

            if (progressFill != null) progressFill.fillAmount = 1f;
            container.SceneLoader.LoadScene(SceneId.MainMenu);
        }

        private void BuildBootCanvas()
        {
            Canvas canvas = DuelystUiPrimitives.CreateRootCanvas("BootCanvas");
            var safe = DuelystUiPrimitives.CreateSafeAreaRoot(canvas.transform);
            DuelystUiPrimitives.CreateStretchPanel("Bg", safe, DuelystUiPrimitives.BgDark);

            var frame = DuelystUiPrimitives.CreateRect("BootBox", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(680, 320), Vector2.zero);
            DuelystUiPrimitives.AddFrame(frame, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);

            DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("Title", frame.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(600, 70), new Vector2(0, -68)),
                "P A N A H O N :  C H R O N O   S H I F T", 24, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);

            statusText = DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("Status", frame.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(580, 32), new Vector2(0, -10)),
                "Initializing Chrono Core...", 14, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleCenter);

            var barBg = DuelystUiPrimitives.CreateRect("ProgressBg", frame.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(540, 18), new Vector2(0, -56));
            DuelystUiPrimitives.AddFrame(barBg, new Color(0.05f, 0.04f, 0.03f, 1f), DuelystUiPrimitives.BronzeBorder);
            var fillObj = DuelystUiPrimitives.CreateStretchPanel("Fill", barBg.transform, DuelystUiPrimitives.GoldAccent);
            progressFill = fillObj.GetComponent<Image>();
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Horizontal;
            progressFill.fillAmount = 0f;

            var skipBtn = DuelystUiPrimitives.CreateButton("BtnSkip", "SKIP INTRO", frame.transform, new Vector2(0, -112), 180, 36,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.BronzeBorder, DuelystUiPrimitives.TextSecondary, 11);
            skipBtn.onClick.AddListener(() => skipped = true);
        }
    }
}
