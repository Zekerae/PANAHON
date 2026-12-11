using NUnit.Framework;
using UnityEngine;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay;
using Panahon.V2.Gameplay.AI;
using Panahon.V2.Gameplay.Match;

namespace Panahon.V2.Tests.EditMode
{
    public class VsAiFlowTests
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

        private static int FindNode(EraDefinitionSO era, TileKind kind, bool wantKind = true)
        {
            for (int i = 0; i < era.Nodes.Count; i++)
                if ((era.Nodes[i].TileKind == kind) == wantKind) return era.Nodes[i].Index;
            return 0;
        }

        [Test]
        public void Initiative_ReordersOperativesAndPicksFirstPlayer()
        {
            var engine = CreateEngine(out var session, out var match);
            Assert.IsFalse(match.InitiativeDone);

            Assert.IsTrue(engine.RollInitiative());
            Assert.IsTrue(match.InitiativeDone);
            Assert.AreEqual(0, match.CurrentPlayerIndex);
            Assert.AreEqual(match.Operatives.Count, match.InitiativeRolls.Count);
            for (int i = 1; i < match.InitiativeRolls.Count; i++)
                Assert.GreaterOrEqual(match.InitiativeRolls[i - 1], match.InitiativeRolls[i], "Initiative rolls must be sorted descending.");
            Assert.AreEqual(ExploringSubPhase.RollDice, engine.StateMachine.SubPhase);
            Assert.IsFalse(engine.RollInitiative(), "Initiative must only run once.");
        }

        [Test]
        public void Timer_ExpiryEndsMatchWithTimeReason()
        {
            var engine = CreateEngine(out _, out var match);
            match.MatchTimeRemainingSeconds = 5f;
            engine.TickTimer(4f);
            Assert.IsFalse(match.GameOver);
            engine.TickTimer(2f);
            Assert.IsTrue(match.GameOver);
            Assert.AreEqual("time", match.EndReason);
            Assert.AreEqual(0f, match.MatchTimeRemainingSeconds);
            engine.TickTimer(10f); // idempotent after game over
            Assert.AreEqual("time", match.EndReason);
        }

        [Test]
        public void ResolveChoice_RejectsActionsNotOfferedAndKeepsChoicePending()
        {
            var engine = CreateEngine(out _, out var match);
            var operative = match.Operatives[0];
            match.PendingChoice = new PendingChoiceState
            {
                Type = "anitoGrab",
                PlayerId = operative.PlayerId,
                OptionActions = new System.Collections.Generic.List<string> { "anito_decline" }
            };
            var pending = match.PendingChoice;

            Assert.IsFalse(engine.ResolveChoice("anito_accept"));
            Assert.AreSame(pending, match.PendingChoice, "Rejected actions must leave the active choice intact.");
            Assert.AreEqual("anito_decline", match.PendingChoice.OptionActions[0]);
        }

        [Test]
        public void ResolveChoice_RejectsChoicesWithUnknownOwner()
        {
            var engine = CreateEngine(out _, out var match);
            match.PendingChoice = new PendingChoiceState
            {
                Type = "eventChoice",
                PlayerId = int.MaxValue,
                OptionActions = new System.Collections.Generic.List<string> { "drawClue" }
            };

            Assert.IsFalse(engine.ResolveChoice("drawClue"));
            Assert.IsNotNull(match.PendingChoice, "An invalid owner must not resolve the choice as the active operative.");
        }

        [Test]
        public void BuildResultSnapshot_ReportsVictoryCollapseAndTimerExpiry()
        {
            var engine = CreateEngine(out _, out var match);

            match.PlacementQueue.AddRange(new[] { 2, 0, 3, 1 });
            foreach (var operative in match.Operatives) operative.Completed = true;
            match.GameOver = true;
            match.EndReason = "allComplete";
            var victory = engine.BuildResultSnapshot();
            Assert.IsFalse(victory.IsTimelineCollapse);
            Assert.AreEqual("allComplete", victory.EndReason);
            CollectionAssert.AreEqual(new[] { 2, 0, 3, 1 }, victory.Rankings.ConvertAll(r => r.PlayerId));
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, victory.Rankings.ConvertAll(r => r.PlacementRank));
            Assert.IsTrue(victory.Rankings.TrueForAll(r => r.Completed));

            match.TimelineMeter = 6;
            match.EndReason = "collapse";
            var collapse = engine.BuildResultSnapshot();
            Assert.IsTrue(collapse.IsTimelineCollapse);
            Assert.AreEqual("collapse", collapse.EndReason);

            match.TimelineMeter = 0;
            match.EndReason = string.Empty;
            match.GameOver = false;
            match.MatchTimeRemainingSeconds = 1f;
            engine.TickTimer(2f);
            var expired = engine.BuildResultSnapshot();
            Assert.IsFalse(expired.IsTimelineCollapse);
            Assert.AreEqual("time", expired.EndReason);
        }

        [Test]
        public void Warp_RequiresTimeGateTile()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = engine.ActiveOperative;
            var era = engine.Registry.GetEra(op.CurrentEra);

            op.TileIndex = FindNode(era, TileKind.TimeGate, wantKind: false);
            op.Energy = 10;
            var target = (EraId)(((int)op.CurrentEra + 1) % 4);
            Assert.IsFalse(engine.TryWarpThroughTimeGate(target), "Warp away from a Time Gate tile must fail.");

            op.TileIndex = FindNode(era, TileKind.TimeGate);
            Assert.IsTrue(engine.TryWarpThroughTimeGate(target), "Warp from a Time Gate tile must succeed.");
            Assert.AreEqual(target, op.CurrentEra);
        }

        [Test]
        public void DangerTile_PausesInModalUntilRolledAndDismissed()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = engine.ActiveOperative;
            var era = engine.Registry.GetEra(op.CurrentEra);
            int dangerIdx = FindNode(era, TileKind.Danger);

            int predecessor = -1;
            for (int i = 0; i < era.Nodes.Count; i++)
            {
                if (EraGraphNavigator.GetNextTileIndex(era, i, -1, 1, 0) == dangerIdx) { predecessor = i; break; }
            }
            Assert.GreaterOrEqual(predecessor, 0, "Test setup: no node leads into the danger tile.");

            op.TileIndex = predecessor;
            op.PreviousTileIndex = -1;
            op.Energy = 10;
            Assert.AreEqual(1, engine.RollDice(1));
            engine.ConfirmPreMove();
            Assert.IsTrue(engine.MoveOneStep());

            Assert.IsNotNull(match.PendingModal, "Danger tile must open a pending modal.");
            Assert.AreEqual("danger", match.PendingModal.Type);
            Assert.IsTrue(match.PendingModal.NeedsRoll);
            int playerIndexBefore = match.CurrentPlayerIndex;
            var stateMachine = engine.StateMachine;
            var decks = engine.Decks;
            engine = new MatchEngine(engine.Registry, stateMachine, match, decks, new System.Random(match.MatchSeed));
            Assert.IsFalse(engine.MoveOneStep(), "Movement must block while a modal is pending after a scene reload.");
            engine.EndTurn();
            Assert.AreEqual(playerIndexBefore, match.CurrentPlayerIndex, "EndTurn must block while a modal is pending.");

            Assert.IsTrue(engine.RollDangerDie());
            Assert.IsTrue(engine.DismissModal());
            Assert.IsNull(match.PendingModal);
            Assert.AreEqual(ExploringSubPhase.PostMoveAction, engine.StateMachine.SubPhase);
        }

        [Test]
        public void SessionDecks_PersistAcrossEngineRecreation()
        {
            var engine = CreateEngine(out var session, out var match);
            Assert.IsNotNull(session.MatchDecks);
            Assert.AreSame(session.MatchDecks, engine.Decks);
            var drawn = engine.Decks.DrawBlindClue(match, EraId.Spanish);
            Assert.IsNotNull(drawn);

            var sm2 = new GameStateMachine();
            var engine2 = new MatchEngine(engine.Registry, sm2, match, session.MatchDecks, session.MatchRng);
            Assert.AreSame(session.MatchDecks, engine2.Decks, "A second engine (new era scene) must reuse the same decks.");
            Assert.AreEqual(3, engine2.Decks.GetFaceUpClues(EraId.Spanish).Count);
        }

        [Test]
        public void BotSoak_FourBotsProgressWithoutStalling()
        {
            var engine = CreateEngine(out _, out var match);
            foreach (var operative in match.Operatives) operative.IsAi = true;
            var ai = new OperativeAiController();

            bool sawClue = false;
            bool sawTriangulation = false;
            bool sawWarp = false;
            var startEras = new System.Collections.Generic.Dictionary<int, EraId>();
            foreach (var operative in match.Operatives) startEras[operative.PlayerId] = operative.CurrentEra;

            int falseStreak = 0;
            int steps = 0;
            const int maxSteps = 20000;
            for (; steps < maxSteps && !match.GameOver; steps++)
            {
                bool acted = ai.ExecuteSingleStep(engine);
                falseStreak = acted ? 0 : falseStreak + 1;
                Assert.Less(falseStreak, 50, "AI stalled: ExecuteSingleStep returned false repeatedly.");

                foreach (var operative in match.Operatives)
                {
                    if (operative.HeldClueCardIds.Count > 0) sawClue = true;
                    if (operative.Triangulation.CompletedSteps > 0) sawTriangulation = true;
                    if (operative.CurrentEra != startEras[operative.PlayerId]) sawWarp = true;
                }
            }

            Assert.Greater(steps, 100, "Bot soak made no progress.");
            Assert.IsTrue(sawClue || sawTriangulation || sawWarp,
                "Bots showed no progress markers (clue, triangulation step, or warp).");
        }
    }
}
