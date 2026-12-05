using Panahon.V2.Data;

namespace Panahon.V2.Gameplay.Artifacts
{
    /// <summary>
    /// Tracks 3-step Temporal Triangulation (Origin Anchor -> Time Gate Rift Vector -> Displaced Impact Sighting).
    /// </summary>
    public static class TriangulationTracker
    {
        public static bool ProcessClueDrawn(OperativeMatchState operative, ClueCardSO card, EraId drawnInEra)
        {
            if (operative == null || card == null || card.IsDecoy) return false;

            // Step 1: Must match the operative's mission relic in its Origin Era
            if (drawnInEra == operative.MissionOriginEra && !operative.Triangulation.OriginAnchor)
            {
                if (card.ArtifactId != operative.MissionArtifactId) return false;
                operative.Triangulation.OriginAnchor = true;
                return true;
            }

            // Step 3: Any non-decoy clue in Displaced Era once Steps 1 & 2 are complete
            if (drawnInEra == operative.MissionDisplacedEra
                && operative.Triangulation.OriginAnchor
                && operative.Triangulation.RiftVector
                && !operative.Triangulation.ImpactSighting)
            {
                operative.Triangulation.ImpactSighting = true;
                operative.MissionPhase = 2;
                return true;
            }

            return false;
        }

        public static bool ProcessTimeGateScan(OperativeMatchState operative)
        {
            if (operative == null) return false;
            if (operative.Triangulation.OriginAnchor && !operative.Triangulation.RiftVector)
            {
                operative.Triangulation.RiftVector = true;
                return true;
            }
            return false;
        }
    }
}
