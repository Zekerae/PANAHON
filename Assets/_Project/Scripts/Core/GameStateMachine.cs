using System;
using System.Collections.Generic;

namespace Panahon.V2.Core
{
    public enum GameState
    {
        Initializing = 0,
        Exploring = 1,
        CameraRotating = 2,
        EventResolution = 3,
        EraTransition = 4,
        Victory = 5,
        GameOver = 6
    }

    public enum ExploringSubPhase
    {
        Initiative = 0,
        RollDice = 1,
        MoveSteps = 2,
        PostMoveAction = 3
    }

    /// <summary>
    /// Centralized state machine enforcing valid state transitions and idempotency guards.
    /// </summary>
    public class GameStateMachine
    {
        private static readonly Dictionary<GameState, HashSet<GameState>> AllowedTransitions =
            new Dictionary<GameState, HashSet<GameState>>
            {
                { GameState.Initializing, new HashSet<GameState> { GameState.Exploring, GameState.GameOver } },
                { GameState.Exploring, new HashSet<GameState> { GameState.CameraRotating, GameState.EventResolution, GameState.EraTransition, GameState.Victory, GameState.GameOver } },
                { GameState.CameraRotating, new HashSet<GameState> { GameState.Exploring, GameState.GameOver } },
                { GameState.EventResolution, new HashSet<GameState> { GameState.Exploring, GameState.EraTransition, GameState.Victory, GameState.GameOver } },
                { GameState.EraTransition, new HashSet<GameState> { GameState.Exploring, GameState.EventResolution, GameState.GameOver } },
                { GameState.Victory, new HashSet<GameState> { GameState.Initializing } },
                { GameState.GameOver, new HashSet<GameState> { GameState.Initializing } }
            };

        private readonly HashSet<string> consumedArtifactIds = new HashSet<string>(StringComparer.Ordinal);

        public GameState CurrentState { get; private set; } = GameState.Initializing;
        public ExploringSubPhase SubPhase { get; private set; } = ExploringSubPhase.RollDice;

        public bool IsTerminalState => CurrentState == GameState.Victory || CurrentState == GameState.GameOver;
        public bool CanRotateCamera => CurrentState == GameState.Exploring;
        public bool CanMove => CurrentState == GameState.Exploring && SubPhase == ExploringSubPhase.MoveSteps;
        public bool CanRollDice => CurrentState == GameState.Exploring && (SubPhase == ExploringSubPhase.RollDice || SubPhase == ExploringSubPhase.Initiative);
        public bool CanUseAbility => CurrentState == GameState.Exploring && (SubPhase == ExploringSubPhase.RollDice || SubPhase == ExploringSubPhase.PostMoveAction);
        public bool CanTriggerEraTransition => CurrentState == GameState.Exploring || CurrentState == GameState.EventResolution;

        public event Action<GameState, GameState, string> OnStateChanged;
        public event Action<ExploringSubPhase> OnSubPhaseChanged;
        public event Action<GameState, GameState, string> OnTransitionRejected;

        public bool CanTransitionTo(GameState nextState)
        {
            if (CurrentState == nextState) return false;
            return AllowedTransitions.TryGetValue(CurrentState, out var allowed) && allowed.Contains(nextState);
        }

        public bool TryTransitionTo(GameState nextState, string reason = "")
        {
            if (!CanTransitionTo(nextState))
            {
                string rejectReason = CurrentState == nextState
                    ? $"Already in state {CurrentState}"
                    : $"Transition {CurrentState} -> {nextState} is not permitted ({reason})";
                OnTransitionRejected?.Invoke(CurrentState, nextState, rejectReason);
                return false;
            }

            GameState previous = CurrentState;
            CurrentState = nextState;
            OnStateChanged?.Invoke(previous, nextState, reason ?? string.Empty);
            return true;
        }

        public bool TrySetSubPhase(ExploringSubPhase nextSubPhase)
        {
            if (CurrentState != GameState.Exploring) return false;
            if (SubPhase == nextSubPhase) return false;

            SubPhase = nextSubPhase;
            OnSubPhaseChanged?.Invoke(SubPhase);
            return true;
        }

        /// <summary>
        /// Guards against duplicate pickup or double consumption of a collected artifact across retries/network packets.
        /// </summary>
        public bool TryMarkArtifactConsumed(string artifactId)
        {
            if (string.IsNullOrEmpty(artifactId)) return false;
            return consumedArtifactIds.Add(artifactId);
        }

        public bool IsArtifactConsumed(string artifactId)
        {
            if (string.IsNullOrEmpty(artifactId)) return false;
            return consumedArtifactIds.Contains(artifactId);
        }

        public void ResetMatch(ExploringSubPhase initialSubPhase = ExploringSubPhase.Initiative)
        {
            consumedArtifactIds.Clear();
            GameState prev = CurrentState;
            CurrentState = GameState.Initializing;
            SubPhase = initialSubPhase;
            if (prev != GameState.Initializing)
            {
                OnStateChanged?.Invoke(prev, GameState.Initializing, "Match reset");
            }
        }
    }
}
