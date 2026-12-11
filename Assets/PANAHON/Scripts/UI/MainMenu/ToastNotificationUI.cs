using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Panahon.UI.MainMenu
{
    public enum ToastType
    {
        Info,
        Success,
        Warning,
        Danger
    }

    /// <summary>
    /// Non-blocking animated toast banner matching the web game's toast notifications.
    /// </summary>
    public class ToastNotificationUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image accentStripeImage;
        [SerializeField] private Text titleText;
        [SerializeField] private Text messageText;

        private Coroutine activeRoutine;

        private void Awake()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup != null) canvasGroup.alpha = 0f;
            gameObject.SetActive(false);
        }

        public void Show(string title, string message, ToastType type = ToastType.Info, float duration = 3.5f)
        {
            // Toasts may be requested while the menu panel that owns this banner is hidden.
            // In that case SetActive(true) cannot activate the hierarchy and StartCoroutine throws.
            if (transform.parent != null && !transform.parent.gameObject.activeInHierarchy)
            {
                return;
            }

            gameObject.SetActive(true);
            // Awake may disable a toast that was created under an inactive menu panel.
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (!isActiveAndEnabled) return;
            if (titleText != null) titleText.text = title;
            if (messageText != null) messageText.text = message;

            Color accent = GetAccentColor(type);
            if (accentStripeImage != null) accentStripeImage.color = accent;
            if (titleText != null) titleText.color = accent;

            if (activeRoutine != null) StopCoroutine(activeRoutine);
            activeRoutine = StartCoroutine(AnimateToast(duration));
        }

        private IEnumerator AnimateToast(float duration)
        {
            if (canvasGroup != null)
            {
                float t = 0f;
                while (t < 0.2f)
                {
                    t += Time.unscaledDeltaTime;
                    canvasGroup.alpha = Mathf.Clamp01(t / 0.2f);
                    yield return null;
                }
                canvasGroup.alpha = 1f;
            }

            yield return new WaitForSecondsRealtime(duration);

            if (canvasGroup != null)
            {
                float t = 0f;
                while (t < 0.3f)
                {
                    t += Time.unscaledDeltaTime;
                    canvasGroup.alpha = 1f - Mathf.Clamp01(t / 0.3f);
                    yield return null;
                }
                canvasGroup.alpha = 0f;
            }

            gameObject.SetActive(false);
            activeRoutine = null;
        }

        private static Color GetAccentColor(ToastType type)
        {
            switch (type)
            {
                case ToastType.Success: return new Color(0.18f, 0.80f, 0.44f);
                case ToastType.Warning: return new Color(0.95f, 0.61f, 0.07f);
                case ToastType.Danger:  return new Color(0.91f, 0.30f, 0.24f);
                default:                return new Color(0.91f, 0.77f, 0.28f);
            }
        }
    }
}
