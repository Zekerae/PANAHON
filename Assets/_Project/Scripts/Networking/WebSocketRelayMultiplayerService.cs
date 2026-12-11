using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Panahon.V2.Data;

namespace Panahon.V2.Networking
{
    /// <summary>
    /// Crossplay ClientWebSocket implementation of IMultiplayerService supporting Windows, Linux, and Android IL2CPP.
    /// Compatible with LocalLanHostRelayService (ws://) and cloud Node server.js relays (wss://).
    /// All internal awaits use ConfigureAwait(false) to prevent UnitySynchronizationContext deadlocks.
    /// </summary>
    public sealed class WebSocketRelayMultiplayerService : IMultiplayerService, IDisposable
    {
        private readonly string relayUrl;
        private readonly string protocolVersionOverride;
        private readonly ConcurrentQueue<Action> mainThreadQueue = new ConcurrentQueue<Action>();
        private readonly List<NetworkRosterEntry> roster = new List<NetworkRosterEntry>();
        private readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);

        private ClientWebSocket socket;
        private CancellationTokenSource cts;
        private TaskCompletionSource<string> hostTcs;
        private TaskCompletionSource<IReadOnlyList<NetworkRosterEntry>> joinTcs;
        private int actionSeq;
        private string localPlayerName = "Operative";
        private OperativeRoleId localRole = OperativeRoleId.Historian;

        public bool IsConnected => socket != null && socket.State == WebSocketState.Open;
        public bool IsOnline => true;
        public bool IsHost { get; private set; }
        public bool IsSpectator { get; private set; }
        public string RoomCode { get; private set; } = string.Empty;
        public int LocalPlayerId { get; private set; } = -1;
        public IReadOnlyList<NetworkRosterEntry> Roster => roster;

        public event Action<string> OnRoomCreated;
        public event Action<string, IReadOnlyList<NetworkRosterEntry>> OnRoomJoined;
        public event Action<IReadOnlyList<NetworkRosterEntry>> OnRosterChanged;
        public event Action<MatchLaunchContext, MatchStateSnapshot> OnMatchStarted;
        public event Action<MultiplayerActionEnvelope> OnActionReceived;
        public event Action<MatchStateSnapshot> OnStateSnapshotReceived;
        public event Action<ChatEnvelope> OnChatReceived;
        public event Action<int> OnHostMigrated;
        public event Action<string> OnRoomClosed;
        public event Action<string> OnError;

        public WebSocketRelayMultiplayerService(string serverUrl, string protocolVersion = null)
        {
            relayUrl = string.IsNullOrWhiteSpace(serverUrl) ? "ws://127.0.0.1:3001" : serverUrl.Trim();
            protocolVersionOverride = string.IsNullOrWhiteSpace(protocolVersion) ? MultiplayerProtocol.ProtocolVersion : protocolVersion;
        }

        public void PumpMessages()
        {
            while (mainThreadQueue.TryDequeue(out var act))
            {
                act?.Invoke();
            }
        }

        public async Task<string> HostRoomAsync(string playerName, OperativeRoleId roleId, CancellationToken ct = default)
        {
            await EnsureConnectedAsync(ct).ConfigureAwait(false);
            localPlayerName = string.IsNullOrWhiteSpace(playerName) ? "Host Operative" : playerName.Trim();
            localRole = roleId;
            hostTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

            await SendEnvelopeAsync(new WireMessageEnvelope
            {
                type = "CREATE_ROOM",
                protocolVersion = protocolVersionOverride,
                playerName = localPlayerName,
                roleId = (int)roleId
            }, ct).ConfigureAwait(false);

            return await WaitWithTimeoutAsync(hostTcs.Task, 6000, ct).ConfigureAwait(false);
        }

        public async Task<IReadOnlyList<NetworkRosterEntry>> JoinRoomAsync(string roomCode, string playerName, OperativeRoleId roleId, CancellationToken ct = default)
        {
            await EnsureConnectedAsync(ct).ConfigureAwait(false);
            localPlayerName = string.IsNullOrWhiteSpace(playerName) ? "Guest Operative" : playerName.Trim();
            localRole = roleId;
            joinTcs = new TaskCompletionSource<IReadOnlyList<NetworkRosterEntry>>(TaskCreationOptions.RunContinuationsAsynchronously);

            await SendEnvelopeAsync(new WireMessageEnvelope
            {
                type = "JOIN_ROOM",
                protocolVersion = protocolVersionOverride,
                roomCode = (roomCode ?? string.Empty).Trim().ToUpperInvariant(),
                playerName = localPlayerName,
                roleId = (int)roleId
            }, ct).ConfigureAwait(false);

            return await WaitWithTimeoutAsync(joinTcs.Task, 6000, ct).ConfigureAwait(false);
        }

        public async Task SpectateRoomAsync(string roomCode, string observerName, CancellationToken ct = default)
        {
            await EnsureConnectedAsync(ct).ConfigureAwait(false);
            IsSpectator = true;
            RoomCode = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
            await SendEnvelopeAsync(new WireMessageEnvelope
            {
                type = "SPECTATE_ROOM",
                protocolVersion = protocolVersionOverride,
                roomCode = RoomCode,
                playerName = observerName,
                isSpectator = true
            }, ct).ConfigureAwait(false);
        }

        public async Task ReconnectAndSyncAsync(CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(RoomCode)) return;
            if (!IsConnected)
            {
                await EnsureConnectedAsync(ct).ConfigureAwait(false);
            }
            await SendEnvelopeAsync(new WireMessageEnvelope
            {
                type = "REJOIN_ROOM",
                protocolVersion = protocolVersionOverride,
                roomCode = RoomCode,
                playerId = LocalPlayerId,
                playerName = localPlayerName
            }, ct).ConfigureAwait(false);
            RequestSync();
        }

        public async Task LeaveRoomAsync()
        {
            if (IsConnected && !string.IsNullOrEmpty(RoomCode))
            {
                try
                {
                    await SendEnvelopeAsync(new WireMessageEnvelope { type = "LEAVE_ROOM", roomCode = RoomCode, playerId = LocalPlayerId }, CancellationToken.None).ConfigureAwait(false);
                }
                catch { }
            }
            CloseSocket();
            RoomCode = string.Empty;
            IsHost = false;
            IsSpectator = false;
            LocalPlayerId = -1;
            roster.Clear();
        }

        public void SelectRole(OperativeRoleId roleId)
        {
            localRole = roleId;
            if (!IsConnected) return;
            _ = SendEnvelopeAsync(new WireMessageEnvelope { type = "UPDATE_SLOT", roomCode = RoomCode, roleId = (int)roleId, isReady = false }, CancellationToken.None);
        }

        public void SetReady(bool isReady)
        {
            if (!IsConnected) return;
            _ = SendEnvelopeAsync(new WireMessageEnvelope { type = "UPDATE_SLOT", roomCode = RoomCode, roleId = (int)localRole, isReady = isReady }, CancellationToken.None);
        }

        public Task StartMatchAsync(MatchLaunchContext launchContext)
        {
            return SendEnvelopeAsync(new WireMessageEnvelope
            {
                type = "START_GAME",
                roomCode = RoomCode,
                payloadJson = WireProtocolCodec.SerializeLaunchContext(launchContext)
            }, CancellationToken.None);
        }

        public void SendAction(MultiplayerActionEnvelope action)
        {
            if (action == null || !IsConnected) return;
            action.SequenceId = ++actionSeq;
            action.SenderPlayerId = LocalPlayerId;
            action.SentAtUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            _ = SendEnvelopeAsync(new WireMessageEnvelope
            {
                type = "GAME_ACTION",
                roomCode = RoomCode,
                playerId = LocalPlayerId,
                payloadJson = WireProtocolCodec.SerializeAction(action)
            }, CancellationToken.None);
        }

        public void BroadcastStateSnapshot(MatchStateSnapshot snapshot)
        {
            if (snapshot == null || !IsConnected || !IsHost) return;
            _ = SendEnvelopeAsync(new WireMessageEnvelope
            {
                type = "STATE_UPDATE",
                roomCode = RoomCode,
                payloadJson = WireProtocolCodec.SerializeSnapshot(snapshot)
            }, CancellationToken.None);
        }

        public void SendChat(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || !IsConnected) return;
            _ = SendEnvelopeAsync(new WireMessageEnvelope
            {
                type = "CHAT_MESSAGE",
                roomCode = RoomCode,
                playerId = LocalPlayerId,
                playerName = localPlayerName,
                roleId = (int)localRole,
                text = text.Trim()
            }, CancellationToken.None);
        }

        public void RequestSync()
        {
            if (!IsConnected) return;
            _ = SendEnvelopeAsync(new WireMessageEnvelope { type = "REQUEST_SYNC", roomCode = RoomCode, playerId = LocalPlayerId }, CancellationToken.None);
        }

        public void Dispose() => CloseSocket();

        private async Task EnsureConnectedAsync(CancellationToken ct)
        {
            if (IsConnected) return;
            CloseSocket();
            cts = new CancellationTokenSource();
            socket = new ClientWebSocket();
            await socket.ConnectAsync(new Uri(relayUrl), ct).ConfigureAwait(false);
            _ = Task.Run(() => ReceiveLoopAsync(cts.Token));
            _ = Task.Run(() => HeartbeatLoopAsync(cts.Token));
        }

        private void CloseSocket()
        {
            if (cts != null) { try { cts.Cancel(); } catch { } cts = null; }
            if (socket != null) { try { socket.Dispose(); } catch { } socket = null; }
        }

        private async Task HeartbeatLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested && IsConnected)
            {
                try
                {
                    await Task.Delay(20000, token).ConfigureAwait(false);
                    if (IsConnected) await SendEnvelopeAsync(new WireMessageEnvelope { type = "PING" }, token).ConfigureAwait(false);
                }
                catch { break; }
            }
        }

        private async Task ReceiveLoopAsync(CancellationToken token)
        {
            byte[] buffer = new byte[8192];
            try
            {
                while (!token.IsCancellationRequested && IsConnected)
                {
                    using (var ms = new MemoryStream())
                    {
                        WebSocketReceiveResult result;
                        do
                        {
                            result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token).ConfigureAwait(false);
                            if (result.MessageType == WebSocketMessageType.Close) return;
                            ms.Write(buffer, 0, result.Count);
                        }
                        while (!result.EndOfMessage);

                        string json = Encoding.UTF8.GetString(ms.ToArray());
                        HandleIncomingJson(json);
                    }
                }
            }
            catch
            {
                // Clean disconnect
            }
        }

        private void HandleIncomingJson(string json)
        {
            var msg = WireProtocolCodec.DeserializeEnvelope(json);
            if (msg == null || string.IsNullOrEmpty(msg.type)) return;

            switch (msg.type)
            {
                case "ROOM_CREATED":
                    RoomCode = msg.roomCode;
                    LocalPlayerId = msg.playerId;
                    IsHost = true;
                    UpdateRoster(msg.players);
                    hostTcs?.TrySetResult(RoomCode);
                    Enqueue(() => { OnRoomCreated?.Invoke(RoomCode); OnRosterChanged?.Invoke(roster); });
                    break;

                case "ROOM_JOINED":
                    RoomCode = msg.roomCode;
                    LocalPlayerId = msg.playerId;
                    IsHost = false;
                    UpdateRoster(msg.players);
                    joinTcs?.TrySetResult(roster);
                    Enqueue(() => { OnRoomJoined?.Invoke(RoomCode, roster); OnRosterChanged?.Invoke(roster); });
                    break;

                case "ROSTER_UPDATE":
                    UpdateRoster(msg.players);
                    Enqueue(() => OnRosterChanged?.Invoke(roster));
                    break;

                case "ROOM_REJOINED":
                    RoomCode = msg.roomCode;
                    LocalPlayerId = msg.playerId;
                    UpdateRoster(msg.players);
                    var rejoinSnap = WireProtocolCodec.DeserializeSnapshot(msg.payloadJson);
                    Enqueue(() =>
                    {
                        OnRosterChanged?.Invoke(roster);
                        if (rejoinSnap != null) OnStateSnapshotReceived?.Invoke(rejoinSnap);
                    });
                    break;

                case "HOST_MIGRATED":
                    UpdateRoster(msg.players);
                    IsHost = (LocalPlayerId == msg.playerId);
                    int newHost = msg.playerId;
                    Enqueue(() => { OnHostMigrated?.Invoke(newHost); OnRosterChanged?.Invoke(roster); });
                    break;

                case "GAME_START":
                    var launch = WireProtocolCodec.DeserializeLaunchContext(msg.payloadJson);
                    Enqueue(() => OnMatchStarted?.Invoke(launch, null));
                    break;

                case "GAME_ACTION":
                    var action = WireProtocolCodec.DeserializeAction(msg.payloadJson);
                    if (action != null) Enqueue(() => OnActionReceived?.Invoke(action));
                    break;

                case "STATE_UPDATE":
                    var snap = WireProtocolCodec.DeserializeSnapshot(msg.payloadJson);
                    if (snap != null) Enqueue(() => OnStateSnapshotReceived?.Invoke(snap));
                    break;

                case "CHAT_MESSAGE":
                    var chat = new ChatEnvelope
                    {
                        SenderId = msg.playerId,
                        SenderName = msg.playerName,
                        RoleId = (OperativeRoleId)msg.roleId,
                        IsSpectator = msg.isSpectator,
                        Text = msg.text,
                        SentAtUtcMs = msg.timestampUtcMs
                    };
                    Enqueue(() => OnChatReceived?.Invoke(chat));
                    break;

                case "ROOM_CLOSED":
                    string closeMsg = msg.message;
                    Enqueue(() => OnRoomClosed?.Invoke(closeMsg));
                    break;

                case "ERROR":
                    string errMsg = msg.message;
                    hostTcs?.TrySetException(new InvalidOperationException(errMsg));
                    joinTcs?.TrySetException(new InvalidOperationException(errMsg));
                    Enqueue(() => OnError?.Invoke(errMsg));
                    break;
            }
        }

        private void UpdateRoster(List<NetworkRosterEntry> incoming)
        {
            if (incoming == null) return;
            roster.Clear();
            roster.AddRange(incoming);
        }

        private void Enqueue(Action act) => mainThreadQueue.Enqueue(act);

        private async Task SendEnvelopeAsync(WireMessageEnvelope env, CancellationToken ct)
        {
            if (!IsConnected) return;
            byte[] bytes = Encoding.UTF8.GetBytes(WireProtocolCodec.SerializeEnvelope(env));
            await sendLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                if (IsConnected)
                {
                    await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct).ConfigureAwait(false);
                }
            }
            finally
            {
                sendLock.Release();
            }
        }

        private static async Task<T> WaitWithTimeoutAsync<T>(Task<T> task, int timeoutMs, CancellationToken ct)
        {
            var delay = Task.Delay(timeoutMs, ct);
            var completed = await Task.WhenAny(task, delay).ConfigureAwait(false);
            if (completed != task) throw new TimeoutException("Multiplayer relay request timed out.");
            return await task.ConfigureAwait(false);
        }
    }
}
