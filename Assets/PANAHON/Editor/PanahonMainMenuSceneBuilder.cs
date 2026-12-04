#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Panahon.Data;
using Panahon.UI.MainMenu;

namespace Panahon.Editor
{
    public static class PanahonMainMenuSceneBuilder
    {
        public const string MainMenuScenePath = "Assets/PANAHON/Scenes/MainMenu.unity";

        [MenuItem("Tools/P.A.N.A.H.O.N./Build Main Menu Scene", false, 1)]
        public static void BuildMainMenuSceneInteractive()
        {
            BuildMainMenuScene(showDialog: true);
        }

        /// <summary>
        /// Batchmode entry point: imports assets, builds MainMenu.unity, and updates Build Settings.
        /// </summary>
        public static void BuildMainMenuSceneBatch()
        {
            PanahonAssetImporter.ReimportAllGameAssets();
            BuildMainMenuScene(showDialog: false);
        }

        public static void BuildMainMenuScene(bool showDialog)
        {
            EnsureFolderExists("Assets/PANAHON/Scenes");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera + AudioListener
            GameObject camObj = new GameObject("Main Camera");
            Camera cam = camObj.AddComponent<Camera>();
            camObj.AddComponent<AudioListener>();
            camObj.tag = "MainCamera";
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.039f, 0.039f, 0.071f, 1f);

            // Canvas
            GameObject canvasObj = new GameObject("PANAHON_MainMenuCanvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            // Load imported GameAssets
            MainMenuAssetRefs assets = LoadAssetRefs();

            // Build Menu Hierarchy
            MainMenuUIBuilder.BuildMenuHierarchy(canvas, gameplayHUD: null, assets: assets);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            RegisterSceneInBuildSettings(MainMenuScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[PANAHON] Main Menu scene built and saved to {MainMenuScenePath}");
            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "PANAHON Main Menu Ready",
                    $"Main Menu scene generated at:\n{MainMenuScenePath}\n\nPress PLAY to test the Title Screen, Custom Lobby, Online Lobby, Field Manual, Settings, and Audio!",
                    "Awesome");
            }
        }

        private static MainMenuAssetRefs LoadAssetRefs()
        {
            var manifest = PanahonWebAssetManifestSync.EnsureManifestAndReturn();
            if (manifest != null)
            {
                return manifest.ToMainMenuRefs();
            }

            var refs = new MainMenuAssetRefs
            {
                LogoSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/PANAHON/GameAssets/Branding/panahon_chrono_shift_logo.png"),
                MapBackground = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/PANAHON/GameAssets/Map/Full Map.png"),
                BgMusic = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/PANAHON/GameAssets/Audio/BgMusic.mp3"),
                EnergyIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/PANAHON/GameAssets/Metrics/ENERGY.png"),
                ParadoxIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/PANAHON/GameAssets/Metrics/PARADOX METER.jpeg"),
                RolePortraits = new List<Sprite>()
            };

            foreach (var role in CastawayRoleCatalog.AllRoles)
            {
                Sprite portrait = AssetDatabase.LoadAssetAtPath<Sprite>(role.PortraitAssetPath);
                refs.RolePortraits.Add(portrait);
            }

            return refs;
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            var existing = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            existing.RemoveAll(s => s.path == scenePath);
            existing.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = existing.ToArray();
        }

        private static void EnsureFolderExists(string assetFolderPath)
        {
            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetFolderPath);
            if (!Directory.Exists(fullPath))
            {
                Directory.CreateDirectory(fullPath);
                AssetDatabase.Refresh();
            }
        }
    }
}
#endif
