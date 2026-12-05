using UnityEngine;

namespace Panahon.V2.Data
{
    /// <summary>
    /// Clue or Decoy card definition (48 artifact clues + 16 decoys).
    /// </summary>
    [CreateAssetMenu(fileName = "ClueCard", menuName = "PANAHON V2/Clue Card")]
    public class ClueCardSO : ScriptableObject
    {
        public string CardId;
        public EraId Era;
        public string ArtifactId;
        public string ArtifactName;
        public bool IsDecoy;
        [TextArea(2, 3)] public string Description;
        public Sprite CardSprite;
    }
}
