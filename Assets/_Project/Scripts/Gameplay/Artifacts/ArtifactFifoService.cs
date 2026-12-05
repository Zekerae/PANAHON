using System;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Paradox;

namespace Panahon.V2.Gameplay.Artifacts
{
    public enum ArtifactActionResult
    {
        Success = 0,
        AlreadyCompleted = 1,
        PrematureTriangulationPenalty = 2,
        WrongEraForRetrieval = 3,
        DuplicateConsumed = 4,
        NoCarriedArtifact = 5,
        OutOfFifoOrder = 6,
        MustStandOnArtifactTile = 7,
        WrongEraReturnPenalty = 8
    }

    /// <summary>
    /// Enforces strict First-In, First-Out (FIFO) artifact carry return order, match FIFO placement ranks (#1..#4),
    /// Era Contamination penalties, and Completed-Operative cooperative support actions.
    /// </summary>
    public class ArtifactFifoService
    {
        private readonly GameBalanceConfigSO balance;
        private readonly ParadoxRuleSetSO rules;

        public ArtifactFifoService(GameBalanceConfigSO balanceConfig, ParadoxRuleSetSO paradoxRules)
        {
            balance = balanceConfig;
            rules = paradoxRules;
        }

        public ArtifactFifoEntry PeekNextReturnArtifact(OperativeMatchState operative)
        {
            if (operative == null || operative.CarriedArtifactsFifo == null || operative.CarriedArtifactsFifo.Count == 0)
            {
                return null;
            }
            return operative.CarriedArtifactsFifo[0];
        }

        public ArtifactActionResult TryRetrieveDisplacedArtifact(
            MatchStateSnapshot match,
            OperativeMatchState operative,
            GameStateMachine stateMachine,
            ParadoxSystem paradox)
        {
            if (operative == null || match == null) return ArtifactActionResult.NoCarriedArtifact;
            if (operative.Completed) return ArtifactActionResult.AlreadyCompleted;

            if (!operative.Triangulation.IsComplete)
            {
                int penalty = rules != null ? rules.PrematureArtifactParadoxPenalty : 1;
                paradox?.ModifyParadox(match, operative, penalty, stateMachine);
                return ArtifactActionResult.PrematureTriangulationPenalty;
            }

            if (operative.CurrentEra != operative.MissionDisplacedEra)
            {
                return ArtifactActionResult.WrongEraForRetrieval;
            }

            string pickupKey = $"pickup_{operative.PlayerId}_{operative.MissionArtifactId}";
            if (stateMachine != null && !stateMachine.TryMarkArtifactConsumed(pickupKey))
            {
                return ArtifactActionResult.DuplicateConsumed;
            }

            operative.CarriedArtifactsFifo.Add(new ArtifactFifoEntry
            {
                ArtifactId = operative.MissionArtifactId,
                DisplayName = operative.MissionArtifactName,
                Nickname = operative.MissionArtifactNickname,
                OriginEra = operative.MissionOriginEra,
                DisplacedEra = operative.MissionDisplacedEra,
                RetrievedAtUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
            operative.MissionPhase = 3;
            return ArtifactActionResult.Success;
        }

        public int CheckEraContamination(
            MatchStateSnapshot match,
            OperativeMatchState operative,
            EraId destinationEra,
            GameStateMachine stateMachine,
            ParadoxSystem paradox)
        {
            if (match == null || operative == null || operative.CarriedArtifactsFifo.Count == 0) return 0;

            int penaltyCount = 0;
            int penaltyPerArtifact = rules != null ? rules.EraContaminationParadoxPenalty : 1;
            for (int i = 0; i < operative.CarriedArtifactsFifo.Count; i++)
            {
                var entry = operative.CarriedArtifactsFifo[i];
                if (destinationEra != entry.OriginEra && destinationEra != entry.DisplacedEra)
                {
                    paradox?.ModifyParadox(match, operative, penaltyPerArtifact, stateMachine);
                    penaltyCount++;
                }
            }
            return penaltyCount;
        }

        public ArtifactActionResult TryReturnArtifactFifo(
            MatchStateSnapshot match,
            OperativeMatchState operative,
            EraDefinitionSO currentEraDef,
            GameStateMachine stateMachine,
            ParadoxSystem paradox,
            string requestedArtifactId = null)
        {
            if (match == null || operative == null) return ArtifactActionResult.NoCarriedArtifact;
            if (operative.Completed) return ArtifactActionResult.AlreadyCompleted;
            if (operative.CarriedArtifactsFifo.Count == 0) return ArtifactActionResult.NoCarriedArtifact;

            ArtifactFifoEntry front = operative.CarriedArtifactsFifo[0];
            if (!string.IsNullOrEmpty(requestedArtifactId) && !string.Equals(requestedArtifactId, front.ArtifactId, StringComparison.Ordinal))
            {
                return ArtifactActionResult.OutOfFifoOrder;
            }

            if (operative.CurrentEra != front.OriginEra)
            {
                int pPenalty = rules != null ? rules.WrongEraReturnParadoxPenalty : 1;
                int tPenalty = rules != null ? rules.WrongEraReturnTimelinePenalty : 1;
                paradox?.ModifyParadox(match, operative, pPenalty, stateMachine);
                paradox?.ModifyTimelineMeter(match, tPenalty, stateMachine);
                return ArtifactActionResult.WrongEraReturnPenalty;
            }

            EraTileNodeData tile = currentEraDef != null ? currentEraDef.GetNode(operative.TileIndex) : null;
            if (tile == null || tile.TileKind != TileKind.Artifact)
            {
                return ArtifactActionResult.MustStandOnArtifactTile;
            }

            string returnKey = $"return_{operative.PlayerId}_{front.ArtifactId}";
            if (stateMachine != null && !stateMachine.TryMarkArtifactConsumed(returnKey))
            {
                return ArtifactActionResult.DuplicateConsumed;
            }

            operative.CarriedArtifactsFifo.RemoveAt(0);

            if (operative.CarriedArtifactsFifo.Count == 0)
            {
                operative.Completed = true;
                operative.MissionPhase = 4;

                if (!match.PlacementQueue.Contains(operative.PlayerId))
                {
                    match.PlacementQueue.Add(operative.PlayerId);
                }
                operative.PlacementRank = match.PlacementQueue.IndexOf(operative.PlayerId) + 1;

                bool allDone = true;
                for (int i = 0; i < match.Operatives.Count; i++)
                {
                    if (!match.Operatives[i].Completed) { allDone = false; break; }
                }
                if (allDone && !match.GameOver)
                {
                    match.GameOver = true;
                    match.EndReason = "allComplete";
                    stateMachine?.TryTransitionTo(GameState.Victory, "All operatives restored relics");
                }
            }

            return ArtifactActionResult.Success;
        }

        public bool TryCoopStabilizeTimeline(MatchStateSnapshot match, OperativeMatchState operative, ParadoxSystem paradox)
        {
            if (match == null || operative == null || !operative.Completed || paradox == null) return false;
            int cost = balance != null ? balance.CoopStabilizeEnergyCost : 2;
            if (operative.Energy < cost) return false;

            paradox.ModifyEnergy(operative, -cost);
            paradox.ModifyTimelineMeter(match, -1);
            return true;
        }

        public bool TryCoopTransferEnergy(OperativeMatchState from, OperativeMatchState to, int amount, ParadoxSystem paradox)
        {
            if (from == null || to == null || paradox == null) return false;
            if (!from.Completed || to.Completed) return false;
            if (amount <= 0 || from.Energy < amount) return false;

            paradox.ModifyEnergy(from, -amount);
            paradox.ModifyEnergy(to, amount);
            return true;
        }
    }
}
