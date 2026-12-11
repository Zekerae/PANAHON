using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Panahon.V2.Audio;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Gameplay.AI;
using Panahon.V2.Gameplay.Camera;
using Panahon.V2.Gameplay.Match;
using Panahon.V2.Gameplay.World;
using Panahon.V2.Networking;

namespace Panahon.V2.UI.Gameplay
{
    /// <summary>
    /// Hosts each Era gameplay scene (Spanish, American, Japanese, Myth).
    /// Drives the turn loop: initiative panel, AI step timer, human auto-move with
    /// pre-move decision pause, pending modal/choice panels, and gated action buttons.
    /// Match state, decks, and rolls persist in SessionContext across era scene loads.
    /// </summary>
    public class EraSceneBootstrap : MonoBehaviour
    {
        [SerializeField] private EraId sceneEra = EraId.Spanish;
        [SerializeField] private float aiStepDelaySeconds = 0.65f;
        [SerializeField] private float humanStepDelaySeconds = 0.4f;

        private ServiceContainer container;
        private AudioService audioService;
        private EraDefinitionSO eraDef;
        private MatchEngine engine;
        private OperativeAiController aiController;
        private PerspectiveCameraRig cameraRig;
        private MatchStateSynchronizer synchronizer;
        private MultiplayerServiceRouter netRouter;

        private readonly Dictionary<int, Transform> pawnTransforms = new Dictionary<int, Transform>();
        private readonly List<string> logLines = new List<string>();
        private Text stateBadgeText;
        private Text fifoQueueText;
        private Text logBannerText;
        private Text timerText;
        private Text diceText;
        private Text handText;
        private Text logText;
        private float aiStepCooldown;
        private float humanStepCooldown;

        private Button btnRoll, btnStep, btnRest, btnEnd, btnAbility, btnReturn, btnTrade, btnCoopStabilize, btnCoopTransfer, btnSkip;
        private readonly List<Button> warpButtons = new List<Button>();

        private GameObject modalPanel, choicePanel, premovePanel, momentumPanel, initiativePanel;
        private Text modalTitleText, modalBodyText, choiceTitleText, choiceBodyText, premoveLabelText, momentumLabelText, initiativeLabelText;
        private Button modalRollButton, modalDismissButton;
        private readonly List<Button> choiceButtons = new List<Button>();
        private Button premoveReverseButton, premoveForeDownButton, premoveForeUpButton;

        private void Start()
        {
            container = AppCompositionBootstrap.EnsureInitialized();
            container.TryGetService(out audioService);
            container.TryGetService(out netRouter);

            MatchStateSnapshot match = container.Session.EnsureStandaloneMockMatch(sceneEra);
            eraDef = container.Registry != null ? container.Registry.GetEra(sceneEra) : null;
            engine = new MatchEngine(container.Registry, container.StateMachine, match,
                container.Session.MatchDecks, container.Session.MatchRng);
            aiController = new OperativeAiController();

            synchronizer = gameObject.AddComponent<MatchStateSynchronizer>();
            synchronizer.Bind(netRouter != null ? netRouter.Active : null, engine, container.StateMachine);
            synchronizer.OnRemoteStateApplied += _ => { SyncPawnTransforms(); RefreshHud(); };
            synchronizer.OnHostMigratedNotice += newHost =>
            {
                if (logBannerText != null) logBannerText.text = $"Host migrated cleanly to Operative #{newHost + 1}.";
            };

            engine.OnLog += msg =>
            {
                if (logBannerText != null) logBannerText.text = msg;
                logLines.Add(msg);
                if (logLines.Count > 40) logLines.RemoveAt(0);
            };
            container.StateMachine.OnStateChanged += HandleStateChanged;

            BuildEra2_5DDiorama(match);
            BuildHudCanvas();
            SyncPawnTransforms();
            RefreshHud();
        }

        private void OnDestroy()
        {
            if (container != null && container.StateMachine != null)
            {
                container.StateMachine.OnStateChanged -= HandleStateChanged;
            }
            if (cameraRig != null)
            {
                cameraRig.OnRotationCompleted -= HandleCameraAligned;
            }
        }

        private void Update()
        {
            if (engine == null || engine.State == null) return;

            engine.TickTimer(Time.deltaTime);

            if (engine.State.GameOver && !container.SceneLoader.IsLoading)
            {
                container.Session.LastMatchResult = engine.BuildResultSnapshot();
                container.SceneLoader.LoadScene(SceneId.MatchSummary);
                return;
            }

            if (!engine.State.InitiativeDone)
            {
                if (!AnyHumanOperative())
                {
                    aiStepCooldown -= Time.deltaTime;
                    if (aiStepCooldown <= 0f)
                    {
                        aiStepCooldown = aiStepDelaySeconds;
                        engine.RollInitiative();
                        SyncPawnTransforms();
                    }
                }
                RefreshPanels();
                RefreshButtonStates();
                return;
            }

            var active = engine.ActiveOperative;
            if (active != null && active.CurrentEra != sceneEra && !container.SceneLoader.IsLoading)
            {
                LoadEraScene(active.CurrentEra);
                return;
            }

            if (active != null && active.IsAi)
            {
                if (engine.StateMachine.CurrentState == GameState.Exploring)
                {
                    aiStepCooldown -= Time.deltaTime;
                    if (aiStepCooldown <= 0f)
                    {
                        aiStepCooldown = aiStepDelaySeconds;
                        aiController.ExecuteSingleStep(engine);
                        SyncPawnTransforms();
                        RefreshHud();
                    }
                }
            }
            else if (active != null)
            {
                // Web parity: only pause auto-move when a real pre-move decision exists.
                if (engine.StateMachine.SubPhase == ExploringSubPhase.MoveSteps && engine.StepsTakenThisTurn == 0
                    && !engine.State.PreMoveResolved && !engine.HasPending && engine.MovesRemaining > 0)
                {
                    bool canReverse = !engine.ReverseDirectionActive && active.ReverseTimeCooldown <= 0 && active.Energy >= 3;
                    bool canForesight = active.RoleId == OperativeRoleId.Chronomancer
                        && active.TemporalForesightCooldown <= 0 && !active.UsedForesightThisTurn;
                    if (!canReverse && !canForesight) engine.ConfirmPreMove();
                }

                bool canAutoStep = engine.StateMachine.SubPhase == ExploringSubPhase.MoveSteps
                    && engine.MovesRemaining > 0
                    && engine.State.PreMoveResolved
                    && !engine.HasPending
                    && !engine.MomentumPauseAvailable;
                if (canAutoStep)
                {
                    humanStepCooldown -= Time.deltaTime;
                    if (humanStepCooldown <= 0f)
                    {
                        humanStepCooldown = humanStepDelaySeconds;
                        engine.MoveOneStep();
                        SafePublish();
                        SyncPawnTransforms();
                        RefreshHud();
                    }
                }
            }

            RefreshPanels();
        }

        private bool AnyHumanOperative()
        {
            foreach (var op in engine.State.Operatives) if (!op.IsAi) return true;
            return false;
        }

        private void LoadEraScene(EraId era)
        {
            container.Session.FocusedSceneEra = era;
            EraDefinitionSO targetEraDef = container.Registry != null ? container.Registry.GetEra(era) : null;
            if (container.TryGetService<TimeWarpTransitionOverlay>(out var warpFx) && warpFx != null)
            {
                warpFx.PlayTimeGateWarp(eraDef, targetEraDef, container.SceneLoader, audioService,
                    () => container.SceneLoader.LoadScene(era.ToSceneId(), container.StateMachine));
            }
            else
            {
                container.SceneLoader.LoadScene(era.ToSceneId(), container.StateMachine);
            }
        }

        private void SafePublish()
        {
            if (synchronizer != null) synchronizer.PublishAuthoritativeState();
        }

        private void AfterAction()
        {
            SafePublish();
            SyncPawnTransforms();
            RefreshHud();
        }

        private void HandleStateChanged(GameState prev, GameState next, string reason)
        {
            RefreshStateBadge();
        }

        private void HandleCameraAligned(CardinalView newView)
        {
            if (engine != null && engine.State != null)
            {
                engine.State.CameraView = newView;
            }
            SyncPawnTransforms();
            RefreshStateBadge();
        }

        private void BuildEra2_5DDiorama(MatchStateSnapshot match)
        {
            var rigObj = new GameObject("PerspectiveCameraRig");
            cameraRig = rigObj.AddComponent<PerspectiveCameraRig>();
            cameraRig.Initialize(container.StateMachine, Camera.main, match != null ? match.CameraView : CardinalView.North);
            cameraRig.OnRotationCompleted += HandleCameraAligned;
            var camInput = rigObj.AddComponent<CrossPlatformCameraInput>();
            camInput.Bind(cameraRig);

            if (Camera.main != null && eraDef != null)
            {
                Camera.main.backgroundColor = eraDef.BackdropTintColor;
            }

            var worldRoot = new GameObject($"EraWorld_{sceneEra}");
            Color baseColor = eraDef != null ? eraDef.AmbientLightColor : new Color(0.18f, 0.14f, 0.12f);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "DioramaPlatform";
            floor.transform.SetParent(worldRoot.transform, false);
            floor.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            floor.transform.localScale = new Vector3(22f, 0.5f, 16f);
            floor.GetComponent<Renderer>().sharedMaterial = DuelystUiPrimitives.CreateUrpSafeMaterial(baseColor);

            if (eraDef != null && eraDef.Nodes != null)
            {
                for (int i = 0; i < eraDef.Nodes.Count; i++)
                {
                    var node = eraDef.Nodes[i];
                    GameObject tileObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tileObj.name = $"Node_{node.Index}_{node.TileKind}";
                    tileObj.transform.SetParent(worldRoot.transform, false);
                    float height = SpatialMovementValidator.BaseTileTopHeight + node.ElevationLevel * SpatialMovementValidator.ElevationStepHeight;
                    tileObj.transform.localPosition = new Vector3(node.WorldPosition2_5D.x, height * 0.5f, node.WorldPosition2_5D.z);
                    tileObj.transform.localScale = new Vector3(1.1f, height, 1.1f);
                    tileObj.GetComponent<Renderer>().sharedMaterial = DuelystUiPrimitives.CreateUrpSafeMaterial(GetTileColor(node.TileKind));
                }
            }

            pawnTransforms.Clear();
            if (match != null)
            {
                for (int i = 0; i < match.Operatives.Count; i++)
                {
                    var op = match.Operatives[i];
                    GameObject pawn = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    pawn.name = $"Operative_{op.PlayerName}";
                    pawn.transform.SetParent(worldRoot.transform, false);
                    pawn.transform.localScale = new Vector3(0.45f, 0.55f, 0.45f);
                    var role = container.Registry != null ? container.Registry.GetRole(op.RoleId) : null;
                    pawn.GetComponent<Renderer>().sharedMaterial = DuelystUiPrimitives.CreateUrpSafeMaterial(role != null ? role.ThemeColor : Color.cyan);
                    pawnTransforms[op.PlayerId] = pawn.transform;
                }
            }
        }

        private void SyncPawnTransforms()
        {
            if (engine == null || engine.State == null) return;
            for (int i = 0; i < engine.State.Operatives.Count; i++)
            {
                var op = engine.State.Operatives[i];
                if (!pawnTransforms.TryGetValue(op.PlayerId, out var t) || t == null) continue;
                bool inThisEra = op.CurrentEra == sceneEra;
                t.gameObject.SetActive(inThisEra);
                if (inThisEra && SpatialMovementValidator.ValidateAndSnapOperative(eraDef, op, i, out Vector3 snapped))
                {
                    t.localPosition = snapped;
                }
            }
        }

        private Button HudButton(string name, string label, Transform parent, Vector2 pos, float w, float h, bool gold = false)
        {
            var btn = DuelystUiPrimitives.CreateButton(name, label, parent, pos, w, h,
                gold ? new Color(0.961f, 0.720f, 0.180f, 0.24f) : DuelystUiPrimitives.BtnDark,
                gold ? DuelystUiPrimitives.GoldAccent : DuelystUiPrimitives.BronzeBorder,
                DuelystUiPrimitives.TextPrimary, 11);
            return btn;
        }

        private static void SetButtonLabel(Button btn, string label)
        {
            if (btn == null) return;
            var t = btn.GetComponentInChildren<Text>(true);
            if (t != null) t.text = label;
        }

        private void BuildHudCanvas()
        {
            Canvas canvas = DuelystUiPrimitives.CreateRootCanvas("GameplayHudCanvas");
            var safe = DuelystUiPrimitives.CreateSafeAreaRoot(canvas.transform);

            // Top Bar
            var topBar = DuelystUiPrimitives.CreateRect("TopBar", safe, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1840, 68), new Vector2(0, -42));
            DuelystUiPrimitives.AddFrame(topBar, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);

            string title = eraDef != null ? $"{eraDef.DisplayName.ToUpperInvariant()} ({eraDef.YearSpan})" : sceneEra.ToString().ToUpperInvariant();
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("EraName", topBar.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(540, 44), new Vector2(290, 0)),
                $"<b>{title}</b>", 18, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleLeft);

            stateBadgeText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("StateBadge", topBar.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(560, 40), new Vector2(-80, 0)),
                "", 13, DuelystUiPrimitives.CyanAccent, TextAnchor.MiddleCenter);
            timerText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Timer", topBar.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(150, 40), new Vector2(330, 0)),
                "40:00", 18, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter);
            diceText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Dice", topBar.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(150, 40), new Vector2(490, 0)),
                "DICE: -", 15, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleCenter);

            DuelystUiPrimitives.CreateButton("BtnMenu", "MENU", topBar.transform, new Vector2(840, 0), 120, 40,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.BronzeBorder, DuelystUiPrimitives.TextPrimary, 12)
                .onClick.AddListener(() => container.SceneLoader.LoadScene(SceneId.MainMenu));

            // Left FIFO strip
            var leftStrip = DuelystUiPrimitives.CreateRect("FifoStrip", safe, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(380, 320), new Vector2(204, 40));
            DuelystUiPrimitives.AddFrame(leftStrip, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);
            fifoQueueText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Txt", leftStrip.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(350, 290), Vector2.zero),
                "FIFO Queue & Timeline", 12, DuelystUiPrimitives.TextPrimary, TextAnchor.UpperLeft);

            // Right panel: hand + log
            var rightPanel = DuelystUiPrimitives.CreateRect("RightPanel", safe, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(380, 320), new Vector2(-204, 40));
            DuelystUiPrimitives.AddFrame(rightPanel, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);
            handText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("HandTxt", rightPanel.transform, new Vector2(0f, 0.62f), new Vector2(1f, 1f), new Vector2(350, 110), Vector2.zero),
                "Active hand", 12, DuelystUiPrimitives.TextPrimary, TextAnchor.UpperLeft);
            logText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("LogTxt", rightPanel.transform, new Vector2(0f, 0f), new Vector2(1f, 0.62f), new Vector2(350, 185), Vector2.zero),
                "", 11, DuelystUiPrimitives.TextSecondary, TextAnchor.UpperLeft);

            // Bottom action bar (two rows)
            var bottomBar = DuelystUiPrimitives.CreateRect("BottomBar", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1840, 150), new Vector2(0, 75));
            DuelystUiPrimitives.AddFrame(bottomBar, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);

            HudButton("BtnRotL", "ROT -90°", bottomBar.transform, new Vector2(-810, 28), 130, 48)
                .onClick.AddListener(() => { audioService?.PlayButtonClick(); cameraRig?.RotateLeft(); });
            HudButton("BtnRotR", "ROT +90°", bottomBar.transform, new Vector2(-670, 28), 130, 48)
                .onClick.AddListener(() => { audioService?.PlayButtonClick(); cameraRig?.RotateRight(); });

            btnRoll = HudButton("BtnRoll", "ROLL D6", bottomBar.transform, new Vector2(-490, 28), 140, 48, gold: true);
            btnRoll.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.RollDice() > 0) AfterAction(); else RefreshHud(); });
            btnStep = HudButton("BtnStep", "STEP", bottomBar.transform, new Vector2(-340, 28), 130, 48);
            btnStep.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.MoveOneStep()) AfterAction(); else RefreshHud(); });
            btnRest = HudButton("BtnRest", "REST (+3E)", bottomBar.transform, new Vector2(-190, 28), 140, 48);
            btnRest.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.RestCurrentOperative()) AfterAction(); else RefreshHud(); });
            btnEnd = HudButton("BtnEndTurn", "END TURN", bottomBar.transform, new Vector2(-35, 28), 140, 48);
            btnEnd.onClick.AddListener(() => { audioService?.PlayButtonClick(); engine.EndTurn(); AfterAction(); });

            warpButtons.Clear();
            AddEraWarpButton("SP", EraId.Spanish, bottomBar.transform, 160);
            AddEraWarpButton("AM", EraId.American, bottomBar.transform, 270);
            AddEraWarpButton("JP", EraId.Japanese, bottomBar.transform, 380);
            AddEraWarpButton("MY", EraId.Myth, bottomBar.transform, 490);

            DuelystUiPrimitives.CreateButton("BtnSummary", "FINISH", bottomBar.transform, new Vector2(740, 28), 160, 48,
                new Color(0.14f, 0.44f, 0.25f, 0.9f), new Color(0.18f, 0.80f, 0.44f), Color.white, 12)
                .onClick.AddListener(() =>
                {
                    container.Session.LastMatchResult = engine.BuildResultSnapshot();
                    container.SceneLoader.LoadScene(SceneId.MatchSummary);
                });

            btnAbility = HudButton("BtnAbility", "ABILITY", bottomBar.transform, new Vector2(-700, -42), 170, 42, gold: true);
            btnAbility.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.UseRoleAbility()) AfterAction(); else RefreshHud(); });
            btnReturn = HudButton("BtnReturn", "RETURN RELIC", bottomBar.transform, new Vector2(-510, -42), 180, 42);
            btnReturn.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                var op = engine.ActiveOperative;
                bool ok = op != null && op.CarriedArtifactsFifo.Count > 0 ? engine.ReturnCarriedArtifact() : engine.RetrieveDisplacedArtifact();
                if (ok) AfterAction(); else RefreshHud();
            });
            btnTrade = HudButton("BtnTrade", "TRADE 2E", bottomBar.transform, new Vector2(-310, -42), 160, 42);
            btnTrade.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                var target = SameTileTeammate();
                if (target != null && engine.TradeEnergyWith(target.PlayerId, engine.ActiveOperative.Energy >= 2 ? 2 : 1)) AfterAction(); else RefreshHud();
            });
            btnCoopStabilize = HudButton("BtnCoopStab", "COOP STABILIZE", bottomBar.transform, new Vector2(-120, -42), 180, 42);
            btnCoopStabilize.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.CoopStabilize()) AfterAction(); else RefreshHud(); });
            btnCoopTransfer = HudButton("BtnCoopGift", "COOP GIFT 2E", bottomBar.transform, new Vector2(80, -42), 180, 42);
            btnCoopTransfer.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                var target = LowestEnergyUncompleted();
                if (target != null && engine.CoopTransfer(target.PlayerId)) AfterAction(); else RefreshHud();
            });
            btnSkip = HudButton("BtnSkip", "SKIP TURN", bottomBar.transform, new Vector2(270, -42), 160, 42);
            btnSkip.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.SkipCurrentTurn()) AfterAction(); else RefreshHud(); });

            logBannerText = DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("LogBanner", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1100, 28), new Vector2(0, 175)),
                "Ready — Roll D6 or Rotate 90° to explore.", 13, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleCenter);

            BuildPanels(safe);
        }

        private void BuildPanels(Transform safe)
        {
            // Initiative panel
            initiativePanel = DuelystUiPrimitives.CreateRect("InitiativePanel", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(560, 190), new Vector2(0, 60));
            DuelystUiPrimitives.AddFrame(initiativePanel, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);
            initiativeLabelText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Txt", initiativePanel.transform, new Vector2(0f, 0.45f), new Vector2(1f, 1f), new Vector2(520, 90), Vector2.zero),
                "INITIATIVE ROLL-OFF\nHighest d6 takes the first turn.", 16, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter);
            HudButton("BtnInitiative", "ROLL INITIATIVE", initiativePanel.transform, new Vector2(0, -45), 260, 48, gold: true)
                .onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.RollInitiative()) AfterAction(); else RefreshHud(); });
            initiativePanel.SetActive(false);

            // Modal panel
            modalPanel = DuelystUiPrimitives.CreateRect("ModalPanel", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(640, 300), new Vector2(0, 110));
            DuelystUiPrimitives.AddFrame(modalPanel, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);
            modalTitleText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Title", modalPanel.transform, new Vector2(0f, 0.78f), new Vector2(1f, 1f), new Vector2(600, 55), Vector2.zero),
                "", 20, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter);
            modalBodyText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Body", modalPanel.transform, new Vector2(0f, 0.3f), new Vector2(1f, 0.78f), new Vector2(600, 140), Vector2.zero),
                "", 14, DuelystUiPrimitives.TextPrimary, TextAnchor.UpperCenter);
            modalRollButton = HudButton("BtnModalRoll", "ROLL D6", modalPanel.transform, new Vector2(-140, -95), 220, 48, gold: true);
            modalRollButton.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                var m = engine.State.PendingModal;
                bool ok = m != null && m.Type == "danger" ? engine.RollDangerDie() : engine.RollEventDie();
                if (ok) AfterAction(); else RefreshHud();
            });
            modalDismissButton = HudButton("BtnModalDismiss", "CONTINUE", modalPanel.transform, new Vector2(140, -95), 220, 48);
            modalDismissButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.DismissModal()) AfterAction(); else RefreshHud(); });
            modalPanel.SetActive(false);

            // Choice panel
            choicePanel = DuelystUiPrimitives.CreateRect("ChoicePanel", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(680, 430), new Vector2(0, 40));
            DuelystUiPrimitives.AddFrame(choicePanel, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.CyanAccent);
            choiceTitleText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Title", choicePanel.transform, new Vector2(0f, 0.85f), new Vector2(1f, 1f), new Vector2(640, 55), Vector2.zero),
                "", 18, DuelystUiPrimitives.CyanAccent, TextAnchor.MiddleCenter);
            choiceBodyText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Body", choicePanel.transform, new Vector2(0f, 0.72f), new Vector2(1f, 0.85f), new Vector2(640, 55), Vector2.zero),
                "", 13, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleCenter);
            choiceButtons.Clear();
            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                var b = HudButton($"ChoiceOpt{i}", $"Option {i + 1}", choicePanel.transform, new Vector2(0, 120 - i * 46), 600, 40);
                b.onClick.AddListener(() =>
                {
                    audioService?.PlayButtonClick();
                    var c = engine.State.PendingChoice;
                    if (c != null && idx < c.OptionActions.Count && engine.ResolveChoice(c.OptionActions[idx])) AfterAction(); else RefreshHud();
                });
                choiceButtons.Add(b);
            }
            choicePanel.SetActive(false);

            // Pre-move decision panel
            premovePanel = DuelystUiPrimitives.CreateRect("PreMovePanel", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(820, 64), new Vector2(0, 215));
            DuelystUiPrimitives.AddFrame(premovePanel, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);
            premoveLabelText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Lbl", premovePanel.transform, new Vector2(0f, 0f), new Vector2(0.32f, 1f), new Vector2(250, 64), Vector2.zero),
                "Pre-move decision:", 13, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleLeft);
            premoveReverseButton = HudButton("BtnReverse", "REVERSE TIME (3E)", premovePanel.transform, new Vector2(-135, 0), 190, 44);
            premoveReverseButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.ActivateReverseTime()) AfterAction(); else RefreshHud(); });
            premoveForeDownButton = HudButton("BtnForeDown", "FORESIGHT -1", premovePanel.transform, new Vector2(75, 0), 150, 44);
            premoveForeDownButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.AdjustChronomancerForesight(-1)) AfterAction(); else RefreshHud(); });
            premoveForeUpButton = HudButton("BtnForeUp", "FORESIGHT +1", premovePanel.transform, new Vector2(235, 0), 150, 44);
            premoveForeUpButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.AdjustChronomancerForesight(1)) AfterAction(); else RefreshHud(); });
            HudButton("BtnBeginMove", "BEGIN MOVEMENT", premovePanel.transform, new Vector2(375, 0), 170, 44, gold: true)
                .onClick.AddListener(() => { audioService?.PlayButtonClick(); engine.ConfirmPreMove(); RefreshHud(); });
            premovePanel.SetActive(false);

            // Momentum pause panel
            momentumPanel = DuelystUiPrimitives.CreateRect("MomentumPanel", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(640, 64), new Vector2(0, 290));
            DuelystUiPrimitives.AddFrame(momentumPanel, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.CyanAccent);
            momentumLabelText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Lbl", momentumPanel.transform, new Vector2(0f, 0f), new Vector2(0.45f, 1f), new Vector2(280, 64), Vector2.zero),
                "Momentum pause:", 13, DuelystUiPrimitives.CyanAccent, TextAnchor.MiddleLeft);
            HudButton("BtnMomentumInteract", "INTERACT TILE", momentumPanel.transform, new Vector2(60, 0), 190, 44, gold: true)
                .onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.InteractMomentumTile()) AfterAction(); else RefreshHud(); });
            HudButton("BtnMomentumContinue", "KEEP MOVING", momentumPanel.transform, new Vector2(235, 0), 170, 44)
                .onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.MoveOneStep()) AfterAction(); else RefreshHud(); });
            momentumPanel.SetActive(false);
        }

        private void AddEraWarpButton(string shortLabel, EraId targetEra, Transform parent, float x)
        {
            var btn = HudButton($"Warp_{targetEra}", $"GATE:{shortLabel}", parent, new Vector2(x, 28), 100, 48);
            warpButtons.Add(btn);
            btn.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                if (!engine.TryWarpThroughTimeGate(targetEra)) { RefreshHud(); return; }
                SafePublish();
                container.Session.FocusedSceneEra = targetEra;
                LoadEraScene(targetEra);
            });
        }

        private OperativeMatchState SameTileTeammate()
        {
            var op = engine.ActiveOperative;
            if (op == null) return null;
            foreach (var p in engine.State.Operatives)
                if (p.PlayerId != op.PlayerId && p.CurrentEra == op.CurrentEra && p.TileIndex == op.TileIndex) return p;
            return null;
        }

        private OperativeMatchState LowestEnergyUncompleted()
        {
            OperativeMatchState best = null;
            foreach (var p in engine.State.Operatives)
            {
                if (p.Completed) continue;
                if (best == null || p.Energy < best.Energy) best = p;
            }
            return best;
        }

        private void RefreshStateBadge()
        {
            if (stateBadgeText == null || container == null) return;
            CardinalView v = cameraRig != null ? cameraRig.ActiveView : CardinalView.North;
            string netTag = (netRouter != null && netRouter.Active != null && netRouter.Active.IsOnline)
                ? $"ONLINE [{netRouter.Active.RoomCode}]"
                : "LOCAL";
            stateBadgeText.text = $"STATE: <b>{container.StateMachine.CurrentState} ({container.StateMachine.SubPhase})</b>  |  VIEW: <b>{v} ({(int)v}°)</b>  |  <b>{netTag}</b>";
        }

        private void RefreshHud()
        {
            RefreshStateBadge();
            RefreshPanels();
            RefreshButtonStates();
            if (engine == null || engine.State == null) return;

            float remaining = Mathf.Max(0f, engine.State.MatchTimeRemainingSeconds);
            int mins = Mathf.FloorToInt(remaining / 60f);
            int secs = Mathf.FloorToInt(remaining % 60f);
            if (timerText != null) timerText.text = $"{mins:00}:{secs:00}";
            if (diceText != null) diceText.text = engine.LastDiceRoll > 0 ? $"DICE: {engine.LastDiceRoll}" : "DICE: -";

            var sb = new StringBuilder();
            sb.AppendLine($"<b>TIMELINE METER:</b> {engine.State.TimelineMeter} / {engine.Paradox.MaxTimelineBreach}");
            sb.AppendLine($"<b>TURN:</b> {engine.State.TurnNumber}  |  <b>MOVES:</b> {engine.MovesRemaining}  |  <b>INITIATIVE:</b> {(engine.State.InitiativeDone ? "done" : "pending")}");
            var active = engine.ActiveOperative;
            if (active != null)
            {
                var front = engine.Artifacts.PeekNextReturnArtifact(active);
                sb.AppendLine($"<b>FIFO NEXT RETURN:</b> {(front != null ? $"{front.Nickname} -> {front.OriginEra}" : "None carried")}");
                var activeEraDef = container.Registry != null ? container.Registry.GetEra(active.CurrentEra) : null;
                var activeTile = activeEraDef?.GetNode(active.TileIndex);
                sb.AppendLine($"<b>ON TILE:</b> {active.CurrentEra} #{active.TileIndex + 1} {(activeTile != null ? activeTile.TileKind.ToString() : "?")}");
            }
            sb.AppendLine("\n<b>OPERATIVES:</b>");
            for (int i = 0; i < engine.State.Operatives.Count; i++)
            {
                var op = engine.State.Operatives[i];
                string activeTag = i == engine.State.CurrentPlayerIndex ? " ◀" : "";
                string botTag = op.IsAi ? " [BOT]" : "";
                sb.AppendLine($"• <b>{op.PlayerName}</b>{botTag}{activeTag} [{op.CurrentEra} #{op.TileIndex + 1}] E:{op.Energy} P:{op.Paradox} Tri:{op.Triangulation.CompletedSteps}/3{(op.Completed ? " DONE" : "")}");
            }
            if (fifoQueueText != null) fifoQueueText.text = sb.ToString();

            if (handText != null && active != null)
            {
                var hb = new StringBuilder();
                hb.AppendLine($"<b>{active.PlayerName}</b> ({active.RoleId})");
                hb.AppendLine($"Mission: <b>{active.MissionArtifactNickname}</b> -> {active.MissionOriginEra} (displaced {active.MissionDisplacedEra}) Phase {active.MissionPhase}");
                hb.AppendLine($"Triangulation: {active.Triangulation.CompletedSteps}/3  Clues {active.HeldClueCardIds.Count}/3");
                foreach (string cid in active.HeldClueCardIds)
                {
                    var clue = engine.Decks.FindClueById(cid);
                    hb.AppendLine($"• {(clue != null ? (clue.IsDecoy ? "Decoy" : clue.ArtifactName) : cid)}");
                }
                foreach (var carried in active.CarriedArtifactsFifo) hb.AppendLine($"• Carrying: {carried.Nickname} -> {carried.OriginEra}");
                handText.text = hb.ToString();
            }
            if (logText != null)
            {
                var lb = new StringBuilder();
                int start = Mathf.Max(0, logLines.Count - 16);
                for (int i = start; i < logLines.Count; i++) lb.AppendLine(logLines[i]);
                logText.text = lb.ToString();
            }
        }

        private void RefreshPanels()
        {
            if (engine == null || engine.State == null) return;
            var state = engine.State;
            var active = engine.ActiveOperative;
            bool humanTurn = active != null && !active.IsAi;

            if (initiativePanel != null) initiativePanel.SetActive(!state.InitiativeDone && AnyHumanOperative());

            var modal = state.PendingModal;
            if (modalPanel != null)
            {
                modalPanel.SetActive(modal != null);
                if (modal != null)
                {
                    if (modalTitleText != null) modalTitleText.text = modal.Title;
                    if (modalBodyText != null)
                        modalBodyText.text = modal.Body + (modal.NeedsRoll && modal.Rolled ? $"  (Rolled {modal.DiceRoll})" : "");
                    if (modalRollButton != null)
                    {
                        modalRollButton.gameObject.SetActive(modal.NeedsRoll && !modal.Rolled);
                        SetButtonLabel(modalRollButton, modal.Type == "danger" ? "ROLL SURVIVAL D6" : "ROLL EVENT D6");
                    }
                    if (modalDismissButton != null) modalDismissButton.gameObject.SetActive(!modal.NeedsRoll || modal.Rolled);
                }
            }

            var choice = state.PendingChoice;
            if (choicePanel != null)
            {
                bool show = choice != null && modal == null && humanTurn;
                choicePanel.SetActive(show);
                if (show)
                {
                    if (choiceTitleText != null) choiceTitleText.text = choice.Title;
                    if (choiceBodyText != null) choiceBodyText.text = choice.Body;
                    for (int i = 0; i < choiceButtons.Count; i++)
                    {
                        bool has = i < choice.OptionActions.Count;
                        choiceButtons[i].gameObject.SetActive(has);
                        if (has)
                        {
                            string label = i < choice.OptionLabels.Count ? choice.OptionLabels[i] : choice.OptionActions[i];
                            SetButtonLabel(choiceButtons[i], label);
                        }
                    }
                }
            }

            bool showPreMove = humanTurn && !engine.HasPending && state.InitiativeDone
                && engine.StateMachine.SubPhase == ExploringSubPhase.MoveSteps
                && engine.StepsTakenThisTurn == 0 && !state.PreMoveResolved && engine.MovesRemaining > 0;
            if (premovePanel != null)
            {
                premovePanel.SetActive(showPreMove);
                if (showPreMove && active != null)
                {
                    if (premoveReverseButton != null)
                        premoveReverseButton.interactable = active.Energy >= 3 && active.ReverseTimeCooldown <= 0 && !engine.ReverseDirectionActive;
                    bool isChrono = active.RoleId == OperativeRoleId.Chronomancer && active.TemporalForesightCooldown <= 0 && !active.UsedForesightThisTurn;
                    if (premoveForeDownButton != null) { premoveForeDownButton.gameObject.SetActive(isChrono); premoveForeDownButton.interactable = isChrono; }
                    if (premoveForeUpButton != null) { premoveForeUpButton.gameObject.SetActive(isChrono); premoveForeUpButton.interactable = isChrono; }
                }
            }

            if (momentumPanel != null) momentumPanel.SetActive(humanTurn && engine.MomentumPauseAvailable && !engine.HasPending);
        }

        private void RefreshButtonStates()
        {
            if (engine == null || engine.State == null) return;
            var state = engine.State;
            var active = engine.ActiveOperative;
            var sub = engine.StateMachine.SubPhase;
            bool humanTurn = active != null && !active.IsAi && state.InitiativeDone;
            bool pending = engine.HasPending;
            bool postMove = sub == ExploringSubPhase.PostMoveAction;

            if (btnRoll != null) btnRoll.interactable = humanTurn && !pending && sub == ExploringSubPhase.RollDice && !active.SkipNextTurn;
            if (btnStep != null) btnStep.interactable = humanTurn && !pending && sub == ExploringSubPhase.MoveSteps && engine.MovesRemaining > 0 && state.PreMoveResolved && !engine.MomentumPauseAvailable;
            if (btnRest != null) btnRest.interactable = humanTurn && !pending && (sub == ExploringSubPhase.RollDice || postMove) && !active.SkipNextTurn;
            if (btnEnd != null) btnEnd.interactable = humanTurn && !pending && postMove;
            if (btnSkip != null)
            {
                btnSkip.gameObject.SetActive(humanTurn && active.SkipNextTurn && sub == ExploringSubPhase.RollDice && !pending);
                btnSkip.interactable = true;
            }
            if (btnAbility != null)
            {
                bool canAbility = false;
                if (humanTurn && !pending && !active.UsedAbilityThisTurn && active.ActiveCooldown <= 0)
                {
                    canAbility = active.RoleId == OperativeRoleId.Explorer
                        ? (sub == ExploringSubPhase.RollDice || (sub == ExploringSubPhase.MoveSteps && engine.StepsTakenThisTurn == 0))
                        : postMove;
                }
                btnAbility.interactable = canAbility;
            }
            if (btnReturn != null)
            {
                bool canReturn = false;
                string label = "RETURN RELIC";
                if (humanTurn && !pending && postMove)
                {
                    var eraDefNow = container.Registry != null ? container.Registry.GetEra(active.CurrentEra) : null;
                    var tile = eraDefNow?.GetNode(active.TileIndex);
                    if (tile != null && tile.TileKind == TileKind.Artifact)
                    {
                        if (active.CarriedArtifactsFifo.Count > 0 && active.CurrentEra == active.CarriedArtifactsFifo[0].OriginEra) { canReturn = true; label = "RETURN RELIC"; }
                        else if (active.CarriedArtifactsFifo.Count == 0 && active.Triangulation.IsComplete && active.CurrentEra == active.MissionDisplacedEra) { canReturn = true; label = "RETRIEVE RELIC"; }
                    }
                }
                btnReturn.interactable = canReturn;
                SetButtonLabel(btnReturn, label);
            }
            if (btnTrade != null) btnTrade.interactable = humanTurn && !pending && postMove && SameTileTeammate() != null && active.Energy >= 1;
            if (btnCoopStabilize != null) btnCoopStabilize.interactable = humanTurn && !pending && postMove && active.Completed && active.Energy >= 2;
            if (btnCoopTransfer != null) btnCoopTransfer.interactable = humanTurn && !pending && postMove && active.Completed && active.Energy >= 2 && LowestEnergyUncompleted() != null;

            if (warpButtons.Count == 4)
            {
                bool onGate = false;
                if (active != null)
                {
                    var eraDefNow = container.Registry != null ? container.Registry.GetEra(active.CurrentEra) : null;
                    var tile = eraDefNow?.GetNode(active.TileIndex);
                    onGate = tile != null && tile.TileKind == TileKind.TimeGate;
                }
                for (int e = 0; e < 4; e++)
                    warpButtons[e].interactable = humanTurn && !pending && postMove && onGate && (EraId)e != active.CurrentEra;
            }
        }

        private static Color GetTileColor(TileKind kind)
        {
            switch (kind)
            {
                case TileKind.Start: return new Color(0.20f, 0.72f, 0.90f);
                case TileKind.Clue: return new Color(0.25f, 0.55f, 0.92f);
                case TileKind.Event: return new Color(0.95f, 0.75f, 0.22f);
                case TileKind.Danger: return new Color(0.86f, 0.25f, 0.22f);
                case TileKind.Artifact: return new Color(0.22f, 0.80f, 0.45f);
                case TileKind.TimeGate: return new Color(0.65f, 0.35f, 0.92f);
                case TileKind.Paradox: return new Color(0.95f, 0.48f, 0.15f);
                default: return new Color(0.32f, 0.29f, 0.26f);
            }
        }
    }
}
