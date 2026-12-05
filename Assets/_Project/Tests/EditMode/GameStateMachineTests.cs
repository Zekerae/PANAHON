using NUnit.Framework;
using Panahon.V2.Core;

namespace Panahon.V2.Tests.EditMode
{
    public class GameStateMachineTests
    {
        [Test]
        public void ValidTransitions_FollowSddLifecycle()
        {
            var sm = new GameStateMachine();
            Assert.AreEqual(GameState.Initializing, sm.CurrentState);

            Assert.IsTrue(sm.TryTransitionTo(GameState.Exploring, "Match initialized"));
            Assert.IsTrue(sm.CanRotateCamera);

            Assert.IsTrue(sm.TryTransitionTo(GameState.CameraRotating, "Rotate +90"));
            Assert.IsFalse(sm.CanRotateCamera);
            Assert.IsFalse(sm.CanMove);
            Assert.IsFalse(sm.CanUseAbility);

            Assert.IsTrue(sm.TryTransitionTo(GameState.Exploring, "Rotation complete"));
            Assert.IsTrue(sm.TryTransitionTo(GameState.EventResolution, "Danger card"));
            Assert.IsTrue(sm.TryTransitionTo(GameState.Exploring, "Card dismissed"));
            Assert.IsTrue(sm.TryTransitionTo(GameState.EraTransition, "Time gate warp"));
            Assert.IsTrue(sm.TryTransitionTo(GameState.Exploring, "Entered destination era"));
            Assert.IsTrue(sm.TryTransitionTo(GameState.Victory, "All relics restored"));
            Assert.IsTrue(sm.IsTerminalState);
        }

        [Test]
        public void InvalidTransitions_AreRejectedAndGuardsEnforced()
        {
            var sm = new GameStateMachine();
            Assert.IsFalse(sm.TryTransitionTo(GameState.CameraRotating, "Cannot rotate before Exploring"));
            Assert.IsFalse(sm.TryTransitionTo(GameState.Victory, "Cannot win from Initializing"));

            Assert.IsTrue(sm.TryTransitionTo(GameState.Exploring));
            Assert.IsTrue(sm.TryTransitionTo(GameState.CameraRotating));
            Assert.IsFalse(sm.TryTransitionTo(GameState.EraTransition, "Cannot warp mid-rotation"));
            Assert.IsFalse(sm.TryTransitionTo(GameState.EventResolution, "Cannot resolve event mid-rotation"));

            Assert.IsTrue(sm.TryTransitionTo(GameState.Exploring));
            Assert.IsTrue(sm.TryTransitionTo(GameState.GameOver, "Timeline Collapse"));
            Assert.IsFalse(sm.TryTransitionTo(GameState.Exploring, "Terminal state locked"));
            Assert.IsTrue(sm.TryTransitionTo(GameState.Initializing, "Rematch reset"));
        }

        [Test]
        public void DuplicateArtifactConsumption_IsRejectedIdempotently()
        {
            var sm = new GameStateMachine();
            Assert.IsTrue(sm.TryMarkArtifactConsumed("sp_coin"));
            Assert.IsTrue(sm.IsArtifactConsumed("sp_coin"));
            Assert.IsFalse(sm.TryMarkArtifactConsumed("sp_coin"));
            Assert.IsFalse(sm.TryMarkArtifactConsumed(""));

            sm.ResetMatch();
            Assert.IsFalse(sm.IsArtifactConsumed("sp_coin"));
            Assert.IsTrue(sm.TryMarkArtifactConsumed("sp_coin"));
        }
    }
}
