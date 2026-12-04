using UnityEngine;

namespace Panahon.UI.MainMenu
{
    /// <summary>
    /// Gentle panning/breathing motion for the Title Screen map backdrop (matches .duelyst-bg-canvas).
    /// </summary>
    public class PanningMapBackdrop : MonoBehaviour
    {
        [SerializeField] private float panAmplitudeX = 36f;
        [SerializeField] private float panAmplitudeY = 22f;
        [SerializeField] private float panSpeed = 0.08f;

        private RectTransform rect;
        private Vector2 basePos;

        private void Awake()
        {
            rect = GetComponent<RectTransform>();
            if (rect != null) basePos = rect.anchoredPosition;
        }

        private void Update()
        {
            if (rect == null) return;
            float t = Time.unscaledTime * panSpeed;
            float x = Mathf.Sin(t) * panAmplitudeX;
            float y = Mathf.Cos(t * 0.7f) * panAmplitudeY;
            rect.anchoredPosition = basePos + new Vector2(x, y);
        }
    }
}
