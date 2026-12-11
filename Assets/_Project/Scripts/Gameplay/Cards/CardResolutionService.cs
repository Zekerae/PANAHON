using System;
using UnityEngine;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Paradox;

namespace Panahon.V2.Gameplay.Cards
{
    public struct CardResolutionOutcome
    {
        public bool Succeeded;
        public bool NegatedByShield;
        public bool RequiresChoice;
        public string Summary;
    }

    /// <summary>
    /// Evaluates all 16 Danger D6 checks + fail penalties (including Guardian Aegis & Strategist Supply Line)
    /// and all 20 Event card effects matching web baseline 3f719a4.
    /// </summary>
    public class CardResolutionService
    {
        public static bool EvaluateDangerRoll(DangerCardSO card, int d6Roll)
        {
            if (card == null) return true;
            switch (card.CheckKind)
            {
                case DangerCheckKind.Exact: return d6Roll == card.CheckThreshold;
                case DangerCheckKind.GreaterOrEqual: return d6Roll >= card.CheckThreshold;
                case DangerCheckKind.LessOrEqual: return d6Roll <= card.CheckThreshold;
                case DangerCheckKind.Odd: return d6Roll % 2 != 0;
                case DangerCheckKind.Even: return d6Roll % 2 == 0;
                default: return d6Roll >= 4;
            }
        }

        public CardResolutionOutcome ResolveDangerCard(
            MatchStateSnapshot match,
            OperativeMatchState target,
            DangerCardSO card,
            int d6Roll,
            ParadoxSystem paradox,
            DeckService decks,
            EraDefinitionSO currentEra,
            GameStateMachine stateMachine = null)
        {
            var outcome = new CardResolutionOutcome();
            if (match == null || target == null || card == null) return outcome;

            // Sanctuary Shield (Safe ka rito sa Intra) negates and consumes next Danger card
            if (target.SanctuaryShield)
            {
                target.SanctuaryShield = false;
                outcome.Succeeded = true;
                outcome.NegatedByShield = true;
                outcome.Summary = $"{target.PlayerName}'s Sanctuary Shield completely negated {card.CardName}!";
                GrantStrategistSupplyLine(match, target, paradox);
                return outcome;
            }

            bool passed = EvaluateDangerRoll(card, d6Roll);
            outcome.Succeeded = passed;
            if (passed)
            {
                GrantStrategistSupplyLine(match, target, paradox);
                outcome.Summary = $"{target.PlayerName} rolled {d6Roll} and survived {card.CardName}!";
                return outcome;
            }

            paradox?.ModifyHealth(target, -1);

            bool hasAegis = target.RoleId == OperativeRoleId.Guardian;
            int reduction = hasAegis ? 1 : 0;

            switch (card.FailEffectKind)
            {
                case DangerFailEffectKind.LoseEnergy:
                {
                    int loss = Mathf.Max(0, card.PrimaryPenalty - reduction);
                    paradox?.ModifyEnergy(target, -loss);
                    break;
                }
                case DangerFailEffectKind.LoseClueAndEnergy:
                {
                    if (target.HeldClueCardIds.Count > 0 && decks != null)
                    {
                        decks.DiscardClueAt(target, 0);
                    }
                    int loss = Mathf.Max(0, card.SecondaryPenalty - reduction);
                    if (loss > 0) paradox?.ModifyEnergy(target, -loss);
                    break;
                }
                case DangerFailEffectKind.SkipNextTurn:
                    target.SkipNextTurn = true;
                    break;
                case DangerFailEffectKind.LoseEnergyAndParadox:
                {
                    int eLoss = Mathf.Max(0, card.PrimaryPenalty - reduction);
                    if (eLoss > 0) paradox?.ModifyEnergy(target, -eLoss);
                    int pGain = (hasAegis && eLoss == 0) ? card.SecondaryPenalty : Mathf.Max(0, card.SecondaryPenalty - reduction);
                    if (pGain > 0) paradox?.ModifyParadox(match, target, pGain, stateMachine);
                    break;
                }
                case DangerFailEffectKind.MoveBackSpaces:
                {
                    int back = Mathf.Max(1, card.PrimaryPenalty - reduction);
                    MoveOperativeSpaces(target, currentEra, -back);
                    break;
                }
                case DangerFailEffectKind.IncreaseTimelineMeter:
                    paradox?.ModifyTimelineMeter(match, card.PrimaryPenalty, stateMachine);
                    break;
                case DangerFailEffectKind.RevealHandAndLoseMissionClue:
                {
                    if (decks != null && target.HeldClueCardIds.Count > 0)
                    {
                        int missionIdx = target.HeldClueCardIds.FindIndex(cid =>
                        {
                            var clue = decks.FindClueById(cid);
                            return clue != null && !clue.IsDecoy && clue.ArtifactId == target.MissionArtifactId;
                        });
                        decks.DiscardClueAt(target, missionIdx >= 0 ? missionIdx : 0);
                    }
                    break;
                }
                case DangerFailEffectKind.LoseEnergyAndMoveBack:
                {
                    int eLoss = Mathf.Max(0, card.PrimaryPenalty - reduction);
                    int back = Mathf.Max(1, card.SecondaryPenalty - reduction);
                    paradox?.ModifyEnergy(target, -eLoss);
                    MoveOperativeSpaces(target, currentEra, -back);
                    break;
                }
                case DangerFailEffectKind.ConvertClueToDecoy:
                {
                    if (decks != null)
                    {
                        for (int i = 0; i < target.HeldClueCardIds.Count; i++)
                        {
                            var clue = decks.FindClueById(target.HeldClueCardIds[i]);
                            if (clue != null && !clue.IsDecoy)
                            {
                                target.HeldClueCardIds[i] = $"decoy_{target.CurrentEra.ToEraKey()}_0";
                                break;
                            }
                        }
                    }
                    break;
                }
            }

            outcome.Summary = $"{target.PlayerName} rolled {d6Roll} and failed {card.CardName}: {card.FailMessage} (-1 Health, {target.Health}/{OperativeMatchState.MaxHealth}).";
            return outcome;
        }

        public CardResolutionOutcome ResolveEventCard(
            MatchStateSnapshot match,
            OperativeMatchState target,
            EventCardSO card,
            int? d6Roll,
            ParadoxSystem paradox,
            DeckService decks,
            EraDefinitionSO currentEra,
            GameStateMachine stateMachine = null)
        {
            var outcome = new CardResolutionOutcome { Succeeded = true };
            if (match == null || target == null || card == null) return outcome;

            switch (card.EffectKind)
            {
                case EventEffectKind.GainEnergy:
                    paradox?.ModifyEnergy(target, card.PrimaryValue);
                    outcome.Summary = $"{card.CardName}: +{card.PrimaryValue} Energy.";
                    break;

                case EventEffectKind.GainEnergyAndDrawClue:
                    paradox?.ModifyEnergy(target, card.PrimaryValue);
                    if (decks != null && decks.IsHandFull(target))
                    {
                        // Do not draw-and-lose the clue: tell the player the hand is full
                        // and leave the clue in the deck.
                        outcome.Summary = $"{card.CardName}: +{card.PrimaryValue} Energy. Hand full — clue stayed in the deck.";
                    }
                    else
                    {
                        var drawn = decks?.DrawBlindClue(match, target.CurrentEra);
                        if (drawn != null) decks.TryAddClueToHand(target, drawn);
                        outcome.Summary = $"{card.CardName}: +{card.PrimaryValue} Energy & drew 1 Clue.";
                    }
                    break;

                case EventEffectKind.GainEnergyAndParadox:
                    paradox?.ModifyEnergy(target, card.PrimaryValue);
                    paradox?.ModifyParadox(match, target, card.SecondaryValue, stateMachine);
                    outcome.Summary = $"{card.CardName}: +{card.PrimaryValue} Energy, +{card.SecondaryValue} Paradox.";
                    break;

                case EventEffectKind.SanctuaryShield:
                    target.SanctuaryShield = true;
                    outcome.Summary = $"{card.CardName}: Sanctuary Shield active.";
                    break;

                case EventEffectKind.GlobalTemporalGlitch:
                    match.TemporalGlitchTurns = Math.Max(match.TemporalGlitchTurns, card.PrimaryValue);
                    outcome.Summary = $"{card.CardName}: Global Temporal Disturbance active for {card.PrimaryValue} turns.";
                    break;

                case EventEffectKind.FreeAdvanceSteps:
                    MoveOperativeSpaces(target, currentEra, card.PrimaryValue);
                    outcome.Summary = $"{card.CardName}: Advanced {card.PrimaryValue} spaces.";
                    break;

                case EventEffectKind.GainEnergyAndSkipNextTurn:
                    paradox?.ModifyEnergy(target, card.PrimaryValue);
                    target.SkipNextTurn = true;
                    outcome.Summary = $"{card.CardName}: +{card.PrimaryValue} Energy, next turn skipped.";
                    break;

                case EventEffectKind.ReduceTimelineMeter:
                    paradox?.ModifyTimelineMeter(match, card.PrimaryValue, stateMachine);
                    outcome.Summary = $"{card.CardName}: Shared Timeline Meter reduced.";
                    break;

                case EventEffectKind.CleanseParadoxAndGainEnergy:
                    paradox?.ModifyEnergy(target, card.PrimaryValue);
                    paradox?.ModifyParadox(match, target, card.SecondaryValue, stateMachine);
                    outcome.Summary = $"{card.CardName}: +{card.PrimaryValue} Energy, {card.SecondaryValue} Paradox.";
                    break;

                case EventEffectKind.HealAllOperativesMythBonus:
                    for (int i = 0; i < match.Operatives.Count; i++)
                    {
                        var op = match.Operatives[i];
                        int heal = op.CurrentEra == EraId.Myth ? card.PrimaryValue : card.SecondaryValue;
                        paradox?.ModifyEnergy(op, heal);
                    }
                    outcome.Summary = $"{card.CardName}: Restored Energy to all operatives.";
                    break;

                case EventEffectKind.BatoBatoRollChooseEra:
                {
                    int roll = d6Roll ?? 4;
                    outcome.Succeeded = roll >= card.RollPassMin;
                    outcome.RequiresChoice = outcome.Succeeded;
                    outcome.Summary = outcome.Succeeded
                        ? $"{card.CardName}: Rolled {roll} — choose any Era Clue deck."
                        : $"{card.CardName}: Rolled {roll} — rune stones stayed silent.";
                    break;
                }

                case EventEffectKind.MaritesTrade:
                case EventEffectKind.PeekTopClues:
                case EventEffectKind.SecretChismisPick:
                case EventEffectKind.HideousPlanChoice:
                case EventEffectKind.AnitoGrabExchange:
                    outcome.RequiresChoice = true;
                    outcome.Summary = $"{card.CardName}: Awaiting operative choice.";
                    break;
            }

            return outcome;
        }

        private static void GrantStrategistSupplyLine(MatchStateSnapshot match, OperativeMatchState survivor, ParadoxSystem paradox)
        {
            if (match == null || survivor == null || paradox == null) return;
            for (int i = 0; i < match.Operatives.Count; i++)
            {
                var op = match.Operatives[i];
                if (op.RoleId == OperativeRoleId.Strategist)
                {
                    paradox.ModifyEnergy(survivor, 1);
                    return;
                }
            }
        }

        private static void MoveOperativeSpaces(OperativeMatchState op, EraDefinitionSO era, int spaces)
        {
            if (op == null || era == null || era.Nodes.Count == 0) return;
            int dir = spaces >= 0 ? 1 : -1;
            int count = Mathf.Abs(spaces);
            for (int s = 0; s < count; s++)
            {
                int next = EraGraphNavigator.GetNextTileIndex(era, op.TileIndex, op.PreviousTileIndex, dir, s);
                op.PreviousTileIndex = op.TileIndex;
                op.TileIndex = next;
            }
        }
    }
}
