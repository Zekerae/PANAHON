using System;
using System.Collections.Generic;

namespace Panahon.V2.Data
{
    [Serializable]
    public class LobbySlotSetup
    {
        public int SlotIndex;
        public LobbySlotKind SlotKind = LobbySlotKind.Human;
        public string PlayerName = "Operative One";
        public OperativeRoleId RoleId = OperativeRoleId.Historian;
        public AiDifficultyLevel Difficulty = AiDifficultyLevel.Normal;
    }

    [Serializable]
    public class MatchLaunchContext
    {
        public int MatchSeed;
        public bool IsOnlineMatch;
        public bool IsSpectator;
        public string RoomCode = string.Empty;
        public EraId InitialFocusEra = EraId.Spanish;
        public List<LobbySlotSetup> Slots = new List<LobbySlotSetup>();
    }

    [Serializable]
    public class TriangulationState
    {
        public bool OriginAnchor;
        public bool RiftVector;
        public bool ImpactSighting;

        public int CompletedSteps => (OriginAnchor ? 1 : 0) + (RiftVector ? 1 : 0) + (ImpactSighting ? 1 : 0);
        public bool IsComplete => ImpactSighting;
    }

    [Serializable]
    public class ArtifactFifoEntry
    {
        public string ArtifactId;
        public string DisplayName;
        public string Nickname;
        public EraId OriginEra;
        public EraId DisplacedEra;
        public long RetrievedAtUtcMs;
    }

    [Serializable]
    public class TileModifierState
    {
        public EraId Era;
        public int TileIndex;
        public int OwnerPlayerId;
        public string OwnerName;
        public bool IsTrap;
        public bool IsCommandPost;
    }

    [Serializable]
    public class OperativeMatchState
    {
        public int PlayerId;
        public string PlayerName;
        public OperativeRoleId RoleId;
        public bool IsLocal = true;
        public bool IsAi;
        public AiDifficultyLevel AiDifficulty = AiDifficultyLevel.Normal;
        public bool IsConnected = true;

        public EraId CurrentEra;
        public int TileIndex;
        public int PreviousTileIndex = -1;

        public const int MaxHealth = 10;
        public int Health = MaxHealth;
        public int Energy = 10;
        public int Paradox = 0;
        public bool Stranded;
        public bool SkipNextTurn;
        public bool SanctuaryShield;

        public string MissionArtifactId;
        public string MissionArtifactName;
        public string MissionArtifactNickname;
        public EraId MissionOriginEra;
        public EraId MissionDisplacedEra;
        public int MissionPhase = 1; // 1=Research, 2=Retrieve, 3=Return, 4=Restored
        public TriangulationState Triangulation = new TriangulationState();

        public List<string> HeldClueCardIds = new List<string>();
        public List<ArtifactFifoEntry> CarriedArtifactsFifo = new List<ArtifactFifoEntry>();
        public bool Completed;
        public int PlacementRank;

        public int SkipTurnsRemaining;
        public int ActiveCooldown;
        public int PassiveCooldown;
        public int ReverseTimeCooldown;
        public int TemporalForesightCooldown;
        public bool UsedAbilityThisTurn;
        public bool UsedForesightThisTurn;
    }

    /// <summary>Web-parity pause card (clue/event/danger/paradox/ability/info). Blocks all other actions until rolled/dismissed.</summary>
    [Serializable]
    public class PendingModalState
    {
        public string Type = "info"; // clue, event, danger, paradox, ability, info
        public string Title = string.Empty;
        public string Body = string.Empty;
        public string CardId = string.Empty;
        public EraId Era;
        public int PlayerId;
        public bool NeedsRoll;
        public bool Rolled;
        public int DiceRoll;
        public string ReturnPhase = "action"; // moving | action
        public string PayloadCardId = string.Empty; // event card awaiting choice creation on dismiss
    }

    /// <summary>Web-parity decision point. Options are action strings consumed by MatchEngine.ResolveChoice.</summary>
    [Serializable]
    public class PendingChoiceState
    {
        public string Type = string.Empty;
        public int PlayerId;
        public string Title = string.Empty;
        public string Body = string.Empty;
        public List<string> OptionActions = new List<string>();
        public List<string> OptionLabels = new List<string>();
        public List<string> PayloadIds = new List<string>();
        public EraId Era;
        public string ReturnPhase = "action";
    }

    [Serializable]
    public class MatchStateSnapshot
    {
        public string ProtocolVersion = "1.0.0";
        public int StateVersion = 1;
        public int MatchSeed;
        public int TurnNumber = 1;
        public int CurrentPlayerIndex = 0;
        public int TimelineMeter = 0;
        public float MatchTimeRemainingSeconds = 2400f;
        public int TemporalGlitchTurns = 0;
        public CardinalView CameraView = CardinalView.North;
        public bool GameStarted;
        public bool GameOver;
        public string EndReason = string.Empty;

        public List<int> PlacementQueue = new List<int>();
        public List<OperativeMatchState> Operatives = new List<OperativeMatchState>();
        public List<TileModifierState> TileModifiers = new List<TileModifierState>();

        // Web-parity turn/pending state. Persisted on the snapshot so era scene reloads rebind the same pauses.
        public PendingModalState PendingModal;
        public List<PendingModalState> ModalQueue = new List<PendingModalState>();
        public PendingChoiceState PendingChoice;
        public bool InitiativeDone;
        public List<int> InitiativeRolls = new List<int>();
        public int MovesRemaining;
        public int StepsTakenThisTurn;
        public int LastDiceRoll;
        public bool HasMovedThisTurn;
        public bool ReverseDirection;
        public bool MomentumActive;
        public bool MomentumUsedMidTile;
        public bool PreMoveResolved;
        public bool MomentumPauseAvailable;

        public OperativeMatchState ActiveOperative =>
            (Operatives != null && CurrentPlayerIndex >= 0 && CurrentPlayerIndex < Operatives.Count)
                ? Operatives[CurrentPlayerIndex]
                : null;
    }

    [Serializable]
    public class OperativeResultSummary
    {
        public int PlayerId;
        public string PlayerName;
        public OperativeRoleId RoleId;
        public int PlacementRank;
        public bool Completed;
        public bool HasRelicInHand;
        public string MissionArtifactNickname;
        public int CluesCollected;
        public int EnergyRemaining;
        public int ParadoxLevel;
        public int EstimatedScore;
    }

    [Serializable]
    public class MatchResultSnapshot
    {
        public bool IsTimelineCollapse;
        public string EndReason = string.Empty;
        public int FinalTimelineMeter;
        public int TotalTurns;
        public string WinnerName = string.Empty;
        public List<OperativeResultSummary> Rankings = new List<OperativeResultSummary>();
    }

    [Serializable]
    public class PlayerSettingsData
    {
        public float MasterVolume = 0.85f;
        public float MusicVolume = 0.70f;
        public float SfxVolume = 0.90f;
        public bool Muted = false;
        public bool Fullscreen = true;
        public int QualityLevel = 1;
        public float ZoomSensitivity = 1.5f;
        public bool InvertZoomScroll = true;
        public string MoveForwardKey = "W";
        public string MoveBackwardKey = "S";
        public string MoveLeftKey = "A";
        public string MoveRightKey = "D";
        public string RotateLeftKey = "Q";
        public string RotateRightKey = "E";
        public string FocusKey = "F";
        public string RollKey = "Space";
        public string StepKey = "X";
        public string RestKey = "R";
        public string EndTurnKey = "Enter";
        public string AbilityKey = "Digit1";
        public string Callsign = "Operative One";
        public OperativeRoleId PreferredRole = OperativeRoleId.Historian;
        public string RelayServerUrl = "wss://panahon-relay-server.onrender.com";
    }
}
