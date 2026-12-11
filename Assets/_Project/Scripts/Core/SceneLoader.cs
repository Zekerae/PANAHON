using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Panahon.V2.Data;

namespace Panahon.V2.Core
{
    /// <summary>
    /// Handles exact-case scene transitions with EraTransition state integration and duplicate-load protection.
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        private bool isLoading;

        public bool IsLoading => isLoading;
        public string ActiveSceneName => SceneManager.GetActiveScene().name;

        public event Action<SceneId> OnSceneLoadStarted;
        public event Action<SceneId> OnSceneLoadCompleted;

        public bool LoadScene(SceneId targetScene, GameStateMachine stateMachine = null)
        {
            if (isLoading) return false;

            string sceneName = targetScene.ToSceneName();
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[SceneLoader] Scene '{sceneName}' is not registered in Build Settings!");
                return false;
            }

            StartCoroutine(LoadSceneRoutine(targetScene, sceneName, stateMachine));
            return true;
        }

        private IEnumerator LoadSceneRoutine(SceneId targetScene, string sceneName, GameStateMachine stateMachine)
        {
            isLoading = true;
            bool enteredEraTransition = stateMachine != null && stateMachine.TryTransitionTo(GameState.EraTransition, $"Loading {sceneName}");
            OnSceneLoadStarted?.Invoke(targetScene);

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (op == null)
            {
                if (enteredEraTransition && stateMachine != null)
                    stateMachine.TryTransitionTo(GameState.Exploring, "Scene load failed to start");
                isLoading = false;
                yield break;
            }

            while (!op.isDone)
            {
                yield return null;
            }

            if (enteredEraTransition && stateMachine != null)
            {
                stateMachine.TryTransitionTo(GameState.Exploring, $"Entered {sceneName}");
            }

            isLoading = false;
            OnSceneLoadCompleted?.Invoke(targetScene);
        }
    }
}
