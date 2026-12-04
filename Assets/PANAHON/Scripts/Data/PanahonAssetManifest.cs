using System.Collections.Generic;
using UnityEngine;
using Panahon.UI.MainMenu;

namespace Panahon.Data
{
    /// <summary>
    /// Resources-loadable manifest holding references to imported PANAHON sprites and audio.
    /// Populated automatically in Editor by PanahonWebAssetManifestSync.
    /// </summary>
    [CreateAssetMenu(fileName = "PanahonAssetManifest", menuName = "PANAHON/Asset Manifest")]
    public class PanahonAssetManifest : ScriptableObject
    {
        public Sprite FullMapSprite;
        public Sprite FullMapWithTilesSprite;
        public AudioClip BgMusicClip;
        public Sprite EnergyIcon;
        public Sprite ParadoxIcon;
        public List<Sprite> RolePortraits = new List<Sprite>(4);

        public MainMenuAssetRefs ToMainMenuRefs()
        {
            return new MainMenuAssetRefs
            {
                MapBackground = FullMapSprite != null ? FullMapSprite : FullMapWithTilesSprite,
                BgMusic = BgMusicClip,
                EnergyIcon = EnergyIcon,
                ParadoxIcon = ParadoxIcon,
                RolePortraits = new List<Sprite>(RolePortraits)
            };
        }
    }
}
