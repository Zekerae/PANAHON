using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay;
using Panahon.V2.Gameplay.AI;
using Panahon.V2.Gameplay.Cards;
using Panahon.V2.Gameplay.Match;

namespace Panahon.V2.Tests.EditMode
{
    /// <summary>
    /// Vs-AI landing parity with the web game: rolling -> moving -> landing card
    /// modal/choice -> effect applied -> action phase. Covers every tile kind,
    /// AI read pacing, and the AI watchdog fallback.
    /// </summary>
    public class VsAiLandingAndPacingTests
    {
        private static MatchEngine CreateEngine(out SessionContext session, out MatchStateSnapshot match)
        {
            var reg = Resources.Load<GameRegistrySO>("PanahonGameRegistry");
            session = new SessionContext();
            session.BindRegistry(reg);
            match = session.EnsureStandaloneMockMatch(EraId.Spanish);
            var sm = new GameStateMachine();
            return new MatchEngine(reg, sm, match, session.MatchDecks, session.MatchRng);
        }

        private static OperativeMatchState BotExplorer(MatchEngine engine, MatchStateSnapshot match)
        {
            var op = match.Operatives.Find(o => o.RoleId == OperativeRoleId.Explorer);
            Assert.IsNotNull(op, "Setup: mock match must contain an Explorer operative.");
            op.IsAi = true;
            op.Completed = false;
            op.SkipNextTurn = false;
            op.Stranded = false;
            op.SanctuaryShield = false;
            op.UsedAbilityThisTurn = false;
            op.ActiveCooldown = 0;
            op.Energy = 10;
            op.Health = OperativeMatchState.MaxHealth;
            match.GameOver = false;
            match.CurrentPlayerIndex = match.Operatives.IndexOf(op);
            return op;
        }

        private static int FindNode(EraDefinitionSO era, TileKind kind)
        {
            for (int i = 0; i < era.Nodes.Count; i++)
                if (era.Nodes[i].TileKind == kind) return era.Nodes[i].Index;
            return 0;
        }

        private static int PlaceBeforeTile(MatchEngine engine, OperativeMatchState op, TileKind kind)
        {
            var era = engine.Registry.GetEra(op.CurrentEra);
            int target = FindNode(era, kind);
            int predecessor = -1;
            for (int i = 0; i < era.Nodes.Count; i++)
            {
                if (EraGraphNavigator.GetNextTileIndex(era, i, -1, 1, 0) == target) { predecessor = i; break; }
            }
            Assert.GreaterOrEqual(predecessor, 0, $"Setup: no node leads into the {kind} tile.");
            op.TileIndex = era.Nodes[predecessor].Index;
            op.PreviousTileIndex = -1;
            return target;
        }

        private static int RollAndStepOnto(MatchEngine engine, OperativeMatchState op, TileKind kind)
        {
            int landedIndex = PlaceBeforeTile(engine, op, kind);
            Assert.AreEqual(1, engine.RollDice(1), "Setup: forced roll of 1 must succeed.");
            engine.ConfirmPreMove();
            Assert.IsTrue(engine.MoveOneStep(), $"Setup: single step onto the {kind} tile must succeed.");
            return landedIndex;
        }

        private static void RunAiUntilClear(MatchEngine engine, MatchStateSnapshot match, int maxSteps = 200)
        {
            var ai = new OperativeAiController();
            for (int i = 0; i < maxSteps; i++)
            {
                if (match.PendingModal == null && match.PendingChoice == null) return;
                ai.ExecuteSingleStep(engine);
            }
            Assert.IsNull(match.PendingModal, "AI did not clear the modal within the step budget.");
            Assert.IsNull(match.PendingChoice, "AI did not clear the choice within the step budget.");
        }

        [Test]
        public void EventLanding_EffectAppliedAndModalShowsOutcome()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = BotExplorer(engine, match);
            op.Energy = 2;
            op.Paradox = 1;
            op.HeldClueCardIds.Clear();
            match.TimelineMeter = 3;
            match.TemporalGlitchTurns = 0;
            foreach (var other in match.Operatives) if (other != op) other.Energy = 2;

            int landedIndex = RollAndStepOnto(engine, op, TileKind.Event);

            Assert.IsNotNull(match.PendingModal, "Event tile must open a modal.");
            Assert.AreEqual("event", match.PendingModal.Type);
            var card = engine.Decks.FindEventById(match.PendingModal.CardId);
            Assert.IsNotNull(card, "Event modal must reference a real event card.");

            if (card.NeedsD6Roll)
            {
                Assert.IsTrue(match.PendingModal.NeedsRoll, "Rolling event card must require a die roll.");
                Assert.IsTrue(engine.RollEventDie());
                StringAssert.Contains("Rolled " + match.PendingModal.DiceRoll, match.PendingModal.Body);
                bool success = match.PendingModal.DiceRoll >= card.RollPassMin;
                Assert.IsTrue(engine.DismissModal());
                if (success)
                {
                    Assert.IsNotNull(match.PendingChoice, "Successful rune roll must offer the era choice.");
                    Assert.AreEqual("batoBatoEra", match.PendingChoice.Type);
                }
                else
                {
                    Assert.IsNull(match.PendingChoice, "Failed rune roll must not offer a choice.");
                }
            }
            else
            {
                // Non-roll events apply their effect BEFORE the modal is dismissed.
                switch (card.EffectKind)
                {
                    case EventEffectKind.GainEnergy:
                        Assert.AreEqual(2 + card.PrimaryValue, op.Energy, card.CardName);
                        break;
                    case EventEffectKind.GainEnergyAndDrawClue:
                        Assert.AreEqual(2 + card.PrimaryValue, op.Energy, card.CardName);
                        Assert.AreEqual(1, op.HeldClueCardIds.Count, card.CardName);
                        break;
                    case EventEffectKind.GainEnergyAndParadox:
                        Assert.AreEqual(2 + card.PrimaryValue, op.Energy, card.CardName);
                        Assert.AreEqual(1 + card.SecondaryValue, op.Paradox, card.CardName);
                        break;
                    case EventEffectKind.SanctuaryShield:
                        Assert.IsTrue(op.SanctuaryShield, card.CardName);
                        break;
                    case EventEffectKind.GlobalTemporalGlitch:
                        Assert.AreEqual(card.PrimaryValue, match.TemporalGlitchTurns, card.CardName);
                        break;
                    case EventEffectKind.FreeAdvanceSteps:
                        Assert.AreNotEqual(landedIndex, op.TileIndex, card.CardName);
                        break;
                    case EventEffectKind.GainEnergyAndSkipNextTurn:
                        Assert.AreEqual(2 + card.PrimaryValue, op.Energy, card.CardName);
                        Assert.IsTrue(op.SkipNextTurn, card.CardName);
                        break;
                    case EventEffectKind.ReduceTimelineMeter:
                        Assert.AreEqual(3 + card.PrimaryValue, match.TimelineMeter, card.CardName);
                        break;
                    case EventEffectKind.CleanseParadoxAndGainEnergy:
                        Assert.AreEqual(2 + card.PrimaryValue, op.Energy, card.CardName);
                        Assert.AreEqual(MathfMax0(1 + card.SecondaryValue), op.Paradox, card.CardName);
                        break;
                    case EventEffectKind.HealAllOperativesMythBonus:
                    {
                        var other = match.Operatives.Find(o => o != op);
                        int expected = 2 + (other.CurrentEra == EraId.Myth ? card.PrimaryValue : card.SecondaryValue);
                        Assert.AreEqual(expected, other.Energy, card.CardName);
                        break;
                    }
                    case EventEffectKind.MaritesTrade:
                    case EventEffectKind.SecretChismisPick:
                    case EventEffectKind.HideousPlanChoice:
                    case EventEffectKind.AnitoGrabExchange:
                        Assert.AreEqual(card.CardId, match.PendingModal.PayloadCardId,
                            "Choice events must carry their card id so dismiss creates the follow-up choice.");
                        break;
                    case EventEffectKind.PeekTopClues:
                        StringAssert.Contains("Top clues", match.PendingModal.Body, card.CardName);
                        break;
                    default:
                        Assert.Fail($"Unhandled event kind in test: {card.EffectKind} ({card.CardName}).");
                        break;
                }
                StringAssert.Contains(card.CardName, match.PendingModal.Body);
            }

            RunAiUntilClear(engine, match);
            Assert.AreEqual(ExploringSubPhase.PostMoveAction, engine.StateMachine.SubPhase,
                "After the event modal/choice chain the turn must reach the action phase.");
        }

        private static int MathfMax0(int v) => v < 0 ? 0 : v;

        [Test]
        public void DangerLanding_AiRollsAppliesOutcomeAndDismisses()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = BotExplorer(engine, match);

            RollAndStepOnto(engine, op, TileKind.Danger);

            Assert.IsNotNull(match.PendingModal, "Danger tile must open a modal.");
            Assert.AreEqual("danger", match.PendingModal.Type);
            Assert.IsTrue(match.PendingModal.NeedsRoll);
            int healthBefore = op.Health;

            var ai = new OperativeAiController();
            string rolledBody = null;
            int rolledValue = 0;
            string dangerCardId = null;
            for (int i = 0; i < 60 && match.PendingModal != null; i++)
            {
                ai.ExecuteSingleStep(engine);
                var m = match.PendingModal;
                if (m != null && m.Rolled && rolledBody == null)
                {
                    rolledBody = m.Body;
                    rolledValue = m.DiceRoll;
                    dangerCardId = m.CardId;
                }
            }

            Assert.IsNull(match.PendingModal, "AI must dismiss the danger modal after rolling.");
            Assert.IsNotNull(rolledBody, "AI must roll the danger die before dismissing.");
            var dangerCard = engine.Decks.FindDangerById(dangerCardId);
            Assert.IsNotNull(dangerCard);
            bool passed = CardResolutionService.EvaluateDangerRoll(dangerCard, rolledValue);
            if (passed)
            {
                Assert.AreEqual(healthBefore, op.Health, "Surviving a danger card must not cost Health.");
                StringAssert.Contains("survived", rolledBody);
            }
            else
            {
                Assert.AreEqual(healthBefore - 1, op.Health, "Failing a danger card must cost 1 Health.");
                StringAssert.Contains("failed", rolledBody);
            }
            Assert.AreEqual(ExploringSubPhase.PostMoveAction, engine.StateMachine.SubPhase);
        }

        [Test]
        public void ClueLanding_AiChoosesClueIntoHand()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = BotExplorer(engine, match);
            op.HeldClueCardIds.Clear();

            RollAndStepOnto(engine, op, TileKind.Clue);
            RunAiUntilClear(engine, match);

            Assert.AreEqual(1, op.HeldClueCardIds.Count, "AI clue pick must land in the bot's hand.");
            int playerIndexBefore = match.CurrentPlayerIndex;
            engine.EndTurn();
            Assert.AreNotEqual(playerIndexBefore, match.CurrentPlayerIndex, "Turn must advance after the clue chain.");
        }

        [Test]
        public void ParadoxLanding_ParadoxAppliedAtLanding()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = BotExplorer(engine, match);
            op.Paradox = 0;

            RollAndStepOnto(engine, op, TileKind.Paradox);

            Assert.IsNotNull(match.PendingModal, "Paradox tile must open a modal.");
            Assert.AreEqual("paradox", match.PendingModal.Type);
            Assert.AreEqual(1, op.Paradox, "Paradox increase must apply before the modal is dismissed.");

            RunAiUntilClear(engine, match, 120);
            Assert.AreEqual(ExploringSubPhase.PostMoveAction, engine.StateMachine.SubPhase);
        }

        [Test]
        public void TimeGateLanding_AiWarpsToMissionEra()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = BotExplorer(engine, match);
            op.MissionPhase = 3;
            op.CurrentEra = op.MissionOriginEra == EraId.Spanish ? EraId.American : EraId.Spanish;
            op.Energy = 10;

            RollAndStepOnto(engine, op, TileKind.TimeGate);
            RunAiUntilClear(engine, match, 150);

            Assert.AreEqual(op.MissionOriginEra, op.CurrentEra, "Phase-3 bot must warp toward its origin era.");
            Assert.AreEqual(9, op.Energy, "Explorer time-gate warp costs 1 Energy.");
        }

        [Test]
        public void ArtifactLanding_AiRetrievesRelicIntoCarriedFifo()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = BotExplorer(engine, match);
            op.Triangulation.OriginAnchor = true;
            op.Triangulation.RiftVector = true;
            op.Triangulation.ImpactSighting = true;
            op.MissionPhase = 2;
            op.CurrentEra = op.MissionDisplacedEra;
            op.CarriedArtifactsFifo.Clear();

            RollAndStepOnto(engine, op, TileKind.Artifact);

            Assert.IsNotNull(match.PendingModal, "Retrieval landing must open a modal.");
            Assert.AreEqual("artifact", match.PendingModal.Type);
            Assert.AreEqual(1, op.CarriedArtifactsFifo.Count, "Relic must be carried after landing retrieval.");

            RunAiUntilClear(engine, match, 120);
            Assert.AreEqual(ExploringSubPhase.PostMoveAction, engine.StateMachine.SubPhase);
        }

        [Test]
        public void AiModalPacing_DangerCardShownBeforeRollAndHeldAfterRoll()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = BotExplorer(engine, match);

            RollAndStepOnto(engine, op, TileKind.Danger);
            Assert.IsNotNull(match.PendingModal);
            Assert.IsFalse(match.PendingModal.Rolled);

            var ai = new OperativeAiController();
            ai.ExecuteSingleStep(engine);
            Assert.IsNotNull(match.PendingModal, "Danger modal must stay visible.");
            Assert.IsFalse(match.PendingModal.Rolled, "AI must let the card show before rolling (web pre-roll pause).");

            int guard = 0;
            while (match.PendingModal != null && !match.PendingModal.Rolled && guard++ < 6) ai.ExecuteSingleStep(engine);
            Assert.IsNotNull(match.PendingModal);
            Assert.IsTrue(match.PendingModal.Rolled, "AI must roll the danger die after the show pause.");
            Assert.AreNotEqual(0, match.PendingModal.DiceRoll);

            ai.ExecuteSingleStep(engine);
            Assert.IsNotNull(match.PendingModal, "AI must hold the rolled danger card for the long read pause.");

            guard = 0;
            while (match.PendingModal != null && guard++ < 30) ai.ExecuteSingleStep(engine);
            Assert.IsNull(match.PendingModal, "AI must dismiss after the read pause elapses.");
        }

        [Test]
        public void AiChoicePacing_ClueChoiceHeldOnScreenBeforeResolve()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = BotExplorer(engine, match);
            op.HeldClueCardIds.Clear();

            RollAndStepOnto(engine, op, TileKind.Clue);
            Assert.IsNotNull(match.PendingChoice, "Clue tile must offer a choice first.");
            Assert.AreEqual("clueDisplay", match.PendingChoice.Type);

            var ai = new OperativeAiController();
            ai.ExecuteSingleStep(engine);
            Assert.IsNotNull(match.PendingChoice, "Choice must be held on screen for observers (web choice pause).");
            ai.ExecuteSingleStep(engine);
            ai.ExecuteSingleStep(engine);
            Assert.IsNotNull(match.PendingChoice, "Choice must not resolve invisibly on the first bot step.");

            int guard = 0;
            while (match.PendingChoice != null && guard++ < 15) ai.ExecuteSingleStep(engine);
            Assert.IsNull(match.PendingChoice, "AI must resolve the choice after the read pause.");

            RunAiUntilClear(engine, match);
            Assert.AreEqual(1, op.HeldClueCardIds.Count);
        }

        [Test]
        public void AiWatchdog_ThrowingChoiceFallbackResolvesThroughEngine()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = BotExplorer(engine, match);

            string nonDecoyClueId = null;
            for (int i = 0; i < engine.Registry.Clues.Count; i++)
            {
                var c = engine.Registry.Clues[i];
                if (c != null && !c.IsDecoy) { nonDecoyClueId = c.CardId; break; }
            }
            Assert.IsNotNull(nonDecoyClueId, "Setup: registry must contain a non-decoy clue.");

            match.PendingChoice = new PendingChoiceState
            {
                Type = "clueHandLimit",
                PlayerId = op.PlayerId,
                Title = "Hand Limit",
                Body = "Discard one clue.",
                ReturnPhase = "action",
                PayloadIds = new List<string> { nonDecoyClueId },
                OptionActions = new List<string> { "discard_drawn" },
                OptionLabels = new List<string> { "Discard drawn clue" }
            };
            // Null hand makes the AI hand-limit picker throw; the watchdog must recover
            // by resolving through the engine, not by deleting the choice.
            op.HeldClueCardIds = null;

            var logs = new List<string>();
            engine.OnLog += logs.Add;

            var ai = new OperativeAiController();
            int guard = 0;
            while (match.PendingChoice != null && guard++ < 15) ai.ExecuteSingleStep(engine);

            Assert.IsNull(match.PendingChoice, "Watchdog must not stall on a throwing choice.");
            Assert.IsTrue(logs.Exists(l => l.Contains("discarded the drawn clue")),
                "Fallback must resolve via MatchEngine.ResolveChoice so the effect applies. Logs: " + string.Join(" | ", logs));
            op.HeldClueCardIds = new List<string>();
        }

        [Test]
        public void EventService_EveryRegistryCardAppliesEffectOrRequiresChoice()
        {
            var engine = CreateEngine(out _, out var match);
            var op = match.Operatives[0];

            Assert.IsTrue(engine.Registry.Events.Count > 0, "Registry must contain event cards.");
            foreach (var card in engine.Registry.Events)
            {
                if (card == null) continue;

                foreach (var p in match.Operatives)
                {
                    p.CurrentEra = card.Era;
                    p.Energy = 2;
                    p.Health = OperativeMatchState.MaxHealth;
                    p.SanctuaryShield = false;
                    p.SkipNextTurn = false;
                    p.HeldClueCardIds.Clear();
                }
                op.Paradox = 3;
                op.TileIndex = FindNode(engine.Registry.GetEra(card.Era), TileKind.Start);
                op.PreviousTileIndex = -1;
                match.TimelineMeter = 3;
                match.TemporalGlitchTurns = 0;
                match.GameOver = false;

                var eraDef = engine.Registry.GetEra(card.Era);
                int? roll = card.NeedsD6Roll || card.EffectKind == EventEffectKind.BatoBatoRollChooseEra
                    ? card.RollPassMin
                    : (int?)null;
                var outcome = engine.Cards.ResolveEventCard(match, op, card, roll, engine.Paradox, engine.Decks, eraDef, engine.StateMachine);

                Assert.IsFalse(string.IsNullOrEmpty(outcome.Summary), $"{card.CardName} must produce an outcome summary.");
                switch (card.EffectKind)
                {
                    case EventEffectKind.GainEnergy:
                        Assert.AreEqual(2 + card.PrimaryValue, op.Energy, card.CardName);
                        break;
                    case EventEffectKind.GainEnergyAndDrawClue:
                        Assert.AreEqual(2 + card.PrimaryValue, op.Energy, card.CardName);
                        Assert.AreEqual(1, op.HeldClueCardIds.Count, card.CardName);
                        break;
                    case EventEffectKind.GainEnergyAndParadox:
                        Assert.AreEqual(2 + card.PrimaryValue, op.Energy, card.CardName);
                        Assert.AreEqual(3 + card.SecondaryValue, op.Paradox, card.CardName);
                        break;
                    case EventEffectKind.SanctuaryShield:
                        Assert.IsTrue(op.SanctuaryShield, card.CardName);
                        break;
                    case EventEffectKind.GlobalTemporalGlitch:
                        Assert.AreEqual(card.PrimaryValue, match.TemporalGlitchTurns, card.CardName);
                        break;
                    case EventEffectKind.FreeAdvanceSteps:
                        Assert.AreNotEqual(FindNode(eraDef, TileKind.Start), op.TileIndex, card.CardName);
                        break;
                    case EventEffectKind.GainEnergyAndSkipNextTurn:
                        Assert.AreEqual(2 + card.PrimaryValue, op.Energy, card.CardName);
                        Assert.IsTrue(op.SkipNextTurn, card.CardName);
                        break;
                    case EventEffectKind.ReduceTimelineMeter:
                        Assert.AreEqual(3 + card.PrimaryValue, match.TimelineMeter, card.CardName);
                        break;
                    case EventEffectKind.CleanseParadoxAndGainEnergy:
                        Assert.AreEqual(2 + card.PrimaryValue, op.Energy, card.CardName);
                        Assert.AreEqual(3 + card.SecondaryValue, op.Paradox, card.CardName);
                        break;
                    case EventEffectKind.HealAllOperativesMythBonus:
                    {
                        var other = match.Operatives.Find(o => o != op);
                        int expected = 2 + (card.Era == EraId.Myth ? card.PrimaryValue : card.SecondaryValue);
                        Assert.AreEqual(expected, other.Energy, card.CardName);
                        break;
                    }
                    case EventEffectKind.BatoBatoRollChooseEra:
                        Assert.IsTrue(outcome.Succeeded, card.CardName);
                        Assert.IsTrue(outcome.RequiresChoice, card.CardName);
                        break;
                    case EventEffectKind.MaritesTrade:
                    case EventEffectKind.PeekTopClues:
                    case EventEffectKind.SecretChismisPick:
                    case EventEffectKind.HideousPlanChoice:
                    case EventEffectKind.AnitoGrabExchange:
                        Assert.IsTrue(outcome.RequiresChoice, $"{card.CardName} must require a follow-up choice.");
                        break;
                    default:
                        Assert.Fail($"Unhandled event kind in test: {card.EffectKind} ({card.CardName}).");
                        break;
                }
            }
        }

        [Test]
        public void EventService_GainEnergyAndDrawClue_HandFullKeepsClueInDeck()
        {
            var engine = CreateEngine(out _, out var match);
            var op = match.Operatives[0];
            EventCardSO card = null;
            for (int i = 0; i < engine.Registry.Events.Count; i++)
            {
                if (engine.Registry.Events[i] != null && engine.Registry.Events[i].EffectKind == EventEffectKind.GainEnergyAndDrawClue)
                {
                    card = engine.Registry.Events[i];
                    break;
                }
            }
            Assert.IsNotNull(card, "Registry must contain a GainEnergyAndDrawClue event.");

            op.Energy = 2;
            op.HeldClueCardIds.Clear();
            for (int i = 0; i < engine.Decks.MaxClueHandSize; i++) op.HeldClueCardIds.Add("dummy_" + i);

            var eraDef = engine.Registry.GetEra(op.CurrentEra);
            var outcome = engine.Cards.ResolveEventCard(match, op, card, null, engine.Paradox, engine.Decks, eraDef, engine.StateMachine);

            Assert.AreEqual(2 + card.PrimaryValue, op.Energy, "Energy gain must still apply at full hand.");
            Assert.AreEqual(engine.Decks.MaxClueHandSize, op.HeldClueCardIds.Count, "Full hand must not absorb a lost clue.");
            StringAssert.Contains("Hand full", outcome.Summary);
        }
    }
}
