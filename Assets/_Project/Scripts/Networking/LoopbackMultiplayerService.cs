using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Panahon.V2.Data;

namespace Panahon.V2.Networking
{
    /// <summary>
    /// In-process zero-latency IMultiplayerService implementation for solo, pass-and-play, AI sim, and EditMode tests.
    /// </summary>
    public class LoopbackMultiplayerService : IMultiplayerService
    {
        private readonly List<NetworkRosterEntry> roster = new List<NetworkRosterEntry>();
        private int actionSeq;

        public bool IsConnected { get; private set; }
        public bool IsOnline => false;
        public bool IsHost { get; private set; }
        public bool IsSpectator { get; private set; }
        public string RoomCode { get; private set; } = string.Empty;
        public int LocalPlayerId { get; private set; }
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

        public Task<string> HostRoomAsync(string playerName, OperativeRoleId roleId, CancellationToken ct = default)
        {
            roster.Clear();
            IsConnected = true;
            IsHost = true;
            IsSpectator = false;
            LocalPlayerId = 0;
            RoomCode = GenerateCode();

            roster.Add(new NetworkRosterEntry
            {
                PlayerId = 0,
                PlayerName = string.IsNullOrWhiteSpace(playerName) ? "Host Operative" : playerName.Trim(),
                RoleId = roleId,
                IsHost = true,
                IsReady = true,
                Connected = true
            });

            OnRoomCreated?.Invoke(RoomCode);
            OnRosterChanged?.Invoke(roster);
            return Task.FromResult(RoomCode);
        }

        public Task<IReadOnlyList<NetworkRosterEntry>> JoinRoomAsync(string roomCode, string playerName, OperativeRoleId roleId, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(roomCode))
            {
                OnError?.Invoke("Room code cannot be empty.");
                return Task.FromResult<IReadOnlyList<NetworkRosterEntry>>(roster);
            }

            roster.Clear();
            IsConnected = true;
            IsHost = false;
            IsSpectator = false;
            RoomCode = roomCode.Trim().ToUpperInvariant();
            LocalPlayerId = 1;

            roster.Add(new NetworkRosterEntry { PlayerId = 0, PlayerName = "Host Operative", RoleId = OperativeRoleId.Historian, IsHost = true, IsReady = true, Connected = true });
            roster.Add(new NetworkRosterEntry { PlayerId = 1, PlayerName = string.IsNullOrWhiteSpace(playerName) ? "Guest Operative" : playerName.Trim(), RoleId = roleId, IsHost = false, IsReady = false, Connected = true });

            OnRoomJoined?.Invoke(RoomCode, roster);
            OnRosterChanged?.Invoke(roster);
            return Task.FromResult<IReadOnlyList<NetworkRosterEntry>>(roster);
        }

        public Task SpectateRoomAsync(string roomCode, string observerName, CancellationToken ct = default)
        {
            IsConnected = true;
            IsHost = false;
            IsSpectator = true;
            RoomCode = string.IsNullOrWhiteSpace(roomCode) ? "OBSVR" : roomCode.Trim().ToUpperInvariant();
            LocalPlayerId = -1;
            OnRoomJoined?.Invoke(RoomCode, roster);
            return Task.CompletedTask;
        }

        public Task LeaveRoomAsync()
        {
            bool wasHost = IsHost;
            roster.Clear();
            IsConnected = false;
            IsHost = false;
            IsSpectator = false;
            RoomCode = string.Empty;
            OnRosterChanged?.Invoke(roster);
            if (wasHost) OnRoomClosed?.Invoke("Lobby closed.");
            return Task.CompletedTask;
        }

        public void SelectRole(OperativeRoleId roleId)
        {
            if (LocalPlayerId < 0 || LocalPlayerId >= roster.Count) return;
            roster[LocalPlayerId].RoleId = roleId;
            OnRosterChanged?.Invoke(roster);
        }

        public void SetReady(bool isReady)
        {
            if (LocalPlayerId < 0 || LocalPlayerId >= roster.Count) return;
            roster[LocalPlayerId].IsReady = isReady;
            OnRosterChanged?.Invoke(roster);
        }

        public Task StartMatchAsync(MatchLaunchContext launchContext)
        {
            OnMatchStarted?.Invoke(launchContext, null);
            return Task.CompletedTask;
        }

        public void SendAction(MultiplayerActionEnvelope action)
        {
            if (action == null) return;
            action.SequenceId = ++actionSeq;
            action.SentAtUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            OnActionReceived?.Invoke(action);
        }

        public void BroadcastStateSnapshot(MatchStateSnapshot snapshot)
        {
            if (snapshot == null) return;
            OnStateSnapshotReceived?.Invoke(snapshot);
        }

        public void SendChat(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var entry = (LocalPlayerId >= 0 && LocalPlayerId < roster.Count) ? roster[LocalPlayerId] : null;
            OnChatReceived?.Invoke(new ChatEnvelope
            {
                SenderId = LocalPlayerId,
                SenderName = entry != null ? entry.PlayerName : "Operative",
                RoleId = entry != null ? entry.RoleId : OperativeRoleId.Historian,
                IsSpectator = IsSpectator,
                Text = text.Trim(),
                SentAtUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
        }

        public void RequestSync() { }

        public void SimulateHostMigration(int newHostPlayerId)
        {
            for (int i = 0; i < roster.Count; i++)
            {
                roster[i].IsHost = roster[i].PlayerId == newHostPlayerId;
            }
            IsHost = LocalPlayerId == newHostPlayerId;
            OnHostMigrated?.Invoke(newHostPlayerId);
            OnRosterChanged?.Invoke(roster);
        }

        private static string GenerateCode()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            char[] buf = new char[5];
            var rng = new Random();
            for (int i = 0; i < 5; i++) buf[i] = chars[rng.Next(chars.Length)];
            return new string(buf);
        }
    }
}
