using System;
using System.Collections.Generic;
using UnityEngine;

namespace Panahon.V2.Data
{
    [Serializable]
    public class AudioCueEntry
    {
        public string CueId;
        public AudioClip Clip;
        [Range(0f, 1f)] public float DefaultVolume = 0.85f;
    }

    /// <summary>
    /// Central audio cue catalog mapping sound.js cue IDs to Unity AudioClips.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioCatalog", menuName = "PANAHON V2/Audio Catalog")]
    public class AudioCatalogSO : ScriptableObject
    {
        public AudioClip BgMusic;
        public List<AudioCueEntry> SfxCues = new List<AudioCueEntry>();

        public bool TryGetCue(string cueId, out AudioCueEntry entry)
        {
            if (!string.IsNullOrEmpty(cueId) && SfxCues != null)
            {
                for (int i = 0; i < SfxCues.Count; i++)
                {
                    if (string.Equals(SfxCues[i].CueId, cueId, StringComparison.OrdinalIgnoreCase))
                    {
                        entry = SfxCues[i];
                        return true;
                    }
                }
            }
            entry = null;
            return false;
        }
    }
}
