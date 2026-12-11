using System.Collections.Generic;
using UnityEngine;

namespace Panahon.V2.Data
{
    /// <summary>
    /// Root ScriptableObject registry loaded from Resources ("PanahonGameRegistry").
    /// </summary>
    [CreateAssetMenu(fileName = "PanahonGameRegistry", menuName = "PANAHON V2/Game Registry")]
    public class GameRegistrySO : ScriptableObject
    {
        [Header("Core Configs")]
        public GameBalanceConfigSO BalanceConfig;
        public ParadoxRuleSetSO ParadoxRules;
        public AudioCatalogSO AudioCatalog;

        [Header("Shared Branding & Map Visuals")]
        public Sprite LogoSprite;
        public Sprite FullMapSprite;
        public Sprite FullMapWithTilesSprite;
        public Sprite EnergyIcon;
        public Sprite ParadoxIcon;

        [Header("Board Tile Art")]
        public Sprite EmptyTileSprite;
        public Sprite ClueTileSprite;
        public Sprite ArtifactTileSprite;
        public Sprite EventTileSprite;
        public Sprite DangerTileSprite;
        public Sprite TimeGateTileSprite;
        public Sprite ParadoxTileSprite;

        [Header("Game Catalogs")]
        public List<EraDefinitionSO> Eras = new List<EraDefinitionSO>(4);
        public List<RoleDefinitionSO> Roles = new List<RoleDefinitionSO>(6);
        public List<ArtifactDefinitionSO> Artifacts = new List<ArtifactDefinitionSO>(16);
        public List<ClueCardSO> Clues = new List<ClueCardSO>(64);
        public List<EventCardSO> Events = new List<EventCardSO>(20);
        public List<DangerCardSO> Dangers = new List<DangerCardSO>(16);

        public EraDefinitionSO GetEra(EraId eraId)
        {
            for (int i = 0; i < Eras.Count; i++)
            {
                if (Eras[i] != null && Eras[i].EraId == eraId) return Eras[i];
            }
            return Eras.Count > 0 ? Eras[0] : null;
        }

        public Sprite GetTileSprite(TileKind kind)
        {
            switch (kind)
            {
                case TileKind.Clue: return ClueTileSprite;
                case TileKind.Artifact: return ArtifactTileSprite;
                case TileKind.Event: return EventTileSprite;
                case TileKind.Danger: return DangerTileSprite;
                case TileKind.TimeGate: return TimeGateTileSprite;
                case TileKind.Paradox: return ParadoxTileSprite;
                case TileKind.Start:
                case TileKind.Empty:
                default: return EmptyTileSprite;
            }
        }

        public RoleDefinitionSO GetRole(OperativeRoleId roleId)
        {
            for (int i = 0; i < Roles.Count; i++)
            {
                if (Roles[i] != null && Roles[i].RoleId == roleId) return Roles[i];
            }
            return Roles.Count > 0 ? Roles[0] : null;
        }

        public ArtifactDefinitionSO GetArtifact(string artifactId)
        {
            for (int i = 0; i < Artifacts.Count; i++)
            {
                if (Artifacts[i] != null && Artifacts[i].ArtifactId == artifactId) return Artifacts[i];
            }
            return null;
        }
    }
}
