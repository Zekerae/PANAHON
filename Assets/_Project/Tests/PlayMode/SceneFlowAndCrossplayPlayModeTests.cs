using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Panahon.V2.Audio;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Camera;
using Panahon.V2.Networking;
using Panahon.V2.UI;
using Panahon.V2.UI.Gameplay;
using Panahon.V2.UI.Summary;

namespace Panahon.V2.Tests.PlayMode
{
    public class SceneFlowAndCrossplayPlayModeTests
    {
        [UnityTest]
        public IEnumerator BootToMainMenu_InitializesPersistentServicesAndLoadsCleanly()
        {
            SceneManager.LoadScene("Boot", LoadSceneMode.Single);
            yield return null;

            float elapsed = 0f;
            while (SceneManager.GetActiveScene().name != "MainMenu" && elapsed < 4f)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
            Assert.IsNotNull(ServiceContainer.Instance);
            Assert.IsNotNull(ServiceContainer.Instance.Registry);
            Assert.IsTrue(ServiceContainer.Instance.TryGetService<AudioService>(out var audio) && audio != null);
            Assert.IsTrue(ServiceContainer.Instance.TryGetService<MultiplayerServiceRouter>(out var net) && net != null);
            Assert.IsTrue(ServiceContainer.Instance.TryGetService<TimeWarpTransitionOverlay>(out var warp) && warp != null);
        }

        [UnityTest]
        public IEnumerator AllFourEraScenes_RunStandaloneInIsolationWithCameraAndSafeArea()
        {
            string[] eraScenes = { "Gameplay_Spanish", "Gameplay_American", "Gameplay_Japanese", "Gameplay_Myth" };
            foreach (string sceneName in eraScenes)
            {
                SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
                yield return null;
                yield return null;

                Assert.AreEqual(sceneName, SceneManager.GetActiveScene().name);
                Assert.IsNotNull(Object.FindAnyObjectByType<EraSceneBootstrap>(), $"{sceneName} missing EraSceneBootstrap");
                Assert.IsNotNull(Object.FindAnyObjectByType<PerspectiveCameraRig>(), $"{sceneName} missing PerspectiveCameraRig");
                Assert.IsNotNull(Object.FindAnyObjectByType<SafeAreaPanel>(), $"{sceneName} missing SafeAreaPanel");
                Assert.IsNotNull(Object.FindAnyObjectByType<MatchStateSynchronizer>(), $"{sceneName} missing MatchStateSynchronizer");
            }
        }

        [UnityTest]
        public IEnumerator PerspectiveCameraRig_Rotates90DegreesAndReleasesLock()
        {
            SceneManager.LoadScene("Gameplay_Spanish", LoadSceneMode.Single);
            yield return null;
            yield return null;

            var rig = Object.FindAnyObjectByType<PerspectiveCameraRig>();
            Assert.IsNotNull(rig);
            CardinalView before = rig.ActiveView;

            Assert.IsTrue(rig.RotateRight());
            Assert.AreEqual(GameState.CameraRotating, ServiceContainer.Instance.StateMachine.CurrentState);

            float wait = 0f;
            while (rig.IsRotating && wait < 2f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(PerspectiveCameraMath.RotateView(before, 1), rig.ActiveView);
            Assert.AreEqual(GameState.Exploring, ServiceContainer.Instance.StateMachine.CurrentState);
        }

        [UnityTest]
        public IEnumerator TimeWarpTransitionOverlay_PlaysVfxAndTransitionsEraScene()
        {
            SceneManager.LoadScene("Gameplay_Spanish", LoadSceneMode.Single);
            yield return null;
            yield return null;

            var container = ServiceContainer.Instance;
            Assert.IsTrue(container.TryGetService<TimeWarpTransitionOverlay>(out var warpFx));
            container.TryGetService<AudioService>(out var audio);

            var fromEra = container.Registry.GetEra(EraId.Spanish);
            var toEra = container.Registry.GetEra(EraId.Japanese);

            warpFx.PlayTimeGateWarp(fromEra, toEra, container.SceneLoader, audio,
                () => container.SceneLoader.LoadScene(SceneId.Gameplay_Japanese, container.StateMachine));

            Assert.IsTrue(warpFx.IsPlaying);

            float wait = 0f;
            while (warpFx.IsPlaying && wait < 5f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsFalse(warpFx.IsPlaying);
            Assert.AreEqual("Gameplay_Japanese", SceneManager.GetActiveScene().name);
            Assert.AreEqual(GameState.Exploring, container.StateMachine.CurrentState);
        }

        [UnityTest]
        public IEnumerator PerspectiveCameraRig_DestroyedMidRotation_ReleasesStateLock()
        {
            SceneManager.LoadScene("Gameplay_Spanish", LoadSceneMode.Single);
            yield return null;
            yield return null;

            var rig = Object.FindAnyObjectByType<PerspectiveCameraRig>();
            Assert.IsNotNull(rig);
            Assert.IsTrue(rig.RotateRight());
            Assert.AreEqual(GameState.CameraRotating, ServiceContainer.Instance.StateMachine.CurrentState);

            Object.Destroy(rig.gameObject);
            yield return null;
            yield return null;

            Assert.AreEqual(GameState.Exploring, ServiceContainer.Instance.StateMachine.CurrentState,
                "Destroying the rig mid-rotation (era scene unload) must release the CameraRotating lock.");
        }

        [UnityTest]
        public IEnumerator MatchSummary_RunsStandaloneWithMockSnapshot()
        {
            SceneManager.LoadScene("MatchSummary", LoadSceneMode.Single);
            yield return null;
            yield return null;

            Assert.AreEqual("MatchSummary", SceneManager.GetActiveScene().name);
            Assert.IsNotNull(Object.FindAnyObjectByType<MatchSummarySceneController>());
        }
    }
}
