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

        private static int FindPredecessor(EraDefinitionSO era, int targetIdx)
        {
            for (int i = 0; i < era.Nodes.Count; i++)
            {
                if (EraGraphNavigator.GetNextTileIndex(era, i, -1, 1, 0) == targetIdx) return i;
            }
            return -1;
        }

        [Test]
        public void RetrieveOnLanding_DismissReachesPostMoveAction()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = engine.ActiveOperative;

            op.Triangulation.OriginAnchor = true;
            op.Triangulation.RiftVector = true;
            op.Triangulation.ImpactSighting = true;
            op.MissionPhase = 2;
            op.CurrentEra = op.MissionDisplacedEra;
            op.CarriedArtifactsFifo.Clear();
            op.Energy = 10;

            var era = engine.Registry.GetEra(op.CurrentEra);
            int artifactIdx = FindNode(era, TileKind.Artifact);
            int predecessor = FindPredecessor(era, artifactIdx);
            Assert.GreaterOrEqual(predecessor, 0, "Test setup: no node leads into the artifact tile.");

            op.TileIndex = predecessor;
            op.PreviousTileIndex = -1;
            Assert.AreEqual(1, engine.RollDice(1));
            engine.ConfirmPreMove();
            Assert.IsTrue(engine.MoveOneStep());

            Assert.IsNotNull(match.PendingModal, "Landing retrieval must open a modal.");
            Assert.AreEqual("artifact", match.PendingModal.Type);
            Assert.AreEqual(1, op.CarriedArtifactsFifo.Count, "Relic must be carried after landing retrieval.");
            Assert.IsTrue(engine.DismissModal());
            Assert.AreEqual(ExploringSubPhase.PostMoveAction, engine.StateMachine.SubPhase,
                "After a move-ending retrieval the turn must reach PostMoveAction so the human can end the turn.");

            int playerIndexBefore = match.CurrentPlayerIndex;
            engine.EndTurn();
            Assert.AreNotEqual(playerIndexBefore, match.CurrentPlayerIndex, "EndTurn must advance after the retrieval modal.");
        }

        [Test]
        public void ReturnOnLanding_DismissReachesPostMoveAction()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = engine.ActiveOperative;

            op.CurrentEra = op.MissionOriginEra;
            op.CarriedArtifactsFifo.Clear();
            op.CarriedArtifactsFifo.Add(new ArtifactFifoEntry
            {
                ArtifactId = op.MissionArtifactId,
                DisplayName = op.MissionArtifactName,
                Nickname = op.MissionArtifactNickname,
                OriginEra = op.MissionOriginEra,
                DisplacedEra = op.MissionDisplacedEra
            });
            op.Energy = 10;

            var era = engine.Registry.GetEra(op.CurrentEra);
            int artifactIdx = FindNode(era, TileKind.Artifact);
            int predecessor = FindPredecessor(era, artifactIdx);
            Assert.GreaterOrEqual(predecessor, 0, "Test setup: no node leads into the artifact tile.");

            op.TileIndex = predecessor;
            op.PreviousTileIndex = -1;
            Assert.AreEqual(1, engine.RollDice(1));
            engine.ConfirmPreMove();
            Assert.IsTrue(engine.MoveOneStep());

            Assert.IsNotNull(match.PendingModal, "Landing return must open a modal.");
            Assert.AreEqual("artifact", match.PendingModal.Type);
            Assert.AreEqual(0, op.CarriedArtifactsFifo.Count, "Relic must be returned after landing on the origin artifact tile.");
            Assert.IsTrue(engine.DismissModal());
            Assert.AreEqual(ExploringSubPhase.PostMoveAction, engine.StateMachine.SubPhase,
                "After a move-ending return the turn must reach PostMoveAction so the human can end the turn.");

            int playerIndexBefore = match.CurrentPlayerIndex;
            engine.EndTurn();
            Assert.AreNotEqual(playerIndexBefore, match.CurrentPlayerIndex, "EndTurn must advance after the return modal.");
        }

        private static OperativeMatchState GuardianInPostMove(MatchEngine engine, MatchStateSnapshot match, int energy, int paradox)
        {
            var op = match.Operatives.Find(o => o.RoleId == OperativeRoleId.Guardian);
            Assert.IsNotNull(op, "Setup: mock match must contain a Guardian operative.");
            op.IsAi = true;
            op.Completed = false;
            op.SkipNextTurn = false;
            op.UsedAbilityThisTurn = false;
            op.ActiveCooldown = 0;
            op.Energy = energy;
            op.Paradox = paradox;
            op.TileIndex = FindNode(engine.Registry.GetEra(op.CurrentEra), TileKind.Start);
            match.CurrentPlayerIndex = match.Operatives.IndexOf(op);
            Assert.IsTrue(engine.StateMachine.TrySetSubPhase(ExploringSubPhase.PostMoveAction));
            return op;
        }

        [Test]
        public void GuardianBot_LowEnergyHighParadox_TurnEndsWithoutLooping()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = GuardianInPostMove(engine, match, energy: 1, paradox: 3);
            int guardianIndex = match.CurrentPlayerIndex;
            var ai = new OperativeAiController();

            int steps = 0;
            while (match.CurrentPlayerIndex == guardianIndex && steps < 50 && !match.GameOver)
            {
                ai.ExecuteSingleStep(engine);
                steps++;
            }

            Assert.AreNotEqual(guardianIndex, match.CurrentPlayerIndex,
                $"Guardian bot turn must end within 50 AI steps (ran {steps}, energy {op.Energy}, paradox {op.Paradox}).");
        }

        [Test]
        public void GuardianBot_ReduceParadoxPath_StillWorks()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = GuardianInPostMove(engine, match, energy: 5, paradox: 3);
            int guardianIndex = match.CurrentPlayerIndex;
            var ai = new OperativeAiController();

            int steps = 0;
            while (match.CurrentPlayerIndex == guardianIndex && steps < 50 && !match.GameOver)
            {
                ai.ExecuteSingleStep(engine);
                steps++;
            }

            Assert.AreNotEqual(guardianIndex, match.CurrentPlayerIndex,
                $"Guardian bot turn must end within 50 AI steps (ran {steps}).");
            Assert.AreEqual(2, op.Paradox, "Reduce mode must lower Paradox by 1.");
            Assert.AreEqual(3, op.Energy, "Reduce mode must spend 2 Energy.");
        }

        private static OperativeMatchState HistorianInPostMove(MatchEngine engine, MatchStateSnapshot match, int energy, bool skipNextTurn, bool completed)
        {
            var op = match.Operatives.Find(o => o.RoleId == OperativeRoleId.Historian);
            Assert.IsNotNull(op, "Setup: mock match must contain a Historian operative.");
            op.IsAi = true;
            op.Completed = completed;
            op.SkipNextTurn = skipNextTurn;
            op.Stranded = energy <= 0;
            op.UsedAbilityThisTurn = false;
            op.ActiveCooldown = 0;
            op.Energy = energy;
            op.Paradox = 2;
            op.CarriedArtifactsFifo.Clear();
            op.TileIndex = FindNode(engine.Registry.GetEra(op.CurrentEra), TileKind.Start);
            match.CurrentPlayerIndex = match.Operatives.IndexOf(op);
            Assert.IsTrue(engine.StateMachine.TrySetSubPhase(ExploringSubPhase.PostMoveAction));
            return op;
        }

        private static void RunUntilTurnEnds(MatchEngine engine, MatchStateSnapshot match, OperativeAiController ai, int fromIndex)
        {
            int steps = 0;
            while (match.CurrentPlayerIndex == fromIndex && steps < 50 && !match.GameOver)
            {
                ai.ExecuteSingleStep(engine);
                steps++;
            }
            Assert.AreNotEqual(fromIndex, match.CurrentPlayerIndex,
                $"Bot turn must end within 50 AI steps (ran {steps}).");
        }

        [Test]
        public void StunnedExhaustedBot_PostMoveRestFails_TurnStillEnds()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = HistorianInPostMove(engine, match, energy: 0, skipNextTurn: true, completed: false);

            RunUntilTurnEnds(engine, match, new OperativeAiController(), match.Operatives.IndexOf(op));
        }

        [Test]
        public void ExhaustedBot_RestSucceeds_TurnEndsWithEnergy()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = HistorianInPostMove(engine, match, energy: 0, skipNextTurn: false, completed: false);

            RunUntilTurnEnds(engine, match, new OperativeAiController(), match.Operatives.IndexOf(op));
            Assert.AreEqual(3, op.Energy, "A successful rest must restore 3 Energy before ending the turn.");
        }

        [Test]
        public void CompletedStunnedBot_LowEnergy_TurnStillEnds()
        {
            var engine = CreateEngine(out _, out var match);
            engine.RollInitiative();
            var op = HistorianInPostMove(engine, match, energy: 1, skipNextTurn: true, completed: true);
            foreach (var other in match.Operatives)
            {
                if (other != op) other.Energy = 10;
            }
            match.TimelineMeter = 0;

            RunUntilTurnEnds(engine, match, new OperativeAiController(), match.Operatives.IndexOf(op));
        }

        [Test]
        public void BotSoak_FourBotsReachGameOver()
        {
            var engine = CreateEngine(out _, out var match);
            foreach (var operative in match.Operatives) operative.IsAi = true;
            var ai = new OperativeAiController();

            int falseStreak = 0;
            int steps = 0;
            const int maxSteps = 200000;
            for (; steps < maxSteps && !match.GameOver; steps++)
            {
                bool acted = ai.ExecuteSingleStep(engine);
                falseStreak = acted ? 0 : falseStreak + 1;
                Assert.Less(falseStreak, 50, $"AI stalled at step {steps}, turn {match.TurnNumber}.");
            }

            int completed = 0;
            foreach (var operative in match.Operatives) if (operative.Completed) completed++;
            Assert.IsTrue(match.GameOver,
                $"Four-bot match must reach an ending within {maxSteps} steps (steps={steps}, rounds={match.TurnNumber}, timeline={match.TimelineMeter}, completed={completed}/4, reason='{match.EndReason}').");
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
