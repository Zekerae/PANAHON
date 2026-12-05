using System;
using UnityEngine;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Match;

namespace Panahon.V2.Networking
{
    /// <summary>
    /// Host-authoritative synchronizer bridging IMultiplayerService with MatchEngine and GameStateMachine,
    /// including Android OnApplicationPause/Focus auto-reconnect and host migration handoff.
    /// </summary>
    public class MatchStateSynchronizer : MonoBehaviour
    {
        private IMultiplayerService network;
        private MatchEngine engine;
        private GameStateMachine stateMachine;
        private bool wasPaused;

        public event Action<MatchStateSnapshot> OnRemoteStateApplied;
        public event Action<int> OnHostMigratedNotice;

        public void Bind(IMultiplayerService multiplayerService, MatchEngine matchEngine, GameStateMachine sm)
        {
            Unbind();
            network = multiplayerService;
            engine = matchEngine;
            stateMachine = sm;

            if (network != null)
            {
                network.OnActionReceived += HandleRemoteAction;
                network.OnStateSnapshotReceived += HandleRemoteSnapshot;
                network.OnHostMigrated += HandleHostMigrated;
            }
        }

        public void Unbind()
        {
            if (network != null)
            {
                network.OnActionReceived -= HandleRemoteAction;
                network.OnStateSnapshotReceived -= HandleRemoteSnapshot;
                network.OnHostMigrated -= HandleHostMigrated;
            }
        }

        private void OnDestroy() => Unbind();

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                wasPaused = true;
                return;
            }

            if (wasPaused && network is WebSocketRelayMultiplayerService ws && !string.IsNullOrEmpty(ws.RoomCode))
            {
                wasPaused = false;
                _ = ws.ReconnectAndSyncAsync();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && wasPaused && network is WebSocketRelayMultiplayerService ws && !string.IsNullOrEmpty(ws.RoomCode))
            {
                wasPaused = false;
                _ = ws.ReconnectAndSyncAsync();
            }
        }

        public void SubmitLocalAction(MultiplayerActionType actionType, string payloadJson = "")
        {
            if (network == null || !network.IsOnline) return;
            network.SendAction(new MultiplayerActionEnvelope
            {
                ActionType = actionType,
                PayloadJson = payloadJson ?? string.Empty
            });
        }

        public void PublishAuthoritativeState()
        {
            if (network == null || engine == null || !network.IsHost) return;
            network.BroadcastStateSnapshot(engine.State);
        }

        private void HandleRemoteAction(MultiplayerActionEnvelope action)
        {
            if (action == null || engine == null || network == null) return;
            if (!network.IsHost) return; // Host-authoritative execution only

            var active = engine.ActiveOperative;
            if (active != null && action.SenderPlayerId >= 0 && action.SenderPlayerId != active.PlayerId
                && action.ActionType != MultiplayerActionType.CameraRotated)
            {
                return; // Reject out-of-turn action
            }

            bool mutated = false;
            switch (action.ActionType)
            {
                case MultiplayerActionType.RollDice:
                    mutated = engine.RollDice() > 0;
                    break;
                case MultiplayerActionType.MoveStep:
                    mutated = engine.MoveOneStep();
                    break;
                case MultiplayerActionType.Rest:
                    mutated = engine.RestCurrentOperative();
                    break;
                case MultiplayerActionType.EndTurn:
                    engine.EndTurn();
                    mutated = true;
                    break;
                case MultiplayerActionType.ReverseTime:
                    mutated = engine.ActivateReverseTime();
                    break;
                case MultiplayerActionType.TimeWarp:
                    if (Enum.TryParse(action.PayloadJson, out EraId targetEra))
                    {
                        mutated = engine.TryWarpThroughTimeGate(targetEra);
                    }
                    break;
            }

            if (mutated)
            {
                engine.State.StateVersion++;
                network.BroadcastStateSnapshot(engine.State);
            }
        }

        private void HandleRemoteSnapshot(MatchStateSnapshot snapshot)
        {
            if (snapshot == null || engine == null || engine.State == null) return;
            if (snapshot.StateVersion < engine.State.StateVersion) return;

            engine.State.StateVersion = snapshot.StateVersion;
            engine.State.TurnNumber = snapshot.TurnNumber;
            engine.State.CurrentPlayerIndex = snapshot.CurrentPlayerIndex;
            engine.State.TimelineMeter = snapshot.TimelineMeter;
            engine.State.TemporalGlitchTurns = snapshot.TemporalGlitchTurns;
            engine.State.GameOver = snapshot.GameOver;
            engine.State.EndReason = snapshot.EndReason;
            engine.State.PlacementQueue = snapshot.PlacementQueue;
            engine.State.Operatives = snapshot.Operatives;
            engine.State.TileModifiers = snapshot.TileModifiers;

            if (snapshot.GameOver && stateMachine != null && !stateMachine.IsTerminalState)
            {
                stateMachine.TryTransitionTo(
                    snapshot.EndReason == "collapse" ? GameState.GameOver : GameState.Victory,
                    "Synced match end");
            }

            OnRemoteStateApplied?.Invoke(engine.State);
        }

        private void HandleHostMigrated(int newHostPlayerId)
        {
            OnHostMigratedNotice?.Invoke(newHostPlayerId);
            if (network != null && network.IsHost && engine != null)
            {
                network.BroadcastStateSnapshot(engine.State);
            }
        }
    }
}
