using NUnit.Framework;
using UnityEngine;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Paradox;

namespace Panahon.V2.Tests.EditMode
{
    public class ParadoxAndTimelineTests
    {
        [Test]
        public void ParadoxEscalation_MatchesWebLevels2Through5AndResetsTo2OnCriticalBreach()
        {
            var reg = Resources.Load<GameRegistrySO>("PanahonGameRegistry");
            var sm = new GameStateMachine();
            sm.TryTransitionTo(GameState.Exploring);

            var paradox = new ParadoxSystem(reg.BalanceConfig, reg.ParadoxRules);
            var match = new MatchStateSnapshot { TimelineMeter = 0 };
            var op = new OperativeMatchState { PlayerId = 0, Energy = 10, Paradox = 0 };

            // Level 1 -> Stable
            var r1 = paradox.TriggerParadoxTile(match, op, sm);
            Assert.AreEqual(1, op.Paradox);
            Assert.IsFalse(r1.TriggeredMinorFriction);

            // Level 2 -> Minor Friction
            var r2 = paradox.TriggerParadoxTile(match, op, sm);
            Assert.AreEqual(2, op.Paradox);
            Assert.IsTrue(r2.TriggeredMinorFriction);
            Assert.AreEqual(10, op.Energy);

            // Level 3 -> Temporal Strain (-2 Energy)
            var r3 = paradox.TriggerParadoxTile(match, op, sm);
            Assert.AreEqual(3, op.Paradox);
            Assert.IsTrue(r3.TriggeredTemporalStrain);
            Assert.AreEqual(8, op.Energy);

            // Level 4 -> Anomaly Trigger (Danger Draw flag)
            var r4 = paradox.TriggerParadoxTile(match, op, sm);
            Assert.AreEqual(4, op.Paradox);
            Assert.IsTrue(r4.TriggeredDangerDraw);

            // Level 5 -> Critical Breach (+2 Timeline, Stunned, Paradox resets to 2)
            var r5 = paradox.TriggerParadoxTile(match, op, sm);
            Assert.IsTrue(r5.TriggeredCriticalBreach);
            Assert.AreEqual(2, op.Paradox);
            Assert.IsTrue(op.SkipNextTurn);
            Assert.AreEqual(2, match.TimelineMeter);
            Assert.IsFalse(match.GameOver);
        }

        [Test]
        public void SharedTimelineMeter_Exceeding5TriggersGlobalCollapseGameOver()
        {
            var reg = Resources.Load<GameRegistrySO>("PanahonGameRegistry");
            var sm = new GameStateMachine();
            sm.TryTransitionTo(GameState.Exploring);

            var paradox = new ParadoxSystem(reg.BalanceConfig, reg.ParadoxRules);
            var match = new MatchStateSnapshot { TimelineMeter = 5 };

            // Reaching 5 is still alive; surpassing 5 (reaching 6) collapses all players
            Assert.IsFalse(match.GameOver);
            bool collapsed = paradox.ModifyTimelineMeter(match, 1, sm);
            Assert.IsTrue(collapsed);
            Assert.AreEqual(6, match.TimelineMeter);
            Assert.IsTrue(match.GameOver);
            Assert.AreEqual("collapse", match.EndReason);
            Assert.AreEqual(GameState.GameOver, sm.CurrentState);
        }
    }
}
