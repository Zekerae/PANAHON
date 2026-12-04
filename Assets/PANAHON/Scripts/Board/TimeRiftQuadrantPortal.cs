using System;
using UnityEngine;
using Panahon.Data;
using Panahon.UI;

namespace Panahon.Board
{
    /// <summary>
    /// 3D Time Rift Portal attached to each quadrant on the tabletop game board.
    /// Provides swirling visual rings, pulsing light, and mouse click detection
    /// to zoom into the era's full map with a white flash transition.
    /// </summary>
    public class TimeRiftQuadrantPortal : MonoBehaviour
    {
        [Header("Quadrant Era")]
        [SerializeField] private EraType era;
        [SerializeField] private Color portalColor;

        [Header("Visual Components")]
        [SerializeField] private Transform outerRing;
        [SerializeField] private Transform innerCore;
        [SerializeField] private Light portalLight;
        [SerializeField] private TextMesh eraLabelMesh;

        [Header("Animation")]
        [SerializeField] private float outerRotationSpeed = 25f;
        [SerializeField] private float innerRotationSpeed = -45f;
        [SerializeField] private float pulseFrequency = 2f;
        [SerializeField] private float hoverScaleMultiplier = 1.15f;

        private Vector3 defaultScale;
        private bool isHovered = false;

        public EraType Era => era;

        public void Setup(EraType eraType, Color color)
        {
            era = eraType;
            portalColor = color;
            defaultScale = transform.localScale;

            if (portalLight != null)
            {
                portalLight.color = color;
            }

            if (eraLabelMesh != null)
            {
                eraLabelMesh.color = color;
                eraLabelMesh.text = $"⊕ {eraType.GetDisplayName().ToUpper()} ⊕\n<size=18>Click to Enter Time Rift</size>";
            }
        }

        private void Start()
        {
            if (defaultScale == Vector3.zero)
                defaultScale = transform.localScale;
        }

        private void Update()
        {
            // Rotate outer and inner rings in opposite directions
            if (outerRing != null)
            {
                outerRing.Rotate(Vector3.forward, outerRotationSpeed * Time.deltaTime, Space.Self);
            }
            if (innerCore != null)
            {
                innerCore.Rotate(Vector3.forward, innerRotationSpeed * Time.deltaTime, Space.Self);
            }

            // Pulsing light intensity
            if (portalLight != null)
            {
                float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * pulseFrequency);
                portalLight.intensity = isHovered ? pulse * 2.5f : pulse * 1.5f;
            }

            // Smooth hover scale
            Vector3 targetScale = isHovered ? defaultScale * hoverScaleMultiplier : defaultScale;
            transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.deltaTime * 8f);
        }

        private void OnMouseEnter()
        {
            isHovered = true;
        }

        private void OnMouseExit()
        {
            isHovered = false;
        }

        private void OnMouseDown()
        {
            TriggerTimeRiftZoom();
        }

        /// <summary>
        /// Triggers the Time Rift zoom + white flash transition into this era's full map.
        /// </summary>
        public void TriggerTimeRiftZoom()
        {
            var riftUI = UnityEngine.Object.FindAnyObjectByType<TimeRiftPortalUI>();
            if (riftUI != null)
            {
                riftUI.OnPortalClicked(era);
            }
            else if (BoardManager.Instance != null)
            {
                BoardManager.Instance.FocusEra(era);
            }
        }
    }
}
