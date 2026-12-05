using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Match;

namespace Panahon.V2.Gameplay.AI
{
    /// <summary>
    /// Deterministic tactical AI driver for bot operatives (1v3, 2v2, and 4-Bot Observatory modes).
    /// </summary>
    public class OperativeAiController
    {
        public bool ExecuteSingleStep(MatchEngine engine)
        {
            if (engine == null || engine.State == null || engine.State.GameOver) return false;
            var op = engine.ActiveOperative;
            if (op == null || !op.IsAi) return false;

            if (op.SkipNextTurn)
            {
                op.SkipNextTurn = false;
                engine.EndTurn();
                return true;
            }

            if (op.Completed)
            {
                if (engine.State.TimelineMeter >= 3 && engine.Artifacts.TryCoopStabilizeTimeline(engine.State, op, engine.Paradox))
                {
                    engine.EndTurn();
                    return true;
                }
                engine.EndTurn();
                return true;
            }

            if (engine.StateMachine.SubPhase == ExploringSubPhase.RollDice ||
                engine.StateMachine.SubPhase == ExploringSubPhase.Initiative)
            {
                if (op.Energy <= 0)
                {
                    return engine.RestCurrentOperative();
                }
                return engine.RollDice() > 0;
            }

            if (engine.StateMachine.SubPhase == ExploringSubPhase.MoveSteps && engine.MovesRemaining > 0)
            {
                var era = engine.Registry?.GetEra(op.CurrentEra);
                var tile = era?.GetNode(op.TileIndex);
                if (tile != null && tile.TileKind == TileKind.TimeGate)
                {
                    EraId desiredEra = op.CarriedArtifactsFifo.Count > 0
                        ? op.CarriedArtifactsFifo[0].OriginEra
                        : (op.Triangulation.RiftVector ? op.MissionDisplacedEra : op.MissionOriginEra);
                    if (desiredEra != op.CurrentEra && engine.TryWarpThroughTimeGate(desiredEra))
                    {
                        return true;
                    }
                }
                return engine.MoveOneStep();
            }

            engine.EndTurn();
            return true;
        }
    }
}
