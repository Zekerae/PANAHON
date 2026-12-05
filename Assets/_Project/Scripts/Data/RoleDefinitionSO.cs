using UnityEngine;

namespace Panahon.V2.Data
{
    /// <summary>
    /// Data-driven Castaway Operative role definition (Historian, Explorer, Guardian, Strategist, Rogue, Chronomancer).
    /// </summary>
    [CreateAssetMenu(fileName = "RoleDefinition", menuName = "PANAHON V2/Role Definition")]
    public class RoleDefinitionSO : ScriptableObject
    {
        public OperativeRoleId RoleId;
        public string RoleKey;
        public string DisplayName;
        public string Tagline;
        public Color ThemeColor = Color.white;
        public Sprite PortraitSprite;

        [Header("Passive Ability")]
        public string PassiveName;
        [TextArea(2, 4)] public string PassiveDescription;
        public int PassiveCooldown;

        [Header("Active Ability")]
        public string ActiveName;
        [TextArea(2, 4)] public string ActiveDescription;
        public int ActiveEnergyCost = 2;
        public int ActiveCooldown = 2;
    }
}
