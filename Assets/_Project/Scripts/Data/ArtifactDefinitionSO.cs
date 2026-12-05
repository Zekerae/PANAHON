using UnityEngine;

namespace Panahon.V2.Data
{
    /// <summary>
    /// Data-driven Philippine historical relic definition (16 total).
    /// </summary>
    [CreateAssetMenu(fileName = "ArtifactDefinition", menuName = "PANAHON V2/Artifact Definition")]
    public class ArtifactDefinitionSO : ScriptableObject
    {
        public string ArtifactId;
        public string DisplayName;
        public string Nickname;
        public string Category;
        public EraId OriginEra;
        public Sprite IconSprite;
        public Sprite CardSprite;
    }
}
