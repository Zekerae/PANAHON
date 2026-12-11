using System;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Match;

namespace Panahon.V2.Gameplay.AI
{
    /// <summary>
    /// Bot brain ported branch-by-branch from web aiPlayer.js (AiController.executeAiStep / handleAiChoice).
    /// One ExecuteSingleStep call performs one atomic action. The scene driver paces calls on a timer;
    /// headless tests call in a loop. Modal read pacing counts steps (driver step = ~0.65s in scene).
    /// </summary>
    public class OperativeAiController
    {
        // Web pacing parity (aiPlayer.js): at the scene step rate of ~0.65s these give
        // ~5.9s for Event/Danger/Paradox modals and ~3.9s for Clue/Info modals and choices,
        // so human observers can read the card before the bot acts on it.
        public const int ModalPreRollSteps = 2;
        public const int ModalLongReadSteps = 9;
        public const int ModalShortReadSteps = 6;
        public const int ChoiceReadSteps = 6;

        private string modalKey = string.Empty;
        private int modalStepsSeen;
        private bool modalRolledSeen;
        private string choiceKey = string.Empty;
        private int choiceStepsSeen;

        public bool ExecuteSingleStep(MatchEngine engine)
        {
            if (engine == null || engine.State == null || engine.State.GameOver) return false;
            var state = engine.State;
            var op = engine.ActiveOperative;

            if (!state.InitiativeDone)
            {
                return engine.RollInitiative();
            }
            if (op == null || !op.IsAi) return false;

            try
            {
                // 1. Pending modal: roll dice when required, else dismiss after a read pause.
                if (state.PendingModal != null)
                {
                    var modal = state.PendingModal;
                    string key = modal.Type + "|" + modal.CardId + "|" + modal.PlayerId + "|" + modal.Title;
                    if (key != modalKey) { modalKey = key; modalStepsSeen = 0; modalRolledSeen = false; }
                    modalStepsSeen++;

                    if (modal.NeedsRoll && !modal.Rolled)
                    {
                        if (modalStepsSeen < ModalPreRollSteps) return true; // let the card "show" first
                        if (modal.Type == "danger") return engine.RollDangerDie();
                        if (modal.Type == "event") return engine.RollEventDie();
                        return true;
                    }
                    if (modal.Rolled && !modalRolledSeen) { modalRolledSeen = true; modalStepsSeen = 0; return true; }
                    if (modalStepsSeen < RequiredModalSteps(modal.Type)) return true; // read pause, web pacing
                    modalKey = string.Empty;
                    modalStepsSeen = 0;
                    modalRolledSeen = false;
                    return engine.DismissModal();
                }
                modalKey = string.Empty;
                modalStepsSeen = 0;
                modalRolledSeen = false;

                // 2. Pending choice: hold it on screen for the read pause so observers see
                // the options (and the bot's pick) instead of resolving invisibly.
                if (state.PendingChoice != null)
                {
                    var choice = state.PendingChoice;
                    string key = choice.Type + "|" + choice.PlayerId + "|" + choice.Title + "|"
                        + (choice.OptionActions != null ? choice.OptionActions.Count : -1);
                    if (key != choiceKey) { choiceKey = key; choiceStepsSeen = 0; }
                    choiceStepsSeen++;
                    if (choiceStepsSeen < ChoiceReadSteps) return true;
                    choiceKey = string.Empty;
                    choiceStepsSeen = 0;
                    return HandleAiChoice(engine, choice, op);
                }
                choiceKey = string.Empty;
                choiceStepsSeen = 0;

                // Completed operatives help the team, then pass (web cooperative branch).
                if (op.Completed)
                {
                    if (state.TimelineMeter >= 3 && op.Energy >= 2 && engine.CoopStabilize()) return true;
                    var needy = LowestEnergyTeammate(engine, includeCompleted: false);
                    if (needy != null && op.Energy >= 3 && engine.CoopTransfer(needy.PlayerId)) return true;
                    if (op.Energy < 3 && engine.RestCurrentOperative()) return true;
                    engine.EndTurn();
                    return true;
                }

                var sub = engine.StateMachine.SubPhase;

                // 3. Rolling phase.
                if (sub == ExploringSubPhase.RollDice)
                {
                    if (op.SkipNextTurn) return engine.SkipCurrentTurn();
                    if (op.Energy <= 0 || op.Stranded) return engine.RestCurrentOperative();

                    if (op.RoleId == OperativeRoleId.Explorer
                        && op.AiDifficulty != AiDifficultyLevel.Easy
                        && !op.UsedAbilityThisTurn && op.ActiveCooldown <= 0
                        && op.Energy >= 2 && !engine.MomentumActive
                        && engine.NextDouble() < 0.75)
                    {
                        if (engine.ActivateMomentum()) return true;
                    }
                    return engine.RollDice() > 0;
                }

                // 4. Moving phase.
                if (sub == ExploringSubPhase.MoveSteps)
                {
                    if (op.Health <= 0 || op.Stranded) return engine.RestCurrentOperative();
                    if (engine.MomentumPauseAvailable)
                    {
                        var eraDef = engine.Registry?.GetEra(op.CurrentEra);
                        var tile = eraDef?.GetNode(op.TileIndex);
                        if (tile != null && (tile.TileKind == TileKind.Clue || tile.TileKind == TileKind.Event || tile.TileKind == TileKind.Artifact))
                        {
                            if (engine.InteractMomentumTile()) return true;
                        }
                    }

                    if (op.RoleId == OperativeRoleId.Chronomancer
                        && op.AiDifficulty != AiDifficultyLevel.Easy
                        && op.TemporalForesightCooldown <= 0 && !op.UsedForesightThisTurn
                        && engine.StepsTakenThisTurn == 0 && engine.MovesRemaining > 0)
                    {
                        int delta = BestForesightDelta(engine, op);
                        if (delta != 0 && engine.AdjustChronomancerForesight(delta)) return true;
                    }

                    if (engine.MovesRemaining > 0) return engine.MoveOneStep();

                    // Moves exhausted but sub-phase did not advance: watchdog ends the turn instead of stalling.
                    engine.EndTurn();
                    return true;
                }

                // 5. Action phase.
                if (sub == ExploringSubPhase.PostMoveAction)
                {
                    var eraDef = engine.Registry?.GetEra(op.CurrentEra);
                    var tile = eraDef?.GetNode(op.TileIndex);
                    bool onArtifact = tile != null && tile.TileKind == TileKind.Artifact;

                    if (onArtifact && op.CarriedArtifactsFifo.Count > 0
                        && op.CurrentEra == op.CarriedArtifactsFifo[0].OriginEra)
                    {
                        if (engine.ReturnCarriedArtifact()) return true;
                    }
                    if (onArtifact && op.Triangulation.IsComplete && op.CurrentEra == op.MissionDisplacedEra
                        && op.CarriedArtifactsFifo.Count == 0)
                    {
                        if (engine.RetrieveDisplacedArtifact()) return true;
                    }

                    if (TryUseAbilityHeuristic(engine, op, tile)) return true;

                    if (tile != null && tile.TileKind == TileKind.TimeGate)
                    {
                        EraId? desired = DesiredGateEra(op);
                        if (desired.HasValue && desired.Value != op.CurrentEra
                            && op.Energy >= engine.Abilities.GetTimeGateCost(op))
                        {
                            if (engine.TryWarpThroughTimeGate(desired.Value)) return true;
                        }
                    }

                    if ((op.Energy <= 0 || op.Stranded) && engine.RestCurrentOperative()) return true;
                    engine.EndTurn();
                    return true;
                }

                // 6. Watchdog: never stall a bot turn.
                if (op.SkipNextTurn) return engine.SkipCurrentTurn();
                engine.EndTurn();
                return true;
            }
            catch (Exception)
            {
                modalKey = string.Empty;
                modalStepsSeen = 0;
                modalRolledSeen = false;
                choiceKey = string.Empty;
                choiceStepsSeen = 0;
                try
                {
                    // Web watchdog parity: never delete a pending choice outright. Resolve it
                    // through the engine (first offered action, then "continueMoving") so its
                    // effect still applies. Only clear as a last resort when no offered action
                    // can resolve the choice at all, which would otherwise stall the bot forever.
                    if (engine.State.PendingChoice != null && engine.State.PendingModal == null)
                    {
                        var pending = engine.State.PendingChoice;
                        string fallback = pending.OptionActions != null && pending.OptionActions.Count > 0
                            ? pending.OptionActions[0]
                            : "continueMoving";
                        if (!engine.ResolveChoice(fallback) && !engine.ResolveChoice("continueMoving"))
                        {
                            engine.State.PendingChoice = null;
                        }
                    }
                    else if (engine.State.PendingModal != null) { engine.State.PendingModal.Rolled = true; engine.DismissModal(); }
                    else engine.EndTurn();
                }
                catch (Exception) { /* watchdog failed; driver safety cap will surface it */ }
                return true;
            }
        }

        private static int RequiredModalSteps(string modalType)
        {
            // Web: 6.0s for Event/Danger (and Paradox hazards), 4.2s for Clue/Info reveals.
            return (modalType == "event" || modalType == "danger" || modalType == "paradox")
                ? ModalLongReadSteps
                : ModalShortReadSteps;
        }

        private static OperativeMatchState LowestEnergyTeammate(MatchEngine engine, bool includeCompleted)
        {
            OperativeMatchState best = null;
            foreach (var p in engine.State.Operatives)
            {
                if (p == engine.ActiveOperative) continue;
                if (!includeCompleted && p.Completed) continue;
                if (best == null || p.Energy < best.Energy) best = p;
            }
            return best;
        }

        private static EraId? DesiredGateEra(OperativeMatchState op)
        {
            if (op.CarriedArtifactsFifo.Count > 0) return op.CarriedArtifactsFifo[0].OriginEra;
            if (op.MissionPhase == 3) return op.MissionOriginEra;
            if (op.Triangulation.OriginAnchor && op.Triangulation.RiftVector && !op.Triangulation.ImpactSighting) return op.MissionDisplacedEra;
            if (op.MissionPhase == 2) return op.MissionDisplacedEra;
            if (!op.Triangulation.OriginAnchor) return op.MissionOriginEra;
            return null;
        }

        private static int BestForesightDelta(MatchEngine engine, OperativeMatchState op)
        {
            var eraDef = engine.Registry?.GetEra(op.CurrentEra);
            if (eraDef == null) return 0;
            int dir = engine.ReverseDirectionActive ? -1 : 1;
            int moves = engine.MovesRemaining;

            TileKind LandingKind(int steps)
            {
                int idx = op.TileIndex;
                int prev = op.PreviousTileIndex;
                for (int s = 0; s < steps; s++)
                {
                    int next = EraGraphNavigator.GetNextTileIndex(eraDef, idx, prev, dir, s);
                    prev = idx;
                    idx = next;
                }
                var node = eraDef.GetNode(idx);
                return node != null ? node.TileKind : TileKind.Empty;
            }

            if (moves < 6 && IsValuable(LandingKind(moves + 1)) && !IsValuable(LandingKind(moves))) return 1;
            if (moves > 1 && IsValuable(LandingKind(moves - 1)) && !IsValuable(LandingKind(moves))) return -1;
            return 0;
        }

        private static bool IsValuable(TileKind kind)
        {
            return kind == TileKind.Clue || kind == TileKind.Artifact;
        }

        private static bool TryUseAbilityHeuristic(MatchEngine engine, OperativeMatchState op, EraTileNodeData tile)
        {
            if (op.AiDifficulty == AiDifficultyLevel.Easy) return false;
            if (op.UsedAbilityThisTurn || op.ActiveCooldown > 0) return false;
            var state = engine.State;

            switch (op.RoleId)
            {
                case OperativeRoleId.Guardian:
                {
                    bool highParadoxTeammate = state.Operatives.Exists(p => p.PlayerId != op.PlayerId && p.Paradox >= 3);
                    if (op.Paradox >= 2 || highParadoxTeammate) return engine.UseRoleAbility();
                    return false;
                }
                case OperativeRoleId.Historian:
                    return op.Energy >= 3 && engine.UseRoleAbility();
                case OperativeRoleId.Strategist:
                {
                    if (tile == null || op.Energy < 2) return false;
                    bool ownPost = state.TileModifiers.Exists(m => m.IsCommandPost && m.OwnerPlayerId == op.PlayerId && m.Era == op.CurrentEra && m.TileIndex == op.TileIndex);
                    if (ownPost) return false;
                    bool valuable = tile.TileKind == TileKind.Clue || tile.TileKind == TileKind.Artifact || tile.TileKind == TileKind.TimeGate;
                    return (valuable || op.Energy >= 4) && engine.UseRoleAbility();
                }
                case OperativeRoleId.Rogue:
                    return tile != null && op.Energy >= 2
                           && (tile.TileKind == TileKind.Clue || tile.TileKind == TileKind.Artifact || tile.TileKind == TileKind.TimeGate)
                           && engine.UseRoleAbility();
                case OperativeRoleId.Chronomancer:
                    return op.Energy >= 3 && state.Operatives.Exists(p => p.PlayerId != op.PlayerId && !p.SkipNextTurn) && engine.UseRoleAbility();
                default:
                    return false;
            }
        }

        private static bool HandleAiChoice(MatchEngine engine, PendingChoiceState choice, OperativeMatchState op)
        {
            var state = engine.State;
            switch (choice.Type)
            {
                case "artifactStop":
                {
                    bool retrieval = op.MissionPhase == 2 && op.CurrentEra == op.MissionDisplacedEra && op.Triangulation.IsComplete;
                    bool restoration = op.MissionPhase == 3 && op.CurrentEra == op.MissionOriginEra
                                       && op.CarriedArtifactsFifo.Exists(a => a.ArtifactId == op.MissionArtifactId);
                    return engine.ResolveChoice((retrieval || restoration) ? "stopForArtifact" : "continueMoving");
                }
                case "timeGatePass":
                case "timeGateTravel":
                {
                    EraId? target = DesiredGateEra(op);
                    int cost = engine.Abilities.GetTimeGateCost(op);
                    if (target.HasValue && target.Value != op.CurrentEra && op.Energy >= cost)
                    {
                        string action = choice.Type == "timeGatePass" ? $"warp_{target.Value}" : target.Value.ToString();
                        if (choice.OptionActions.Contains(action)) return engine.ResolveChoice(action);
                    }
                    return engine.ResolveChoice(choice.Type == "timeGatePass" ? "continueMoving" : "stay");
                }
                case "historianDecipher":
                    return engine.ResolveChoice("pick_0");
                case "clueDisplay":
                    return engine.ResolveChoice(PickFaceUp(engine, choice, op));
                case "clueHandLimit":
                    return engine.ResolveChoice(PickHandLimit(engine, choice, op));
                case "guardianRepair":
                    return engine.ResolveChoice(op.Paradox >= 2 && op.Energy >= 2 && choice.OptionActions.Contains("reduceEnergy") ? "reduceEnergy" : "restoreEnergy");
                case "hideousPlan":
                    return engine.ResolveChoice(op.Paradox >= 3 ? "hideous_reset_paradox" : "hideous_restore_energy");
                case "anitoGrab":
                    return engine.ResolveChoice(op.Energy >= 4 && op.HeldClueCardIds.Count < 3 ? "anito_accept" : "anito_decline");
                case "batoBatoEra":
                    return engine.ResolveChoice($"bato_era_{op.MissionDisplacedEra}");
                case "secretChismis":
                {
                    for (int i = 0; i < choice.PayloadIds.Count; i++)
                    {
                        var card = engine.Decks.FindClueById(choice.PayloadIds[i]);
                        if (card != null && !card.IsDecoy && card.ArtifactId == op.MissionArtifactId)
                            return engine.ResolveChoice($"secret_clue_{i}");
                    }
                    return engine.ResolveChoice(choice.OptionActions.Count > 0 ? choice.OptionActions[0] : "secret_clue_0");
                }
                default:
                    return engine.ResolveChoice(choice.OptionActions.Count > 0 ? choice.OptionActions[0] : "continueMoving");
            }
        }

        private static string PickFaceUp(MatchEngine engine, PendingChoiceState choice, OperativeMatchState op)
        {
            bool needsStep1 = !op.Triangulation.OriginAnchor && op.CurrentEra == op.MissionOriginEra;
            bool needsStep3 = op.Triangulation.OriginAnchor && op.Triangulation.RiftVector && !op.Triangulation.ImpactSighting
                              && op.CurrentEra == op.MissionDisplacedEra;
            string firstNonDecoy = null;
            foreach (string action in choice.OptionActions)
            {
                if (!action.StartsWith("faceup_")) continue;
                var card = engine.Decks.FindClueById(action.Substring(7));
                if (card == null) continue;
                if (needsStep1 && !card.IsDecoy && card.ArtifactId == op.MissionArtifactId) return action;
                if (firstNonDecoy == null && !card.IsDecoy) firstNonDecoy = action;
            }
            if (firstNonDecoy != null) return firstNonDecoy;
            if (choice.OptionActions.Contains("draw_blind")) return "draw_blind";
            return choice.OptionActions.Count > 0 ? choice.OptionActions[0] : "draw_blind";
        }

        private static string PickHandLimit(MatchEngine engine, PendingChoiceState choice, OperativeMatchState op)
        {
            var drawn = choice.PayloadIds.Count > 0 ? engine.Decks.FindClueById(choice.PayloadIds[0]) : null;
            if (drawn != null && !drawn.IsDecoy)
            {
                for (int i = 0; i < op.HeldClueCardIds.Count; i++)
                {
                    var hand = engine.Decks.FindClueById(op.HeldClueCardIds[i]);
                    if (hand != null && hand.IsDecoy) return $"discard_hand_{i}";
                }
                if (drawn.ArtifactId == op.MissionArtifactId)
                {
                    for (int i = 0; i < op.HeldClueCardIds.Count; i++)
                    {
                        var hand = engine.Decks.FindClueById(op.HeldClueCardIds[i]);
                        if (hand == null || hand.ArtifactId != op.MissionArtifactId) return $"discard_hand_{i}";
                    }
                }
            }
            return "discard_drawn";
        }
    }
}
