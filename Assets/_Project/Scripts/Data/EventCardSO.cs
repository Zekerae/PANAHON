using UnityEngine;

namespace Panahon.V2.Data
{
    /// <summary>
    /// Historical Event card definition (20 total, 5 per era).
    /// </summary>
    [CreateAssetMenu(fileName = "EventCard", menuName = "PANAHON V2/Event Card")]
    public class EventCardSO : ScriptableObject
    {
        public string CardId;
        public string CardName;
        [TextArea(2, 4)] public string Description;
        public EraId Era;
        public EventEffectKind EffectKind;
        public int PrimaryValue;
        public int SecondaryValue;
        public bool NeedsD6Roll;
        public int RollPassMin = 4;
        public string SuccessMessage;
        public string FailMessage;
        public string VfxTag;
        public string SfxTag;
        public Sprite CardSprite;
    }
}
