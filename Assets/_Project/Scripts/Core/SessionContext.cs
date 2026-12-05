using System;
using System.Collections.Generic;
using Panahon.V2.Data;

namespace Panahon.V2.Core
{
    /// <summary>
    /// Persistent match & UI handoff context carried cleanly across scenes in DontDestroyOnLoad.
    /// Includes deterministic standalone mock generation so any Era or MatchSummary scene can be tested in isolation.
    /// </summary>
    public class SessionContext
    {
        public GameRegistrySO Registry { get; private set; }
        public LobbyEntryMode RequestedLobbyMode { get; set; } = LobbyEntryMode.Local1v3;
        public MatchLaunchContext LaunchContext { get; set; }
        public MatchStateSnapshot ActiveMatch { get; set; }
        public MatchResultSnapshot LastMatchResult { get; set; }
        public EraId FocusedSceneEra { get; set; } = EraId.Spanish;

        public void BindRegistry(GameRegistrySO registry)
        {
            Registry = registry;
        }

        public MatchStateSnapshot EnsureStandaloneMockMatch(EraId activeEra)
        {
            FocusedSceneEra = activeEra;
            if (ActiveMatch != null && ActiveMatch.GameStarted && ActiveMatch.Operatives.Count > 0)
            {
                return ActiveMatch;
            }

            var launch = new MatchLaunchContext
            {
                MatchSeed = 2026,
                IsOnlineMatch = false,
                InitialFocusEra = activeEra,
                Slots = new List<LobbySlotSetup>
                {
                    new LobbySlotSetup { SlotIndex = 0, SlotKind = LobbySlotKind.Human, PlayerName = "Operative One", RoleId = OperativeRoleId.Historian },
                    new LobbySlotSetup { SlotIndex = 1, SlotKind = LobbySlotKind.Ai, PlayerName = "Bot Explorer", RoleId = OperativeRoleId.Explorer },
                    new LobbySlotSetup { SlotIndex = 2, SlotKind = LobbySlotKind.Ai, PlayerName = "Bot Guardian", RoleId = OperativeRoleId.Guardian },
                    new LobbySlotSetup { SlotIndex = 3, SlotKind = LobbySlotKind.Ai, PlayerName = "Bot Strategist", RoleId = OperativeRoleId.Strategist }
                }
            };

            return InitializeMatchFromLaunch(launch, activeEra);
        }

        public MatchStateSnapshot InitializeMatchFromLaunch(MatchLaunchContext launch, EraId? overrideStartEra = null)
        {
            LaunchContext = launch;
            var balance = Registry != null ? Registry.BalanceConfig : null;
            int startEnergy = balance != null ? balance.StartingEnergy : 10;
            int minutes = balance != null ? balance.GameTimeMinutes : 40;

            var snapshot = new MatchStateSnapshot
            {
                MatchSeed = launch.MatchSeed != 0 ? launch.MatchSeed : Environment.TickCount,
                TurnNumber = 1,
                CurrentPlayerIndex = 0,
                TimelineMeter = 0,
                MatchTimeRemainingSeconds = minutes * 60f,
                GameStarted = true,
                GameOver = false
            };

            int playerNum = 0;
            for (int i = 0; i < launch.Slots.Count; i++)
            {
                var slot = launch.Slots[i];
                if (slot == null || slot.SlotKind == LobbySlotKind.Closed) continue;

                EraId originEra = (EraId)(playerNum % 4);
                EraId displacedEra = (EraId)((playerNum + 1) % 4);
                EraId currentEra = overrideStartEra ?? launch.InitialFocusEra;

                ArtifactDefinitionSO relic = (Registry != null && Registry.Artifacts.Count > 0)
                    ? Registry.Artifacts[(playerNum * 4) % Registry.Artifacts.Count]
                    : null;

                var op = new OperativeMatchState
                {
                    PlayerId = playerNum,
                    PlayerName = string.IsNullOrWhiteSpace(slot.PlayerName) ? $"Operative {playerNum + 1}" : slot.PlayerName.Trim(),
                    RoleId = slot.RoleId,
                    IsLocal = slot.SlotKind == LobbySlotKind.Human,
                    IsAi = slot.SlotKind == LobbySlotKind.Ai,
                    AiDifficulty = slot.Difficulty,
                    CurrentEra = currentEra,
                    TileIndex = 0,
                    Energy = startEnergy,
                    Paradox = 0,
                    MissionArtifactId = relic != null ? relic.ArtifactId : $"relic_{playerNum}",
                    MissionArtifactName = relic != null ? relic.DisplayName : "Historical Relic",
                    MissionArtifactNickname = relic != null ? relic.Nickname : "Relic",
                    MissionOriginEra = relic != null ? relic.OriginEra : originEra,
                    MissionDisplacedEra = displacedEra,
                    MissionPhase = 1
                };
                snapshot.Operatives.Add(op);
                playerNum++;
            }

            ActiveMatch = snapshot;
            FocusedSceneEra = snapshot.ActiveOperative != null ? snapshot.ActiveOperative.CurrentEra : EraId.Spanish;
            return snapshot;
        }

        public MatchResultSnapshot EnsureStandaloneMockSummary()
        {
            if (LastMatchResult != null && LastMatchResult.Rankings.Count > 0)
            {
                return LastMatchResult;
            }

            var sample = new MatchResultSnapshot
            {
                IsTimelineCollapse = false,
                EndReason = "Standalone Summary Preview",
                FinalTimelineMeter = 2,
                TotalTurns = 14,
                WinnerName = "Operative One"
            };
            sample.Rankings.Add(new OperativeResultSummary
            {
                PlayerId = 0, PlayerName = "Operative One", RoleId = OperativeRoleId.Historian,
                PlacementRank = 1, Completed = true, HasRelicInHand = false,
                MissionArtifactNickname = "Barya ng OG", CluesCollected = 3, EnergyRemaining = 5, ParadoxLevel = 1, EstimatedScore = 25
            });
            sample.Rankings.Add(new OperativeResultSummary
            {
                PlayerId = 1, PlayerName = "Bot Explorer", RoleId = OperativeRoleId.Explorer,
                PlacementRank = 2, Completed = false, HasRelicInHand = true,
                MissionArtifactNickname = "The Executive Order", CluesCollected = 3, EnergyRemaining = 3, ParadoxLevel = 2, EstimatedScore = 6
            });
            LastMatchResult = sample;
            return LastMatchResult;
        }
    }
}
