using UnityEngine;
using Panahon.V2.Data;

namespace Panahon.V2.Gameplay.Camera
{
    /// <summary>
    /// Pure discrete 90-degree camera basis & projection math for FEZ-inspired 2.5D perspective shifting.
    /// </summary>
    public static class PerspectiveCameraMath
    {
        public static CardinalView RotateView(CardinalView current, int deltaSteps)
        {
            int idx = ((int)current / 90 + deltaSteps) % 4;
            if (idx < 0) idx += 4;
            return (CardinalView)(idx * 90);
        }

        public static void GetBasis(CardinalView view, out Vector3 right, out Vector3 forward)
        {
            switch (view)
            {
                case CardinalView.East:
                    right = Vector3.back;      // (0, 0, -1)
                    forward = Vector3.right;   // (1, 0, 0)
                    break;
                case CardinalView.South:
                    right = Vector3.left;      // (-1, 0, 0)
                    forward = Vector3.back;    // (0, 0, -1)
                    break;
                case CardinalView.West:
                    right = Vector3.forward;   // (0, 0, 1)
                    forward = Vector3.left;    // (-1, 0, 0)
                    break;
                case CardinalView.North:
                default:
                    right = Vector3.right;     // (1, 0, 0)
                    forward = Vector3.forward; // (0, 0, 1)
                    break;
            }
        }

        public static Vector3 ProjectInputToWorld(CardinalView view, Vector2 input2D)
        {
            GetBasis(view, out Vector3 right, out Vector3 forward);
            return right * input2D.x + forward * input2D.y;
        }

        public static float ComputeDepthKey(CardinalView view, Vector3 worldPos)
        {
            GetBasis(view, out _, out Vector3 forward);
            return Vector3.Dot(worldPos, forward);
        }
    }
}
