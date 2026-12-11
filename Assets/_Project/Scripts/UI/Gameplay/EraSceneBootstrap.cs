using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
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
        private CrossPlatformCameraInput cameraInput;
        private MatchStateSynchronizer synchronizer;
        private MultiplayerServiceRouter netRouter;

        private readonly Dictionary<int, Transform> pawnTransforms = new Dictionary<int, Transform>();
        private readonly List<Transform> tileBillboards = new List<Transform>();
        private readonly List<string> logLines = new List<string>();
        private Text stateBadgeText;
        private Text logBannerText;
        private Text timerText;
        private Text diceText;
        private Text handText;
        private Text logText;
        private Image audioButtonIcon;
        private float aiStepCooldown;
        private float humanStepCooldown;
        private bool modalButtonActionPending;
        private Key rollKey = Key.Space;
        private Key stepKey = Key.X;
        private Key restKey = Key.R;
        private Key endTurnKey = Key.Enter;
        private Key abilityKey = Key.Digit1;

        private Button btnRoll, btnStep, btnRest, btnEnd, btnAbility, btnReturn, btnTrade, btnCoopStabilize, btnCoopTransfer, btnSkip;
        private readonly List<Button> warpButtons = new List<Button>();
        private readonly List<OperativeCardWidgets> operativeCards = new List<OperativeCardWidgets>();

        private GameObject modalPanel, modalCardFrame, choicePanel, premovePanel, momentumPanel, initiativePanel, manualPanel, settingsPanel, turnPromptPanel, modalBackdrop;
        private Text modalTitleText, modalBodyText, choiceTitleText, choiceBodyText, premoveLabelText, momentumLabelText, initiativeLabelText, turnPromptBodyText;
        private Image modalCardImage;
        private Button modalRollButton, modalDismissButton, turnPromptRollButton, turnPromptRestButton, turnPromptSkipButton, turnPromptAbilityButton;

        // Web Dice.jsx parity: 3x3 pip layouts, cell indices 0 (top-left) to 8 (bottom-right).
        private static readonly int[][] DicePipConfigs =
        {
            null,
            new[] { 4 },
            new[] { 2, 6 },
            new[] { 2, 4, 6 },
            new[] { 0, 2, 6, 8 },
            new[] { 0, 2, 4, 6, 8 },
            new[] { 0, 2, 3, 5, 6, 8 }
        };
        private GameObject aiCardPanel, aiCardFrame;
        private Text aiCardTitleText, aiCardBodyText;
        private Image aiCardImage;
        private RectTransform diceFaceRect;
        private readonly Image[] dicePipImages = new Image[9];
        private readonly RectTransform[] dicePipRects = new RectTransform[9];
        private Text diceUnknownText;
        private Text diceResultText;
        private Vector2 diceFaceBasePos;
        private int lastObservedDiceRoll = -1;
        private int diceAnimToken;
        private Coroutine diceRollCoroutine;
        private readonly List<Button> choiceButtons = new List<Button>();
        private Button premoveReverseButton, premoveForeDownButton, premoveForeUpButton, premoveBeginButton;
        private GameObject postMovePanel;
        private Text postMoveBodyText;
        private Button postMoveAbilityButton, postMoveRestButton, postMoveReturnButton, postMoveTradeButton, postMoveCoopStabilizeButton, postMoveCoopTransferButton, postMoveEndButton;
        private readonly List<Button> postMoveWarpButtons = new List<Button>();

        private sealed class OperativeCardWidgets
        {
            public GameObject Root;
            public Image Accent;
            public Image Glow;
            public Image Portrait;
            public Image Background;
            public Text Title;
            public Text Details;
            public Text HealthLabel;
            public Text EnergyLabel;
            public Image[] HealthSegments;
            public Image[] EnergySegments;
        }

        private void Start()
        {
            container = AppCompositionBootstrap.EnsureInitialized();
            container.TryGetService(out audioService);
            container.TryGetService(out netRouter);
            ApplyGameplayKeySettings(container.Settings != null ? container.Settings.Current : null);
            if (container.Settings != null) container.Settings.OnSettingsChanged += ApplyGameplayKeySettings;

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
            if (container != null && container.Settings != null)
                container.Settings.OnSettingsChanged -= ApplyGameplayKeySettings;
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

            HandleGameplayKeyInput();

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

            PollDiceRollIndicator();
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
            SyncTileBillboards();
            SyncPawnTransforms();
            RefreshStateBadge();
        }

        private void FocusActiveOperative()
        {
            var active = engine != null ? engine.ActiveOperative : null;
            if (active != null && pawnTransforms.TryGetValue(active.PlayerId, out var pawn) && pawn != null)
            {
                cameraRig?.FocusOn(pawn.position);
                return;
            }

            cameraRig?.CenterMap();
        }

        private void BuildEra2_5DDiorama(MatchStateSnapshot match)
        {
            var rigObj = new GameObject("PerspectiveCameraRig");
            cameraRig = rigObj.AddComponent<PerspectiveCameraRig>();
            cameraRig.Initialize(container.StateMachine, Camera.main, match != null ? match.CameraView : CardinalView.North);
            cameraRig.OnRotationCompleted += HandleCameraAligned;
            cameraInput = rigObj.AddComponent<CrossPlatformCameraInput>();
            cameraInput.Bind(cameraRig, container.Settings);
            cameraInput.FocusRequested += FocusActiveOperative;

            if (Camera.main != null && eraDef != null)
            {
                Camera.main.backgroundColor = eraDef.BackdropTintColor;
            }

            var worldRoot = new GameObject($"EraWorld_{sceneEra}");
            Color baseColor = new Color(0.055f, 0.045f, 0.04f);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "DioramaPlatform";
            floor.transform.SetParent(worldRoot.transform, false);
            floor.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            floor.transform.localScale = new Vector3(22.5f, 0.5f, 16.5f);
            floor.GetComponent<Renderer>().sharedMaterial = DuelystUiPrimitives.CreateUrpSafeMaterial(baseColor);

            Sprite mapSprite = container.Registry != null
                ? (container.Registry.FullMapSprite != null ? container.Registry.FullMapSprite : container.Registry.FullMapWithTilesSprite)
                : null;
            var spriteMaterial = DuelystUiPrimitives.GetSpriteMaterial();
            if (mapSprite != null)
            {
                GameObject mapSurface = new GameObject("IllustratedChronoMap");
                mapSurface.transform.SetParent(worldRoot.transform, false);
                mapSurface.transform.localPosition = Vector3.zero;
                var filter = mapSurface.AddComponent<MeshFilter>();
                var renderer = mapSurface.AddComponent<MeshRenderer>();
                var mesh = new Mesh { name = "ChronoMapSurface" };
                mesh.vertices = new[]
                {
                    new Vector3(-11f, 0.012f, -8f), new Vector3(-11f, 0.012f, 8f),
                    new Vector3(11f, 0.012f, 8f), new Vector3(11f, 0.012f, -8f)
                };
                mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
                mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                mesh.RecalculateNormals();
                filter.sharedMesh = mesh;
                renderer.sharedMaterial = DuelystUiPrimitives.CreateTexturedUnlitMaterial(mapSprite.texture);
            }

            if (eraDef != null && eraDef.Nodes != null)
            {
                Material routeMaterial = DuelystUiPrimitives.CreateUrpSafeMaterial(new Color(0.98f, 0.77f, 0.34f, 0.9f));
                tileBillboards.Clear();
                for (int i = 0; i < eraDef.Nodes.Count; i++)
                {
                    var node = eraDef.Nodes[i];
                    Vector3 mapPosition = GetMapWorldPosition(node);
                    float height = SpatialMovementValidator.BaseTileTopHeight + node.ElevationLevel * SpatialMovementValidator.ElevationStepHeight;

                    if (node.OutgoingConnections != null)
                    {
                        foreach (int targetIndex in node.OutgoingConnections)
                        {
                            var target = eraDef.GetNode(targetIndex);
                            if (target == null) continue;
                            var route = new GameObject($"Route_{node.Index}_{targetIndex}");
                            route.transform.SetParent(worldRoot.transform, false);
                            var line = route.AddComponent<LineRenderer>();
                            line.useWorldSpace = false;
                            line.positionCount = 2;
                            line.startWidth = 0.055f;
                            line.endWidth = 0.055f;
                            line.sharedMaterial = routeMaterial;
                            line.startColor = new Color(0.98f, 0.77f, 0.34f, 0.9f);
                            line.endColor = line.startColor;
                            float targetHeight = SpatialMovementValidator.BaseTileTopHeight + target.ElevationLevel * SpatialMovementValidator.ElevationStepHeight;
                            line.SetPosition(0, mapPosition + Vector3.up * (height + 0.035f));
                            line.SetPosition(1, GetMapWorldPosition(target) + Vector3.up * (targetHeight + 0.035f));
                        }
                    }

                    GameObject tileObj = new GameObject($"Node_{node.Index}_{node.TileKind}");
                    tileObj.transform.SetParent(worldRoot.transform, false);
                    tileObj.transform.localPosition = mapPosition + Vector3.up * (height + 0.42f);
                    tileObj.transform.localScale = Vector3.one * 0.1f;
                    if (Camera.main != null) tileObj.transform.rotation = Quaternion.LookRotation(Camera.main.transform.forward, Vector3.up);
                    tileBillboards.Add(tileObj.transform);
                    var tileRenderer = tileObj.AddComponent<SpriteRenderer>();
                    tileRenderer.sprite = container.Registry != null ? container.Registry.GetTileSprite(node.TileKind) : null;
                    tileRenderer.sortingOrder = 2;
                    if (spriteMaterial != null) tileRenderer.sharedMaterial = spriteMaterial;
                    if (tileRenderer.sprite == null)
                    {
                        tileRenderer.color = GetTileColor(node.TileKind);
                    }
                }
            }

            pawnTransforms.Clear();
            if (match != null)
            {
                for (int i = 0; i < match.Operatives.Count; i++)
                {
                    var op = match.Operatives[i];
                    GameObject pawn = new GameObject($"Operative_{op.PlayerName}");
                    pawn.transform.SetParent(worldRoot.transform, false);
                    var role = container.Registry != null ? container.Registry.GetRole(op.RoleId) : null;
                    var portrait = pawn.AddComponent<SpriteRenderer>();
                    portrait.sprite = role != null ? role.PortraitSprite : null;
                    portrait.color = role != null ? Color.white : Color.cyan;
                    portrait.sortingOrder = 4;
                    if (spriteMaterial != null) portrait.sharedMaterial = spriteMaterial;
                    pawn.transform.localScale = Vector3.one * GetOperativeSpriteScale(op.RoleId);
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
                var node = eraDef != null ? eraDef.GetNode(op.TileIndex) : null;
                if (inThisEra && node != null)
                {
                    Vector2 spread = (i % 4) switch
                    {
                        0 => new Vector2(-0.18f, -0.16f),
                        1 => new Vector2(0.18f, -0.16f),
                        2 => new Vector2(-0.18f, 0.16f),
                        _ => new Vector2(0.18f, 0.16f)
                    };
                    float tileTop = SpatialMovementValidator.BaseTileTopHeight + node.ElevationLevel * SpatialMovementValidator.ElevationStepHeight;
                    t.localPosition = GetMapWorldPosition(node) + new Vector3(spread.x, tileTop + SpatialMovementValidator.PawnGroundHalfHeight, spread.y);
                    if (Camera.main != null) t.rotation = Quaternion.LookRotation(Camera.main.transform.forward, Vector3.up);
                }
            }
        }

        private void SyncTileBillboards()
        {
            if (Camera.main == null) return;
            Quaternion facing = Quaternion.LookRotation(Camera.main.transform.forward, Vector3.up);
            foreach (var tile in tileBillboards)
            {
                if (tile != null) tile.rotation = facing;
            }
        }

        private static Vector3 GetMapWorldPosition(EraTileNodeData node)
        {
            if (node == null) return Vector3.zero;
            return new Vector3((node.MapPercentPosition.x - 50f) * 0.22f, 0f, (50f - node.MapPercentPosition.y) * 0.16f);
        }

        private static float GetOperativeSpriteScale(OperativeRoleId roleId)
        {
            switch (roleId)
            {
                case OperativeRoleId.Guardian: return 0.13f;
                case OperativeRoleId.Rogue:
                case OperativeRoleId.Chronomancer: return 0.7f;
                case OperativeRoleId.Strategist: return 0.9f;
                default: return 0.6f;
            }
        }

        private Button HudButton(string name, string label, Transform parent, Vector2 pos, float w, float h, bool gold = false)
        {
            var btn = DuelystUiPrimitives.CreateButton(name, label, parent, pos, w, h,
                gold ? new Color(0.961f, 0.720f, 0.180f, 0.24f) : DuelystUiPrimitives.BtnDark,
                gold ? DuelystUiPrimitives.GoldAccent : DuelystUiPrimitives.BronzeBorder,
                DuelystUiPrimitives.TextPrimary, 11);
            DuelystUiPrimitives.ApplyPixelButtonSkin(btn, gold);
            var labelText = btn.GetComponentInChildren<Text>();
            if (labelText != null)
            {
                labelText.fontSize = 16;
                labelText.resizeTextForBestFit = true;
                labelText.resizeTextMinSize = 11;
                labelText.resizeTextMaxSize = 16;
            }
            return btn;
        }

        private Button HudArtButton(string name, string label, Transform parent, Vector2 pos, float w, float h)
        {
            var button = DuelystUiPrimitives.CreateButton(name, label, parent, pos, w, h,
                Color.clear, Color.clear, new Color(0.24f, 0.16f, 0.09f, 1f), 17);
            DuelystUiPrimitives.ApplyPixelButtonSkin(button, true);
            var image = button.GetComponent<Image>();
            image.color = Color.clear;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.clear;
            colors.highlightedColor = new Color(1f, 0.82f, 0.38f, 0.42f);
            colors.pressedColor = new Color(0.48f, 0.29f, 0.10f, 0.70f);
            colors.selectedColor = new Color(1f, 0.82f, 0.38f, 0.32f);
            colors.disabledColor = Color.clear;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            var outline = image.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;
            button.gameObject.AddComponent<PixelButtonPressFeedback>();
            var text = button.GetComponentInChildren<Text>();
            if (text != null)
            {
                text.fontStyle = FontStyle.Bold;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 14;
                text.resizeTextMaxSize = 17;
            }
            return button;
        }

        private IEnumerator CloseManualAfterButtonFeedback()
        {
            yield return new WaitForSecondsRealtime(0.14f);
            if (manualPanel != null) manualPanel.SetActive(false);
        }

        private IEnumerator RollModalAfterButtonFeedback()
        {
            yield return new WaitForSecondsRealtime(0.14f);
            modalButtonActionPending = false;
            var modal = engine != null && engine.State != null ? engine.State.PendingModal : null;
            if (modal == null || !ModalOwnerIsHuman(modal)) yield break;
            bool ok = modal.Type == "danger" ? engine.RollDangerDie() : engine.RollEventDie();
            if (ok) AfterAction(); else RefreshHud();
        }

        private IEnumerator DismissModalAfterButtonFeedback()
        {
            yield return new WaitForSecondsRealtime(0.14f);
            modalButtonActionPending = false;
            var modal = engine != null && engine.State != null ? engine.State.PendingModal : null;
            if (modal == null || !ModalOwnerIsHuman(modal)) yield break;
            if (engine.DismissModal()) AfterAction(); else RefreshHud();
        }

        private static void AnchorButtonToRight(Button button)
        {
            if (button == null) return;
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
        }

        private static void ApplyPixelPanelSkin(GameObject panel, string assetName)
        {
            if (panel == null) return;
            var image = panel.GetComponent<Image>();
            Sprite sprite = DuelystUiPrimitives.GetPixelUiSprite(assetName);
            if (image == null || sprite == null) return;
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.color = Color.white;
            var outline = panel.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;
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

            // Keep text and controls on a plain pixel panel; the ornamental atlas header contains
            // baked-in gears and badges that collide with live labels at runtime resolutions.
            var topBar = DuelystUiPrimitives.CreateRect("TopBar", safe, new Vector2(0.035f, 1f), new Vector2(0.965f, 1f), new Vector2(0, 132), new Vector2(0, -72));
            DuelystUiPrimitives.AddFrame(topBar, new Color(0.055f, 0.038f, 0.026f, 0.98f), new Color(0.77f, 0.52f, 0.22f, 0.95f));
            ApplyPixelPanelSkin(topBar, "TopBar");

            // The atlas header has baked gears and a badge at its right end. Keep that art
            // clear of the live controls by giving them a dedicated dark pixel dock.
            var headerControlsDock = DuelystUiPrimitives.CreateRect("HeaderControlsDock", topBar.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(740, 86), new Vector2(-385, 0));
            DuelystUiPrimitives.AddFrame(headerControlsDock, new Color(0.055f, 0.038f, 0.026f, 0.96f), new Color(0.77f, 0.52f, 0.22f, 0.55f));

            string title = eraDef != null ? $"{eraDef.DisplayName.ToUpperInvariant()}  /  {eraDef.YearSpan}" : sceneEra.ToString().ToUpperInvariant();
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("EraName", topBar.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(400, 48), new Vector2(220, 0)),
                $"<b>{title}</b>", 19, new Color(0.24f, 0.16f, 0.09f, 1f), TextAnchor.MiddleLeft);

            stateBadgeText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("StateBadge", topBar.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(300, 48), Vector2.zero),
                "", 19, new Color(0.24f, 0.16f, 0.09f, 1f), TextAnchor.MiddleCenter);
            stateBadgeText.resizeTextForBestFit = true;
            stateBadgeText.resizeTextMinSize = 16;
            stateBadgeText.resizeTextMaxSize = 19;
            timerText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Timer", topBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(84, 48), new Vector2(-560, 0)),
                "40:00", 19, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            diceText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Dice", topBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(84, 48), new Vector2(-445, 0)),
                "D6: —", 16, DuelystUiPrimitives.TextSecondary, TextAnchor.MiddleCenter);
            diceText.resizeTextForBestFit = true;
            diceText.resizeTextMinSize = 13;
            diceText.resizeTextMaxSize = 16;

            var audioButton = DuelystUiPrimitives.CreateButton("BtnAudio", "", topBar.transform, new Vector2(-320, 0), 56, 42,
                new Color(1f, 1f, 1f, 0.06f), new Color(1f, 1f, 1f, 0.18f), DuelystUiPrimitives.TextPrimary, 10);
            AnchorButtonToRight(audioButton);
            DuelystUiPrimitives.ApplyPixelButtonSkin(audioButton, false);
            audioButtonIcon = DuelystUiPrimitives.ApplyPixelButtonIcon(audioButton, audioService != null && audioService.IsMuted ? "SoundOff" : "SoundOn", 24);
            audioButton.onClick.AddListener(() =>
            {
                audioService?.ToggleMute();
                RefreshAudioButton();
            });

            var settingsButton = DuelystUiPrimitives.CreateButton("BtnSettings", "", topBar.transform, new Vector2(-240, 0), 56, 42,
                new Color(1f, 1f, 1f, 0.06f), new Color(1f, 1f, 1f, 0.18f), DuelystUiPrimitives.TextPrimary, 9);
            AnchorButtonToRight(settingsButton);
            DuelystUiPrimitives.ApplyPixelButtonSkin(settingsButton, false);
            DuelystUiPrimitives.ApplyPixelButtonIcon(settingsButton, "Settings", 25);
            settingsButton.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                cameraInput?.SetInputBlocked(true);
                if (settingsPanel != null) settingsPanel.SetActive(true);
            });

            var manualButton = DuelystUiPrimitives.CreateButton("BtnManual", "", topBar.transform, new Vector2(-160, 0), 56, 42,
                new Color(1f, 1f, 1f, 0.06f), new Color(1f, 1f, 1f, 0.18f), DuelystUiPrimitives.TextPrimary, 10);
            AnchorButtonToRight(manualButton);
            DuelystUiPrimitives.ApplyPixelButtonSkin(manualButton, false);
            DuelystUiPrimitives.ApplyPixelButtonIcon(manualButton, "Guide", 25);
            manualButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (manualPanel != null) manualPanel.SetActive(true); });

            var menuButton = DuelystUiPrimitives.CreateButton("BtnMenu", "", topBar.transform, new Vector2(-80, 0), 56, 42,
                new Color(0.075f, 0.185f, 0.178f, 0.96f), DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.TextPrimary, 10);
            AnchorButtonToRight(menuButton);
            DuelystUiPrimitives.ApplyPixelButtonSkin(menuButton, false);
            DuelystUiPrimitives.ApplyPixelButtonIcon(menuButton, "Exit", 24);
            menuButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); container.SceneLoader.LoadScene(SceneId.MainMenu); });

            // Compact roster card. A narrow footprint leaves the camera on the open board.
            var leftStrip = DuelystUiPrimitives.CreateRect("FifoStrip", safe, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(320, 438), new Vector2(168, 0));
            DuelystUiPrimitives.AddFrame(leftStrip, new Color(0.055f, 0.038f, 0.026f, 0.97f), new Color(0.77f, 0.52f, 0.22f, 0.9f));
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("DossierHeading", leftStrip.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-24, 28), new Vector2(0, -20)),
                "TEMPORAL CASTAWAYS", 15, DuelystUiPrimitives.CyanAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            operativeCards.Clear();
            for (int i = 0; i < 4; i++)
            {
                var card = DuelystUiPrimitives.CreateRect($"DossierCard_{i + 1}", leftStrip.transform,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(296, 82), new Vector2(0, -96 - i * 86));
                var bg = DuelystUiPrimitives.AddFrame(card, new Color(0.035f, 0.095f, 0.098f, 0.97f), new Color(0.835f, 0.560f, 0.200f, 0.28f));
                Sprite nameplateSprite = DuelystUiPrimitives.GetPixelUiSprite("OperativeNameplate");
                if (nameplateSprite != null)
                {
                    bg.sprite = nameplateSprite;
                    bg.type = Image.Type.Simple;
                    bg.color = Color.white;
                }
                var glowObj = DuelystUiPrimitives.CreateRect("RoleGlow", card.transform,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(120, 120), new Vector2(-22, 0));
                var glow = glowObj.AddComponent<Image>();
                glow.sprite = Resources.Load<Sprite>("UI_RadialGlow");
                glow.preserveAspect = true;
                glow.raycastTarget = false;
                glow.color = new Color(1f, 1f, 1f, 0.035f);
                var portraitFrame = DuelystUiPrimitives.CreateRect("PortraitFrame", card.transform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(66, 66), new Vector2(33, 0)).AddComponent<Image>();
                portraitFrame.sprite = DuelystUiPrimitives.GetPixelUiSprite("OperativePortraitFrame");
                portraitFrame.preserveAspect = true;
                portraitFrame.raycastTarget = false;
                var accent = DuelystUiPrimitives.CreateRect("RoleAccent", card.transform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4, 82), new Vector2(2, 0)).AddComponent<Image>();
                accent.color = Color.white;
                var portrait = DuelystUiPrimitives.CreateRect("Portrait", card.transform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(42, 42), new Vector2(33, 0)).AddComponent<Image>();
                portrait.color = Color.white;
                portrait.preserveAspect = true;
                var titleText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("NameRole", card.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(214, 20), new Vector2(45, 27)),
                    "OPERATIVE", 19, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
                titleText.resizeTextForBestFit = true;
                titleText.resizeTextMinSize = 15;
                titleText.resizeTextMaxSize = 19;
                var detailsText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Stats", card.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(214, 22), new Vector2(45, 7)),
                    "ROLE · CLUE COUNT", 18, DuelystUiPrimitives.TextSecondary, TextAnchor.MiddleLeft);
                detailsText.resizeTextForBestFit = true;
                detailsText.resizeTextMinSize = 15;
                detailsText.resizeTextMaxSize = 18;
                var healthLabel = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("HealthLabel", card.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(52, 14), new Vector2(4, -13)),
                "HP 10/10", 15, new Color(0.32f, 0.19f, 0.09f), TextAnchor.MiddleLeft, FontStyle.Bold);
                var energyLabel = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("EnergyLabel", card.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(52, 14), new Vector2(4, -30)),
                "EN 10/10", 15, new Color(0.07f, 0.34f, 0.32f), TextAnchor.MiddleLeft, FontStyle.Bold);
                healthLabel.resizeTextForBestFit = true;
                healthLabel.resizeTextMinSize = 12;
                healthLabel.resizeTextMaxSize = 15;
                energyLabel.resizeTextForBestFit = true;
                energyLabel.resizeTextMinSize = 12;
                energyLabel.resizeTextMaxSize = 15;
                Image[] healthSegments = CreateStatusSegments(card.transform, "Health", -13, OperativeMatchState.MaxHealth, new Color(0.94f, 0.49f, 0.20f));
                int maxEnergy = container.Registry != null && container.Registry.BalanceConfig != null ? container.Registry.BalanceConfig.MaxEnergy : 10;
                Image[] energySegments = CreateStatusSegments(card.transform, "Energy", -30, maxEnergy, new Color(0.12f, 0.73f, 0.67f));
                operativeCards.Add(new OperativeCardWidgets { Root = card, Accent = accent, Glow = glow, Portrait = portrait, Background = bg, Title = titleText, Details = detailsText, HealthLabel = healthLabel, EnergyLabel = energyLabel, HealthSegments = healthSegments, EnergySegments = energySegments });
            }

            // Mission and recent events share a pixel-art dossier frame. Text stays in its
            // two clean parchment fields, away from the decorative corners and action tab.
            var rightPanel = DuelystUiPrimitives.CreateRect("RightPanel", safe, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(420, 440), new Vector2(-216, 0));
            DuelystUiPrimitives.AddFrame(rightPanel, new Color(0.055f, 0.038f, 0.026f, 0.97f), new Color(0.77f, 0.52f, 0.22f, 0.9f));
            ApplyPixelPanelSkin(rightPanel, "EventFrame");
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("MissionHeader", rightPanel.transform, new Vector2(0.13f, 0.80f), new Vector2(0.87f, 0.89f), Vector2.zero, Vector2.zero),
                "MISSION", 19, new Color(0.24f, 0.16f, 0.09f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
            handText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("HandTxt", rightPanel.transform, new Vector2(0.13f, 0.51f), new Vector2(0.87f, 0.76f), Vector2.zero, Vector2.zero),
                "", 18, new Color(0.24f, 0.16f, 0.09f, 1f), TextAnchor.UpperLeft);
            handText.resizeTextForBestFit = true;
            handText.resizeTextMinSize = 15;
            handText.resizeTextMaxSize = 18;
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("LogHeader", rightPanel.transform, new Vector2(0.13f, 0.40f), new Vector2(0.87f, 0.47f), Vector2.zero, Vector2.zero),
                "FIELD LOG", 16, new Color(0.07f, 0.34f, 0.32f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
            logText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("LogTxt", rightPanel.transform, new Vector2(0.13f, 0.19f), new Vector2(0.87f, 0.38f), Vector2.zero, Vector2.zero),
                "", 15, new Color(0.24f, 0.16f, 0.09f, 1f), TextAnchor.UpperLeft);
            logText.resizeTextForBestFit = true;
            logText.resizeTextMinSize = 13;
            logText.resizeTextMaxSize = 15;
            var focusButton = HudArtButton("BtnFocusFromDossier", "FOCUS HERO", rightPanel.transform,
                new Vector2(0, -170), 150, 32);
            focusButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); FocusActiveOperative(); });

            // Floating action dock: primary turn controls above, situational actions below.
            var bottomBar = DuelystUiPrimitives.CreateRect("BottomBar", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1280, 136), new Vector2(0, 78));
            DuelystUiPrimitives.AddFrame(bottomBar, new Color(0.075f, 0.046f, 0.027f, 0.98f), new Color(0.77f, 0.52f, 0.22f, 0.88f));

            HudButton("BtnZoomOut", "ZOOM −", bottomBar.transform, new Vector2(-580, 34), 112, 36)
                .onClick.AddListener(() => { audioService?.PlayButtonClick(); cameraRig?.ZoomBy(-1f, false); });
            HudButton("BtnZoomIn", "ZOOM +", bottomBar.transform, new Vector2(-452, 34), 112, 36)
                .onClick.AddListener(() => { audioService?.PlayButtonClick(); cameraRig?.ZoomBy(1f, false); });

            btnRoll = HudButton("BtnRoll", "ROLL", bottomBar.transform, new Vector2(-324, 34), 112, 36, gold: true);
            btnRoll.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.RollDice() > 0) AfterAction(); else RefreshHud(); });
            btnStep = HudButton("BtnStep", "MOVE", bottomBar.transform, new Vector2(-196, 34), 112, 36);
            btnStep.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.MoveOneStep()) AfterAction(); else RefreshHud(); });
            btnRest = HudButton("BtnRest", "REST", bottomBar.transform, new Vector2(-68, 34), 112, 36);
            btnRest.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.RestCurrentOperative()) AfterAction(); else RefreshHud(); });
            btnEnd = HudButton("BtnEndTurn", "END TURN", bottomBar.transform, new Vector2(60, 34), 112, 36, gold: true);
            btnEnd.onClick.AddListener(() => { audioService?.PlayButtonClick(); engine.EndTurn(); AfterAction(); });

            warpButtons.Clear();
            AddEraWarpButton("SP", EraId.Spanish, bottomBar.transform, 182);
            AddEraWarpButton("AM", EraId.American, bottomBar.transform, 304);
            AddEraWarpButton("JP", EraId.Japanese, bottomBar.transform, 426);
            AddEraWarpButton("MY", EraId.Myth, bottomBar.transform, 548);

            btnAbility = HudButton("BtnAbility", "ABILITY", bottomBar.transform, new Vector2(-375, -36), 142, 34, gold: true);
            btnAbility.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.UseRoleAbility()) AfterAction(); else RefreshHud(); });
            btnReturn = HudButton("BtnReturn", "RELIC", bottomBar.transform, new Vector2(-215, -36), 142, 34);
            btnReturn.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                var op = engine.ActiveOperative;
                bool ok = op != null && op.CarriedArtifactsFifo.Count > 0 ? engine.ReturnCarriedArtifact() : engine.RetrieveDisplacedArtifact();
                if (ok) AfterAction(); else RefreshHud();
            });
            btnTrade = HudButton("BtnTrade", "TRADE", bottomBar.transform, new Vector2(-55, -36), 142, 34);
            btnTrade.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                var target = SameTileTeammate();
                if (target != null && engine.TradeEnergyWith(target.PlayerId, engine.ActiveOperative.Energy >= 2 ? 2 : 1)) AfterAction(); else RefreshHud();
            });
            btnCoopStabilize = HudButton("BtnCoopStab", "STABILIZE", bottomBar.transform, new Vector2(105, -36), 142, 34);
            btnCoopStabilize.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.CoopStabilize()) AfterAction(); else RefreshHud(); });
            btnCoopTransfer = HudButton("BtnCoopGift", "GIFT", bottomBar.transform, new Vector2(265, -36), 142, 34);
            btnCoopTransfer.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                var target = LowestEnergyUncompleted();
                if (target != null && engine.CoopTransfer(target.PlayerId)) AfterAction(); else RefreshHud();
            });
            btnSkip = HudButton("BtnSkip", "SKIP TURN", bottomBar.transform, new Vector2(425, -36), 142, 34);
            btnSkip.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.SkipCurrentTurn()) AfterAction(); else RefreshHud(); });
            HudButton("BtnFocusHero", "FOCUS [F]", bottomBar.transform, new Vector2(560, -36), 126, 34, gold: true)
                .onClick.AddListener(() => { audioService?.PlayButtonClick(); FocusActiveOperative(); });

            logBannerText = DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("LogBanner", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(960, 24), new Vector2(0, 174)),
                "WASD / ARROWS PAN   ·   MIDDLE DRAG   ·   SCROLL ZOOM   ·   Q / E ROTATE", 11, DuelystUiPrimitives.CyanAccent, TextAnchor.MiddleCenter);

            BuildPanels(safe);
            BuildDiceIndicator(safe);
            settingsPanel = ZoomSettingsPanelBuilder.Build(safe, container.Settings, () =>
            {
                cameraInput?.SetInputBlocked(false);
                RefreshAudioButton();
                audioService?.PlayButtonClick();
            });
        }

        private void BuildPanels(Transform safe)
        {
            manualPanel = DuelystUiPrimitives.CreateRect("FieldManual", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(700, 680), Vector2.zero);
            DuelystUiPrimitives.AddFrame(manualPanel, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldAccent);
            ApplyPixelPanelSkin(manualPanel, "EventFrame");
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("ManualTitle", manualPanel.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(680, 48), new Vector2(0, -38)),
                "<b>FIELD MANUAL</b>  <color=#A09888>PANAHON: CHRONO SHIFT</color>", 18, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter);
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("ManualBody", manualPanel.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(-64, -128), new Vector2(0, -2)),
                "<b>MISSION</b>\nCollect clues to triangulate your assigned relic. Recover it in its displaced era, then return it to its origin era.\n\n" +
                "<b>YOUR TURN</b>\nUse ROLL to roll the movement die, then MOVE one space at a time. Resolve tile cards and choices before using an action or END TURN.\n\n" +
                "<b>TILE SYMBOLS</b>\nClue tiles reveal leads. Artifact tiles let you recover or return relics. Event, Danger, and Paradox tiles trigger cards and choices.\n\n" +
                "<b>TIME GATES</b>\nYou can warp only from a Time Gate. Travel costs energy and may cause temporal contamination.\n\n" +
                "<b>HEALTH & ENERGY</b>\nEvery operative starts with 10 Health and 10 Energy. Failed Danger checks cost Health. REST restores 3 Energy. At 0 Health, rest before moving again.\n\n" +
                BuildRoleSkillSummary() + "\n\n" +
                "<b>TEAMWORK</b>\nTeammates can trade energy, stabilize the timeline, or transfer energy to a stranded operative.\n\n" +
                "Use the keybinds shown in Settings for camera and turn actions. Arrow keys also pan; middle mouse drag, scroll zoom, and touch gestures remain available.",
                12, DuelystUiPrimitives.TextPrimary, TextAnchor.UpperLeft);
            var manualClose = HudArtButton("BtnManualClose", "BACK TO EXPEDITION", manualPanel.transform, new Vector2(0, -294), 250, 44);
            manualClose.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                StartCoroutine(CloseManualAfterButtonFeedback());
            });
            manualPanel.SetActive(false);

            // Initiative panel
            initiativePanel = DuelystUiPrimitives.CreateRect("InitiativePanel", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(560, 190), new Vector2(0, 60));
            DuelystUiPrimitives.AddFrame(initiativePanel, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);
            initiativeLabelText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Txt", initiativePanel.transform, new Vector2(0f, 0.45f), new Vector2(1f, 1f), new Vector2(520, 90), Vector2.zero),
                "INITIATIVE ROLL-OFF\nHighest d6 takes the first turn.", 16, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter);
            HudButton("BtnInitiative", "ROLL INITIATIVE", initiativePanel.transform, new Vector2(0, -45), 260, 48, gold: true)
                .onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.RollInitiative()) AfterAction(); else RefreshHud(); });
            initiativePanel.SetActive(false);

            // Modal backdrop: dims and blocks the background HUD (dock buttons must not
            // peek around or stay clickable while a card modal is up).
            modalBackdrop = DuelystUiPrimitives.CreateStretchRect("ModalBackdrop", safe);
            var modalBackdropImage = modalBackdrop.AddComponent<Image>();
            modalBackdropImage.color = new Color(0.01f, 0.02f, 0.04f, 0.68f);
            modalBackdropImage.raycastTarget = true;
            modalBackdrop.SetActive(false);

            // Modal panel. The card art is large (web modal parity), and all text sits on a
            // solid dark plate so light text stays readable whether the pixel skin loads or not.
            modalPanel = DuelystUiPrimitives.CreateRect("ModalPanel", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(720, 612), new Vector2(0, 16));
            DuelystUiPrimitives.AddFrame(modalPanel, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);
            ApplyPixelPanelSkin(modalPanel, "EventFrame");
            var modalTextPlate = DuelystUiPrimitives.CreateRect("TextPlate", modalPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(360, 410), new Vector2(165, 40));
            DuelystUiPrimitives.AddFrame(modalTextPlate, new Color(0.03f, 0.05f, 0.07f, 0.97f), DuelystUiPrimitives.GoldBorder);
            modalCardFrame = DuelystUiPrimitives.CreateRect("CardFrame", modalPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(248, 330), new Vector2(-210, 36));
            DuelystUiPrimitives.AddFrame(modalCardFrame, new Color(0.05f, 0.04f, 0.03f, 1f), DuelystUiPrimitives.GoldAccent);
            var cardArt = DuelystUiPrimitives.CreateStretchRect("CardArtwork", modalCardFrame.transform);
            cardArt.GetComponent<RectTransform>().offsetMin = new Vector2(5, 5);
            cardArt.GetComponent<RectTransform>().offsetMax = new Vector2(-5, -5);
            modalCardImage = cardArt.AddComponent<Image>();
            modalCardImage.preserveAspect = true;
            modalCardFrame.SetActive(false);
            modalTitleText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Title", modalPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(330, 58), new Vector2(165, 200)),
                "", 19, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            modalBodyText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Body", modalPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(330, 280), new Vector2(165, -25)),
                "", 15, DuelystUiPrimitives.TextPrimary, TextAnchor.UpperLeft);
            modalRollButton = HudArtButton("BtnModalRoll", "ROLL D6", modalPanel.transform, new Vector2(0, -262), 260, 48);
            modalRollButton.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                var m = engine.State.PendingModal;
                if (modalButtonActionPending || m == null || !ModalOwnerIsHuman(m)) return; // observer only on AI turns
                modalButtonActionPending = true;
                StartCoroutine(RollModalAfterButtonFeedback());
            });
            modalDismissButton = HudArtButton("BtnModalDismiss", "CONTINUE", modalPanel.transform, new Vector2(0, -262), 260, 48);
            modalDismissButton.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                var m = engine.State.PendingModal;
                if (modalButtonActionPending || m == null || !ModalOwnerIsHuman(m)) return; // observer only on AI turns
                modalButtonActionPending = true;
                StartCoroutine(DismissModalAfterButtonFeedback());
            });
            modalPanel.SetActive(false);

            // AI card side panel: when a bot draws a card, only this one card shows, docked
            // to the right edge — never the center modal. The center modal is for the
            // human's own cards only. Solid dark plate, light text, clicks pass through.
            // Docked just left of the mission/log panel (which spans the right 426px), so
            // the bot card never overlaps it: card right edge sits 12px left of that panel.
            aiCardPanel = DuelystUiPrimitives.CreateRect("AiCardPanel", safe, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(276, 420), new Vector2(-576, 40));
            DuelystUiPrimitives.AddFrame(aiCardPanel, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.CyanAccent);
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("AiCardHeader", aiCardPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(252, 18), new Vector2(0, 192)),
                "BOT CARD", 11, DuelystUiPrimitives.CyanAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            aiCardTitleText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("AiCardTitle", aiCardPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(252, 40), new Vector2(0, 162)),
                "", 15, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            aiCardTitleText.resizeTextForBestFit = true;
            aiCardTitleText.resizeTextMinSize = 11;
            aiCardTitleText.resizeTextMaxSize = 15;
            aiCardFrame = DuelystUiPrimitives.CreateRect("AiCardFrame", aiCardPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(196, 256), new Vector2(0, 24));
            DuelystUiPrimitives.AddFrame(aiCardFrame, new Color(0.05f, 0.04f, 0.03f, 1f), DuelystUiPrimitives.GoldAccent);
            var aiCardArt = DuelystUiPrimitives.CreateStretchRect("AiCardArtwork", aiCardFrame.transform);
            aiCardArt.GetComponent<RectTransform>().offsetMin = new Vector2(5, 5);
            aiCardArt.GetComponent<RectTransform>().offsetMax = new Vector2(-5, -5);
            aiCardImage = aiCardArt.AddComponent<Image>();
            aiCardImage.preserveAspect = true;
            aiCardBodyText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("AiCardBody", aiCardPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(252, 70), new Vector2(0, -150)),
                "", 12, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleCenter);
            aiCardBodyText.resizeTextForBestFit = true;
            aiCardBodyText.resizeTextMinSize = 10;
            aiCardBodyText.resizeTextMaxSize = 12;
            foreach (var graphic in aiCardPanel.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            aiCardPanel.SetActive(false);

            // Choice panel. Title/body sit on a solid dark plate with light text so contrast
            // holds regardless of the pixel skin behind the panel.
            choicePanel = DuelystUiPrimitives.CreateRect("ChoicePanel", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(680, 612), new Vector2(0, 40));
            DuelystUiPrimitives.AddFrame(choicePanel, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.CyanAccent);
            ApplyPixelPanelSkin(choicePanel, "EventFrame");
            var choiceTextPlate = DuelystUiPrimitives.CreateRect("TextPlate", choicePanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(624, 160), new Vector2(0, 212));
            DuelystUiPrimitives.AddFrame(choiceTextPlate, new Color(0.03f, 0.05f, 0.07f, 0.97f), DuelystUiPrimitives.GoldBorder);
            choiceTitleText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Title", choicePanel.transform, new Vector2(0f, 0.88f), new Vector2(1f, 1f), new Vector2(-64, -26), Vector2.zero),
                "", 18, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            choiceBodyText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Body", choicePanel.transform, new Vector2(0f, 0.80f), new Vector2(1f, 0.88f), new Vector2(-64, -12), Vector2.zero),
                "", 13, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleCenter);
            choiceButtons.Clear();
            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                var b = HudButton($"ChoiceOpt{i}", $"Option {i + 1}", choicePanel.transform, new Vector2(0, 105 - i * 42), 560, 36);
                b.onClick.AddListener(() =>
                {
                    audioService?.PlayButtonClick();
                    var c = engine.State.PendingChoice;
                    var own = c != null ? engine.State.Operatives.Find(o => o.PlayerId == c.PlayerId) : null;
                    if (own != null && own.IsAi) return; // observer only on AI turns
                    if (c != null && c.OptionActions != null && idx < c.OptionActions.Count && engine.ResolveChoice(c.OptionActions[idx])) AfterAction(); else RefreshHud();
                });
                choiceButtons.Add(b);
            }
            choicePanel.SetActive(false);

            // Pre-move decision modal (replaces the old bottom strip): when a real
            // pre-move choice exists it pops up center-screen over a dim backdrop, so
            // Reverse Time / Foresight / Begin Movement never use bottom-dock buttons.
            premovePanel = DuelystUiPrimitives.CreateStretchRect("PreMoveModal", safe);
            var premoveBackdrop = premovePanel.GetComponent<Image>() ?? premovePanel.AddComponent<Image>();
            premoveBackdrop.color = new Color(0.01f, 0.02f, 0.04f, 0.62f);
            premoveBackdrop.raycastTarget = true;
            var premoveCard = DuelystUiPrimitives.CreateRect("PreMoveCard", premovePanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(560, 430), new Vector2(0, 10));
            DuelystUiPrimitives.AddFrame(premoveCard, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);
            ApplyPixelPanelSkin(premoveCard, "EventFrame");
            var premovePlate = DuelystUiPrimitives.CreateRect("TextPlate", premoveCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(512, 160), new Vector2(0, 92));
            DuelystUiPrimitives.AddFrame(premovePlate, new Color(0.03f, 0.05f, 0.07f, 0.97f), DuelystUiPrimitives.GoldBorder);
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Title", premoveCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(512, 40), new Vector2(0, 150)),
                "<b>PRE-MOVE DECISION</b>", 19, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            premoveLabelText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Body", premoveCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(488, 96), new Vector2(0, 84)),
                "", 13, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleCenter);
            premoveReverseButton = HudButton("BtnReverse", "REVERSE TIME (3E)", premoveCard.transform, new Vector2(0, -30), 340, 48);
            StyleSolidButton(premoveReverseButton, gold: false);
            premoveReverseButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.ActivateReverseTime()) AfterAction(); else RefreshHud(); });
            premoveForeDownButton = HudButton("BtnForeDown", "FORESIGHT -1", premoveCard.transform, new Vector2(-86, -96), 164, 44);
            StyleSolidButton(premoveForeDownButton, gold: false);
            premoveForeDownButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.AdjustChronomancerForesight(-1)) AfterAction(); else RefreshHud(); });
            premoveForeUpButton = HudButton("BtnForeUp", "FORESIGHT +1", premoveCard.transform, new Vector2(86, -96), 164, 44);
            StyleSolidButton(premoveForeUpButton, gold: false);
            premoveForeUpButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.AdjustChronomancerForesight(1)) AfterAction(); else RefreshHud(); });
            premoveBeginButton = HudButton("BtnBeginMove", "BEGIN MOVEMENT", premoveCard.transform, new Vector2(0, -162), 300, 52, gold: true);
            StyleSolidButton(premoveBeginButton, gold: true);
            premoveBeginButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); engine.ConfirmPreMove(); RefreshHud(); });
            premovePanel.SetActive(false);

            // Post-move action modal: after movement resolves, the human's Rest, role
            // Ability, situational actions and End Turn live in this popup instead of
            // the bottom dock (same pattern as the turn prompt and pre-move modal).
            postMovePanel = DuelystUiPrimitives.CreateStretchRect("PostMoveModal", safe);
            var postMoveBackdrop = postMovePanel.GetComponent<Image>() ?? postMovePanel.AddComponent<Image>();
            postMoveBackdrop.color = new Color(0.01f, 0.02f, 0.04f, 0.62f);
            postMoveBackdrop.raycastTarget = true;
            var postMoveCard = DuelystUiPrimitives.CreateRect("PostMoveCard", postMovePanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(560, 640), new Vector2(0, 10));
            DuelystUiPrimitives.AddFrame(postMoveCard, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);
            ApplyPixelPanelSkin(postMoveCard, "EventFrame");
            var postMovePlate = DuelystUiPrimitives.CreateRect("TextPlate", postMoveCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(512, 110), new Vector2(0, 196));
            DuelystUiPrimitives.AddFrame(postMovePlate, new Color(0.03f, 0.05f, 0.07f, 0.97f), DuelystUiPrimitives.GoldBorder);
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Title", postMoveCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(512, 40), new Vector2(0, 262)),
                "<b>ACTION PHASE</b>", 19, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            postMoveBodyText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Body", postMoveCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(488, 80), new Vector2(0, 196)),
                "", 13, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleCenter);
            postMoveAbilityButton = HudButton("BtnPostMoveAbility", "ROLE ABILITY", postMoveCard.transform, new Vector2(0, 110), 340, 46, gold: true);
            StyleSolidButton(postMoveAbilityButton, gold: true);
            postMoveAbilityButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.UseRoleAbility()) AfterAction(); else RefreshHud(); });
            postMoveReturnButton = HudButton("BtnPostMoveReturn", "RETURN RELIC", postMoveCard.transform, new Vector2(0, 56), 340, 46);
            StyleSolidButton(postMoveReturnButton, gold: false);
            postMoveReturnButton.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                var op = engine.ActiveOperative;
                bool ok = op != null && op.CarriedArtifactsFifo.Count > 0 ? engine.ReturnCarriedArtifact() : engine.RetrieveDisplacedArtifact();
                if (ok) AfterAction(); else RefreshHud();
            });
            postMoveTradeButton = HudButton("BtnPostMoveTrade", "TRADE ENERGY", postMoveCard.transform, new Vector2(0, 2), 340, 46);
            StyleSolidButton(postMoveTradeButton, gold: false);
            postMoveTradeButton.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                var target = SameTileTeammate();
                if (target != null && engine.TradeEnergyWith(target.PlayerId, engine.ActiveOperative.Energy >= 2 ? 2 : 1)) AfterAction(); else RefreshHud();
            });
            postMoveCoopStabilizeButton = HudButton("BtnPostMoveCoopStab", "STABILIZE TIMELINE", postMoveCard.transform, new Vector2(0, -52), 340, 46);
            StyleSolidButton(postMoveCoopStabilizeButton, gold: false);
            postMoveCoopStabilizeButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.CoopStabilize()) AfterAction(); else RefreshHud(); });
            postMoveCoopTransferButton = HudButton("BtnPostMoveCoopGift", "GIFT ENERGY", postMoveCard.transform, new Vector2(0, -106), 340, 46);
            StyleSolidButton(postMoveCoopTransferButton, gold: false);
            postMoveCoopTransferButton.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                var target = LowestEnergyUncompleted();
                if (target != null && engine.CoopTransfer(target.PlayerId)) AfterAction(); else RefreshHud();
            });
            postMoveWarpButtons.Clear();
            for (int e = 0; e < 4; e++)
            {
                EraId targetEra = (EraId)e;
                var warpBtn = HudButton($"BtnPostMoveWarp_{targetEra}", targetEra.ToString().ToUpperInvariant(), postMoveCard.transform, new Vector2(0, -160), 128, 42);
                StyleSolidButton(warpBtn, gold: false);
                warpBtn.onClick.AddListener(() =>
                {
                    audioService?.PlayButtonClick();
                    if (!engine.TryWarpThroughTimeGate(targetEra)) { RefreshHud(); return; }
                    SafePublish();
                    container.Session.FocusedSceneEra = targetEra;
                    LoadEraScene(targetEra);
                });
                postMoveWarpButtons.Add(warpBtn);
            }
            postMoveRestButton = HudButton("BtnPostMoveRest", "REST (+3 ENERGY)", postMoveCard.transform, new Vector2(0, -214), 340, 46);
            StyleSolidButton(postMoveRestButton, gold: false);
            postMoveRestButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.RestCurrentOperative()) AfterAction(); else RefreshHud(); });
            postMoveEndButton = HudButton("BtnPostMoveEnd", "END TURN", postMoveCard.transform, new Vector2(0, -268), 340, 52, gold: true);
            StyleSolidButton(postMoveEndButton, gold: true);
            postMoveEndButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); engine.EndTurn(); AfterAction(); });
            postMovePanel.SetActive(false);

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

            // Human turn-start prompt. Built last so it sits above every other panel and
            // blocks the bottom dock while it is up: on a local human's RollDice phase the
            // player must explicitly Roll, Rest (or Skip a skipped turn) before play moves on.
            turnPromptPanel = DuelystUiPrimitives.CreateStretchRect("TurnStartPrompt", safe);
            var promptBackdrop = turnPromptPanel.GetComponent<Image>() ?? turnPromptPanel.AddComponent<Image>();
            promptBackdrop.color = new Color(0.01f, 0.02f, 0.04f, 0.72f);
            promptBackdrop.raycastTarget = true;
            var promptCard = DuelystUiPrimitives.CreateRect("TurnPromptCard", turnPromptPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(560, 420), new Vector2(0, 10));
            DuelystUiPrimitives.AddFrame(promptCard, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);
            ApplyPixelPanelSkin(promptCard, "EventFrame");
            var promptPlate = DuelystUiPrimitives.CreateRect("TextPlate", promptCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(512, 190), new Vector2(0, 78));
            DuelystUiPrimitives.AddFrame(promptPlate, new Color(0.03f, 0.05f, 0.07f, 0.97f), DuelystUiPrimitives.GoldBorder);
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Title", promptCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(512, 44), new Vector2(0, 132)),
                "<b>YOUR TURN</b>", 20, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            turnPromptBodyText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("Body", promptCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(488, 120), new Vector2(0, 64)),
                "", 14, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleCenter);
            turnPromptRollButton = HudButton("BtnPromptRoll", "ROLL DICE", promptCard.transform, new Vector2(-140, -88), 248, 52, gold: true);
            turnPromptRollButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.RollDice() > 0) AfterAction(); else RefreshHud(); });
            turnPromptRestButton = HudButton("BtnPromptRest", "REST (+3 ENERGY)", promptCard.transform, new Vector2(140, -88), 248, 52);
            turnPromptRestButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.RestCurrentOperative()) AfterAction(); else RefreshHud(); });
            turnPromptSkipButton = HudButton("BtnPromptSkip", "SKIP TURN", promptCard.transform, new Vector2(0, -88), 260, 52, gold: true);
            turnPromptSkipButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.SkipCurrentTurn()) AfterAction(); else RefreshHud(); });
            turnPromptAbilityButton = HudButton("BtnPromptAbility", "ROLE ABILITY", promptCard.transform, new Vector2(0, -162), 300, 44, gold: true);
            turnPromptAbilityButton.onClick.AddListener(() => { audioService?.PlayButtonClick(); if (engine.UseRoleAbility()) AfterAction(); else RefreshHud(); });
            turnPromptPanel.SetActive(false);
        }

        private void AddEraWarpButton(string shortLabel, EraId targetEra, Transform parent, float x)
        {
            var btn = HudButton($"Warp_{targetEra}", $"GATE {shortLabel}", parent, new Vector2(x, 34), 108, 36);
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
            var active = engine != null ? engine.ActiveOperative : null;
            string player = active != null ? active.PlayerName.ToUpperInvariant() : "MATCH SETUP";
            string turn = container.StateMachine.SubPhase.ToString()
                .Replace("RollDice", "ROLL")
                .Replace("MoveSteps", "MOVING")
                .Replace("PostMoveAction", "ACTION")
                .ToUpperInvariant();
            stateBadgeText.text = $"<b>{player}</b>   ·   {turn}";
        }

        private void RefreshHud()
        {
            RefreshStateBadge();
            RefreshAudioButton();
            RefreshPanels();
            RefreshButtonStates();
            if (engine == null || engine.State == null) return;

            float remaining = Mathf.Max(0f, engine.State.MatchTimeRemainingSeconds);
            int mins = Mathf.FloorToInt(remaining / 60f);
            int secs = Mathf.FloorToInt(remaining % 60f);
            if (timerText != null) timerText.text = $"{mins:00}:{secs:00}";
            if (diceText != null) diceText.text = engine.LastDiceRoll > 0 ? $"D6: {engine.LastDiceRoll}" : "D6: -";

            for (int i = 0; i < engine.State.Operatives.Count; i++)
            {
                var op = engine.State.Operatives[i];
                if (i >= operativeCards.Count) break;
                var widgets = operativeCards[i];
                var role = container.Registry != null ? container.Registry.GetRole(op.RoleId) : null;
                Color roleColor = role != null ? role.ThemeColor : Color.white;
                bool isActive = i == engine.State.CurrentPlayerIndex;
                widgets.Root.SetActive(true);
                widgets.Accent.color = roleColor;
                widgets.Portrait.sprite = role != null ? role.PortraitSprite : null;
                widgets.Background.color = Color.white;
                widgets.Title.color = new Color(0.24f, 0.16f, 0.09f, 1f);
                widgets.Details.color = new Color(0.32f, 0.22f, 0.13f, 1f);
                int maxEnergy = container.Registry != null && container.Registry.BalanceConfig != null ? container.Registry.BalanceConfig.MaxEnergy : 10;
                int health = Mathf.Clamp(op.Health, 0, OperativeMatchState.MaxHealth);
                int energy = Mathf.Clamp(op.Energy, 0, maxEnergy);
                widgets.HealthLabel.text = $"HP {health}/{OperativeMatchState.MaxHealth}";
                widgets.EnergyLabel.text = $"EN {energy}/{maxEnergy}";
                SetStatusSegments(widgets.HealthSegments, health);
                SetStatusSegments(widgets.EnergySegments, energy);
                if (widgets.Glow != null) widgets.Glow.color = new Color(roleColor.r, roleColor.g, roleColor.b, isActive ? 0.12f : 0.035f);
                var outline = widgets.Background.GetComponent<Outline>();
                if (outline != null) outline.effectColor = new Color(roleColor.r, roleColor.g, roleColor.b, isActive ? 0.90f : 0.25f);
                string roleName = role != null ? role.DisplayName.ToUpperInvariant().Replace("THE ", string.Empty) : op.RoleId.ToString().ToUpperInvariant();
                widgets.Title.text = $"{(isActive ? "● " : "")}{op.PlayerName}";
                widgets.Details.text = $"<color=#{ColorUtility.ToHtmlStringRGB(roleColor)}>{roleName}</color>  ·  CLUE {op.Triangulation.CompletedSteps}/3";
            }
            for (int i = engine.State.Operatives.Count; i < operativeCards.Count; i++) operativeCards[i].Root.SetActive(false);

            var active = engine.ActiveOperative;
            if (handText != null && active != null)
            {
                var hb = new StringBuilder();
                hb.AppendLine($"<b>{active.MissionArtifactNickname}</b>  ·  PHASE {active.MissionPhase}");
                hb.AppendLine($"Travel: {active.CurrentEra} → {active.MissionDisplacedEra} → {active.MissionOriginEra}");
                hb.AppendLine($"Clues {active.Triangulation.CompletedSteps}/3   ·   Hand {active.HeldClueCardIds.Count}/3");
                foreach (string cid in active.HeldClueCardIds)
                {
                    var clue = engine.Decks.FindClueById(cid);
                    hb.AppendLine($"  {(clue != null ? (clue.IsDecoy ? "Decoy clue" : clue.ArtifactName) : cid)}");
                }
                foreach (var carried in active.CarriedArtifactsFifo) hb.AppendLine($"Carrying: {carried.Nickname} → {carried.OriginEra}");
                handText.text = hb.ToString();
            }
            if (logText != null)
            {
                var lb = new StringBuilder();
                int start = Mathf.Max(0, logLines.Count - 1);
                for (int i = start; i < logLines.Count; i++) lb.AppendLine(logLines[i]);
                logText.text = lb.ToString();
            }
        }

        private void RefreshAudioButton()
        {
            if (audioButtonIcon != null) audioButtonIcon.sprite = DuelystUiPrimitives.GetPixelUtilityIcon(audioService != null && audioService.IsMuted ? "SoundOff" : "SoundOn");
        }

        private void ApplyGameplayKeySettings(PlayerSettingsData settings)
        {
            if (settings == null) return;
            rollKey = ParseKey(settings.RollKey, Key.Space);
            stepKey = ParseKey(settings.StepKey, Key.X);
            restKey = ParseKey(settings.RestKey, Key.R);
            endTurnKey = ParseKey(settings.EndTurnKey, Key.Enter);
            abilityKey = ParseKey(settings.AbilityKey, Key.Digit1);
        }

        private static Key ParseKey(string value, Key fallback)
        {
            return System.Enum.TryParse(value, true, out Key parsed) && parsed != Key.None ? parsed : fallback;
        }

        private void HandleGameplayKeyInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            // While the turn-start prompt is up, roll/rest keys drive the prompt itself,
            // and Enter picks the primary action (Roll, else Skip, else Rest).
            if (turnPromptPanel != null && turnPromptPanel.activeSelf
                && !(settingsPanel != null && settingsPanel.activeSelf)
                && !(manualPanel != null && manualPanel.activeSelf))
            {
                if (keyboard[rollKey].wasPressedThisFrame) InvokeShortcut(turnPromptRollButton);
                else if (keyboard[restKey].wasPressedThisFrame) InvokeShortcut(turnPromptRestButton);
                else if (keyboard[endTurnKey].wasPressedThisFrame)
                {
                    if (turnPromptRollButton != null && turnPromptRollButton.interactable) InvokeShortcut(turnPromptRollButton);
                    else if (turnPromptSkipButton != null && turnPromptSkipButton.gameObject.activeSelf) InvokeShortcut(turnPromptSkipButton);
                    else InvokeShortcut(turnPromptRestButton);
                }
                return;
            }

            // Pre-move modal: Enter begins movement; other shortcuts stay blocked while up.
            if (premovePanel != null && premovePanel.activeSelf
                && !(settingsPanel != null && settingsPanel.activeSelf)
                && !(manualPanel != null && manualPanel.activeSelf))
            {
                if (keyboard[endTurnKey].wasPressedThisFrame) InvokeShortcut(premoveBeginButton);
                return;
            }

            // Post-move modal: ability/rest keys drive the modal buttons, Enter ends turn.
            if (postMovePanel != null && postMovePanel.activeSelf
                && !(settingsPanel != null && settingsPanel.activeSelf)
                && !(manualPanel != null && manualPanel.activeSelf))
            {
                if (keyboard[abilityKey].wasPressedThisFrame) InvokeShortcut(postMoveAbilityButton);
                else if (keyboard[restKey].wasPressedThisFrame) InvokeShortcut(postMoveRestButton);
                else if (keyboard[endTurnKey].wasPressedThisFrame) InvokeShortcut(postMoveEndButton);
                return;
            }

            if (engine.HasPending
                || manualPanel != null && manualPanel.activeSelf
                || settingsPanel != null && settingsPanel.activeSelf
                || modalPanel != null && modalPanel.activeSelf
                || choicePanel != null && choicePanel.activeSelf
                || premovePanel != null && premovePanel.activeSelf
                || momentumPanel != null && momentumPanel.activeSelf
                || initiativePanel != null && initiativePanel.activeSelf) return;

            if (keyboard[rollKey].wasPressedThisFrame) InvokeShortcut(btnRoll);
            if (keyboard[stepKey].wasPressedThisFrame) InvokeShortcut(btnStep);
            if (keyboard[restKey].wasPressedThisFrame) InvokeShortcut(btnRest);
            if (keyboard[endTurnKey].wasPressedThisFrame) InvokeShortcut(btnEnd);
            if (keyboard[abilityKey].wasPressedThisFrame) InvokeShortcut(btnAbility);
        }

        private static void InvokeShortcut(Button button)
        {
            if (button != null && button.interactable) button.onClick.Invoke();
        }

        private string BuildRoleSkillSummary()
        {
            var summary = new StringBuilder("<b>OPERATIVE SKILLS</b>\n");
            if (container == null || container.Registry == null || container.Registry.Roles == null) return summary.ToString();
            foreach (var role in container.Registry.Roles)
            {
                if (role == null) continue;
                summary.Append("<b>").Append(role.DisplayName).Append("</b>  ")
                    .Append(role.PassiveName).Append(": ").Append(role.PassiveDescription);
                if (role.PassiveCooldown > 0 && (role.PassiveDescription == null || !role.PassiveDescription.ToUpperInvariant().Contains("CD")))
                    summary.Append(" (").Append(role.PassiveCooldown).Append(" turn cooldown)");
                summary.Append("\n")
                    .Append(role.ActiveName).Append(" (")
                    .Append(role.RoleId == OperativeRoleId.Guardian ? "variable Energy cost, " : $"{role.ActiveEnergyCost} Energy, ")
                    .Append(role.ActiveCooldown).Append(" turn cooldown): ").Append(role.ActiveDescription).Append("\n");
            }
            return summary.ToString();
        }

        private static Image[] CreateStatusSegments(Transform parent, string name, float y, int count, Color activeColor)
        {
            const float barWidth = 104f;
            const float barHeight = 12f;
            const float gap = 2f;
            var track = DuelystUiPrimitives.CreateRect($"{name}Track", parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(barWidth, barHeight), new Vector2(82, y));
            var trackImage = track.AddComponent<Image>();
            trackImage.color = new Color(0.12f, 0.095f, 0.075f, 1f);
            trackImage.raycastTarget = false;

            count = Mathf.Max(1, count);
            var segments = new Image[count];
            float segmentWidth = (barWidth - 4f - gap * (count - 1)) / count;
            for (int i = 0; i < count; i++)
            {
                var segment = DuelystUiPrimitives.CreateRect($"{name}Segment_{i + 1}", track.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(segmentWidth, barHeight - 4f),
                    new Vector2(-barWidth * 0.5f + 2f + segmentWidth * 0.5f + i * (segmentWidth + gap), 0f));
                segments[i] = segment.AddComponent<Image>();
                segments[i].color = activeColor;
                segments[i].raycastTarget = false;
            }
            SetStatusSegments(segments, count);
            return segments;
        }

        private static void SetStatusSegments(Image[] segments, int value)
        {
            if (segments == null) return;
            for (int i = 0; i < segments.Length; i++)
            {
                if (segments[i] == null) continue;
                Color color = segments[i].color;
                bool filled = i < value;
                color.a = filled ? 1f : 0.22f;
                segments[i].color = color;
            }
        }

        // Solid high-contrast button for modal actions that sit on the panel skin:
        // opaque background plus light text, readable in every skin state.
        private static void StyleSolidButton(Button button, bool gold)
        {
            if (button == null) return;
            var bg = button.GetComponent<Image>();
            if (bg != null)
            {
                bg.sprite = null;
                bg.type = Image.Type.Simple;
                bg.color = gold ? new Color(0.42f, 0.29f, 0.08f, 1f) : DuelystUiPrimitives.BtnDark;
            }
            var label = button.GetComponentInChildren<Text>(true);
            if (label != null) label.color = DuelystUiPrimitives.TextPrimary;
        }

        // The EventFrame skin already contains a gold action button. Keep a transparent
        // clickable hitbox over it so ROLL / CONTINUE never draws a second button on top.
        private static void StyleModalActionButton(Button button)
        {
            if (button == null) return;
            var bg = button.GetComponent<Image>();
            if (bg != null)
            {
                bg.sprite = null;
                bg.type = Image.Type.Simple;
                bg.color = Color.clear;
            }
            var outline = button.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;
            button.transition = Selectable.Transition.None;
            var label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.color = new Color(0.24f, 0.16f, 0.09f, 1f);
                label.fontStyle = FontStyle.Bold;
            }
        }

        private bool ModalOwnerIsHuman(PendingModalState modal)
        {
            if (modal == null || engine == null || engine.State == null) return false;
            var owner = engine.State.Operatives.Find(o => o.PlayerId == modal.PlayerId);
            return owner != null && !owner.IsAi;
        }

        // Movement dice indicator (web Dice.jsx parity): an ivory pixel die at the top
        // center that tumbles through random faces every 65ms while rolling, then lands
        // on the true value with the web squash-and-bounce settle. Display only — it
        // never blocks input and never changes engine timing.
        private void BuildDiceIndicator(Transform safe)
        {
            var root = DuelystUiPrimitives.CreateRect("DiceIndicator", safe, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(150, 158), new Vector2(0, -148));
            DuelystUiPrimitives.AddFrame(root, new Color(0.03f, 0.05f, 0.07f, 0.92f), DuelystUiPrimitives.GoldBorder);
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("DiceLabel", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(140, 18), new Vector2(0, 66)),
                "MOVEMENT DIE", 11, DuelystUiPrimitives.CyanAccent, TextAnchor.MiddleCenter, FontStyle.Bold);

            diceFaceBasePos = new Vector2(0, 8);
            var faceObj = DuelystUiPrimitives.CreateRect("DiceFace", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(76, 76), diceFaceBasePos);
            DuelystUiPrimitives.AddFrame(faceObj, new Color(0.992f, 0.961f, 0.886f, 1f), new Color(0.14f, 0.08f, 0.03f, 1f));
            diceFaceRect = faceObj.GetComponent<RectTransform>();

            for (int cell = 0; cell < 9; cell++)
            {
                int col = cell % 3;
                int row = cell / 3;
                var pipObj = DuelystUiPrimitives.CreateRect($"Pip{cell}", faceObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(13, 13), new Vector2((col - 1) * 23f, (1 - row) * 23f));
                dicePipRects[cell] = pipObj.GetComponent<RectTransform>();
                dicePipImages[cell] = pipObj.AddComponent<Image>();
                dicePipImages[cell].color = new Color(0.14f, 0.08f, 0.03f, 1f);
                dicePipImages[cell].gameObject.SetActive(false);
            }

            diceUnknownText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("DiceUnknown", faceObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(76, 76), Vector2.zero),
                "?", 34, new Color(0.35f, 0.20f, 0.10f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            diceResultText = DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateRect("DiceResult", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(146, 22), new Vector2(0, -56)),
                "", 13, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);

            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        }

        private void PollDiceRollIndicator()
        {
            if (engine == null || diceFaceRect == null) return;
            int roll = engine.LastDiceRoll;
            if (roll == lastObservedDiceRoll) return;
            lastObservedDiceRoll = roll;

            if (roll > 0)
            {
                diceAnimToken++;
                if (diceRollCoroutine != null) StopCoroutine(diceRollCoroutine);
                diceRollCoroutine = StartCoroutine(AnimateDiceRoll(roll, diceAnimToken));
            }
            else
            {
                diceAnimToken++;
                if (diceRollCoroutine != null) { StopCoroutine(diceRollCoroutine); diceRollCoroutine = null; }
                diceFaceRect.localRotation = Quaternion.identity;
                diceFaceRect.localScale = Vector3.one;
                diceFaceRect.anchoredPosition = diceFaceBasePos;
                ShowDiceFace(0);
                if (diceResultText != null) diceResultText.text = "";
            }
        }

        private void ShowDiceFace(int value)
        {
            bool unknown = value < 1 || value > 6;
            if (diceUnknownText != null) diceUnknownText.gameObject.SetActive(unknown);
            var config = unknown ? null : DicePipConfigs[value];
            for (int cell = 0; cell < 9; cell++)
            {
                bool on = config != null && System.Array.IndexOf(config, cell) >= 0;
                if (dicePipImages[cell] != null) dicePipImages[cell].gameObject.SetActive(on);
                if (on && dicePipRects[cell] != null)
                {
                    bool ace = value == 1;
                    dicePipRects[cell].sizeDelta = new Vector2(ace ? 20f : 13f, ace ? 20f : 13f);
                    dicePipImages[cell].color = ace
                        ? new Color(0.86f, 0.15f, 0.15f, 1f)
                        : new Color(0.14f, 0.08f, 0.03f, 1f);
                }
            }
        }

        private IEnumerator AnimateDiceRoll(int finalValue, int token)
        {
            if (diceResultText != null) diceResultText.text = "Rolling...";

            // Tumble phase: cycle faces at the web 65ms rate with a bouncing, tilting die.
            const float cycleSeconds = 0.065f;
            const float tumbleSeconds = 0.65f;
            float elapsed = 0f;
            while (elapsed < tumbleSeconds)
            {
                if (token != diceAnimToken) yield break;
                ShowDiceFace(Random.Range(1, 7));
                float p = elapsed / tumbleSeconds;
                float hop = Mathf.Abs(Mathf.Sin(p * Mathf.PI * 3f));
                diceFaceRect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-16f, 16f));
                diceFaceRect.anchoredPosition = diceFaceBasePos + new Vector2(0f, 2f + hop * 10f);
                float s = 1.08f + hop * 0.08f;
                diceFaceRect.localScale = new Vector3(s, s, 1f);
                yield return new WaitForSecondsRealtime(cycleSeconds);
                elapsed += cycleSeconds;
            }

            // Landed phase: settle on the true face with the web squash-and-bounce.
            if (token != diceAnimToken) yield break;
            ShowDiceFace(finalValue);
            diceFaceRect.localRotation = Quaternion.identity;
            diceFaceRect.anchoredPosition = diceFaceBasePos;
            const float landSeconds = 0.5f;
            float landElapsed = 0f;
            while (landElapsed < landSeconds)
            {
                if (token != diceAnimToken) yield break;
                diceFaceRect.localScale = LandedScale(landElapsed / landSeconds);
                yield return new WaitForSecondsRealtime(0.05f);
                landElapsed += 0.05f;
            }

            if (token != diceAnimToken) yield break;
            diceFaceRect.localScale = Vector3.one;
            diceFaceRect.anchoredPosition = diceFaceBasePos;
            if (diceResultText != null)
                diceResultText.text = $"Rolled {finalValue} · {finalValue} space{(finalValue == 1 ? "" : "s")}";
            diceRollCoroutine = null;
        }

        private static Vector3 LandedScale(float t)
        {
            // Web pixelDiceLand keyframes: squash, stretch up, settle.
            if (t < 0.35f) return Vector3.Lerp(new Vector3(1.22f, 0.80f, 1f), new Vector3(0.90f, 1.12f, 1f), t / 0.35f);
            if (t < 0.65f) return Vector3.Lerp(new Vector3(0.90f, 1.12f, 1f), new Vector3(1.06f, 0.96f, 1f), (t - 0.35f) / 0.30f);
            return Vector3.Lerp(new Vector3(1.06f, 0.96f, 1f), Vector3.one, (t - 0.65f) / 0.35f);
        }

        private Sprite ResolveModalCardSprite(PendingModalState modal)
        {
            if (container == null || container.Registry == null || modal == null) return null;
            var registry = container.Registry;
            string cardId = modal.CardId;
            if (!string.IsNullOrEmpty(cardId))
            {
                if (registry.Clues != null)
                    for (int i = 0; i < registry.Clues.Count; i++)
                        if (registry.Clues[i] != null && registry.Clues[i].CardId == cardId && registry.Clues[i].CardSprite != null) return registry.Clues[i].CardSprite;
                if (registry.Events != null)
                    for (int i = 0; i < registry.Events.Count; i++)
                        if (registry.Events[i] != null && registry.Events[i].CardId == cardId && registry.Events[i].CardSprite != null) return registry.Events[i].CardSprite;
                if (registry.Dangers != null)
                    for (int i = 0; i < registry.Dangers.Count; i++)
                        if (registry.Dangers[i] != null && registry.Dangers[i].CardId == cardId && registry.Dangers[i].CardSprite != null) return registry.Dangers[i].CardSprite;
                if (registry.Artifacts != null)
                    for (int i = 0; i < registry.Artifacts.Count; i++)
                        if (registry.Artifacts[i] != null && registry.Artifacts[i].ArtifactId == cardId)
                        {
                            if (registry.Artifacts[i].CardSprite != null) return registry.Artifacts[i].CardSprite;
                            if (registry.Artifacts[i].IconSprite != null) return registry.Artifacts[i].IconSprite;
                        }
            }

            // Fallback so the large card frame is never empty: the tile art for the modal kind.
            switch (modal.Type)
            {
                case "clue": return registry.GetTileSprite(TileKind.Clue);
                case "event": return registry.GetTileSprite(TileKind.Event);
                case "danger": return registry.GetTileSprite(TileKind.Danger);
                case "artifact": return registry.GetTileSprite(TileKind.Artifact);
                case "paradox": return registry.GetTileSprite(TileKind.Paradox);
                default: return registry.GetTileSprite(TileKind.Start);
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
            // Human cards open the center modal (with backdrop). Bot cards show only the
            // single right-side card panel — no center popup, no backdrop dimming.
            bool modalOwnerHuman = modal != null && ModalOwnerIsHuman(modal);
            bool aiModal = modal != null && !modalOwnerHuman;
            if (modalBackdrop != null) modalBackdrop.SetActive(modal != null && !aiModal);
            if (aiCardPanel != null)
            {
                aiCardPanel.SetActive(aiModal);
                if (aiModal)
                {
                    if (aiCardTitleText != null) aiCardTitleText.text = modal.Title;
                    if (aiCardBodyText != null)
                    {
                        string body = modal.Body + (modal.NeedsRoll && modal.Rolled ? $"  (Rolled {modal.DiceRoll})" : "");
                        aiCardBodyText.text = body.Length > 160 ? body.Substring(0, 157) + "..." : body;
                    }
                    if (aiCardImage != null)
                    {
                        Sprite cardSprite = ResolveModalCardSprite(modal);
                        aiCardImage.sprite = cardSprite;
                        aiCardImage.enabled = cardSprite != null;
                        if (aiCardFrame != null) aiCardFrame.SetActive(cardSprite != null);
                    }
                }
            }
            if (modalPanel != null)
            {
                modalPanel.SetActive(modal != null && !aiModal);
                if (modal != null)
                {
                    if (modalTitleText != null) modalTitleText.text = modal.Title;
                    if (modalBodyText != null)
                        modalBodyText.text = modal.Body + (modal.NeedsRoll && modal.Rolled ? $"  (Rolled {modal.DiceRoll})" : "");
                    if (modalCardImage != null)
                    {
                        Sprite cardSprite = ResolveModalCardSprite(modal);
                        modalCardImage.sprite = cardSprite;
                        modalCardImage.enabled = cardSprite != null;
                        if (modalCardFrame != null) modalCardFrame.SetActive(cardSprite != null);
                    }
                    // Only the modal owner's side may roll/dismiss. Bot modals never reach
                    // this center panel; they render on the right-side card instead.
                    if (modalRollButton != null)
                    {
                        modalRollButton.gameObject.SetActive(modal.NeedsRoll && !modal.Rolled);
                        modalRollButton.interactable = modalOwnerHuman;
                        SetButtonLabel(modalRollButton, modal.Type == "danger" ? "ROLL SURVIVAL D6" : "ROLL EVENT D6");
                    }
                    if (modalDismissButton != null)
                    {
                        modalDismissButton.gameObject.SetActive(!modal.NeedsRoll || modal.Rolled);
                        modalDismissButton.interactable = modalOwnerHuman;
                    }
                }
            }

            var choice = state.PendingChoice;
            if (choicePanel != null)
            {
                // Observer view: an AI-owned choice is shown (buttons disabled) while the bot
                // holds its read pause, so the human sees what the bot is deciding between.
                var choiceOwner = choice != null ? state.Operatives.Find(o => o.PlayerId == choice.PlayerId) : null;
                bool choiceOwnerHuman = choiceOwner != null && !choiceOwner.IsAi;
                bool show = choice != null && modal == null;
                choicePanel.SetActive(show);
                if (show)
                {
                    if (choiceTitleText != null) choiceTitleText.text = choice.Title;
                    if (choiceBodyText != null)
                        choiceBodyText.text = choiceOwnerHuman
                            ? choice.Body
                            : $"{(choiceOwner != null ? choiceOwner.PlayerName : "AI Bot")} (AI) is choosing:\n{choice.Body}";
                    for (int i = 0; i < choiceButtons.Count; i++)
                    {
                        bool has = choice.OptionActions != null && i < choice.OptionActions.Count;
                        choiceButtons[i].gameObject.SetActive(has);
                        choiceButtons[i].interactable = choiceOwnerHuman;
                        if (has)
                        {
                            string label = choice.OptionLabels != null && i < choice.OptionLabels.Count ? choice.OptionLabels[i] : choice.OptionActions[i];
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
                    if (premoveLabelText != null)
                        premoveLabelText.text = $"{active.PlayerName} rolled {engine.LastDiceRoll} · {engine.MovesRemaining} movement spaces\nDirection: {(engine.ReverseDirectionActive ? "Backward" : "Forward")}\nReverse Time or adjust Foresight, then Begin Movement.";
                    if (premoveReverseButton != null)
                        premoveReverseButton.interactable = active.Energy >= 3 && active.ReverseTimeCooldown <= 0 && !engine.ReverseDirectionActive;
                    bool isChrono = active.RoleId == OperativeRoleId.Chronomancer && active.TemporalForesightCooldown <= 0 && !active.UsedForesightThisTurn;
                    if (premoveForeDownButton != null) { premoveForeDownButton.gameObject.SetActive(isChrono); premoveForeDownButton.interactable = isChrono; }
                    if (premoveForeUpButton != null) { premoveForeUpButton.gameObject.SetActive(isChrono); premoveForeUpButton.interactable = isChrono; }
                }
            }

            // Post-move action modal: after movement, Rest / Ability / End Turn (and the
            // situational actions) are chosen in this popup, not the bottom dock.
            bool showPostMove = postMovePanel != null && active != null && humanTurn && active.IsLocal
                && state.InitiativeDone && !state.GameOver && !engine.HasPending
                && engine.StateMachine.CurrentState == GameState.Exploring
                && engine.StateMachine.SubPhase == ExploringSubPhase.PostMoveAction;
            if (postMovePanel != null) postMovePanel.SetActive(showPostMove);
            if (showPostMove)
            {
                var eraDefNow = container.Registry != null ? container.Registry.GetEra(active.CurrentEra) : null;
                var tile = eraDefNow?.GetNode(active.TileIndex);
                bool onArtifact = tile != null && tile.TileKind == TileKind.Artifact;
                bool onGate = tile != null && tile.TileKind == TileKind.TimeGate;
                if (postMoveBodyText != null)
                    postMoveBodyText.text = $"{active.PlayerName} · HP {active.Health}/{OperativeMatchState.MaxHealth} · EN {active.Energy}\nTile: {(tile != null ? tile.TileKind.ToString() : "Unknown")} · {active.CurrentEra}\nUse an ability or rest, then End Turn.";

                float stackY = 104f;
                void Place(Button b, bool visible, bool interactable)
                {
                    if (b == null) return;
                    b.gameObject.SetActive(visible);
                    b.interactable = interactable;
                    if (visible)
                    {
                        b.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, stackY);
                        stackY -= 54f;
                    }
                }

                bool canAbility = !active.UsedAbilityThisTurn && active.ActiveCooldown <= 0
                    && active.RoleId != OperativeRoleId.Explorer;
                if (canAbility && postMoveAbilityButton != null)
                {
                    var roleDefinition = container.Registry != null ? container.Registry.GetRole(active.RoleId) : null;
                    SetButtonLabel(postMoveAbilityButton, roleDefinition != null && !string.IsNullOrEmpty(roleDefinition.ActiveName)
                        ? roleDefinition.ActiveName.ToUpperInvariant()
                        : "ROLE ABILITY");
                }
                Place(postMoveAbilityButton, canAbility, canAbility);

                bool canReturn = false;
                string returnLabel = "RETURN RELIC";
                if (onArtifact)
                {
                    if (active.CarriedArtifactsFifo.Count > 0 && active.CurrentEra == active.CarriedArtifactsFifo[0].OriginEra) { canReturn = true; returnLabel = "RETURN RELIC"; }
                    else if (active.CarriedArtifactsFifo.Count == 0 && active.Triangulation.IsComplete && active.CurrentEra == active.MissionDisplacedEra) { canReturn = true; returnLabel = "RETRIEVE RELIC"; }
                }
                if (canReturn) SetButtonLabel(postMoveReturnButton, returnLabel);
                Place(postMoveReturnButton, canReturn, canReturn);

                bool canTrade = SameTileTeammate() != null && active.Energy >= 1;
                Place(postMoveTradeButton, canTrade, canTrade);

                bool canCoopStab = active.Completed && active.Energy >= 2;
                Place(postMoveCoopStabilizeButton, canCoopStab, canCoopStab);
                bool canCoopGift = active.Completed && active.Energy >= 2 && LowestEnergyUncompleted() != null;
                Place(postMoveCoopTransferButton, canCoopGift, canCoopGift);

                for (int e = 0; e < postMoveWarpButtons.Count; e++)
                {
                    var warpBtn = postMoveWarpButtons[e];
                    bool warEra = onGate && (EraId)e != active.CurrentEra;
                    warpBtn.gameObject.SetActive(warEra);
                    warpBtn.interactable = warEra;
                    if (warEra) warpBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2((e - 1.5f) * 138f, stackY);
                }
                if (onGate) stackY -= 54f;

                Place(postMoveRestButton, true, !active.SkipNextTurn);
                Place(postMoveEndButton, true, true);
            }

            if (momentumPanel != null) momentumPanel.SetActive(humanTurn && engine.MomentumPauseAvailable && !engine.HasPending);

            // Turn-start prompt: a local human in the RollDice phase must choose Roll or
            // Rest (or Skip when skipped) in this modal before anything else proceeds.
            // Card modals/choices take precedence, so the prompt yields while HasPending.
            bool showTurnPrompt = turnPromptPanel != null && active != null && humanTurn && active.IsLocal
                && state.InitiativeDone && !state.GameOver && !engine.HasPending
                && engine.StateMachine.CurrentState == GameState.Exploring
                && engine.StateMachine.SubPhase == ExploringSubPhase.RollDice;
            if (turnPromptPanel != null) turnPromptPanel.SetActive(showTurnPrompt);
            if (showTurnPrompt)
            {
                bool needsRest = active.Health <= 0 || active.Energy <= 0;
                bool isSkipped = active.SkipNextTurn;
                if (turnPromptBodyText != null)
                {
                    turnPromptBodyText.text = isSkipped
                        ? $"{active.PlayerName}, your turn is skipped.\nHP {active.Health}/{OperativeMatchState.MaxHealth}  ·  EN {active.Energy}\nTap SKIP TURN to pass this turn."
                        : needsRest
                            ? $"{active.PlayerName}, you cannot roll right now.\nHP {active.Health}/{OperativeMatchState.MaxHealth}  ·  EN {active.Energy}\nRest to recover +3 Energy and end your turn."
                            : $"{active.PlayerName}, it is your turn.\nHP {active.Health}/{OperativeMatchState.MaxHealth}  ·  EN {active.Energy}\nRoll the movement die, or Rest to recover +3 Energy and end your turn.";
                }
                if (turnPromptRollButton != null)
                {
                    turnPromptRollButton.gameObject.SetActive(!isSkipped);
                    turnPromptRollButton.interactable = !isSkipped && !needsRest;
                }
                if (turnPromptRestButton != null)
                {
                    turnPromptRestButton.gameObject.SetActive(!isSkipped);
                    turnPromptRestButton.interactable = !isSkipped;
                }
                if (turnPromptSkipButton != null)
                {
                    turnPromptSkipButton.gameObject.SetActive(isSkipped);
                    turnPromptSkipButton.interactable = isSkipped;
                }
                if (turnPromptAbilityButton != null)
                {
                    // Explorer Momentum is usable before rolling; keep it reachable from the prompt.
                    bool canAbility = !isSkipped && active.RoleId == OperativeRoleId.Explorer
                        && !active.UsedAbilityThisTurn && active.ActiveCooldown <= 0;
                    turnPromptAbilityButton.gameObject.SetActive(canAbility);
                    turnPromptAbilityButton.interactable = canAbility;
                    if (canAbility)
                    {
                        var roleDefinition = container.Registry != null ? container.Registry.GetRole(active.RoleId) : null;
                        SetButtonLabel(turnPromptAbilityButton, roleDefinition != null && !string.IsNullOrEmpty(roleDefinition.ActiveName)
                            ? roleDefinition.ActiveName.ToUpperInvariant()
                            : "ROLE ABILITY");
                    }
                }
            }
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

            bool needsRest = active != null && (active.Health <= 0 || active.Energy <= 0);
            if (btnRoll != null) btnRoll.interactable = humanTurn && !pending && !needsRest && sub == ExploringSubPhase.RollDice && !active.SkipNextTurn;
            if (btnStep != null) btnStep.interactable = humanTurn && !pending && !needsRest && sub == ExploringSubPhase.MoveSteps && engine.MovesRemaining > 0 && state.PreMoveResolved && !engine.MomentumPauseAvailable;
            if (btnRest != null) btnRest.interactable = humanTurn && !pending && (needsRest || sub == ExploringSubPhase.RollDice || postMove) && !active.SkipNextTurn;
            if (btnEnd != null) btnEnd.interactable = humanTurn && !pending && postMove;
            if (btnSkip != null)
            {
                btnSkip.gameObject.SetActive(humanTurn && active.SkipNextTurn && sub == ExploringSubPhase.RollDice && !pending);
                btnSkip.interactable = true;
            }
            if (btnAbility != null)
            {
                var roleDefinition = active != null && container.Registry != null ? container.Registry.GetRole(active.RoleId) : null;
                SetButtonLabel(btnAbility, roleDefinition != null && !string.IsNullOrEmpty(roleDefinition.ActiveName)
                    ? roleDefinition.ActiveName.ToUpperInvariant()
                    : "ROLE ABILITY");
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
