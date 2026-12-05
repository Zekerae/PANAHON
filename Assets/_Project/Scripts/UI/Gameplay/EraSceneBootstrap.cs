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
    /// Hosts each Era gameplay scene (Spanish, American, Japanese, Myth):
    /// wires PerspectiveCameraRig, SpatialMovementValidator, MatchEngine, OperativeAiController,
    /// and the SafeArea HUD. Works both end-to-end from Boot and standalone in isolation.
    /// </summary>
    public class EraSceneBootstrap : MonoBehaviour
    {
        [SerializeField] private EraId sceneEra = EraId.Spanish;

        private ServiceContainer container;
        private AudioService audioService;
        private EraDefinitionSO eraDef;
        private MatchEngine engine;
        private OperativeAiController aiController;
        private PerspectiveCameraRig cameraRig;
        private MatchStateSynchronizer synchronizer;
        private MultiplayerServiceRouter netRouter;

        private readonly Dictionary<int, Transform> pawnTransforms = new Dictionary<int, Transform>();
        private Text stateBadgeText;
        private Text fifoQueueText;
        private Text logBannerText;
        private float aiStepCooldown;

        private void Start()
        {
            container = AppCompositionBootstrap.EnsureInitialized();
            container.TryGetService(out audioService);
            container.TryGetService(out netRouter);

            MatchStateSnapshot match = container.Session.EnsureStandaloneMockMatch(sceneEra);
            eraDef = container.Registry != null ? container.Registry.GetEra(sceneEra) : null;
            engine = new MatchEngine(container.Registry, container.StateMachine, match);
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

            if (engine.State.GameOver && !container.SceneLoader.IsLoading)
            {
                container.Session.LastMatchResult = engine.BuildResultSnapshot();
                container.SceneLoader.LoadScene(SceneId.MatchSummary);
                return;
            }

            // Drive AI operatives cleanly during Exploring
            if (container.StateMachine.CurrentState == GameState.Exploring
                && engine.ActiveOperative != null
                && engine.ActiveOperative.IsAi)
            {
                aiStepCooldown -= Time.deltaTime;
                if (aiStepCooldown <= 0f)
                {
                    aiStepCooldown = 0.65f;
                    EraId beforeEra = engine.ActiveOperative.CurrentEra;
                    aiController.ExecuteSingleStep(engine);
                    SyncPawnTransforms();
                    RefreshHud();

                    if (engine.ActiveOperative != null && engine.ActiveOperative.CurrentEra != beforeEra && engine.ActiveOperative.CurrentEra != sceneEra)
                    {
                        container.Session.FocusedSceneEra = engine.ActiveOperative.CurrentEra;
                    }
                }
            }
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

            stateBadgeText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("StateBadge", topBar.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(560, 40), new Vector2(-20, 0)),
                "", 13, DuelystUiPrimitives.CyanAccent, TextAnchor.MiddleCenter);

            DuelystUiPrimitives.CreateButton("BtnMenu", "MENU", topBar.transform, new Vector2(840, 0), 120, 40,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.BronzeBorder, DuelystUiPrimitives.TextPrimary, 12)
                .onClick.AddListener(() => container.SceneLoader.LoadScene(SceneId.MainMenu));

            // Left FIFO & Timeline Status Strip
            var leftStrip = DuelystUiPrimitives.CreateRect("FifoStrip", safe, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(380, 320), new Vector2(204, 40));
            DuelystUiPrimitives.AddFrame(leftStrip, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);
            fifoQueueText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Txt", leftStrip.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(350, 290), Vector2.zero),
                "FIFO Queue & Timeline", 12, DuelystUiPrimitives.TextPrimary, TextAnchor.UpperLeft);

            // Bottom Control Bar
            var bottomBar = DuelystUiPrimitives.CreateRect("BottomBar", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1840, 86), new Vector2(0, 50));
            DuelystUiPrimitives.AddFrame(bottomBar, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);

            DuelystUiPrimitives.CreateButton("BtnRotL", "ROT -90°", bottomBar.transform, new Vector2(-810, 0), 130, 48,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.GoldAccent, 12)
                .onClick.AddListener(() => { audioService?.PlayButtonClick(); cameraRig?.RotateLeft(); });

            DuelystUiPrimitives.CreateButton("BtnRotR", "ROT +90°", bottomBar.transform, new Vector2(-670, 0), 130, 48,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.GoldAccent, 12)
                .onClick.AddListener(() => { audioService?.PlayButtonClick(); cameraRig?.RotateRight(); });

            DuelystUiPrimitives.CreateButton("BtnRoll", "ROLL D6", bottomBar.transform, new Vector2(-490, 0), 140, 48,
                new Color(0.961f, 0.720f, 0.180f, 0.24f), DuelystUiPrimitives.GoldAccent, DuelystUiPrimitives.GoldAccent, 12)
                .onClick.AddListener(() =>
                {
                    audioService?.PlayButtonClick();
                    if (engine.RollDice() > 0) synchronizer?.PublishAuthoritativeState();
                    RefreshHud();
                });

            DuelystUiPrimitives.CreateButton("BtnStep", "STEP", bottomBar.transform, new Vector2(-340, 0), 130, 48,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.CyanAccent, DuelystUiPrimitives.TextPrimary, 12)
                .onClick.AddListener(() =>
                {
                    audioService?.PlayButtonClick();
                    if (engine.MoveOneStep()) synchronizer?.PublishAuthoritativeState();
                    SyncPawnTransforms();
                    RefreshHud();
                });

            DuelystUiPrimitives.CreateButton("BtnRest", "REST (+3E)", bottomBar.transform, new Vector2(-190, 0), 140, 48,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.BronzeBorder, DuelystUiPrimitives.TextPrimary, 11)
                .onClick.AddListener(() =>
                {
                    audioService?.PlayButtonClick();
                    if (engine.RestCurrentOperative()) synchronizer?.PublishAuthoritativeState();
                    SyncPawnTransforms();
                    RefreshHud();
                });

            DuelystUiPrimitives.CreateButton("BtnEndTurn", "END TURN", bottomBar.transform, new Vector2(-35, 0), 140, 48,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.TextPrimary, 11)
                .onClick.AddListener(() =>
                {
                    audioService?.PlayButtonClick();
                    engine.EndTurn();
                    synchronizer?.PublishAuthoritativeState();
                    SyncPawnTransforms();
                    RefreshHud();
                });

            AddEraWarpButton("SP", EraId.Spanish, bottomBar.transform, 160);
            AddEraWarpButton("AM", EraId.American, bottomBar.transform, 270);
            AddEraWarpButton("JP", EraId.Japanese, bottomBar.transform, 380);
            AddEraWarpButton("MY", EraId.Myth, bottomBar.transform, 490);

            DuelystUiPrimitives.CreateButton("BtnSummary", "FINISH", bottomBar.transform, new Vector2(740, 0), 160, 48,
                new Color(0.14f, 0.44f, 0.25f, 0.9f), new Color(0.18f, 0.80f, 0.44f), Color.white, 12)
                .onClick.AddListener(() =>
                {
                    container.Session.LastMatchResult = engine.BuildResultSnapshot();
                    container.SceneLoader.LoadScene(SceneId.MatchSummary);
                });

            logBannerText = DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("LogBanner", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1100, 28), new Vector2(0, 104)),
                "Ready — Roll D6 or Rotate 90° to explore.", 13, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleCenter);
        }

        private void AddEraWarpButton(string shortLabel, EraId targetEra, Transform parent, float x)
        {
            bool isHere = targetEra == sceneEra;
            var btn = DuelystUiPrimitives.CreateButton($"Warp_{targetEra}", $"GATE:{shortLabel}", parent, new Vector2(x, 0), 100, 48,
                isHere ? new Color(0.2f, 0.45f, 0.65f, 0.8f) : DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.CyanAccent, DuelystUiPrimitives.TextPrimary, 11);
            btn.interactable = !isHere;
            btn.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                if (!engine.TryWarpThroughTimeGate(targetEra)) return;
                synchronizer?.PublishAuthoritativeState();
                container.Session.FocusedSceneEra = targetEra;

                EraDefinitionSO targetEraDef = container.Registry != null ? container.Registry.GetEra(targetEra) : null;
                if (container.TryGetService<TimeWarpTransitionOverlay>(out var warpFx) && warpFx != null)
                {
                    warpFx.PlayTimeGateWarp(
                        eraDef,
                        targetEraDef,
                        container.SceneLoader,
                        audioService,
                        () => container.SceneLoader.LoadScene(targetEra.ToSceneId(), container.StateMachine));
                }
                else
                {
                    container.SceneLoader.LoadScene(targetEra.ToSceneId(), container.StateMachine);
                }
            });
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
            if (fifoQueueText == null || engine == null || engine.State == null) return;

            var sb = new StringBuilder();
            sb.AppendLine($"<b>TIMELINE METER:</b> {engine.State.TimelineMeter} / {engine.Paradox.MaxTimelineBreach}");
            sb.AppendLine($"<b>TURN:</b> {engine.State.TurnNumber}  |  <b>MOVES:</b> {engine.MovesRemaining}");
            if (engine.ActiveOperative != null)
            {
                var front = engine.Artifacts.PeekNextReturnArtifact(engine.ActiveOperative);
                sb.AppendLine($"<b>FIFO NEXT RETURN:</b> {(front != null ? $"{front.Nickname} -> {front.OriginEra}" : "None carried")}");
            }
            sb.AppendLine("\n<b>OPERATIVES:</b>");
            for (int i = 0; i < engine.State.Operatives.Count; i++)
            {
                var op = engine.State.Operatives[i];
                string activeTag = i == engine.State.CurrentPlayerIndex ? " ◀" : "";
                sb.AppendLine($"• <b>{op.PlayerName}</b>{activeTag} [{op.CurrentEra} #{op.TileIndex + 1}] E:{op.Energy} P:{op.Paradox} Tri:{op.Triangulation.CompletedSteps}/3");
            }
            fifoQueueText.text = sb.ToString();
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
