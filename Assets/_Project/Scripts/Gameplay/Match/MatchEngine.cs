using System;
using System.Collections.Generic;
using UnityEngine;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Artifacts;
using Panahon.V2.Gameplay.Cards;
using Panahon.V2.Gameplay.Paradox;
using Panahon.V2.Gameplay.Roles;

namespace Panahon.V2.Gameplay.Match
{
    /// <summary>
    /// Authoritative native C# match engine coordinating state transitions, movement, cards,
    /// Paradox escalation, Triangulation + FIFO Artifact Return, and 6 Operative roles.
    /// </summary>
    public class MatchEngine
    {
        private readonly System.Random rng;

        public GameRegistrySO Registry { get; }
        public GameStateMachine StateMachine { get; }
        public MatchStateSnapshot State { get; }
        public ParadoxSystem Paradox { get; }
        public ArtifactFifoService Artifacts { get; }
        public DeckService Decks { get; }
        public CardResolutionService Cards { get; }
        public AbilityService Abilities { get; }

        public int LastDiceRoll { get; private set; }
        public int MovesRemaining { get; private set; }
        public int StepsTakenThisTurn { get; private set; }
        public bool ReverseDirectionActive { get; private set; }
        public bool MomentumActive { get; private set; }
        public string LastEventSummary { get; private set; } = string.Empty;

        public event Action<string> OnLog;

        public MatchEngine(GameRegistrySO registry, GameStateMachine stateMachine, MatchStateSnapshot matchState)
        {
            Registry = registry;
            StateMachine = stateMachine;
            State = matchState;
            rng = new System.Random(matchState != null && matchState.MatchSeed != 0 ? matchState.MatchSeed : 2026);

            var bal = registry != null ? registry.BalanceConfig : null;
            var pRules = registry != null ? registry.ParadoxRules : null;

            Paradox = new ParadoxSystem(bal, pRules);
            Artifacts = new ArtifactFifoService(bal, pRules);
            Decks = new DeckService(registry, matchState != null ? matchState.MatchSeed : 2026);
            Cards = new CardResolutionService();
            Abilities = new AbilityService(bal);

            if (StateMachine.CurrentState == GameState.Initializing)
            {
                StateMachine.TryTransitionTo(GameState.Exploring, "MatchEngine ready");
            }
            StateMachine.TrySetSubPhase(ExploringSubPhase.RollDice);
        }

        public OperativeMatchState ActiveOperative => State?.ActiveOperative;

        public int RollDice(int? explicitRoll = null)
        {
            if (State == null || State.GameOver || !StateMachine.CanRollDice) return 0;
            var op = ActiveOperative;
            if (op == null || op.SkipNextTurn) return 0;
            if (op.Energy <= 0 && !MomentumActive)
            {
                op.Stranded = true;
                EmitLog($"{op.PlayerName} has 0 Energy and must Rest.");
                return 0;
            }

            int roll = explicitRoll.HasValue ? Mathf.Clamp(explicitRoll.Value, 1, 6) : rng.Next(1, 7);
            LastDiceRoll = roll;
            MovesRemaining = roll;
            StepsTakenThisTurn = 0;
            ReverseDirectionActive = false;
            StateMachine.TrySetSubPhase(ExploringSubPhase.MoveSteps);
            EmitLog($"{op.PlayerName} rolled a {roll}.");
            return roll;
        }

        public bool ActivateReverseTime()
        {
            if (!StateMachine.CanMove || StepsTakenThisTurn > 0 || ReverseDirectionActive) return false;
            if (!Abilities.TryReverseTime(ActiveOperative, Paradox)) return false;
            ReverseDirectionActive = true;
            EmitLog($"{ActiveOperative.PlayerName} activated Reverse Time.");
            return true;
        }

        public bool AdjustChronomancerForesight(int delta)
        {
            if (!StateMachine.CanMove || StepsTakenThisTurn > 0) return false;
            int moves = MovesRemaining;
            if (!Abilities.TryUseChronomancerForesight(ActiveOperative, ref moves, delta)) return false;
            MovesRemaining = moves;
            EmitLog($"{ActiveOperative.PlayerName} used Temporal Foresight ({(delta > 0 ? "+1" : "-1")} -> {moves}).");
            return true;
        }

        public bool MoveOneStep()
        {
            if (!StateMachine.CanMove || MovesRemaining <= 0) return false;
            var op = ActiveOperative;
            var era = Registry?.GetEra(op.CurrentEra);
            if (op == null || era == null) return false;

            int dir = ReverseDirectionActive ? -1 : 1;
            int nextIdx = EraGraphNavigator.GetNextTileIndex(era, op.TileIndex, op.PreviousTileIndex, dir, StepsTakenThisTurn);

            op.PreviousTileIndex = op.TileIndex;
            op.TileIndex = nextIdx;
            MovesRemaining--;
            StepsTakenThisTurn++;

            var modResult = Abilities.ResolveTileModifiersOnEntry(State, op, Paradox);
            if (modResult.TriggeredCommandPost) EmitLog(modResult.Summary);
            if (modResult.TriggeredTrap)
            {
                EmitLog(modResult.Summary);
                ResolveDangerEncounter(op, era);
            }

            var tile = era.GetNode(op.TileIndex);
            if (tile != null && tile.TileKind == TileKind.TimeGate)
            {
                if (TriangulationTracker.ProcessTimeGateScan(op))
                {
                    EmitLog($"Step 2 Chrono-Scan verified! {op.MissionArtifactNickname} displaced in {op.MissionDisplacedEra}.");
                }
            }

            if (MovesRemaining <= 0 && !State.GameOver)
            {
                ReverseDirectionActive = false;
                MomentumActive = false;
                ResolveCurrentTile();
            }

            return true;
        }

        public bool TryWarpThroughTimeGate(EraId targetEra)
        {
            var op = ActiveOperative;
            if (op == null || op.CurrentEra == targetEra || !StateMachine.CanTriggerEraTransition) return false;

            int cost = Abilities.GetTimeGateCost(op);
            if (op.Energy < cost) return false;

            Artifacts.CheckEraContamination(State, op, targetEra, StateMachine, Paradox);
            if (State.GameOver) return false;

            Paradox.ModifyEnergy(op, -cost);
            op.CurrentEra = targetEra;
            op.PreviousTileIndex = -1;

            var destEra = Registry?.GetEra(targetEra);
            int gateIdx = 0;
            if (destEra != null)
            {
                for (int i = 0; i < destEra.Nodes.Count; i++)
                {
                    if (destEra.Nodes[i].TileKind == TileKind.TimeGate) { gateIdx = i; break; }
                }
            }
            op.TileIndex = gateIdx;
            MovesRemaining = 0;
            StateMachine.TrySetSubPhase(ExploringSubPhase.PostMoveAction);
            EmitLog($"{op.PlayerName} warped to {targetEra} (-{cost} Energy).");
            return true;
        }

        public void ResolveCurrentTile()
        {
            var op = ActiveOperative;
            var era = Registry?.GetEra(op.CurrentEra);
            var tile = era?.GetNode(op.TileIndex);
            if (op == null || tile == null) return;

            switch (tile.TileKind)
            {
                case TileKind.Paradox:
                {
                    var pOut = Paradox.TriggerParadoxTile(State, op, StateMachine);
                    EmitLog($"{op.PlayerName} hit Paradox Node ({pOut.OldParadox} -> {pOut.NewParadox}).");
                    if (pOut.TriggeredDangerDraw && !State.GameOver)
                    {
                        ResolveDangerEncounter(op, era);
                    }
                    break;
                }
                case TileKind.Clue:
                {
                    var clue = Decks.DrawBlindClue(State, op.CurrentEra);
                    if (clue != null)
                    {
                        TriangulationTracker.ProcessClueDrawn(op, clue, op.CurrentEra);
                        Decks.TryAddClueToHand(op, clue);
                        EmitLog($"{op.PlayerName} drew {(clue.IsDecoy ? "Decoy" : clue.ArtifactName)} clue.");
                    }
                    break;
                }
                case TileKind.Event:
                {
                    var evt = Decks.DrawEventCard(State, op.CurrentEra);
                    if (evt != null)
                    {
                        int? roll = evt.NeedsD6Roll ? rng.Next(1, 7) : (int?)null;
                        var res = Cards.ResolveEventCard(State, op, evt, roll, Paradox, Decks, era, StateMachine);
                        EmitLog(res.Summary);
                    }
                    break;
                }
                case TileKind.Danger:
                    ResolveDangerEncounter(op, era);
                    break;
                case TileKind.Artifact:
                {
                    if (op.CarriedArtifactsFifo.Count > 0)
                    {
                        var ret = Artifacts.TryReturnArtifactFifo(State, op, era, StateMachine, Paradox);
                        EmitLog($"{op.PlayerName} Artifact return result: {ret}.");
                    }
                    else
                    {
                        var pick = Artifacts.TryRetrieveDisplacedArtifact(State, op, StateMachine, Paradox);
                        EmitLog($"{op.PlayerName} Artifact retrieval result: {pick}.");
                    }
                    break;
                }
            }

            if (!State.GameOver && StateMachine.CurrentState == GameState.Exploring)
            {
                StateMachine.TrySetSubPhase(ExploringSubPhase.PostMoveAction);
            }
        }

        public bool RestCurrentOperative()
        {
            var op = ActiveOperative;
            if (op == null || !Abilities.TryRest(op, Paradox)) return false;
            EmitLog($"{op.PlayerName} rested (+3 Energy).");
            EndTurn();
            return true;
        }

        public void EndTurn()
        {
            if (State == null || State.GameOver || State.Operatives.Count == 0) return;

            if (State.TemporalGlitchTurns > 0 && State.CurrentPlayerIndex == 0)
            {
                State.TemporalGlitchTurns--;
            }

            State.CurrentPlayerIndex = (State.CurrentPlayerIndex + 1) % State.Operatives.Count;
            if (State.CurrentPlayerIndex == 0)
            {
                State.TurnNumber++;
            }

            var next = ActiveOperative;
            if (next != null)
            {
                next.UsedAbilityThisTurn = false;
                next.UsedForesightThisTurn = false;
                if (next.ActiveCooldown > 0) next.ActiveCooldown--;
                if (next.PassiveCooldown > 0) next.PassiveCooldown--;
                if (next.ReverseTimeCooldown > 0) next.ReverseTimeCooldown--;
                if (next.TemporalForesightCooldown > 0) next.TemporalForesightCooldown--;
            }

            MovesRemaining = 0;
            StepsTakenThisTurn = 0;
            ReverseDirectionActive = false;
            MomentumActive = false;
            State.StateVersion++;

            if (StateMachine.CurrentState == GameState.Exploring)
            {
                StateMachine.TrySetSubPhase(ExploringSubPhase.RollDice);
            }
        }

        public MatchResultSnapshot BuildResultSnapshot()
        {
            bool collapse = State.EndReason == "collapse" || State.TimelineMeter > Paradox.MaxTimelineBreach;
            var result = new MatchResultSnapshot
            {
                IsTimelineCollapse = collapse,
                EndReason = string.IsNullOrEmpty(State.EndReason) ? (collapse ? "collapse" : "allComplete") : State.EndReason,
                FinalTimelineMeter = State.TimelineMeter,
                TotalTurns = State.TurnNumber
            };

            var ordered = new List<OperativeMatchState>(State.Operatives.Count);
            var seen = new HashSet<int>();
            foreach (int pid in State.PlacementQueue)
            {
                var found = State.Operatives.Find(o => o.PlayerId == pid);
                if (found != null && seen.Add(pid)) ordered.Add(found);
            }

            var unfinished = new List<OperativeMatchState>();
            foreach (var op in State.Operatives)
            {
                if (!seen.Contains(op.PlayerId)) unfinished.Add(op);
            }
            unfinished.Sort((a, b) =>
            {
                int artCmp = (b.CarriedArtifactsFifo.Count > 0 ? 1 : 0).CompareTo(a.CarriedArtifactsFifo.Count > 0 ? 1 : 0);
                if (artCmp != 0) return artCmp;
                int clueCmp = b.Triangulation.CompletedSteps.CompareTo(a.Triangulation.CompletedSteps);
                if (clueCmp != 0) return clueCmp;
                int pCmp = a.Paradox.CompareTo(b.Paradox);
                if (pCmp != 0) return pCmp;
                return b.Energy.CompareTo(a.Energy);
            });
            ordered.AddRange(unfinished);

            for (int i = 0; i < ordered.Count; i++)
            {
                var op = ordered[i];
                op.PlacementRank = i + 1;
                result.Rankings.Add(new OperativeResultSummary
                {
                    PlayerId = op.PlayerId,
                    PlayerName = op.PlayerName,
                    RoleId = op.RoleId,
                    PlacementRank = op.PlacementRank,
                    Completed = op.Completed,
                    HasRelicInHand = op.CarriedArtifactsFifo.Count > 0,
                    MissionArtifactNickname = op.MissionArtifactNickname,
                    CluesCollected = op.Triangulation.CompletedSteps,
                    EnergyRemaining = op.Energy,
                    ParadoxLevel = op.Paradox,
                    EstimatedScore = ComputeScore(op)
                });
            }

            result.WinnerName = !collapse && result.Rankings.Count > 0 ? result.Rankings[0].PlayerName : string.Empty;
            return result;
        }

        private void ResolveDangerEncounter(OperativeMatchState op, EraDefinitionSO era)
        {
            var card = Decks.DrawDangerCard(State, op.CurrentEra);
            if (card == null) return;
            int roll = rng.Next(1, 7);
            var res = Cards.ResolveDangerCard(State, op, card, roll, Paradox, Decks, era, StateMachine);
            EmitLog(res.Summary);
        }

        private int ComputeScore(OperativeMatchState op)
        {
            var bal = Registry?.BalanceConfig;
            int score = 0;
            if (op.Completed)
            {
                score += (bal != null ? bal.ScoreCompleteMission : 10) + (bal != null ? bal.ScoreReturnArtifactCorrect : 5);
            }
            else
            {
                score += bal != null ? bal.ScoreMissionFailurePenalty : -5;
            }
            score += op.Triangulation.CompletedSteps * (bal != null ? bal.ScorePerClue : 1);
            score += op.Energy * (bal != null ? bal.ScorePerUnusedEnergy : 1);
            if (op.Paradox <= 1) score += bal != null ? bal.ScoreParadoxLowBonus : 2;
            else if (op.Paradox >= 4) score += bal != null ? bal.ScoreParadoxHighPenalty : -3;
            return score;
        }

        private void EmitLog(string msg)
        {
            LastEventSummary = msg;
            OnLog?.Invoke(msg);
        }
    }
}
