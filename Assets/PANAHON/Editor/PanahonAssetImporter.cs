#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Panahon.Editor
{
    /// <summary>
    /// Automatically configures Sprite and Audio import settings for PANAHON assets under Assets/PANAHON/GameAssets.
    /// </summary>
    public class PanahonAssetImporter : AssetPostprocessor
    {
        private const string GameAssetsRoot = "Assets/PANAHON/GameAssets/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(GameAssetsRoot)) return;

            TextureImporter importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            bool isPixelArt =
                assetPath.Contains("/Artifacts/Png/") ||
                assetPath.EndsWith("/Cards/skull.png") ||
                assetPath.EndsWith("/Copy of librarian.png") ||
                assetPath.EndsWith("/Copy of adventurer.png") ||
                assetPath.EndsWith("/Copy of adventurer(dark).png") ||
                assetPath.EndsWith("/Copy of strategist.png");

            if (isPixelArt)
            {
                importer.filterMode = FilterMode.Point;
                importer.spritePixelsPerUnit = 64f;
            }
            else
            {
                importer.filterMode = FilterMode.Bilinear;
                importer.spritePixelsPerUnit = 100f;
            }
        }

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(GameAssetsRoot)) return;

            AudioImporter importer = (AudioImporter)assetImporter;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            importer.defaultSampleSettings = settings;
        }

        [MenuItem("Tools/P.A.N.A.H.O.N./Reimport All Game Assets", false, 50)]
        public static void ReimportAllGameAssets()
        {
            string[] guids = AssetDatabase.FindAssets("", new[] { "Assets/PANAHON/GameAssets" });
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!AssetDatabase.IsValidFolder(path))
                    {
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh();
            }
            Debug.Log($"[PANAHON] Reimported {guids.Length} assets under Assets/PANAHON/GameAssets.");
        }
    }
}
#endif
