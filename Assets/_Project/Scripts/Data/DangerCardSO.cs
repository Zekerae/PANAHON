using UnityEngine;

namespace Panahon.V2.Data
{
    /// <summary>
    /// Hazard / Danger card definition (16 total, 4 per era).
    /// </summary>
    [CreateAssetMenu(fileName = "DangerCard", menuName = "PANAHON V2/Danger Card")]
    public class DangerCardSO : ScriptableObject
    {
        public string CardId;
        public string CardName;
        public string Nickname;
        [TextArea(2, 4)] public string Description;
        public EraId Era;
        public bool IsGroupHazard;
        public DangerCheckKind CheckKind = DangerCheckKind.GreaterOrEqual;
        public int CheckThreshold = 4;
        public string SuccessMessage;
        public string FailMessage;
        public DangerFailEffectKind FailEffectKind;
        public int PrimaryPenalty = 1;
        public int SecondaryPenalty = 1;
        public string VfxTag;
        public string SfxTag;
        public Sprite CardSprite;
    }
}
