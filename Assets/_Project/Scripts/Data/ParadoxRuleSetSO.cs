using UnityEngine;

namespace Panahon.V2.Data
{
    /// <summary>
    /// Data-driven Paradox Meter escalation thresholds (Levels 0-5).
    /// </summary>
    [CreateAssetMenu(fileName = "ParadoxRuleSet", menuName = "PANAHON V2/Paradox Rule Set")]
    public class ParadoxRuleSetSO : ScriptableObject
    {
        [Header("Escalation Thresholds")]
        public int MinorFrictionThreshold = 2;
        public int TemporalStrainThreshold = 3;
        public int TemporalStrainEnergyLoss = 2;
        public int AnomalyTriggerThreshold = 4;

        [Header("Critical Breach (Level 5)")]
        public int CriticalBreachThreshold = 5;
        public int CriticalBreachTimelinePenalty = 2;
        public int CriticalBreachResetLevel = 2;
        public bool CriticalBreachStunsOperative = true;

        [Header("Triangulation & Contamination")]
        public int PrematureArtifactParadoxPenalty = 1;
        public int EraContaminationParadoxPenalty = 1;
        public int WrongEraReturnParadoxPenalty = 1;
        public int WrongEraReturnTimelinePenalty = 1;
    }
}
