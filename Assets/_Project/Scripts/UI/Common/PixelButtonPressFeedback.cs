using UnityEngine;
using UnityEngine.EventSystems;

namespace Panahon.V2.UI
{
    public sealed class PixelButtonPressFeedback : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private RectTransform target;
        private Vector3 baseScale = Vector3.one;
        private bool pointerInside;
        private float pressedVisualUntil;

        private void Awake()
        {
            target = transform as RectTransform;
            if (target != null) baseScale = target.localScale;
        }

        private void Update()
        {
            if (target == null) return;
            float scaleFactor = Time.unscaledTime < pressedVisualUntil ? 0.92f : pointerInside ? 1.04f : 1f;
            Vector3 scale = baseScale * scaleFactor;
            target.localScale = Vector3.Lerp(target.localScale, scale, 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime));
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            pointerInside = true;
            pressedVisualUntil = Time.unscaledTime + 0.10f;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressedVisualUntil = Mathf.Max(pressedVisualUntil, Time.unscaledTime + 0.10f);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            pointerInside = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            pointerInside = false;
        }
    }
}
