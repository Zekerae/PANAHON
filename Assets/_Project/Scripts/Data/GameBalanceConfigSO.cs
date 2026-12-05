using UnityEngine;

namespace Panahon.V2.Data
{
    /// <summary>
    /// Authoritative game balance & scoring configuration matching web baseline 3f719a4.
    /// </summary>
    [CreateAssetMenu(fileName = "GameBalanceConfig", menuName = "PANAHON V2/Game Balance Config")]
    public class GameBalanceConfigSO : ScriptableObject
    {
        [Header("Player & Energy")]
        public int MaxPlayers = 4;
        public int StartingEnergy = 10;
        public int MaxEnergy = 10;
        public int RestEnergyRecovery = 3;

        [Header("Traversal & Time Actions")]
        public int TimeGateCost = 2;
        public int TimeGateCostExplorer = 1;
        public int TimeWarpCost = 2;
        public int ReverseTimeCost = 3;
        public int ReverseTimeCooldown = 2;

        [Header("Meters & Failure Thresholds")]
        public int MaxParadox = 5;
        public int MaxTimelineBreach = 5; // Collapses when > MaxTimelineBreach (reaches 6)
        public int GameTimeMinutes = 40;

        [Header("Clues & Artifacts")]
        public int RequiredCluesForArtifact = 3;
        public int MaxClueHandSize = 3;
        public int FaceUpClueCount = 3;

        [Header("Scoring")]
        public int ScoreCompleteMission = 10;
        public int ScoreReturnArtifactCorrect = 5;
        public int ScoreOptionalObjective = 2;
        public int ScorePerClue = 1;
        public int ScorePerUnusedEnergy = 1;
        public int ScoreParadoxLowBonus = 2;
        public int ScoreParadoxMid = 0;
        public int ScoreParadoxHighPenalty = -3;
        public int ScoreMissionFailurePenalty = -5;

        [Header("Cooperative Actions")]
        public int CoopStabilizeEnergyCost = 2;
        public int CoopTransferDefaultAmount = 2;
    }
}
