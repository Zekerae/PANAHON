using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Panahon.V2.Data;

namespace Panahon.V2.Networking
{
    /// <summary>
    /// Culture-invariant UTF-8 JSON wire envelopes compatible across Windows, Linux, Android, and server.js.
    /// </summary>
    [Serializable]
    public class WireMessageEnvelope
    {
        public string type = string.Empty;
        public string protocolVersion = MultiplayerProtocol.ProtocolVersion;
        public string roomCode = string.Empty;
        public int playerId = -1;
        public string playerName = string.Empty;
        public int roleId;
        public bool isReady;
        public bool isSpectator;
        public string text = string.Empty;
        public string message = string.Empty;
        public long timestampUtcMs;
        public string payloadJson = string.Empty;
        public List<NetworkRosterEntry> players = new List<NetworkRosterEntry>();
    }

    public static class WireProtocolCodec
    {
        public static string SerializeEnvelope(WireMessageEnvelope env)
        {
            if (env == null) return "{}";
            if (string.IsNullOrEmpty(env.protocolVersion))
            {
                env.protocolVersion = MultiplayerProtocol.ProtocolVersion;
            }
            if (env.timestampUtcMs <= 0)
            {
                env.timestampUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            }
            return JsonUtility.ToJson(env);
        }

        public static WireMessageEnvelope DeserializeEnvelope(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                return JsonUtility.FromJson<WireMessageEnvelope>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[WireProtocolCodec] Envelope parse failed: {ex.Message}");
                return null;
            }
        }

        public static string SerializeAction(MultiplayerActionEnvelope action)
        {
            return action != null ? JsonUtility.ToJson(action) : "{}";
        }

        public static MultiplayerActionEnvelope DeserializeAction(string json)
        {
            return string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<MultiplayerActionEnvelope>(json);
        }

        public static string SerializeSnapshot(MatchStateSnapshot snapshot)
        {
            return snapshot != null ? JsonUtility.ToJson(snapshot) : "{}";
        }

        public static MatchStateSnapshot DeserializeSnapshot(string json)
        {
            return string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<MatchStateSnapshot>(json);
        }

        public static string SerializeLaunchContext(MatchLaunchContext ctx)
        {
            return ctx != null ? JsonUtility.ToJson(ctx) : "{}";
        }

        public static MatchLaunchContext DeserializeLaunchContext(string json)
        {
            return string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<MatchLaunchContext>(json);
        }

        public static bool IsProtocolCompatible(string remoteVersion)
        {
            if (string.IsNullOrWhiteSpace(remoteVersion)) return true; // Back-compat with legacy server.js frames
            return string.Equals(remoteVersion.Trim(), MultiplayerProtocol.ProtocolVersion, StringComparison.Ordinal);
        }

        public static string FormatInvariantFloat(float value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
