#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Panahon.Data;

namespace Panahon.Editor
{
    /// <summary>
    /// Ensures Assets/PANAHON/Resources/PanahonAssetManifest.asset and UI shape sprites stay populated.
    /// </summary>
    [InitializeOnLoad]
    public static class PanahonWebAssetManifestSync
    {
        private const string ManifestPath = "Assets/PANAHON/Resources/PanahonAssetManifest.asset";
        private const string RoundedRectPngPath = "Assets/PANAHON/Resources/UI_RoundedRect.png";
        private const string RadialGlowPngPath = "Assets/PANAHON/Resources/UI_RadialGlow.png";

        static PanahonWebAssetManifestSync()
        {
            EditorApplication.delayCall += EnsureManifestExists;
        }

        [MenuItem("Tools/P.A.N.A.H.O.N./Sync Asset Manifest", false, 51)]
        public static PanahonAssetManifest EnsureManifestAndReturn()
        {
            EnsureFolder("Assets/PANAHON/Resources");
            EnsureUiShapeSprites();

            var manifest = AssetDatabase.LoadAssetAtPath<PanahonAssetManifest>(ManifestPath);
            if (manifest == null)
            {
                manifest = ScriptableObject.CreateInstance<PanahonAssetManifest>();
                AssetDatabase.CreateAsset(manifest, ManifestPath);
            }

            manifest.FullMapSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/PANAHON/GameAssets/Map/Full Map.png");
            manifest.FullMapWithTilesSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/PANAHON/GameAssets/Map/Full Map with Tiles.png");
            manifest.BgMusicClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/PANAHON/GameAssets/Audio/BgMusic.mp3");
            manifest.EnergyIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/PANAHON/GameAssets/Metrics/ENERGY.png");
            manifest.ParadoxIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/PANAHON/GameAssets/Metrics/PARADOX METER.jpeg");

            manifest.RolePortraits = new List<Sprite>();
            foreach (var role in CastawayRoleCatalog.AllRoles)
            {
                manifest.RolePortraits.Add(AssetDatabase.LoadAssetAtPath<Sprite>(role.PortraitAssetPath));
            }

            EditorUtility.SetDirty(manifest);
            AssetDatabase.SaveAssets();
            return manifest;
        }

        private static void EnsureUiShapeSprites()
        {
            if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), RoundedRectPngPath)))
            {
                int size = 48;
                int radius = 12;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x < radius ? radius - x - 0.5f : (x >= size - radius ? x - (size - radius) + 0.5f : 0f);
                        float dy = y < radius ? radius - y - 0.5f : (y >= size - radius ? y - (size - radius) + 0.5f : 0f);
                        float alpha = (dx > 0f && dy > 0f) ? Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f) : 1f;
                        pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                    }
                }
                tex.SetPixels(pixels);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), RoundedRectPngPath), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(RoundedRectPngPath, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(RoundedRectPngPath) is TextureImporter imp)
                {
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.spriteBorder = new Vector4(radius, radius, radius, radius);
                    imp.mipmapEnabled = false;
                    imp.SaveAndReimport();
                }
            }

            if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), RadialGlowPngPath)))
            {
                int size = 256;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color[] pixels = new Color[size * size];
                float half = size * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float nx = (x + 0.5f - half) / half;
                        float ny = (y + 0.5f - half) / half;
                        float d = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                        pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Pow(1f - d, 2.0f));
                    }
                }
                tex.SetPixels(pixels);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), RadialGlowPngPath), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(RadialGlowPngPath, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(RadialGlowPngPath) is TextureImporter imp)
                {
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.mipmapEnabled = false;
                    imp.SaveAndReimport();
                }
            }
        }

        private static void EnsureManifestExists()
        {
            var manifest = AssetDatabase.LoadAssetAtPath<PanahonAssetManifest>(ManifestPath);
            if (manifest == null || manifest.FullMapSprite == null || manifest.RolePortraits == null || manifest.RolePortraits.Count < 4)
            {
                EnsureManifestAndReturn();
            }
            else
            {
                EnsureUiShapeSprites();
            }
        }

        private static void EnsureFolder(string path)
        {
            string full = Path.Combine(Directory.GetCurrentDirectory(), path);
            if (!Directory.Exists(full))
            {
                Directory.CreateDirectory(full);
                AssetDatabase.Refresh();
            }
        }
    }
}
#endif
