using UnityEngine;

namespace Panahon.UI.MainMenu
{
    /// <summary>
    /// Subtle continuous rotation / pulse animation for the Chrono Portal ring and title accents.
    /// </summary>
    public class RotatingPortalGraphic : MonoBehaviour
    {
        [SerializeField] private float rotationSpeed = 12f;
        [SerializeField] private float pulseSpeed = 1.6f;
        [SerializeField] private float pulseAmplitude = 0.03f;

        private Vector3 baseScale;

        private void Awake()
        {
            baseScale = transform.localScale;
        }

        private void Update()
        {
            if (Mathf.Abs(rotationSpeed) > 0.001f)
            {
                transform.Rotate(0f, 0f, -rotationSpeed * Time.unscaledDeltaTime);
            }

            if (pulseAmplitude > 0.0001f)
            {
                float s = 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed) * pulseAmplitude;
                transform.localScale = baseScale * s;
            }
        }
    }
}
