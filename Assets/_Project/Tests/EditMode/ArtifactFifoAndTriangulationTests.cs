using NUnit.Framework;
using UnityEngine;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Artifacts;
using Panahon.V2.Gameplay.Paradox;

namespace Panahon.V2.Tests.EditMode
{
    public class ArtifactFifoAndTriangulationTests
    {
        [Test]
        public void TriangulationAndFifoReturn_EnforcesSteps1To3ContaminationAndOrder()
        {
            var reg = Resources.Load<GameRegistrySO>("PanahonGameRegistry");
            var sm = new GameStateMachine();
            sm.TryTransitionTo(GameState.Exploring);

            var paradox = new ParadoxSystem(reg.BalanceConfig, reg.ParadoxRules);
            var fifo = new ArtifactFifoService(reg.BalanceConfig, reg.ParadoxRules);
            var match = new MatchStateSnapshot();

            var op = new OperativeMatchState
            {
                PlayerId = 0,
                PlayerName = "Operative One",
                CurrentEra = EraId.Spanish,
                Energy = 10,
                MissionArtifactId = "sp_coin",
                MissionArtifactName = "1732 Silver Dos Mundos",
                MissionArtifactNickname = "Barya ng OG",
                MissionOriginEra = EraId.Spanish,
                MissionDisplacedEra = EraId.American
            };
            match.Operatives.Add(op);

            // Premature retrieval before Triangulation inflicts +1 Paradox
            var premature = fifo.TryRetrieveDisplacedArtifact(match, op, sm, paradox);
            Assert.AreEqual(ArtifactActionResult.PrematureTriangulationPenalty, premature);
            Assert.AreEqual(1, op.Paradox);

            // Step 1: Origin Anchor requires matching mission clue in Origin Era
            var matchingClue = reg.Clues.Find(c => !c.IsDecoy && c.ArtifactId == "sp_coin");
            Assert.IsTrue(TriangulationTracker.ProcessClueDrawn(op, matchingClue, EraId.Spanish));
            Assert.IsTrue(op.Triangulation.OriginAnchor);

            // Step 2: Time Gate Chrono-Scan unlocks Rift Vector
            Assert.IsTrue(TriangulationTracker.ProcessTimeGateScan(op));
            Assert.IsTrue(op.Triangulation.RiftVector);

            // Step 3: Any non-decoy clue in Displaced Era completes Triangulation
            var displacedClue = reg.Clues.Find(c => !c.IsDecoy && c.Era == EraId.American);
            Assert.IsTrue(TriangulationTracker.ProcessClueDrawn(op, displacedClue, EraId.American));
            Assert.IsTrue(op.Triangulation.IsComplete);
            Assert.AreEqual(2, op.MissionPhase);

            // Retrieval in Displaced Era succeeds once; duplicate rejected
            op.CurrentEra = EraId.American;
            Assert.AreEqual(ArtifactActionResult.Success, fifo.TryRetrieveDisplacedArtifact(match, op, sm, paradox));
            Assert.AreEqual(1, op.CarriedArtifactsFifo.Count);
            Assert.AreEqual(ArtifactActionResult.DuplicateConsumed, fifo.TryRetrieveDisplacedArtifact(match, op, sm, paradox));

            // Era Contamination: bringing carried relic into Japanese (neither Spanish nor American) adds +1 Paradox
            int contam = fifo.CheckEraContamination(match, op, EraId.Japanese, sm, paradox);
            Assert.AreEqual(1, contam);
            Assert.AreEqual(2, op.Paradox);

            // Strict FIFO Carry Order: add a second carried relic and ensure out-of-order return is rejected
            op.CarriedArtifactsFifo.Add(new ArtifactFifoEntry { ArtifactId = "am_typewriter", OriginEra = EraId.American, DisplacedEra = EraId.Japanese });
            op.CurrentEra = EraId.Spanish;
            op.TileIndex = 24; // Artifact tile in Spanish Era
            var spanishEra = reg.GetEra(EraId.Spanish);
            Assert.AreEqual(ArtifactActionResult.OutOfFifoOrder, fifo.TryReturnArtifactFifo(match, op, spanishEra, sm, paradox, "am_typewriter"));

            // Returning the FIFO front ("sp_coin") succeeds and leaves "am_typewriter" as new front
            Assert.AreEqual(ArtifactActionResult.Success, fifo.TryReturnArtifactFifo(match, op, spanishEra, sm, paradox, "sp_coin"));
            Assert.AreEqual("am_typewriter", fifo.PeekNextReturnArtifact(op).ArtifactId);

            // Return second artifact in American Era artifact tile (node 22) -> completes mission & triggers Victory
            op.CurrentEra = EraId.American;
            op.TileIndex = 22;
            Assert.AreEqual(ArtifactActionResult.Success, fifo.TryReturnArtifactFifo(match, op, reg.GetEra(EraId.American), sm, paradox));
            Assert.IsTrue(op.Completed);
            Assert.AreEqual(1, op.PlacementRank);
            Assert.AreEqual(GameState.Victory, sm.CurrentState);
        }

        [Test]
        public void CooperativeActions_WorkOnlyForCompletedOperatives()
        {
            var reg = Resources.Load<GameRegistrySO>("PanahonGameRegistry");
            var paradox = new ParadoxSystem(reg.BalanceConfig, reg.ParadoxRules);
            var fifo = new ArtifactFifoService(reg.BalanceConfig, reg.ParadoxRules);
            var match = new MatchStateSnapshot { TimelineMeter = 4 };
            var doneOp = new OperativeMatchState { PlayerId = 0, Energy = 6, Completed = true };
            var activeOp = new OperativeMatchState { PlayerId = 1, Energy = 2, Completed = false };

            Assert.IsTrue(fifo.TryCoopStabilizeTimeline(match, doneOp, paradox));
            Assert.AreEqual(4, doneOp.Energy);
            Assert.AreEqual(3, match.TimelineMeter);

            Assert.IsTrue(fifo.TryCoopTransferEnergy(doneOp, activeOp, 2, paradox));
            Assert.AreEqual(2, doneOp.Energy);
            Assert.AreEqual(4, activeOp.Energy);
            Assert.IsFalse(fifo.TryCoopTransferEnergy(activeOp, doneOp, 1, paradox));
        }
    }
}
