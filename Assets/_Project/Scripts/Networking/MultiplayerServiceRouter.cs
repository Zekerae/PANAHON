using System.Threading.Tasks;
using UnityEngine;
using Panahon.V2.Data;

namespace Panahon.V2.Networking
{
    /// <summary>
    /// Persistent transport router on DontDestroyOnLoad ServiceContainer.
    /// Pumps WebSocket main-thread messages and manages optional embedded LocalLanHostRelayService.
    /// </summary>
    public class MultiplayerServiceRouter : MonoBehaviour
    {
        private IMultiplayerService activeService;
        private LocalLanHostRelayService embeddedLanRelay;

        public IMultiplayerService Active
        {
            get
            {
                if (activeService == null) activeService = new LoopbackMultiplayerService();
                return activeService;
            }
        }

        public LocalLanHostRelayService EmbeddedLanRelay => embeddedLanRelay;

        private void Update()
        {
            if (activeService is WebSocketRelayMultiplayerService ws)
            {
                ws.PumpMessages();
            }
        }

        private void OnDestroy()
        {
            DisposeActive();
        }

        public void UseLoopback()
        {
            DisposeActive();
            activeService = new LoopbackMultiplayerService();
        }

        public WebSocketRelayMultiplayerService UseWebSocketRelay(string relayUrl)
        {
            DisposeActive();
            var ws = new WebSocketRelayMultiplayerService(relayUrl);
            activeService = ws;
            return ws;
        }

        public async Task<string> HostLocalLanMatchAsync(string playerName, OperativeRoleId roleId, int port = 3001)
        {
            DisposeActive();
            embeddedLanRelay = new LocalLanHostRelayService();
            embeddedLanRelay.Start(port);

            var ws = new WebSocketRelayMultiplayerService(embeddedLanRelay.LocalWsUrl);
            activeService = ws;
            return await ws.HostRoomAsync(playerName, roleId);
        }

        public void SetService(IMultiplayerService service)
        {
            if (service != null) activeService = service;
        }

        private void DisposeActive()
        {
            if (activeService is WebSocketRelayMultiplayerService ws) ws.Dispose();
            if (embeddedLanRelay != null)
            {
                embeddedLanRelay.Dispose();
                embeddedLanRelay = null;
            }
        }
    }
}
