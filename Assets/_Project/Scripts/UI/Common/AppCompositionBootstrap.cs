using UnityEngine;
using UnityEngine.EventSystems;
using Panahon.V2.Audio;
using Panahon.V2.Core;
using Panahon.V2.Networking;

namespace Panahon.V2.UI
{
    /// <summary>
    /// Composition root guaranteeing persistent Core, Audio, Networking services, and an InputSystem-ready EventSystem
    /// across Boot and standalone scenes.
    /// </summary>
    public static class AppCompositionBootstrap
    {
        public static ServiceContainer EnsureInitialized()
        {
            ServiceContainer container = ServiceContainer.EnsureInitialized();

            if (!container.TryGetService<AudioService>(out var audio) || audio == null)
            {
                audio = container.GetComponent<AudioService>() ?? container.gameObject.AddComponent<AudioService>();
                var catalog = container.Registry != null ? container.Registry.AudioCatalog : null;
                audio.Initialize(catalog, container.Settings);
                container.RegisterService(audio);
            }

            if (!container.TryGetService<MultiplayerServiceRouter>(out var netRouter) || netRouter == null)
            {
                netRouter = container.GetComponent<MultiplayerServiceRouter>() ?? container.gameObject.AddComponent<MultiplayerServiceRouter>();
                container.RegisterService(netRouter);
                container.RegisterService<IMultiplayerService>(netRouter.Active);
            }

            if (!container.TryGetService<TimeWarpTransitionOverlay>(out var warpFx) || warpFx == null)
            {
                warpFx = container.GetComponent<TimeWarpTransitionOverlay>() ?? container.gameObject.AddComponent<TimeWarpTransitionOverlay>();
                container.RegisterService(warpFx);
            }

            EnsureEventSystem();
            return container;
        }

        public static void EnsureEventSystem()
        {
            var es = Object.FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<EventSystem>();
            }

            var standalone = es.GetComponent<StandaloneInputModule>();
            System.Type newInputModule = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (newInputModule != null)
            {
                if (es.GetComponent(newInputModule) == null)
                {
                    if (standalone != null) Object.Destroy(standalone);
                    es.gameObject.AddComponent(newInputModule);
                }
            }
            else if (standalone == null)
            {
                es.gameObject.AddComponent<StandaloneInputModule>();
            }
        }
    }
}
