using UnityEngine;
using Panahon.V2.Data;

namespace Panahon.V2.Gameplay.World
{
    /// <summary>
    /// Validates operative node bounds, walkable surface elevation, and non-overlapping pawn anchors
    /// after movement steps, warps, and 90-degree perspective rotations.
    /// </summary>
    public static class SpatialMovementValidator
    {
        public static readonly Vector2 EraBoundsHalfExtents = new Vector2(10.5f, 7.5f);

        private static readonly Vector3[] SlotSpreadOffsets =
        {
            new Vector3(-0.28f, 0f, 0.22f),
            new Vector3(0.28f, 0f, 0.22f),
            new Vector3(-0.28f, 0f, -0.22f),
            new Vector3(0.28f, 0f, -0.22f)
        };

        public const float BaseTileTopHeight = 0.25f;
        public const float ElevationStepHeight = 0.25f;
        public const float PawnGroundHalfHeight = 0.55f;

        public static bool ValidateAndSnapOperative(
            EraDefinitionSO era,
            OperativeMatchState operative,
            int slotIndex,
            out Vector3 snappedWorldPos)
        {
            snappedWorldPos = new Vector3(0f, PawnGroundHalfHeight, 0f);
            if (era == null || era.Nodes == null || era.Nodes.Count == 0 || operative == null)
            {
                return false;
            }

            operative.TileIndex = Mathf.Clamp(operative.TileIndex, 0, era.Nodes.Count - 1);
            EraTileNodeData node = era.Nodes[operative.TileIndex];

            Vector3 spread = SlotSpreadOffsets[Mathf.Abs(slotIndex) % SlotSpreadOffsets.Length];
            float surfaceTopY = BaseTileTopHeight + (Mathf.Max(0, node.ElevationLevel) * ElevationStepHeight);
            float clampedX = Mathf.Clamp(node.WorldPosition2_5D.x + spread.x, -EraBoundsHalfExtents.x, EraBoundsHalfExtents.x);
            float clampedZ = Mathf.Clamp(node.WorldPosition2_5D.z + spread.z, -EraBoundsHalfExtents.y, EraBoundsHalfExtents.y);

            snappedWorldPos = new Vector3(clampedX, surfaceTopY + PawnGroundHalfHeight, clampedZ);
            return true;
        }

        public static bool IsWithinEraBounds(Vector3 worldPos)
        {
            return Mathf.Abs(worldPos.x) <= EraBoundsHalfExtents.x + 0.001f
                   && Mathf.Abs(worldPos.z) <= EraBoundsHalfExtents.y + 0.001f
                   && worldPos.y >= 0f;
        }
    }
}
