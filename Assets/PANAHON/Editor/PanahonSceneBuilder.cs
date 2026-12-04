#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Panahon.Core;
using Panahon.Data;
using Panahon.Networking;
using Panahon.UI;
using Panahon.UI.MainMenu;

namespace Panahon.Editor
{
    public static class PanahonSceneBuilder
    {
        [MenuItem("Tools/P.A.N.A.H.O.N./Generate Web-Based Scene (Current Scene)", false, 0)]
        [MenuItem("Tools/P.A.N.A.H.O.N./Generate Complete Multiplayer 2.5D Scene", false, 2)]
        public static void GenerateCompleteScene()
        {
            Debug.Log("[PANAHON] Generating Web-Based PANAHON: Chrono Shift Scene...");

            CleanupExistingObjects();
            SetupCamera();
            PanahonAssetManifest manifest = PanahonWebAssetManifestSync.EnsureManifestAndReturn();
            SetupNetworking();

            GameObject canvasObj = new GameObject("PANAHON_Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            WebGameBoardController webBoard = WebGameBoardBuilder.BuildWebGameplayHUD(canvas, manifest);
            MainMenuManager menuMgr = MainMenuUIBuilder.BuildMenuHierarchy(canvas, webBoard.gameObject, manifest != null ? manifest.ToMainMenuRefs() : null);
            HowToPlayUI manual = canvasObj.GetComponentInChildren<HowToPlayUI>(true);
            webBoard.SetExternalReferences(manual, menuMgr);

            GameObject gmObj = new GameObject("GameManager");
            gmObj.AddComponent<GameManager>();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();

            Debug.Log("[PANAHON] Web-Based Scene Generation SUCCESSFUL! Scene saved.");
            EditorUtility.DisplayDialog(
                "PANAHON: Chrono Shift Ready",
                "Generated the Web-Based PANAHON scene!\n\n" +
                "• New Title Screen & Custom / Online Lobbies\n" +
                "• Full Map.png board with 99 winding-road tiles\n" +
                "• Castaway Dossiers, Portraits & BgMusic.mp3\n\n" +
                "Press PLAY to test!",
                "Let's Play!");
        }

        private static void CleanupExistingObjects()
        {
            string[] oldNames =
            {
                "=== GAME BOARD ===",
                "TabletopSurface",
                "PANAHON_Canvas",
                "PANAHON_MainMenuCanvas",
                "CardDatabase",
                "DeckManager",
                "TimelineManager",
                "ParadoxManager",
                "ScoreManager",
                "TurnManager",
                "NetworkManager",
                "GameManager",
                "PanahonAudioManager",
                "EventSystem"
            };

            foreach (string objName in oldNames)
            {
                GameObject existing = GameObject.Find(objName);
                while (existing != null)
                {
                    Object.DestroyImmediate(existing);
                    existing = GameObject.Find(objName);
                }
            }
        }

        private static void SetupCamera()
        {
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                mainCam = camObj.AddComponent<Camera>();
                camObj.AddComponent<AudioListener>();
                camObj.tag = "MainCamera";
            }

            mainCam.orthographic = true;
            mainCam.orthographicSize = 5f;
            mainCam.transform.position = new Vector3(0f, 0f, -10f);
            mainCam.transform.rotation = Quaternion.identity;
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color(0.039f, 0.039f, 0.071f, 1f);
        }

        private static void SetupNetworking()
        {
            GameObject netObj = new GameObject("NetworkManager");
            NetworkManager netMgr = netObj.AddComponent<NetworkManager>();

            var config = UnityEngine.Resources.Load<PhotonFusionConfig>("PhotonFusionConfig");
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<PhotonFusionConfig>();
                System.IO.Directory.CreateDirectory("Assets/PANAHON/Resources");
                AssetDatabase.CreateAsset(config, "Assets/PANAHON/Resources/PhotonFusionConfig.asset");
                AssetDatabase.SaveAssets();
            }
            netMgr.SetConfig(config);
            netObj.AddComponent<NetworkTurnSync>();
        }
    }
}
#endif
