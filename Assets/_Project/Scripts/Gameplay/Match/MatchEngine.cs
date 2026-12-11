using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.Artifacts;
using Panahon.V2.Gameplay.Cards;
using Panahon.V2.Gameplay.Paradox;
using Panahon.V2.Gameplay.Roles;

namespace Panahon.V2.Gameplay.Match
{
    /// <summary>
    /// Authoritative native C# match engine. Web-parity turn flow:
    /// initiative roll-off -> rolling -> moving (step pauses for artifact/gate choices)
    /// -> card resolution modals/choices -> action -> end turn.
    /// Pure C# (no MonoBehaviour) so EditMode tests and AI soak runs drive it headless.
    /// </summary>
    public class MatchEngine
    {
        private readonly System.Random rng;
        private bool encounterActive;
        private string encounterReturnPhase = "action";
        private bool resumeGateAtMoveEnd;

        public GameRegistrySO Registry { get; }
        public GameStateMachine StateMachine { get; }
        public MatchStateSnapshot State { get; }
        public ParadoxSystem Paradox { get; }
        public ArtifactFifoService Artifacts { get; }
        public DeckService Decks { get; }
        public CardResolutionService Cards { get; }
        public AbilityService Abilities { get; }

        public int LastDiceRoll { get => State != null ? State.LastDiceRoll : 0; private set { if (State != null) State.LastDiceRoll = value; } }
        public int MovesRemaining { get => State != null ? State.MovesRemaining : 0; private set { if (State != null) State.MovesRemaining = value; } }
        public int StepsTakenThisTurn { get => State != null ? State.StepsTakenThisTurn : 0; private set { if (State != null) State.StepsTakenThisTurn = value; } }
        public bool ReverseDirectionActive { get => State != null && State.ReverseDirection; private set { if (State != null) State.ReverseDirection = value; } }
        public bool MomentumActive { get => State != null && State.MomentumActive; private set { if (State != null) State.MomentumActive = value; } }
        public bool MomentumPauseAvailable => State != null && State.MomentumPauseAvailable;
        public bool HasPending => State != null && (State.PendingModal != null || State.PendingChoice != null || (State.ModalQueue != null && State.ModalQueue.Count > 0));
        public string LastEventSummary { get; private set; } = string.Empty;

        public event Action<string> OnLog;

        public MatchEngine(GameRegistrySO registry, GameStateMachine stateMachine, MatchStateSnapshot matchState,
            DeckService decks = null, System.Random rng = null)
        {
            Registry = registry;
            StateMachine = stateMachine;
            State = matchState;
            this.rng = rng ?? new System.Random(matchState != null && matchState.MatchSeed != 0 ? matchState.MatchSeed : 2026);

            var bal = registry != null ? registry.BalanceConfig : null;
            var pRules = registry != null ? registry.ParadoxRules : null;

            Paradox = new ParadoxSystem(bal, pRules);
            Artifacts = new ArtifactFifoService(bal, pRules);
            Decks = decks ?? new DeckService(registry, matchState != null ? matchState.MatchSeed : 2026);
            Cards = new CardResolutionService();
            Abilities = new AbilityService(bal);

            bool freshStateMachine = StateMachine.CurrentState == GameState.Initializing;
            if (freshStateMachine)
            {
                StateMachine.TryTransitionTo(GameState.Exploring, "MatchEngine ready");
                if (State != null && State.InitiativeDone) StateMachine.TrySetSubPhase(ExploringSubPhase.RollDice);
                else StateMachine.TrySetSubPhase(ExploringSubPhase.Initiative);
            }
            // Era scene reloads recreate the engine around the persisted snapshot and the
            // persistent state machine. Keep the existing sub-phase (e.g. PostMoveAction after a warp).
            if (State != null)
            {
                PendingChoiceState pendingChoice = State.PendingChoice;
                PendingModalState pendingModal = State.PendingModal;
                if (pendingChoice != null || pendingModal != null || State.ModalQueue.Count > 0)
                {
                    encounterActive = true;
                    encounterReturnPhase = pendingChoice != null
                        ? pendingChoice.ReturnPhase
                        : pendingModal != null
                            ? pendingModal.ReturnPhase
                            : State.ModalQueue[0].ReturnPhase;
                }
            }
        }

        public OperativeMatchState ActiveOperative => State?.ActiveOperative;

        public double NextDouble() => rng.NextDouble();
        public int NextRoll(int maxExclusive) => rng.Next(1, maxExclusive + 1);

        // ---------- Initiative (web GameIntroModal + setPlayerTurnOrder) ----------

        public bool RollInitiative()
        {
            if (State == null || State.GameOver || State.InitiativeDone || State.Operatives.Count == 0) return false;

            var rolls = new Dictionary<int, int>();
            for (int i = 0; i < State.Operatives.Count; i++) rolls[i] = rng.Next(1, 7);

            for (int guard = 0; guard < 10; guard++)
            {
                int best = rolls.Values.Max();
                var tied = rolls.Where(kv => kv.Value == best).Select(kv => kv.Key).ToList();
                if (tied.Count <= 1) break;
                EmitLog($"Initiative tie at {best}: re-rolling {tied.Count} operatives.");
                foreach (int idx in tied) rolls[idx] = rng.Next(1, 7);
            }

            var ordered = State.Operatives
                .Select((op, idx) => new { op, roll = rolls[idx] })
                .OrderByDescending(x => x.roll)
                .ToList();
            State.Operatives = ordered.Select(x => x.op).ToList();
            State.InitiativeRolls = ordered.Select(x => x.roll).ToList();
            State.CurrentPlayerIndex = 0;
            State.InitiativeDone = true;
            foreach (var x in ordered) EmitLog($"Initiative: {x.op.PlayerName} rolled {x.roll}.");
            EmitLog($"{ActiveOperative.PlayerName} takes the first turn!");
            StateMachine.TrySetSubPhase(ExploringSubPhase.RollDice);
            return true;
        }

        // ---------- Match timer (web startTimer / endGame on expiry) ----------

        public void TickTimer(float deltaSeconds)
        {
            if (State == null || State.GameOver || deltaSeconds <= 0f) return;
            State.MatchTimeRemainingSeconds -= deltaSeconds;
            if (State.MatchTimeRemainingSeconds <= 0f)
            {
                State.MatchTimeRemainingSeconds = 0f;
                State.GameOver = true;
                State.EndReason = "time";
                StateMachine?.TryTransitionTo(GameState.Victory, "Match timer expired");
                EmitLog("Time expired! Final standings locked in.");
            }
        }

        // ---------- Pending modal / choice plumbing ----------

        private void ShowModal(PendingModalState modal)
        {
            if (modal == null) return;
            if (State.PendingModal == null) State.PendingModal = modal;
            else State.ModalQueue.Add(modal);
        }

        private void BeginEncounter(string returnPhase)
        {
            encounterActive = true;
            encounterReturnPhase = returnPhase;
        }

        private void AdvanceAfterPending()
        {
            if (State == null || State.GameOver) return;
            if (State.PendingChoice != null) return;
            if (State.PendingModal == null && State.ModalQueue.Count > 0)
            {
                State.PendingModal = State.ModalQueue[0];
                State.ModalQueue.RemoveAt(0);
                return;
            }
            if (State.PendingModal != null) return;
            if (!encounterActive)
            {
                if (StateMachine.SubPhase == ExploringSubPhase.MoveSteps && MovesRemaining <= 0)
                    StateMachine.TrySetSubPhase(ExploringSubPhase.PostMoveAction);
                return;
            }
            encounterActive = false;
            if (resumeGateAtMoveEnd)
            {
                resumeGateAtMoveEnd = false;
                ResolveCurrentTile();
                return;
            }
            if (encounterReturnPhase == "moving" && MovesRemaining > 0) StateMachine.TrySetSubPhase(ExploringSubPhase.MoveSteps);
            else if (encounterReturnPhase == "action") StateMachine.TrySetSubPhase(ExploringSubPhase.PostMoveAction);
            else if (StateMachine.SubPhase == ExploringSubPhase.MoveSteps && MovesRemaining <= 0) StateMachine.TrySetSubPhase(ExploringSubPhase.PostMoveAction);
            // "stay": sub-phase unchanged (ability modals outside an encounter).
        }

        public bool DismissModal()
        {
            if (State == null || State.PendingModal == null) return false;
            var modal = State.PendingModal;
            if (modal.NeedsRoll && !modal.Rolled) return false;
            State.PendingModal = null;
            if (modal.ReturnPhase == "moving" || modal.ReturnPhase == "action")
            {
                encounterActive = true;
                encounterReturnPhase = modal.ReturnPhase;
            }
            if (!string.IsNullOrEmpty(modal.PayloadCardId))
            {
                CreateEventChoice(modal.PayloadCardId);
            }
            AdvanceAfterPending();
            return true;
        }

        private PendingChoiceState NewChoice(string type, string title, string body, string returnPhase, OperativeMatchState op)
        {
            var choice = new PendingChoiceState
            {
                Type = type,
                Title = title,
                Body = body,
                ReturnPhase = returnPhase,
                PlayerId = op != null ? op.PlayerId : -1,
                Era = op != null ? op.CurrentEra : EraId.Spanish
            };
            State.PendingChoice = choice;
            encounterActive = true;
            encounterReturnPhase = returnPhase;
            return choice;
        }

        private static void AddOption(PendingChoiceState choice, string action, string label)
        {
            choice.OptionActions.Add(action);
            choice.OptionLabels.Add(label);
        }

        private OperativeMatchState OperativeById(int playerId)
        {
            return State?.Operatives.Find(o => o.PlayerId == playerId);
        }

        private int RolePassiveCooldown(OperativeRoleId roleId)
        {
            var def = Registry != null ? Registry.GetRole(roleId) : null;
            return def != null && def.PassiveCooldown > 0 ? def.PassiveCooldown : 2;
        }

        private static string ClueLabel(ClueCardSO card)
        {
            if (card == null) return "Clue Card";
            if (card.IsDecoy) return "Decoy Card";
            return !string.IsNullOrEmpty(card.ArtifactName) ? card.ArtifactName : (!string.IsNullOrEmpty(card.Description) ? card.Description : "Clue Card");
        }

        private static bool TryParseEra(string text, out EraId era)
        {
            return Enum.TryParse(text, out era);
        }

        // ---------- Rolling / pre-move decisions ----------

        public int RollDice(int? explicitRoll = null)
        {
            if (State == null || State.GameOver || HasPending || !StateMachine.CanRollDice) return 0;
            var op = ActiveOperative;
            if (op == null || op.SkipNextTurn) return 0;
            if (op.Health <= 0)
            {
                op.Stranded = true;
                EmitLog($"{op.PlayerName} has no Health remaining and must Rest.");
                return 0;
            }
            if (op.Energy <= 0 && !MomentumActive)
            {
                op.Stranded = true;
                EmitLog($"{op.PlayerName} has 0 Energy and must Rest.");
                return 0;
            }

            int roll = explicitRoll.HasValue ? Mathf.Clamp(explicitRoll.Value, 1, 6) : rng.Next(1, 7);
            LastDiceRoll = roll;
            MovesRemaining = roll;
            StepsTakenThisTurn = 0;
            State.HasMovedThisTurn = false;
            State.PreMoveResolved = false;
            State.MomentumPauseAvailable = false;
            ReverseDirectionActive = false;
            StateMachine.TrySetSubPhase(ExploringSubPhase.MoveSteps);
            EmitLog($"{op.PlayerName} rolled a {roll}.");
            return roll;
        }

        public bool ActivateReverseTime()
        {
            if (State == null || HasPending || !StateMachine.CanMove || StepsTakenThisTurn > 0 || ReverseDirectionActive) return false;
            var op = ActiveOperative;
            if (op == null || !Abilities.TryReverseTime(op, Paradox)) return false;
            ReverseDirectionActive = true;
            State.PreMoveResolved = true;
            BeginEncounter("stay");
            ShowModal(new PendingModalState
            {
                Type = "ability", Title = "REVERSE TIME ACTIVATED!",
                Body = $"{op.PlayerName} inverted trajectory! Moving backward {MovesRemaining} spaces.",
                PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = "stay"
            });
            EmitLog($"{op.PlayerName} activated Reverse Time.");
            return true;
        }

        public bool AdjustChronomancerForesight(int delta)
        {
            if (State == null || HasPending || !StateMachine.CanMove || StepsTakenThisTurn > 0) return false;
            int moves = MovesRemaining;
            if (!Abilities.TryUseChronomancerForesight(ActiveOperative, ref moves, delta)) return false;
            MovesRemaining = moves;
            State.PreMoveResolved = true;
            EmitLog($"{ActiveOperative.PlayerName} used Temporal Foresight ({(delta > 0 ? "+1" : "-1")} -> {moves}).");
            return true;
        }

        public void ConfirmPreMove() { if (State != null) State.PreMoveResolved = true; }

        public bool ActivateMomentum()
        {
            if (State == null || HasPending || MomentumActive) return false;
            var op = ActiveOperative;
            if (op == null || op.RoleId != OperativeRoleId.Explorer) return false;
            bool inRolling = StateMachine.SubPhase == ExploringSubPhase.RollDice;
            bool inMovingStart = StateMachine.SubPhase == ExploringSubPhase.MoveSteps && StepsTakenThisTurn == 0;
            if (!inRolling && !inMovingStart) return false;
            if (!Abilities.TryUseExplorerMomentum(op, Paradox)) return false;
            MomentumActive = true;
            State.MomentumUsedMidTile = false;
            BeginEncounter("stay");
            ShowModal(new PendingModalState
            {
                Type = "ability", Title = "MOMENTUM ACTIVATED!",
                Body = $"{op.PlayerName} can pause to interact with a tile mid-movement, then continue with remaining spaces.",
                PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = "stay"
            });
            EmitLog($"{op.PlayerName} activated Momentum.");
            return true;
        }

        // ---------- Movement (web movePlayerStep) ----------

        public bool MoveOneStep()
        {
            if (State == null || State.GameOver || HasPending || !StateMachine.CanMove || MovesRemaining <= 0) return false;
            var op = ActiveOperative;
            if (op == null || op.Health <= 0)
            {
                if (op != null) op.Stranded = true;
                return false;
            }
            var era = Registry?.GetEra(op.CurrentEra);
            if (era == null) return false;

            if (State.MomentumPauseAvailable) State.MomentumPauseAvailable = false; // continue past the pause tile

            int dir = ReverseDirectionActive ? -1 : 1;
            int nextIdx = EraGraphNavigator.GetNextTileIndex(era, op.TileIndex, op.PreviousTileIndex, dir, StepsTakenThisTurn);
            op.PreviousTileIndex = op.TileIndex;
            op.TileIndex = nextIdx;
            MovesRemaining--;
            StepsTakenThisTurn++;
            State.HasMovedThisTurn = true;

            var tile = era.GetNode(op.TileIndex);
            if (tile == null) return true;

            var modResult = Abilities.ResolveTileModifiersOnEntry(State, op, Paradox);
            if (modResult.TriggeredCommandPost) EmitLog(modResult.Summary);
            if (modResult.TriggeredTrap)
            {
                EmitLog(modResult.Summary);
                BeginEncounter(MovesRemaining > 0 ? "moving" : "action");
                DangerCardEncounter(op);
                return true;
            }

            bool scanFired = false;
            if (tile.TileKind == TileKind.TimeGate && TriangulationTracker.ProcessTimeGateScan(op))
            {
                scanFired = true;
                EmitLog($"Step 2 Chrono-Scan verified! {op.MissionArtifactNickname} displaced in {op.MissionDisplacedEra}.");
                BeginEncounter(MovesRemaining > 0 ? "moving" : "action");
                ShowModal(new PendingModalState
                {
                    Type = "info", Title = "RIFT VECTOR SCANNED!",
                    Body = $"Step 2 of 3: trajectory locked. The {op.MissionArtifactNickname} was displaced into {op.MissionDisplacedEra}.",
                    PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = MovesRemaining > 0 ? "moving" : "action"
                });
                if (MovesRemaining <= 0) resumeGateAtMoveEnd = true;
            }

            if (MovesRemaining > 0 && MomentumActive && !State.MomentumUsedMidTile
                && (tile.TileKind == TileKind.Clue || tile.TileKind == TileKind.Event || tile.TileKind == TileKind.Artifact))
            {
                State.MomentumPauseAvailable = true;
                EmitLog($"{op.PlayerName} may interact with this {tile.TileKind} tile via Momentum, or keep moving.");
                return true;
            }

            if (tile.TileKind == TileKind.Artifact && MovesRemaining > 0)
            {
                var choice = NewChoice("artifactStop", "Artifact Tile!",
                    "You landed on an Artifact Tile. Stop and investigate, or keep moving?", "moving", op);
                AddOption(choice, "stopForArtifact", "Stop & Investigate");
                AddOption(choice, "continueMoving", "Continue Moving");
                return true;
            }

            if (tile.TileKind == TileKind.TimeGate && MovesRemaining > 0)
            {
                int cost = Abilities.GetTimeGateCost(op);
                var choice = NewChoice("timeGatePass", "Time Gate Portal!",
                    op.Energy >= cost ? $"Warp to another era (-{cost} Energy) or continue with {MovesRemaining} spaces left?"
                                       : $"You need {cost} Energy to warp (you have {op.Energy}).", "moving", op);
                if (op.Energy >= cost)
                {
                    for (int e = 0; e < 4; e++)
                    {
                        var target = (EraId)e;
                        if (target != op.CurrentEra) AddOption(choice, $"warp_{target}", $"Warp to {target} (-{cost}E)");
                    }
                }
                AddOption(choice, "continueMoving", $"Continue Moving ({MovesRemaining} left)");
                return true;
            }

            if (MovesRemaining <= 0 && !State.GameOver)
            {
                if (scanFired) return true; // gate tile resolves after the scan modal dismisses
                ReverseDirectionActive = false;
                MomentumActive = false;
                State.MomentumUsedMidTile = false;
                ResolveTileEncounter(op, tile, era, midMove: false);
            }
            return true;
        }

        public bool InteractMomentumTile()
        {
            if (State == null || HasPending || !MomentumActive || State.MomentumUsedMidTile) return false;
            var op = ActiveOperative;
            var era = Registry?.GetEra(op.CurrentEra);
            var tile = era?.GetNode(op.TileIndex);
            if (op == null || tile == null || tile.TileKind == TileKind.Start || tile.TileKind == TileKind.Empty) return false;
            State.MomentumUsedMidTile = true;
            State.MomentumPauseAvailable = false;
            EmitLog($"{op.PlayerName} used Momentum to interact with the {tile.TileKind} tile!");
            ResolveTileEncounter(op, tile, era, midMove: true);
            return true;
        }

        // ---------- Time Gate travel (web travelToEra / timeWarp) ----------

        public bool TryWarpThroughTimeGate(EraId targetEra)
        {
            if (State == null || State.GameOver || HasPending) return false;
            var op = ActiveOperative;
            if (op == null || op.CurrentEra == targetEra || !StateMachine.CanTriggerEraTransition) return false;
            var era = Registry?.GetEra(op.CurrentEra);
            var tile = era?.GetNode(op.TileIndex);
            if (tile == null || tile.TileKind != TileKind.TimeGate) return false;
            return TravelToEra(targetEra);
        }

        public bool TravelToEra(EraId targetEra)
        {
            var op = ActiveOperative;
            if (op == null || op.CurrentEra == targetEra) return false;
            int cost = Abilities.GetTimeGateCost(op);
            if (op.Energy < cost) { EmitLog($"{op.PlayerName} lacks Energy to warp (need {cost})."); return false; }

            int contaminated = Artifacts.CheckEraContamination(State, op, targetEra, StateMachine, Paradox);
            if (State.GameOver) return false;
            if (contaminated > 0)
            {
                ShowModal(new PendingModalState
                {
                    Type = "danger", Title = "TEMPORAL CONTAMINATION",
                    Body = $"{op.PlayerName} carried a relic into {targetEra} (neither origin nor displaced era)! Paradox +{contaminated}.",
                    PlayerId = op.PlayerId, Era = targetEra, ReturnPhase = "action"
                });
            }

            Paradox.ModifyEnergy(op, -cost);
            op.CurrentEra = targetEra;
            op.PreviousTileIndex = -1;
            var destEra = Registry?.GetEra(targetEra);
            int gateIdx = -1;
            if (destEra != null)
            {
                for (int i = 0; i < destEra.Nodes.Count; i++)
                    if (destEra.Nodes[i].TileKind == TileKind.TimeGate) { gateIdx = destEra.Nodes[i].Index; break; }
                if (gateIdx < 0)
                    for (int i = 0; i < destEra.Nodes.Count; i++)
                        if (destEra.Nodes[i].TileKind == TileKind.Start) { gateIdx = destEra.Nodes[i].Index; break; }
            }
            op.TileIndex = gateIdx >= 0 ? gateIdx : 0;
            MovesRemaining = 0;
            ReverseDirectionActive = false;
            MomentumActive = false;
            State.MomentumUsedMidTile = false;
            State.MomentumPauseAvailable = false;
            encounterActive = false;
            resumeGateAtMoveEnd = false;
            StateMachine.TrySetSubPhase(ExploringSubPhase.PostMoveAction);
            EmitLog($"{op.PlayerName} warped to {targetEra} (-{cost} Energy).");
            return true;
        }

        // ---------- Tile encounters (web resolveTile family) ----------

        public void ResolveCurrentTile()
        {
            if (State == null || HasPending) return;
            var op = ActiveOperative;
            var era = Registry?.GetEra(op?.CurrentEra ?? EraId.Spanish);
            var tile = era?.GetNode(op?.TileIndex ?? 0);
            if (op == null || tile == null) return;
            ResolveTileEncounter(op, tile, era, midMove: false);
        }

        private void ResolveTileEncounter(OperativeMatchState op, EraTileNodeData tile, EraDefinitionSO eraDef, bool midMove)
        {
            string returnPhase = midMove ? "moving" : "action";
            BeginEncounter(returnPhase);
            switch (tile.TileKind)
            {
                case TileKind.Clue:
                    ClueTileEncounter(op, returnPhase);
                    break;
                case TileKind.Event:
                    EventTileEncounter(op, returnPhase);
                    break;
                case TileKind.Danger:
                    DangerCardEncounter(op);
                    break;
                case TileKind.Artifact:
                    ArtifactEncounter(op, returnPhase);
                    break;
                case TileKind.TimeGate:
                    TimeGateEncounter(op, returnPhase);
                    break;
                case TileKind.Paradox:
                    ParadoxEncounter(op, eraDef, returnPhase);
                    break;
                default:
                    EmitLog($"{op.PlayerName} rested at {tile.TileKind} tile.");
                    AdvanceAfterPending();
                    break;
            }
        }

        private void ClueTileEncounter(OperativeMatchState op, string returnPhase)
        {
            EraId era = Decks.ResolveEffectiveDrawEra(State, op.CurrentEra);
            var faceUp = Decks.GetFaceUpClues(era);
            if (faceUp.Count > 0)
            {
                var choice = NewChoice("clueDisplay", "Clue Display",
                    $"Choose 1 of the {faceUp.Count} face-up clues in {era}, or draw blind.", returnPhase, op);
                choice.Era = era;
                foreach (var c in faceUp)
                {
                    choice.PayloadIds.Add(c.CardId);
                    AddOption(choice, $"faceup_{c.CardId}", ClueLabel(c));
                }
                if (Decks.HasBlindClue(era)) AddOption(choice, "draw_blind", "Draw Blind");
                EmitLog($"{op.PlayerName} faces {faceUp.Count} face-up clues in {era}.");
                return;
            }
            BlindClueDraw(op, era);
        }

        private void FaceUpClueChoice(OperativeMatchState op, EraId era, string returnPhase)
        {
            var faceUp = Decks.GetFaceUpClues(era);
            if (faceUp.Count > 0)
            {
                var choice = NewChoice("clueDisplay", "Clue Display",
                    $"Choose 1 face-up clue in {era}, or draw blind.", returnPhase, op);
                choice.Era = era;
                foreach (var c in faceUp)
                {
                    choice.PayloadIds.Add(c.CardId);
                    AddOption(choice, $"faceup_{c.CardId}", ClueLabel(c));
                }
                if (Decks.HasBlindClue(era)) AddOption(choice, "draw_blind", "Draw Blind");
                return;
            }
            BlindClueDraw(op, era);
        }

        private void BlindClueDraw(OperativeMatchState op, EraId era)
        {
            var card = Decks.DrawBlindClue(State, era);
            if (card == null)
            {
                EmitLog($"No clue cards left in {era}.");
                AdvanceAfterPending();
                return;
            }
            ReceiveClueCard(op, card, card.Era, encounterReturnPhase);
        }

        private void ReceiveClueCard(OperativeMatchState op, ClueCardSO card, EraId drawnInEra, string returnPhase)
        {
            if (card.IsDecoy && op.RoleId == OperativeRoleId.Historian && op.PassiveCooldown <= 0)
            {
                op.PassiveCooldown = RolePassiveCooldown(op.RoleId);
                Decks.ReturnClueToDeck(card);
                EmitLog($"{op.PlayerName} used Decoy Discard! The decoy returned to the deck.");
                ShowModal(new PendingModalState
                {
                    Type = "ability", Title = "DECOY SAFELY NEUTRALIZED!",
                    Body = "Historian passive purged the decoy back into the deck.",
                    CardId = card.CardId, PlayerId = op.PlayerId, Era = drawnInEra, ReturnPhase = returnPhase
                });
                return;
            }

            bool step = TriangulationTracker.ProcessClueDrawn(op, card, drawnInEra);
            if (step) EmitLog($"{op.PlayerName} completed a triangulation step ({op.Triangulation.CompletedSteps}/3)!");

            if (Decks.IsHandFull(op))
            {
                var choice = NewChoice("clueHandLimit", "Clue Hand Limit Reached (Max 3)!",
                    $"You drew \"{ClueLabel(card)}\" but hold 3 clues. Discard the drawn card or swap one from hand.", returnPhase, op);
                choice.PayloadIds.Add(card.CardId);
                AddOption(choice, "discard_drawn", $"Discard drawn: {ClueLabel(card)}");
                for (int i = 0; i < op.HeldClueCardIds.Count; i++)
                {
                    var handCard = Decks.FindClueById(op.HeldClueCardIds[i]);
                    AddOption(choice, $"discard_hand_{i}", $"Keep drawn, discard #{i + 1}: {ClueLabel(handCard)}");
                }
                EmitLog($"{op.PlayerName} drew a clue at hand limit. Choice required.");
                return;
            }

            Decks.TryAddClueToHand(op, card);
            string title = card.IsDecoy ? "Decoy Anomaly!" : "Historical Clue Found!";
            if (!card.IsDecoy && op.Triangulation.ImpactSighting && op.MissionPhase == 2) title = "STEP 3 OF 3: TRIANGULATION COMPLETE";
            else if (step && op.Triangulation.OriginAnchor && !op.Triangulation.RiftVector) title = "STEP 1 OF 3: MISSION CLUE";
            ShowModal(new PendingModalState
            {
                Type = "clue", Title = title,
                Body = $"{ClueLabel(card)} ({drawnInEra}). Triangulation {op.Triangulation.CompletedSteps}/3. Hand {op.HeldClueCardIds.Count}/3.",
                CardId = card.CardId, PlayerId = op.PlayerId, Era = drawnInEra, ReturnPhase = returnPhase
            });
            EmitLog($"{op.PlayerName} drew {(card.IsDecoy ? "a Decoy" : ClueLabel(card))} clue in {drawnInEra}.");
        }

        private void EventTileEncounter(OperativeMatchState op, string returnPhase)
        {
            var card = Decks.DrawEventCard(State, op.CurrentEra);
            if (card == null) { AdvanceAfterPending(); return; }
            var modal = new PendingModalState
            {
                Type = "event", Title = card.CardName,
                Body = string.IsNullOrEmpty(card.Description) ? card.CardName : card.Description,
                CardId = card.CardId, PlayerId = op.PlayerId, Era = card.Era, ReturnPhase = returnPhase
            };
            if (card.NeedsD6Roll) modal.NeedsRoll = true;
            else ApplyEventOutcome(op, card, null, modal);
            ShowModal(modal);
        }

        private void ApplyEventOutcome(OperativeMatchState op, EventCardSO card, int? roll, PendingModalState modal)
        {
            var eraDef = Registry?.GetEra(op.CurrentEra);
            var outcome = Cards.ResolveEventCard(State, op, card, roll, Paradox, Decks, eraDef, StateMachine);
            modal.Body = outcome.Summary;
            if (outcome.RequiresChoice)
            {
                modal.PayloadCardId = card.CardId;
                if (card.EffectKind == EventEffectKind.PeekTopClues)
                {
                    var top = Decks.PeekTopClues(op.CurrentEra, 3);
                    var names = string.Join(", ", top.Select(ClueLabel));
                    modal.Body = $"{outcome.Summary} Top clues: {(string.IsNullOrEmpty(names) ? "none" : names)}";
                    modal.PayloadCardId = string.Empty;
                }
            }
        }

        private void CreateEventChoice(string eventCardId)
        {
            var card = Decks.FindEventById(eventCardId);
            var op = ActiveOperative;
            if (card == null || op == null) return;
            string rp = encounterReturnPhase;
            switch (card.EffectKind)
            {
                case EventEffectKind.MaritesTrade:
                {
                    var targets = State.Operatives.FindAll(p => p.PlayerId != op.PlayerId && p.HeldClueCardIds.Count > 0);
                    if (targets.Count == 0 || op.HeldClueCardIds.Count == 0)
                    {
                        Paradox.ModifyEnergy(op, 2);
                        EmitLog($"{op.PlayerName}: no trade partner. +2 Energy instead!");
                        return;
                    }
                    var choice = NewChoice("maritesTrade", "Marites Network: Clue Trade", "Request a 1-for-1 clue trade.", rp, op);
                    foreach (var t in targets) AddOption(choice, $"marites_target_{t.PlayerId}", $"Trade with {t.PlayerName} ({t.HeldClueCardIds.Count} clues)");
                    break;
                }
                case EventEffectKind.SecretChismisPick:
                {
                    var deck = Decks.GetDeckSnapshot(op.CurrentEra);
                    if (deck.Count == 0) { BlindClueDraw(op, op.CurrentEra); return; }
                    var choice = NewChoice("secretChismis", "Secret Chismis: Select 1 Clue Card", "Choose classified intel from the deck.", rp, op);
                    choice.Era = op.CurrentEra;
                    for (int i = 0; i < deck.Count; i++)
                    {
                        choice.PayloadIds.Add(deck[i].CardId);
                        AddOption(choice, $"secret_clue_{i}", ClueLabel(deck[i]));
                    }
                    break;
                }
                case EventEffectKind.HideousPlanChoice:
                {
                    var choice = NewChoice("hideousPlan", "HIDEous plan: Stealth Sanctuary", "Skip next 2 turns to restore energy or reset paradox.", rp, op);
                    AddOption(choice, "hideous_restore_energy", "Skip 2 turns -> Energy 10/10");
                    AddOption(choice, "hideous_reset_paradox", "Skip 2 turns -> Paradox 0");
                    break;
                }
                case EventEffectKind.AnitoGrabExchange:
                {
                    var choice = NewChoice("anitoGrab", "Anito Grab: Mystical Bargain", "Spend 2 Energy to draw 1 clue?", rp, op);
                    if (op.Energy >= 2) AddOption(choice, "anito_accept", "Spend 2 Energy -> Draw Clue");
                    AddOption(choice, "anito_decline", "Decline");
                    break;
                }
                case EventEffectKind.BatoBatoRollChooseEra:
                {
                    var choice = NewChoice("batoBatoEra", "Bato-bato sa langit: Choose Era Deck", "Rune stones resonated! Choose an era deck.", rp, op);
                    for (int e = 0; e < 4; e++) { var era = (EraId)e; AddOption(choice, $"bato_era_{era}", $"{era} Timeline"); }
                    break;
                }
                default:
                    EmitLog($"{op.PlayerName}: {card.CardName} awaits choice (unhandled kind).");
                    break;
            }
        }

        private void DangerCardEncounter(OperativeMatchState op)
        {
            var card = Decks.DrawDangerCard(State, op.CurrentEra);
            if (card == null) { AdvanceAfterPending(); return; }
            ShowModal(new PendingModalState
            {
                Type = "danger", Title = card.CardName,
                Body = $"{card.Description} Roll d6 to survive. (Check: {card.CheckKind} {card.CheckThreshold})",
                CardId = card.CardId, PlayerId = op.PlayerId, Era = card.Era,
                NeedsRoll = true, ReturnPhase = encounterReturnPhase
            });
        }

        public bool RollDangerDie()
        {
            if (State?.PendingModal == null || State.PendingModal.Type != "danger" || !State.PendingModal.NeedsRoll || State.PendingModal.Rolled) return false;
            var modal = State.PendingModal;
            var target = OperativeById(modal.PlayerId);
            var card = Decks.FindDangerById(modal.CardId);
            if (target == null || card == null) return false;
            int roll = rng.Next(1, 7);
            var eraDef = Registry?.GetEra(target.CurrentEra);
            var outcome = Cards.ResolveDangerCard(State, target, card, roll, Paradox, Decks, eraDef, StateMachine);
            modal.Rolled = true;
            modal.DiceRoll = roll;
            modal.Body = outcome.Summary;
            EmitLog(outcome.Summary);
            return true;
        }

        public bool RollEventDie()
        {
            if (State?.PendingModal == null || State.PendingModal.Type != "event" || !State.PendingModal.NeedsRoll || State.PendingModal.Rolled) return false;
            var modal = State.PendingModal;
            var target = OperativeById(modal.PlayerId);
            var card = Decks.FindEventById(modal.CardId);
            if (target == null || card == null) return false;
            int roll = rng.Next(1, 7);
            modal.Rolled = true;
            modal.DiceRoll = roll;
            ApplyEventOutcome(target, card, roll, modal);
            EmitLog(modal.Body);
            return true;
        }

        private void ParadoxEncounter(OperativeMatchState op, EraDefinitionSO eraDef, string returnPhase)
        {
            var outcome = Paradox.TriggerParadoxTile(State, op, StateMachine);
            EmitLog($"{op.PlayerName} hit Paradox Node ({outcome.OldParadox} -> {outcome.NewParadox}).");
            ShowModal(new PendingModalState
            {
                Type = "paradox", Title = "Paradox Node",
                Body = $"{op.PlayerName}: Paradox {outcome.OldParadox} -> {outcome.NewParadox}/5. Timeline {State.TimelineMeter}/5.",
                PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = returnPhase
            });
            if (outcome.TriggeredDangerDraw && !State.GameOver) DangerCardEncounter(op);
        }

        private void TimeGateEncounter(OperativeMatchState op, string returnPhase)
        {
            if (TriangulationTracker.ProcessTimeGateScan(op))
            {
                EmitLog($"Step 2 Chrono-Scan verified! {op.MissionArtifactNickname} displaced in {op.MissionDisplacedEra}.");
            }
            int cost = Abilities.GetTimeGateCost(op);
            if (op.Energy < cost)
            {
                ShowModal(new PendingModalState
                {
                    Type = "info", Title = "Time Gate",
                    Body = $"Not enough Energy to travel! Need {cost} (you have {op.Energy}).",
                    PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = returnPhase
                });
                return;
            }
            var choice = NewChoice("timeGateTravel", "Time Gate Travel", $"Choose a timeline to travel to (Cost: {cost} Energy).", returnPhase, op);
            for (int e = 0; e < 4; e++)
            {
                var target = (EraId)e;
                if (target != op.CurrentEra) AddOption(choice, target.ToString(), $"Warp to {target}");
            }
            AddOption(choice, "stay", "Stay in Current Era");
        }

        private void ArtifactEncounter(OperativeMatchState op, string returnPhase)
        {
            if (op.Completed)
            {
                ShowModal(new PendingModalState
                {
                    Type = "info", Title = "Directive Restored",
                    Body = $"You already secured #{op.PlacementRank} place! Use cooperative actions to help teammates.",
                    PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = returnPhase
                });
                return;
            }
            if (op.CarriedArtifactsFifo.Count > 0)
            {
                var front = Artifacts.PeekNextReturnArtifact(op);
                if (op.CurrentEra == front.OriginEra) { ReturnCarriedArtifact(); return; }
                ShowModal(new PendingModalState
                {
                    Type = "info", Title = "Transporting Relic",
                    Body = $"Carrying {front.Nickname}! Return it to its origin era ({front.OriginEra}) on an Artifact tile.",
                    PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = returnPhase
                });
                return;
            }
            if (!op.Triangulation.IsComplete)
            {
                var outcome = Paradox.ModifyParadox(State, op, 1, StateMachine);
                EmitLog($"{op.PlayerName} accessed an Artifact early! Paradox +1 ({outcome.OldParadox} -> {outcome.NewParadox}).");
                ShowModal(new PendingModalState
                {
                    Type = "danger", Title = "TEMPORAL TRIANGULATION INCOMPLETE",
                    Body = $"Complete triangulation (now {op.Triangulation.CompletedSteps}/3) before retrieving the {op.MissionArtifactNickname}. Paradox +1!",
                    PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = returnPhase
                });
                if (outcome.TriggeredDangerDraw && !State.GameOver) DangerCardEncounter(op);
                return;
            }
            if (op.CurrentEra == op.MissionDisplacedEra) { RetrieveDisplacedArtifact(); return; }
            ShowModal(new PendingModalState
            {
                Type = "info", Title = "Displaced Relic Location",
                Body = $"Your target ({op.MissionArtifactNickname}) is displaced in {op.MissionDisplacedEra}. Warp there to retrieve it.",
                PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = returnPhase
            });
        }

        public bool ReturnCarriedArtifact()
        {
            if (State == null || State.GameOver || State.PendingModal != null || State.PendingChoice != null) return false;
            var op = ActiveOperative;
            var eraDef = Registry?.GetEra(op?.CurrentEra ?? EraId.Spanish);
            if (op == null || eraDef == null || op.CarriedArtifactsFifo.Count == 0) return false;
            var front = Artifacts.PeekNextReturnArtifact(op);
            var result = Artifacts.TryReturnArtifactFifo(State, op, eraDef, StateMachine, Paradox);
            EmitLog($"{op.PlayerName} return attempt ({front.Nickname}): {result}.");
            if (!encounterActive) BeginEncounter("stay");
            ShowModal(new PendingModalState
            {
                Type = "artifact",
                Title = result == ArtifactActionResult.Success ? "RELIC RESTORED!" : "Return Failed",
                Body = result == ArtifactActionResult.Success
                    ? $"{op.PlayerName} restored {front.Nickname}! FIFO rank #{op.PlacementRank} locked in."
                    : $"{op.PlayerName}: {result}.",
                PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = "stay"
            });
            return result == ArtifactActionResult.Success;
        }

        public bool RetrieveDisplacedArtifact()
        {
            if (State == null || State.GameOver || State.PendingModal != null || State.PendingChoice != null) return false;
            var op = ActiveOperative;
            if (op == null) return false;
            var result = Artifacts.TryRetrieveDisplacedArtifact(State, op, StateMachine, Paradox);
            EmitLog($"{op.PlayerName} retrieval attempt: {result}.");
            if (!encounterActive) BeginEncounter("stay");
            ShowModal(new PendingModalState
            {
                Type = "artifact",
                Title = result == ArtifactActionResult.Success ? "RELIC RETRIEVED!" : "Retrieval Failed",
                Body = result == ArtifactActionResult.Success
                    ? $"{op.PlayerName} retrieved the {op.MissionArtifactNickname} in {op.CurrentEra}! Carry it to {op.MissionOriginEra}."
                    : $"{op.PlayerName}: {result}.",
                PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = "stay"
            });
            return result == ArtifactActionResult.Success;
        }

        // ---------- Choices (web resolveChoice) ----------

        public bool ResolveChoice(string action)
        {
            if (State == null || State.PendingChoice == null || State.PendingModal != null) return false;
            var choice = State.PendingChoice;
            if (string.IsNullOrEmpty(action) || choice.OptionActions == null || !choice.OptionActions.Contains(action)) return false;
            var op = OperativeById(choice.PlayerId);
            if (op == null) return false;
            State.PendingChoice = null;
            encounterActive = true;
            encounterReturnPhase = choice.ReturnPhase;

            switch (choice.Type)
            {
                case "artifactStop":
                    if (action == "stopForArtifact")
                    {
                        MovesRemaining = 0;
                        ReverseDirectionActive = false;
                        MomentumActive = false;
                        State.MomentumUsedMidTile = false;
                        var eraDef = Registry?.GetEra(op.CurrentEra);
                        var tile = eraDef?.GetNode(op.TileIndex);
                        if (tile != null) ResolveTileEncounter(op, tile, eraDef, midMove: false);
                    }
                    break;
                case "timeGatePass":
                    if (action != null && action.StartsWith("warp_") && TryParseEra(action.Substring(5), out var passEra))
                        TravelToEra(passEra);
                    break;
                case "timeGateTravel":
                    if (action != "stay" && action != null && TryParseEra(action, out var travelEra))
                        TravelToEra(travelEra);
                    break;
                case "clueDisplay":
                    if (action == "draw_blind") BlindClueDraw(op, choice.Era);
                    else if (action != null && action.StartsWith("faceup_"))
                    {
                        string cardId = action.Substring(7);
                        var claimed = Decks.ClaimClueById(choice.Era, cardId);
                        if (claimed != null) ReceiveClueCard(op, claimed, claimed.Era, choice.ReturnPhase);
                        else BlindClueDraw(op, choice.Era);
                    }
                    break;
                case "clueHandLimit":
                {
                    var drawn = choice.PayloadIds.Count > 0 ? Decks.FindClueById(choice.PayloadIds[0]) : null;
                    if (action == "discard_drawn")
                    {
                        if (drawn != null) Decks.ReturnClueToDeck(drawn);
                        EmitLog($"{op.PlayerName} discarded the drawn clue back to the deck.");
                    }
                    else if (action != null && action.StartsWith("discard_hand_") && int.TryParse(action.Substring(13), out int handIdx))
                    {
                        string discardedId = Decks.DiscardClueAt(op, handIdx);
                        if (drawn != null) Decks.TryAddClueToHand(op, drawn);
                        EmitLog($"{op.PlayerName} kept the drawn clue and discarded hand #{handIdx + 1} ({discardedId}).");
                    }
                    break;
                }
                case "historianDecipher":
                {
                    int pick = 0;
                    if (action != null && action.StartsWith("pick_")) int.TryParse(action.Substring(5), out pick);
                    if (pick < 0 || pick >= choice.PayloadIds.Count) pick = 0;
                    var card = Decks.FindClueById(choice.PayloadIds[pick]);
                    if (card != null && card.IsDecoy && op.RoleId == OperativeRoleId.Historian && op.PassiveCooldown <= 0)
                    {
                        op.PassiveCooldown = RolePassiveCooldown(op.RoleId);
                        EmitLog($"{op.PlayerName} neutralized a decoy via Decoy Discard.");
                        ShowModal(new PendingModalState { Type = "ability", Title = "DECOY SAFELY NEUTRALIZED!", Body = "The decoy stayed in the deck.", PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = choice.ReturnPhase });
                    }
                    else if (card != null)
                    {
                        var claimed = Decks.ClaimClueById(op.CurrentEra, card.CardId);
                        if (claimed != null) ReceiveClueCard(op, claimed, claimed.Era, choice.ReturnPhase);
                    }
                    break;
                }
                case "guardianRepair":
                {
                    bool reduce = action == "reduceEnergy";
                    bool ok = Abilities.TryUseGuardianTemporalRepair(State, op, reduce, Paradox);
                    EmitLog(ok ? $"{op.PlayerName} used Temporal Repair ({(reduce ? "-1 Paradox, -2 Energy" : "+1 Energy")})." : $"{op.PlayerName} could not use Temporal Repair.");
                    if (ok)
                        ShowModal(new PendingModalState { Type = "ability", Title = "TEMPORAL REPAIR!", Body = reduce ? "Reduced Paradox by 1 for 2 Energy." : "Restored 1 Energy.", PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = choice.ReturnPhase });
                    break;
                }
                case "chronomancerTimeStop":
                {
                    if (action != null && action.StartsWith("freeze_") && int.TryParse(action.Substring(7), out int victimId))
                    {
                        var victim = OperativeById(victimId);
                        bool ok = victim != null && Abilities.TryUseChronomancerTimeStop(op, victim, Paradox);
                        if (ok)
                        {
                            EmitLog($"TIME STOP! {op.PlayerName} froze {victim.PlayerName}!");
                            ShowModal(new PendingModalState { Type = "ability", Title = "TEMPORAL STASIS!", Body = $"{victim.PlayerName}'s next turn will be skipped.", PlayerId = victim.PlayerId, Era = victim.CurrentEra, ReturnPhase = choice.ReturnPhase });
                        }
                    }
                    break;
                }
                case "maritesTrade":
                {
                    if (action != null && action.StartsWith("marites_target_") && int.TryParse(action.Substring(15), out int targetId))
                    {
                        var target = OperativeById(targetId);
                        bool accept = target != null && !(target.IsAi && rng.NextDouble() < 0.25);
                        ExecuteMaritesTrade(op, target, accept);
                    }
                    break;
                }
                case "secretChismis":
                {
                    if (action != null && action.StartsWith("secret_clue_") && int.TryParse(action.Substring(12), out int deckIdx)
                        && deckIdx >= 0 && deckIdx < choice.PayloadIds.Count)
                    {
                        var claimed = Decks.ClaimClueById(choice.Era, choice.PayloadIds[deckIdx]);
                        if (claimed != null) ReceiveClueCard(op, claimed, claimed.Era, choice.ReturnPhase);
                    }
                    break;
                }
                case "hideousPlan":
                    op.SkipTurnsRemaining = 2;
                    op.SkipNextTurn = true;
                    if (action == "hideous_reset_paradox") { op.Paradox = 0; EmitLog($"{op.PlayerName} hid: paradox reset to 0, next 2 turns skipped."); }
                    else { Paradox.ModifyEnergy(op, 10); EmitLog($"{op.PlayerName} hid: energy restored to 10, next 2 turns skipped."); }
                    break;
                case "anitoGrab":
                    if (action == "anito_accept" && op.Energy >= 2)
                    {
                        Paradox.ModifyEnergy(op, -2);
                        BlindClueDraw(op, op.CurrentEra);
                        EmitLog($"{op.PlayerName} exchanged 2 Energy for 1 clue via Anito Grab.");
                    }
                    else EmitLog($"{op.PlayerName} declined the Anito Grab.");
                    break;
                case "batoBatoEra":
                    if (action != null && action.StartsWith("bato_era_") && TryParseEra(action.Substring(9), out var batoEra))
                        FaceUpClueChoice(op, batoEra, choice.ReturnPhase);
                    break;
                case "eventChoice":
                    if (action == "drawClue") BlindClueDraw(op, op.CurrentEra);
                    else if (action == "viewArtifact") ShowModal(new PendingModalState { Type = "info", Title = "Era Artifacts", Body = $"Artifacts belonging to {op.CurrentEra}.", PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = choice.ReturnPhase });
                    break;
                default:
                    EmitLog($"{op.PlayerName}: choice '{choice.Type}' -> {action}");
                    break;
            }
            AdvanceAfterPending();
            return true;
        }

        private void ExecuteMaritesTrade(OperativeMatchState from, OperativeMatchState to, bool accept)
        {
            if (from == null || to == null) return;
            if (!accept || from.HeldClueCardIds.Count == 0 || to.HeldClueCardIds.Count == 0)
            {
                Paradox.ModifyEnergy(from, 2);
                EmitLog($"{to.PlayerName} declined the trade. {from.PlayerName} gained +2 Energy!");
                return;
            }
            string fromCard = from.HeldClueCardIds[from.HeldClueCardIds.Count - 1];
            string toCard = to.HeldClueCardIds[to.HeldClueCardIds.Count - 1];
            from.HeldClueCardIds[from.HeldClueCardIds.Count - 1] = toCard;
            to.HeldClueCardIds[to.HeldClueCardIds.Count - 1] = fromCard;
            EmitLog($"Clue trade accepted! {from.PlayerName} and {to.PlayerName} swapped clue cards.");
        }

        // ---------- Role abilities (web useActiveAbility) ----------

        public bool UseRoleAbility()
        {
            if (State == null || State.GameOver || HasPending) return false;
            var op = ActiveOperative;
            if (op == null || op.UsedAbilityThisTurn || op.ActiveCooldown > 0) return false;

            if (op.RoleId == OperativeRoleId.Explorer)
            {
                return ActivateMomentum();
            }
            if (StateMachine.SubPhase != ExploringSubPhase.PostMoveAction) return false;

            switch (op.RoleId)
            {
                case OperativeRoleId.Historian:
                {
                    if (!Abilities.TryUseHistorianClueDecipher(op, Decks, Paradox, out var offered) || offered.Count == 0) return false;
                    var choice = NewChoice("historianDecipher", "Clue Decipher (Historian)",
                        "Keep 1 mystery card. The others stay in the deck.", "action", op);
                    for (int i = 0; i < offered.Count; i++)
                    {
                        choice.PayloadIds.Add(offered[i].CardId);
                        AddOption(choice, $"pick_{i}", $"Keep Mystery Card #{i + 1}");
                    }
                    EmitLog($"{op.PlayerName} activated Clue Decipher!");
                    return true;
                }
                case OperativeRoleId.Guardian:
                {
                    var choice = NewChoice("guardianRepair", "Temporal Repair (Guardian)", "Choose your Temporal Repair mode:", "stay", op);
                    if (op.Energy >= 2) AddOption(choice, "reduceEnergy", "Spend 2 Energy, -1 Paradox");
                    AddOption(choice, "restoreEnergy", "Regen +1 Energy");
                    return true;
                }
                case OperativeRoleId.Strategist:
                {
                    if (!Abilities.TryUseStrategistCommandPost(State, op, Paradox)) return false;
                    BeginEncounter("stay");
                    ShowModal(new PendingModalState { Type = "ability", Title = "COMMAND POST ESTABLISHED!", Body = $"{op.PlayerName} fortified this tile. Owner +2E on entry, rivals pay 1E toll.", PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = "stay" });
                    EmitLog($"{op.PlayerName} established a Command Post!");
                    return true;
                }
                case OperativeRoleId.Rogue:
                {
                    if (!Abilities.TryUseRogueTemporalTrap(State, op, Paradox)) return false;
                    BeginEncounter("stay");
                    ShowModal(new PendingModalState { Type = "ability", Title = "TEMPORAL TRAP ARMED!", Body = $"{op.PlayerName} armed a trap here. Rivals trigger a hazard and grant +1E.", PlayerId = op.PlayerId, Era = op.CurrentEra, ReturnPhase = "stay" });
                    EmitLog($"{op.PlayerName} planted a Temporal Trap!");
                    return true;
                }
                case OperativeRoleId.Chronomancer:
                {
                    var targets = State.Operatives.FindAll(p => p.PlayerId != op.PlayerId);
                    if (targets.Count == 0 || op.Energy < 3) return false;
                    var choice = NewChoice("chronomancerTimeStop", "Time Stop (Chronomancer)", "Freeze an operative (skip their next turn):", "stay", op);
                    foreach (var t in targets) AddOption(choice, $"freeze_{t.PlayerId}", $"Freeze {t.PlayerName}");
                    EmitLog($"{op.PlayerName} channels Time Stop!");
                    return true;
                }
                default:
                    return false;
            }
        }

        // ---------- Rest / skip / trade / coop / end turn ----------

        public bool RestOnly()
        {
            if (State == null || HasPending) return false;
            var op = ActiveOperative;
            if (op == null || !Abilities.TryRest(op, Paradox)) return false;
            EmitLog($"{op.PlayerName} rested (+3 Energy, +1 Health).");
            return true;
        }

        public bool RestCurrentOperative()
        {
            if (!RestOnly()) return false;
            EndTurn();
            return true;
        }

        public bool SkipCurrentTurn()
        {
            if (State == null || State.GameOver || HasPending) return false;
            var op = ActiveOperative;
            if (op == null || !op.SkipNextTurn) return false;
            if (op.SkipTurnsRemaining > 1)
            {
                op.SkipTurnsRemaining--;
                EmitLog($"{op.PlayerName}'s turn skipped ({op.SkipTurnsRemaining} more to skip)!");
            }
            else
            {
                op.SkipTurnsRemaining = 0;
                op.SkipNextTurn = false;
                EmitLog($"{op.PlayerName}'s turn skipped!");
            }
            EndTurn();
            return true;
        }

        public bool TradeEnergyWith(int targetPlayerId, int amount)
        {
            if (State == null || HasPending) return false;
            var op = ActiveOperative;
            var target = OperativeById(targetPlayerId);
            if (op == null || target == null || target == op) return false;
            if (!Abilities.TryTradeEnergy(op, target, amount, Paradox)) return false;
            EmitLog($"{op.PlayerName} traded {amount} Energy to {target.PlayerName}.");
            return true;
        }

        public bool CoopStabilize()
        {
            if (State == null || HasPending) return false;
            var op = ActiveOperative;
            if (op == null || !Artifacts.TryCoopStabilizeTimeline(State, op, Paradox)) return false;
            EmitLog($"{op.PlayerName} stabilized the timeline (-1). Now {State.TimelineMeter}/5.");
            return true;
        }

        public bool CoopTransfer(int targetPlayerId)
        {
            if (State == null || HasPending) return false;
            var op = ActiveOperative;
            var target = OperativeById(targetPlayerId);
            if (op == null || target == null || !Artifacts.TryCoopTransferEnergy(op, target, 2, Paradox)) return false;
            EmitLog($"{op.PlayerName} transferred 2 Energy to {target.PlayerName}.");
            return true;
        }

        public void EndTurn()
        {
            if (State == null || State.GameOver || State.Operatives.Count == 0 || HasPending) return;
            if (!State.InitiativeDone) return;

            if (State.TemporalGlitchTurns > 0 && State.CurrentPlayerIndex == 0) State.TemporalGlitchTurns--;

            State.CurrentPlayerIndex = (State.CurrentPlayerIndex + 1) % State.Operatives.Count;
            if (State.CurrentPlayerIndex == 0)
            {
                State.TurnNumber++;
                EmitLog($"=== ROUND {State.TurnNumber} ===");
            }

            var next = ActiveOperative;
            if (next != null)
            {
                next.UsedAbilityThisTurn = false;
                next.UsedForesightThisTurn = false;
                if (next.ActiveCooldown > 0) next.ActiveCooldown--;
                if (next.PassiveCooldown > 0) next.PassiveCooldown--;
                if (next.ReverseTimeCooldown > 0) next.ReverseTimeCooldown--;
                if (next.TemporalForesightCooldown > 0) next.TemporalForesightCooldown--;
            }

            MovesRemaining = 0;
            StepsTakenThisTurn = 0;
            LastDiceRoll = 0;
            State.HasMovedThisTurn = false;
            State.PreMoveResolved = false;
            State.MomentumPauseAvailable = false;
            ReverseDirectionActive = false;
            MomentumActive = false;
            State.MomentumUsedMidTile = false;
            State.PendingModal = null;
            State.ModalQueue.Clear();
            State.PendingChoice = null;
            encounterActive = false;
            resumeGateAtMoveEnd = false;
            State.StateVersion++;

            if (StateMachine.CurrentState == GameState.Exploring)
            {
                StateMachine.TrySetSubPhase(ExploringSubPhase.RollDice);
            }
        }

        // ---------- Results ----------

        public MatchResultSnapshot BuildResultSnapshot()
        {
            bool collapse = State.EndReason == "collapse" || State.TimelineMeter > Paradox.MaxTimelineBreach;
            var result = new MatchResultSnapshot
            {
                IsTimelineCollapse = collapse,
                EndReason = string.IsNullOrEmpty(State.EndReason) ? (collapse ? "collapse" : "allComplete") : State.EndReason,
                FinalTimelineMeter = State.TimelineMeter,
                TotalTurns = State.TurnNumber
            };

            var ordered = new List<OperativeMatchState>(State.Operatives.Count);
            var seen = new HashSet<int>();
            foreach (int pid in State.PlacementQueue)
            {
                var found = State.Operatives.Find(o => o.PlayerId == pid);
                if (found != null && seen.Add(pid)) ordered.Add(found);
            }

            var unfinished = new List<OperativeMatchState>();
            foreach (var op in State.Operatives)
            {
                if (!seen.Contains(op.PlayerId)) unfinished.Add(op);
            }
            unfinished.Sort((a, b) =>
            {
                int artCmp = (b.CarriedArtifactsFifo.Count > 0 ? 1 : 0).CompareTo(a.CarriedArtifactsFifo.Count > 0 ? 1 : 0);
                if (artCmp != 0) return artCmp;
                int clueCmp = b.Triangulation.CompletedSteps.CompareTo(a.Triangulation.CompletedSteps);
                if (clueCmp != 0) return clueCmp;
                int pCmp = a.Paradox.CompareTo(b.Paradox);
                if (pCmp != 0) return pCmp;
                return b.Energy.CompareTo(a.Energy);
            });
            ordered.AddRange(unfinished);

            for (int i = 0; i < ordered.Count; i++)
            {
                var op = ordered[i];
                op.PlacementRank = i + 1;
                result.Rankings.Add(new OperativeResultSummary
                {
                    PlayerId = op.PlayerId,
                    PlayerName = op.PlayerName,
                    RoleId = op.RoleId,
                    PlacementRank = op.PlacementRank,
                    Completed = op.Completed,
                    HasRelicInHand = op.CarriedArtifactsFifo.Count > 0,
                    MissionArtifactNickname = op.MissionArtifactNickname,
                    CluesCollected = op.Triangulation.CompletedSteps,
                    EnergyRemaining = op.Energy,
                    ParadoxLevel = op.Paradox,
                    EstimatedScore = ComputeScore(op)
                });
            }

            result.WinnerName = !collapse && result.Rankings.Count > 0 ? result.Rankings[0].PlayerName : string.Empty;
            return result;
        }

        private int ComputeScore(OperativeMatchState op)
        {
            var bal = Registry?.BalanceConfig;
            int score = 0;
            if (op.Completed)
            {
                score += (bal != null ? bal.ScoreCompleteMission : 10) + (bal != null ? bal.ScoreReturnArtifactCorrect : 5);
            }
            else
            {
                score += bal != null ? bal.ScoreMissionFailurePenalty : -5;
            }
            score += op.Triangulation.CompletedSteps * (bal != null ? bal.ScorePerClue : 1);
            score += op.Energy * (bal != null ? bal.ScorePerUnusedEnergy : 1);
            if (op.Paradox <= 1) score += bal != null ? bal.ScoreParadoxLowBonus : 2;
            else if (op.Paradox >= 4) score += bal != null ? bal.ScoreParadoxHighPenalty : -3;
            return score;
        }

        private void EmitLog(string msg)
        {
            LastEventSummary = msg;
            OnLog?.Invoke(msg);
        }
    }
}
