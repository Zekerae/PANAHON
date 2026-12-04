using System.Collections.Generic;
using UnityEngine;
using Panahon.UI.MainMenu;

namespace Panahon.Data
{
    [CreateAssetMenu(fileName = "PanahonAssetManifest", menuName = "PANAHON/Asset Manifest")]
    public class PanahonAssetManifest : ScriptableObject
    {
        public Sprite LogoSprite;
        public Sprite FullMapSprite;
        public Sprite FullMapWithTilesSprite;
        public AudioClip BgMusicClip;
        public Sprite EnergyIcon;
        public Sprite ParadoxIcon;
        public List<Sprite> RolePortraits = new List<Sprite>(6);
        public List<Sprite> ArtifactIcons = new List<Sprite>(16);
        public List<Sprite> SampleClueCards = new List<Sprite>();
        public List<Sprite> SampleEventCards = new List<Sprite>();
        public List<Sprite> SampleDangerCards = new List<Sprite>();

        public MainMenuAssetRefs ToMainMenuRefs()
        {
            return new MainMenuAssetRefs
            {
                LogoSprite = LogoSprite,
                MapBackground = FullMapSprite != null ? FullMapSprite : FullMapWithTilesSprite,
                BgMusic = BgMusicClip,
                EnergyIcon = EnergyIcon,
                ParadoxIcon = ParadoxIcon,
                RolePortraits = new List<Sprite>(RolePortraits),
                ArtifactIcons = new List<Sprite>(ArtifactIcons),
                SampleClueCards = new List<Sprite>(SampleClueCards),
                SampleEventCards = new List<Sprite>(SampleEventCards),
                SampleDangerCards = new List<Sprite>(SampleDangerCards)
            };
        }
    }
}
