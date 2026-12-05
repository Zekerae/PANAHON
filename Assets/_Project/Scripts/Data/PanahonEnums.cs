using System;

namespace Panahon.V2.Data
{
    public enum EraId
    {
        Spanish = 0,
        American = 1,
        Japanese = 2,
        Myth = 3
    }

    public enum TileKind
    {
        Start = 0,
        Empty = 1,
        Clue = 2,
        Artifact = 3,
        Event = 4,
        Danger = 5,
        TimeGate = 6,
        Paradox = 7
    }

    public enum OperativeRoleId
    {
        Historian = 0,
        Explorer = 1,
        Guardian = 2,
        Strategist = 3,
        Rogue = 4,
        Chronomancer = 5
    }

    public enum LobbySlotKind
    {
        Human = 0,
        Ai = 1,
        Closed = 2
    }

    public enum AiDifficultyLevel
    {
        Easy = 0,
        Normal = 1,
        Hard = 2
    }

    public enum CardinalView
    {
        North = 0,
        East = 90,
        South = 180,
        West = 270
    }

    public enum SceneId
    {
        Boot = 0,
        MainMenu = 1,
        Lobby = 2,
        Gameplay_Spanish = 3,
        Gameplay_American = 4,
        Gameplay_Japanese = 5,
        Gameplay_Myth = 6,
        MatchSummary = 7
    }

    public enum LobbyEntryMode
    {
        Local1v3 = 0,
        Custom = 1,
        Online = 2,
        Spectator = 3
    }

    public enum EventEffectKind
    {
        None = 0,
        GainEnergyAndDrawClue = 1,
        GainEnergyAndParadox = 2,
        MaritesTrade = 3,
        SanctuaryShield = 4,
        GlobalTemporalGlitch = 5,
        PeekTopClues = 6,
        FreeAdvanceSteps = 7,
        GainEnergyAndSkipNextTurn = 8,
        GainEnergy = 9,
        SecretChismisPick = 10,
        ReduceTimelineMeter = 11,
        HideousPlanChoice = 12,
        CleanseParadoxAndGainEnergy = 13,
        AnitoGrabExchange = 14,
        HealAllOperativesMythBonus = 15,
        BatoBatoRollChooseEra = 16
    }

    public enum DangerCheckKind
    {
        Exact = 0,
        GreaterOrEqual = 1,
        LessOrEqual = 2,
        Odd = 3,
        Even = 4
    }

    public enum DangerFailEffectKind
    {
        LoseEnergy = 0,
        LoseClueAndEnergy = 1,
        SkipNextTurn = 2,
        LoseEnergyAndParadox = 3,
        MoveBackSpaces = 4,
        IncreaseTimelineMeter = 5,
        RevealHandAndLoseMissionClue = 6,
        LoseEnergyAndMoveBack = 7,
        ConvertClueToDecoy = 8
    }

    /// <summary>
    /// Exact-case scene and era conversion utilities safe for Linux and Android builds.
    /// </summary>
    public static class SceneIdExtensions
    {
        public static string ToSceneName(this SceneId sceneId)
        {
            switch (sceneId)
            {
                case SceneId.Boot: return "Boot";
                case SceneId.MainMenu: return "MainMenu";
                case SceneId.Lobby: return "Lobby";
                case SceneId.Gameplay_Spanish: return "Gameplay_Spanish";
                case SceneId.Gameplay_American: return "Gameplay_American";
                case SceneId.Gameplay_Japanese: return "Gameplay_Japanese";
                case SceneId.Gameplay_Myth: return "Gameplay_Myth";
                case SceneId.MatchSummary: return "MatchSummary";
                default: throw new ArgumentOutOfRangeException(nameof(sceneId), sceneId, null);
            }
        }

        public static string ToScenePath(this SceneId sceneId)
        {
            return $"Assets/_Project/Scenes/{sceneId.ToSceneName()}.unity";
        }

        public static SceneId ToSceneId(this EraId eraId)
        {
            switch (eraId)
            {
                case EraId.Spanish: return SceneId.Gameplay_Spanish;
                case EraId.American: return SceneId.Gameplay_American;
                case EraId.Japanese: return SceneId.Gameplay_Japanese;
                case EraId.Myth: return SceneId.Gameplay_Myth;
                default: return SceneId.Gameplay_Spanish;
            }
        }

        public static string ToEraKey(this EraId eraId)
        {
            switch (eraId)
            {
                case EraId.Spanish: return "spanish";
                case EraId.American: return "american";
                case EraId.Japanese: return "japanese";
                case EraId.Myth: return "myth";
                default: return "spanish";
            }
        }
    }
}
