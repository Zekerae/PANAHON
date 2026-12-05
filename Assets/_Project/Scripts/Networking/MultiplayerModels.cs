using System;
using Panahon.V2.Data;

namespace Panahon.V2.Networking
{
    public static class MultiplayerProtocol
    {
        public const string ProtocolVersion = "1.0.0";
    }

    public enum MultiplayerActionType
    {
        InitiativeRoll = 0,
        SetTurnOrder = 1,
        SkipTurn = 2,
        RollDice = 3,
        RollDangerDie = 4,
        RollEventDie = 5,
        MoveStep = 6,
        MoveToTile = 7,
        EndTurn = 8,
        UseAbility = 9,
        InteractMomentum = 10,
        ResolveChoice = 11,
        DismissModal = 12,
        TimeWarp = 13,
        ReverseTime = 14,
        AdjustForesight = 15,
        Rest = 16,
        TradeEnergy = 17,
        ReturnArtifact = 18,
        CoopStabilizeTimeline = 19,
        CoopTransferEnergy = 20,
        CameraRotated = 21
    }

    [Serializable]
    public class NetworkRosterEntry
    {
        public int PlayerId;
        public string PlayerName;
        public OperativeRoleId RoleId;
        public bool IsHost;
        public bool IsReady;
        public bool IsSpectator;
        public bool Connected = true;
    }

    [Serializable]
    public class MultiplayerActionEnvelope
    {
        public string ProtocolVersion = MultiplayerProtocol.ProtocolVersion;
        public int SequenceId;
        public int SenderPlayerId;
        public MultiplayerActionType ActionType;
        public string PayloadJson = string.Empty;
        public long SentAtUtcMs;
    }

    [Serializable]
    public class ChatEnvelope
    {
        public int SenderId;
        public string SenderName;
        public OperativeRoleId RoleId;
        public bool IsSpectator;
        public string Text;
        public long SentAtUtcMs;
    }
}
