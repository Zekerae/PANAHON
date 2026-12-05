using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Panahon.V2.Data;

namespace Panahon.V2.Networking
{
    /// <summary>
    /// Decoupled transport contract for Windows, Linux, Android crossplay & offline loopback.
    /// </summary>
    public interface IMultiplayerService
    {
        bool IsConnected { get; }
        bool IsOnline { get; }
        bool IsHost { get; }
        bool IsSpectator { get; }
        string RoomCode { get; }
        int LocalPlayerId { get; }
        IReadOnlyList<NetworkRosterEntry> Roster { get; }

        Task<string> HostRoomAsync(string playerName, OperativeRoleId roleId, CancellationToken ct = default);
        Task<IReadOnlyList<NetworkRosterEntry>> JoinRoomAsync(string roomCode, string playerName, OperativeRoleId roleId, CancellationToken ct = default);
        Task SpectateRoomAsync(string roomCode, string observerName, CancellationToken ct = default);
        Task LeaveRoomAsync();
        void SelectRole(OperativeRoleId roleId);
        void SetReady(bool isReady);
        Task StartMatchAsync(MatchLaunchContext launchContext);
        void SendAction(MultiplayerActionEnvelope action);
        void BroadcastStateSnapshot(MatchStateSnapshot snapshot);
        void SendChat(string text);
        void RequestSync();

        event Action<string> OnRoomCreated;
        event Action<string, IReadOnlyList<NetworkRosterEntry>> OnRoomJoined;
        event Action<IReadOnlyList<NetworkRosterEntry>> OnRosterChanged;
        event Action<MatchLaunchContext, MatchStateSnapshot> OnMatchStarted;
        event Action<MultiplayerActionEnvelope> OnActionReceived;
        event Action<MatchStateSnapshot> OnStateSnapshotReceived;
        event Action<ChatEnvelope> OnChatReceived;
        event Action<int> OnHostMigrated;
        event Action<string> OnRoomClosed;
        event Action<string> OnError;
    }
}
