using System;
using System.Collections.Generic;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Cards;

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

        // One deck set and one roll stream per match, shared across era scene loads.
        public DeckService MatchDecks { get; private set; }
        public Random MatchRng { get; private set; }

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

            int seed = launch.MatchSeed != 0 ? launch.MatchSeed : Environment.TickCount;
            var setupRng = new Random(seed);
            MatchDecks = new DeckService(Registry, seed);
            MatchRng = new Random(seed);

            var snapshot = new MatchStateSnapshot
            {
                MatchSeed = seed,
                TurnNumber = 1,
                CurrentPlayerIndex = 0,
                TimelineMeter = 0,
                MatchTimeRemainingSeconds = minutes * 60f,
                GameStarted = true,
                GameOver = false
            };

            // Web initGame parity: shuffled unique missions, shuffled start eras, START tile placement.
            var missionPool = Registry != null ? new List<ArtifactDefinitionSO>(Registry.Artifacts) : new List<ArtifactDefinitionSO>();
            Shuffle(missionPool, setupRng);
            var shuffledEras = new List<EraId> { EraId.Spanish, EraId.American, EraId.Japanese, EraId.Myth };
            Shuffle(shuffledEras, setupRng);
            while (shuffledEras.Count < launch.Slots.Count)
            {
                var again = new List<EraId> { EraId.Spanish, EraId.American, EraId.Japanese, EraId.Myth };
                Shuffle(again, setupRng);
                shuffledEras.AddRange(again);
            }

            int playerNum = 0;
            for (int i = 0; i < launch.Slots.Count; i++)
            {
                var slot = launch.Slots[i];
                if (slot == null || slot.SlotKind == LobbySlotKind.Closed) continue;

                ArtifactDefinitionSO relic = missionPool.Count > 0
                    ? missionPool[playerNum % missionPool.Count]
                    : null;
                EraId originEra = relic != null ? relic.OriginEra : (EraId)(playerNum % 4);
                var otherEras = new List<EraId>();
                for (int e = 0; e < 4; e++) { var era = (EraId)e; if (era != originEra) otherEras.Add(era); }
                EraId displacedEra = otherEras[playerNum % otherEras.Count];
                EraId currentEra = shuffledEras[playerNum % shuffledEras.Count];
                int startTile = 0;
                var eraDef = Registry != null ? Registry.GetEra(currentEra) : null;
                if (eraDef != null)
                {
                    for (int n = 0; n < eraDef.Nodes.Count; n++)
                        if (eraDef.Nodes[n].TileKind == TileKind.Start) { startTile = eraDef.Nodes[n].Index; break; }
                }

                var op = new OperativeMatchState
                {
                    PlayerId = playerNum,
                    PlayerName = string.IsNullOrWhiteSpace(slot.PlayerName) ? $"Operative {playerNum + 1}" : slot.PlayerName.Trim(),
                    RoleId = slot.RoleId,
                    IsLocal = slot.SlotKind == LobbySlotKind.Human,
                    IsAi = slot.SlotKind == LobbySlotKind.Ai,
                    AiDifficulty = slot.Difficulty,
                    CurrentEra = currentEra,
                    TileIndex = startTile,
                    PreviousTileIndex = -1,
                    Health = OperativeMatchState.MaxHealth,
                    Energy = startEnergy,
                    Paradox = 0,
                    MissionArtifactId = relic != null ? relic.ArtifactId : $"relic_{playerNum}",
                    MissionArtifactName = relic != null ? relic.DisplayName : "Historical Relic",
                    MissionArtifactNickname = relic != null ? relic.Nickname : "Relic",
                    MissionOriginEra = originEra,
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

        private static void Shuffle<T>(List<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
