using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Panahon.V2.Data;

namespace Panahon.V2.Networking
{
    /// <summary>
    /// Cross-platform RFC 6455 WebSocket LAN relay built strictly on System.Net.Sockets.TcpListener
    /// (works identically on Windows, Linux, and Android IL2CPP without HttpListener).
    /// </summary>
    public sealed class LocalLanHostRelayService : IDisposable
    {
        private sealed class ClientPeer
        {
            public TcpClient Tcp;
            public NetworkStream Stream;
            public readonly SemaphoreSlim SendLock = new SemaphoreSlim(1, 1);
            public string RoomCode;
            public int PlayerId = -1;
            public string PlayerName;
            public OperativeRoleId RoleId;
            public bool IsSpectator;
            public bool IsReady;
            public bool Connected = true;
        }

        private sealed class RoomState
        {
            public string Code;
            public int HostPlayerId;
            public bool MatchStarted;
            public string LatestSnapshotJson = string.Empty;
            public readonly List<ClientPeer> Peers = new List<ClientPeer>();
        }

        private TcpListener listener;
        private CancellationTokenSource cts;
        private readonly object roomsLock = new object();
        private readonly Dictionary<string, RoomState> rooms = new Dictionary<string, RoomState>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentBag<ClientPeer> allPeers = new ConcurrentBag<ClientPeer>();

        public int BoundPort { get; private set; }
        public bool IsRunning => listener != null && cts != null && !cts.IsCancellationRequested;
        public string LocalWsUrl => $"ws://127.0.0.1:{BoundPort}";

        public void Start(int port = 3001)
        {
            if (IsRunning) return;
            cts = new CancellationTokenSource();
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            BoundPort = ((IPEndPoint)listener.LocalEndpoint).Port;
            Task.Run(() => AcceptLoopAsync(cts.Token));
        }

        public void Stop()
        {
            if (cts != null)
            {
                try { cts.Cancel(); } catch { }
            }
            if (listener != null)
            {
                try { listener.Stop(); } catch { }
                listener = null;
            }
            while (allPeers.TryTake(out var peer))
            {
                try { peer.Tcp?.Close(); } catch { }
            }
            lock (roomsLock) rooms.Clear();
        }

        public void Dispose() => Stop();

        private async Task AcceptLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient tcp;
                try
                {
                    tcp = await listener.AcceptTcpClientAsync();
                }
                catch
                {
                    break;
                }

                var peer = new ClientPeer { Tcp = tcp, Stream = tcp.GetStream() };
                allPeers.Add(peer);
                _ = Task.Run(() => HandlePeerAsync(peer, token), token);
            }
        }

        private async Task HandlePeerAsync(ClientPeer peer, CancellationToken token)
        {
            try
            {
                if (!await PerformWebSocketHandshakeAsync(peer.Stream, token))
                {
                    peer.Tcp.Close();
                    return;
                }

                while (!token.IsCancellationRequested && peer.Tcp.Connected)
                {
                    string text = await ReadTextFrameAsync(peer.Stream, token);
                    if (text == null) break;
                    await ProcessMessageAsync(peer, text);
                }
            }
            catch
            {
                // Clean disconnect path handled in finally
            }
            finally
            {
                await HandlePeerDisconnectAsync(peer);
                try { peer.Tcp.Close(); } catch { }
            }
        }

        private async Task ProcessMessageAsync(ClientPeer peer, string rawJson)
        {
            var msg = WireProtocolCodec.DeserializeEnvelope(rawJson);
            if (msg == null || string.IsNullOrEmpty(msg.type)) return;

            if (msg.type == "PING")
            {
                await SendAsync(peer, new WireMessageEnvelope { type = "PONG" });
                return;
            }

            if ((msg.type == "CREATE_ROOM" || msg.type == "JOIN_ROOM") && !WireProtocolCodec.IsProtocolCompatible(msg.protocolVersion))
            {
                await SendAsync(peer, new WireMessageEnvelope
                {
                    type = "ERROR",
                    message = $"Protocol version mismatch (client={msg.protocolVersion}, host={MultiplayerProtocol.ProtocolVersion})."
                });
                return;
            }

            switch (msg.type)
            {
                case "CREATE_ROOM":
                {
                    string code = string.IsNullOrWhiteSpace(msg.roomCode) ? GenerateCode() : msg.roomCode.Trim().ToUpperInvariant();
                    RoomState room;
                    List<NetworkRosterEntry> roster;
                    lock (roomsLock)
                    {
                        room = new RoomState { Code = code, HostPlayerId = 0 };
                        peer.RoomCode = code;
                        peer.PlayerId = 0;
                        peer.PlayerName = string.IsNullOrWhiteSpace(msg.playerName) ? "Host" : msg.playerName.Trim();
                        peer.RoleId = (OperativeRoleId)msg.roleId;
                        peer.IsReady = true;
                        peer.Connected = true;
                        room.Peers.Add(peer);
                        rooms[code] = room;
                        roster = BuildRoster(room);
                    }
                    await SendAsync(peer, new WireMessageEnvelope { type = "ROOM_CREATED", roomCode = code, playerId = 0, players = roster });
                    break;
                }

                case "JOIN_ROOM":
                {
                    string code = (msg.roomCode ?? string.Empty).Trim().ToUpperInvariant();
                    RoomState room = null;
                    string err = null;
                    List<NetworkRosterEntry> roster = null;
                    int assignedId = -1;

                    lock (roomsLock)
                    {
                        if (!rooms.TryGetValue(code, out room))
                        {
                            err = $"Room {code} not found.";
                        }
                        else
                        {
                            int activeCount = 0;
                            var usedIds = new HashSet<int>();
                            foreach (var p in room.Peers)
                            {
                                if (!p.IsSpectator)
                                {
                                    activeCount++;
                                    usedIds.Add(p.PlayerId);
                                }
                            }

                            if (activeCount >= 4)
                            {
                                err = "Room is full (max 4 operatives).";
                            }
                            else
                            {
                                assignedId = 0;
                                while (usedIds.Contains(assignedId)) assignedId++;
                                peer.RoomCode = code;
                                peer.PlayerId = assignedId;
                                peer.PlayerName = string.IsNullOrWhiteSpace(msg.playerName) ? $"Operative {assignedId + 1}" : msg.playerName.Trim();
                                peer.RoleId = (OperativeRoleId)msg.roleId;
                                peer.IsReady = false;
                                peer.Connected = true;
                                room.Peers.Add(peer);
                                roster = BuildRoster(room);
                            }
                        }
                    }

                    if (err != null)
                    {
                        await SendAsync(peer, new WireMessageEnvelope { type = "ERROR", message = err });
                        return;
                    }

                    await SendAsync(peer, new WireMessageEnvelope { type = "ROOM_JOINED", roomCode = code, playerId = assignedId, players = roster });
                    await BroadcastAsync(room, new WireMessageEnvelope { type = "ROSTER_UPDATE", roomCode = code, players = roster }, exclude: peer);
                    break;
                }

                case "REJOIN_ROOM":
                {
                    string code = (msg.roomCode ?? string.Empty).Trim().ToUpperInvariant();
                    RoomState room;
                    string snap = string.Empty;
                    List<NetworkRosterEntry> roster = null;
                    lock (roomsLock)
                    {
                        if (!rooms.TryGetValue(code, out room)) return;
                        peer.RoomCode = code;
                        peer.PlayerId = msg.playerId >= 0 ? msg.playerId : 1;
                        peer.PlayerName = string.IsNullOrWhiteSpace(msg.playerName) ? $"Operative {peer.PlayerId + 1}" : msg.playerName;
                        peer.Connected = true;
                        if (!room.Peers.Contains(peer)) room.Peers.Add(peer);
                        snap = room.LatestSnapshotJson;
                        roster = BuildRoster(room);
                    }
                    await SendAsync(peer, new WireMessageEnvelope
                    {
                        type = "ROOM_REJOINED",
                        roomCode = code,
                        playerId = peer.PlayerId,
                        payloadJson = snap,
                        players = roster
                    });
                    break;
                }

                case "UPDATE_SLOT":
                {
                    RoomState room = GetRoom(peer.RoomCode);
                    if (room == null) return;
                    List<NetworkRosterEntry> roster;
                    lock (roomsLock)
                    {
                        peer.RoleId = (OperativeRoleId)msg.roleId;
                        peer.IsReady = msg.isReady;
                        roster = BuildRoster(room);
                    }
                    await BroadcastAsync(room, new WireMessageEnvelope { type = "ROSTER_UPDATE", roomCode = room.Code, players = roster });
                    break;
                }

                case "START_GAME":
                {
                    RoomState room = GetRoom(peer.RoomCode);
                    if (room == null) return;
                    lock (roomsLock) room.MatchStarted = true;
                    await BroadcastAsync(room, new WireMessageEnvelope
                    {
                        type = "GAME_START",
                        roomCode = room.Code,
                        payloadJson = msg.payloadJson
                    });
                    break;
                }

                case "GAME_ACTION":
                {
                    RoomState room = GetRoom(peer.RoomCode);
                    if (room == null) return;
                    await BroadcastAsync(room, new WireMessageEnvelope
                    {
                        type = "GAME_ACTION",
                        roomCode = room.Code,
                        playerId = peer.PlayerId,
                        payloadJson = msg.payloadJson
                    }, exclude: peer);
                    break;
                }

                case "STATE_UPDATE":
                {
                    RoomState room = GetRoom(peer.RoomCode);
                    if (room == null) return;
                    lock (roomsLock) room.LatestSnapshotJson = msg.payloadJson ?? string.Empty;
                    await BroadcastAsync(room, new WireMessageEnvelope
                    {
                        type = "STATE_UPDATE",
                        roomCode = room.Code,
                        payloadJson = msg.payloadJson
                    }, exclude: peer);
                    break;
                }

                case "REQUEST_SYNC":
                {
                    RoomState room = GetRoom(peer.RoomCode);
                    if (room == null) return;
                    string cached;
                    lock (roomsLock) cached = room.LatestSnapshotJson;
                    if (!string.IsNullOrEmpty(cached))
                    {
                        await SendAsync(peer, new WireMessageEnvelope { type = "STATE_UPDATE", roomCode = room.Code, payloadJson = cached });
                    }
                    else
                    {
                        await BroadcastAsync(room, new WireMessageEnvelope { type = "REQUEST_SYNC", roomCode = room.Code, playerId = peer.PlayerId }, exclude: peer);
                    }
                    break;
                }

                case "CHAT_MESSAGE":
                {
                    RoomState room = GetRoom(peer.RoomCode);
                    if (room == null) return;
                    await BroadcastAsync(room, new WireMessageEnvelope
                    {
                        type = "CHAT_MESSAGE",
                        roomCode = room.Code,
                        playerId = peer.PlayerId,
                        playerName = peer.PlayerName,
                        roleId = (int)peer.RoleId,
                        isSpectator = peer.IsSpectator,
                        text = msg.text
                    });
                    break;
                }

                case "LEAVE_ROOM":
                    await HandlePeerDisconnectAsync(peer);
                    break;
            }
        }

        private async Task HandlePeerDisconnectAsync(ClientPeer peer)
        {
            if (string.IsNullOrEmpty(peer.RoomCode)) return;
            string code = peer.RoomCode;
            peer.RoomCode = null;
            peer.Connected = false;

            RoomState room;
            bool closeRoom = false;
            int migratedHostId = -1;
            List<NetworkRosterEntry> roster = null;

            lock (roomsLock)
            {
                if (!rooms.TryGetValue(code, out room)) return;
                room.Peers.Remove(peer);

                if (room.Peers.Count == 0)
                {
                    rooms.Remove(code);
                    return;
                }

                if (peer.PlayerId == room.HostPlayerId)
                {
                    if (!room.MatchStarted)
                    {
                        closeRoom = true;
                        rooms.Remove(code);
                    }
                    else
                    {
                        int lowest = int.MaxValue;
                        foreach (var p in room.Peers)
                        {
                            if (!p.IsSpectator && p.PlayerId < lowest) lowest = p.PlayerId;
                        }
                        if (lowest != int.MaxValue)
                        {
                            room.HostPlayerId = lowest;
                            migratedHostId = lowest;
                        }
                    }
                }
                roster = BuildRoster(room);
            }

            if (closeRoom)
            {
                await BroadcastAsync(room, new WireMessageEnvelope { type = "ROOM_CLOSED", roomCode = code, message = "Host closed the lobby." });
            }
            else
            {
                if (migratedHostId >= 0)
                {
                    await BroadcastAsync(room, new WireMessageEnvelope { type = "HOST_MIGRATED", roomCode = code, playerId = migratedHostId, players = roster });
                }
                else
                {
                    await BroadcastAsync(room, new WireMessageEnvelope { type = "ROSTER_UPDATE", roomCode = code, players = roster });
                }
            }
        }

        private RoomState GetRoom(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            lock (roomsLock)
            {
                rooms.TryGetValue(code, out var room);
                return room;
            }
        }

        private static List<NetworkRosterEntry> BuildRoster(RoomState room)
        {
            var list = new List<NetworkRosterEntry>(room.Peers.Count);
            foreach (var p in room.Peers)
            {
                list.Add(new NetworkRosterEntry
                {
                    PlayerId = p.PlayerId,
                    PlayerName = p.PlayerName,
                    RoleId = p.RoleId,
                    IsHost = p.PlayerId == room.HostPlayerId,
                    IsReady = p.IsReady,
                    IsSpectator = p.IsSpectator,
                    Connected = p.Connected
                });
            }
            list.Sort((a, b) => a.PlayerId.CompareTo(b.PlayerId));
            return list;
        }

        private async Task BroadcastAsync(RoomState room, WireMessageEnvelope env, ClientPeer exclude = null)
        {
            List<ClientPeer> targets;
            lock (roomsLock) targets = new List<ClientPeer>(room.Peers);
            string json = WireProtocolCodec.SerializeEnvelope(env);
            byte[] frame = EncodeTextFrame(json);
            foreach (var p in targets)
            {
                if (p == exclude || !p.Connected) continue;
                await SendRawAsync(p, frame);
            }
        }

        private Task SendAsync(ClientPeer peer, WireMessageEnvelope env)
        {
            return SendRawAsync(peer, EncodeTextFrame(WireProtocolCodec.SerializeEnvelope(env)));
        }

        private static async Task SendRawAsync(ClientPeer peer, byte[] frame)
        {
            if (peer == null || !peer.Connected || peer.Stream == null) return;
            await peer.SendLock.WaitAsync();
            try
            {
                await peer.Stream.WriteAsync(frame, 0, frame.Length);
                await peer.Stream.FlushAsync();
            }
            catch
            {
                peer.Connected = false;
            }
            finally
            {
                peer.SendLock.Release();
            }
        }

        private static async Task<bool> PerformWebSocketHandshakeAsync(NetworkStream stream, CancellationToken token)
        {
            var sb = new StringBuilder();
            byte[] buf = new byte[1];
            while (!token.IsCancellationRequested)
            {
                int read = await stream.ReadAsync(buf, 0, 1, token);
                if (read <= 0) return false;
                sb.Append((char)buf[0]);
                if (sb.Length >= 4 && sb.ToString(sb.Length - 4, 4) == "\r\n\r\n") break;
                if (sb.Length > 8192) return false;
            }

            string req = sb.ToString();
            string secKey = null;
            foreach (string line in req.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase))
                {
                    secKey = line.Substring("Sec-WebSocket-Key:".Length).Trim();
                    break;
                }
            }
            if (string.IsNullOrEmpty(secKey)) return false;

            string accept;
            using (var sha1 = SHA1.Create())
            {
                byte[] hash = sha1.ComputeHash(Encoding.UTF8.GetBytes(secKey + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"));
                accept = Convert.ToBase64String(hash);
            }

            string response =
                "HTTP/1.1 101 Switching Protocols\r\n" +
                "Upgrade: websocket\r\n" +
                "Connection: Upgrade\r\n" +
                $"Sec-WebSocket-Accept: {accept}\r\n\r\n";
            byte[] respBytes = Encoding.UTF8.GetBytes(response);
            await stream.WriteAsync(respBytes, 0, respBytes.Length, token);
            await stream.FlushAsync(token);
            return true;
        }

        private static async Task<string> ReadTextFrameAsync(NetworkStream stream, CancellationToken token)
        {
            byte[] header = new byte[2];
            if (!await ReadExactAsync(stream, header, 0, 2, token)) return null;

            int opcode = header[0] & 0x0F;
            if (opcode == 0x08) return null; // Close frame

            bool masked = (header[1] & 0x80) != 0;
            ulong payloadLen = (ulong)(header[1] & 0x7F);
            if (payloadLen == 126)
            {
                byte[] ext = new byte[2];
                if (!await ReadExactAsync(stream, ext, 0, 2, token)) return null;
                payloadLen = (ulong)((ext[0] << 8) | ext[1]);
            }
            else if (payloadLen == 127)
            {
                byte[] ext = new byte[8];
                if (!await ReadExactAsync(stream, ext, 0, 8, token)) return null;
                payloadLen = 0;
                for (int i = 0; i < 8; i++) payloadLen = (payloadLen << 8) | ext[i];
            }

            byte[] maskKey = null;
            if (masked)
            {
                maskKey = new byte[4];
                if (!await ReadExactAsync(stream, maskKey, 0, 4, token)) return null;
            }

            byte[] payload = new byte[payloadLen];
            if (payloadLen > 0 && !await ReadExactAsync(stream, payload, 0, (int)payloadLen, token)) return null;

            if (masked && maskKey != null)
            {
                for (int i = 0; i < payload.Length; i++) payload[i] ^= maskKey[i % 4];
            }

            return Encoding.UTF8.GetString(payload);
        }

        private static async Task<bool> ReadExactAsync(Stream stream, byte[] buffer, int offset, int count, CancellationToken token)
        {
            int total = 0;
            while (total < count)
            {
                int r = await stream.ReadAsync(buffer, offset + total, count - total, token);
                if (r <= 0) return false;
                total += r;
            }
            return true;
        }

        private static byte[] EncodeTextFrame(string text)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            using (var ms = new MemoryStream())
            {
                ms.WriteByte(0x81); // FIN + Text
                if (data.Length < 126)
                {
                    ms.WriteByte((byte)data.Length);
                }
                else if (data.Length <= ushort.MaxValue)
                {
                    ms.WriteByte(126);
                    ms.WriteByte((byte)((data.Length >> 8) & 0xFF));
                    ms.WriteByte((byte)(data.Length & 0xFF));
                }
                else
                {
                    ms.WriteByte(127);
                    ulong len = (ulong)data.Length;
                    for (int i = 7; i >= 0; i--) ms.WriteByte((byte)((len >> (8 * i)) & 0xFF));
                }
                ms.Write(data, 0, data.Length);
                return ms.ToArray();
            }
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
