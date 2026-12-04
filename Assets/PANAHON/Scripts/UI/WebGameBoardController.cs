using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Panahon.Core;
using Panahon.Data;
using Panahon.UI.MainMenu;

namespace Panahon.UI
{
    public enum WebBoardCameraMode
    {
        FullMap,
        Spanish,
        American,
        Japanese,
        Myth,
        Auto
    }

    [Serializable]
    public class WebPlayerDossierWidgets
    {
        public GameObject Root;
        public Image LeftAccent;
        public Image Portrait;
        public Text NameText;
        public Text RoleText;
        public Text PointsText;
        public Image EnergyFill;
        public Text EnergyText;
        public Image ParadoxFill;
        public Text ParadoxText;
        public Text EraCluesText;
    }

    [Serializable]
    public class WebPlayerPawnWidget
    {
        public RectTransform Rect;
        public Image Portrait;
        public Image Pedestal;
        public Text BadgeText;
    }

    /// <summary>
    /// Controls the Web-Based PANAHON: Chrono Shift board scene in Unity:
    /// camera quadrant focus, castaway dossiers, pawns on Full Map.png, and HUD previews.
    /// </summary>
    public class WebGameBoardController : MonoBehaviour
    {
        [Header("Header Controls")]
        [SerializeField] private Image timelineFillImage;
        [SerializeField] private Text timelineValueText;
        [SerializeField] private Text timerText;
        [SerializeField] private Text roundText;
        [SerializeField] private Button manualButton;
        [SerializeField] private Button audioButton;
        [SerializeField] private Text audioButtonText;
        [SerializeField] private Button menuButton;

        [Header("Map & Camera")]
        [SerializeField] private RectTransform mapWrapperRect;
        [SerializeField] private Button camFullButton;
        [SerializeField] private Button camSpanishButton;
        [SerializeField] private Button camAmericanButton;
        [SerializeField] private Button camJapaneseButton;
        [SerializeField] private Button camMythButton;
        [SerializeField] private Button camAutoButton;

        [Header("Player Dossiers & Pawns")]
        [SerializeField] private List<WebPlayerDossierWidgets> dossierCards = new List<WebPlayerDossierWidgets>();
        [SerializeField] private List<WebPlayerPawnWidget> playerPawns = new List<WebPlayerPawnWidget>();

        [Header("Right Command Panel")]
        [SerializeField] private Image activeTurnAccent;
        [SerializeField] private Image activeTurnPortrait;
        [SerializeField] private Text activeTurnNameText;
        [SerializeField] private Text activeTurnLocationText;
        [SerializeField] private Text diceResultText;
        [SerializeField] private Text phaseStatusText;
        [SerializeField] private Button rollDiceButton;
        [SerializeField] private Button reverseTimeButton;
        [SerializeField] private Button restButton;
        [SerializeField] private Button roleSkillButton;
        [SerializeField] private Text roleSkillButtonText;
        [SerializeField] private Button returnRelicButton;
        [SerializeField] private Button finishTurnButton;
        [SerializeField] private Text chronicleLogText;

        [Header("Bottom Dossier Panel")]
        [SerializeField] private Button tabMissionButton;
        [SerializeField] private Button tabCluesButton;
        [SerializeField] private Button tabArtifactsButton;
        [SerializeField] private Text viewingOwnerText;
        [SerializeField] private Text handContentText;

        [Header("External References")]
        [SerializeField] private HowToPlayUI howToPlayUI;
        [SerializeField] private MainMenuManager mainMenuManager;

        private class RuntimeCastaway
        {
            public int Index;
            public string Name;
            public bool IsAi;
            public CastawayRoleDefinition Role;
            public Color Color;
            public EraType CurrentEra;
            public int TileIndex;
            public int Energy = 10;
            public int Paradox = 0;
            public int Points = 0;
        }

        private readonly List<RuntimeCastaway> castaways = new List<RuntimeCastaway>();
        private readonly StringBuilder chronicleBuffer = new StringBuilder();
        private WebBoardCameraMode cameraMode = WebBoardCameraMode.FullMap;
        private Vector3 targetMapScale = Vector3.one;
        private Vector2 targetMapPos = Vector2.zero;
        private int currentTurnIndex = 0;
        private int roundNumber = 1;
        private int activeHandTab = 0; // 0: Mission, 1: Clues, 2: Relics
        private float missionSecondsRemaining = 40f * 60f;
        private bool sessionActive = false;

        private void Start()
        {
            BindButtons();
            if (PanahonAudioManager.Instance != null)
            {
                PanahonAudioManager.Instance.OnMuteChanged += UpdateAudioLabel;
                UpdateAudioLabel(PanahonAudioManager.Instance.IsMuted);
            }
            if (castaways.Count == 0)
            {
                InitializeFromSessionConfig();
            }
        }

        private void OnDestroy()
        {
            if (PanahonAudioManager.Instance != null)
            {
                PanahonAudioManager.Instance.OnMuteChanged -= UpdateAudioLabel;
            }
        }

        private void Update()
        {
            if (mapWrapperRect != null)
            {
                mapWrapperRect.localScale = Vector3.Lerp(mapWrapperRect.localScale, targetMapScale, Time.unscaledDeltaTime * 7f);
                mapWrapperRect.anchoredPosition = Vector2.Lerp(mapWrapperRect.anchoredPosition, targetMapPos, Time.unscaledDeltaTime * 7f);
            }

            if (sessionActive && gameObject.activeInHierarchy && timerText != null)
            {
                missionSecondsRemaining = Mathf.Max(0f, missionSecondsRemaining - Time.deltaTime);
                int mins = Mathf.FloorToInt(missionSecondsRemaining / 60f);
                int secs = Mathf.FloorToInt(missionSecondsRemaining % 60f);
                timerText.text = $"{mins:00}:{secs:00}";
            }
        }

        public void SetExternalReferences(HowToPlayUI manual, MainMenuManager menu)
        {
            howToPlayUI = manual;
            mainMenuManager = menu;
        }

        public void InitializeFromSessionConfig()
        {
            castaways.Clear();
            chronicleBuffer.Clear();
            roundNumber = 1;
            currentTurnIndex = 0;
            missionSecondsRemaining = 40f * 60f;
            sessionActive = true;

            var manifest = Resources.Load<PanahonAssetManifest>("PanahonAssetManifest");
            var configured = PanahonSessionConfig.ActiveSlots;

            if (configured != null && configured.Count > 0)
            {
                for (int i = 0; i < configured.Count && i < 4; i++)
                {
                    var slot = configured[i];
                    var role = CastawayRoleCatalog.GetRole(slot.RoleId);
                    Sprite portrait = (manifest != null && manifest.RolePortraits != null && (int)slot.RoleId < manifest.RolePortraits.Count)
                        ? manifest.RolePortraits[(int)slot.RoleId]
                        : null;
                    if (portrait != null) role.PortraitSprite = portrait;

                    castaways.Add(new RuntimeCastaway
                    {
                        Index = i,
                        Name = string.IsNullOrWhiteSpace(slot.PlayerName) ? $"Castaway {i + 1}" : slot.PlayerName,
                        IsAi = slot.SlotType == LobbySlotType.AI,
                        Role = role,
                        Color = CastawayRoleCatalog.PlayerSlotColors[i % 4],
                        CurrentEra = (EraType)(i % 4),
                        TileIndex = 0
                    });
                }
            }
            else
            {
                string[] defaultNames = { "Player 1", "Bot Explorer", "Bot Guardian", "Bot Strategist" };
                for (int i = 0; i < 4; i++)
                {
                    var role = CastawayRoleCatalog.GetRole(i);
                    Sprite portrait = (manifest != null && manifest.RolePortraits != null && i < manifest.RolePortraits.Count)
                        ? manifest.RolePortraits[i]
                        : null;
                    if (portrait != null) role.PortraitSprite = portrait;

                    castaways.Add(new RuntimeCastaway
                    {
                        Index = i,
                        Name = defaultNames[i],
                        IsAi = i > 0,
                        Role = role,
                        Color = CastawayRoleCatalog.PlayerSlotColors[i],
                        CurrentEra = (EraType)i,
                        TileIndex = 0
                    });
                }
            }

            AppendChronicle("SYSTEM", $"Chrono Shift engaged with {castaways.Count} Castaway(s).");
            AppendChronicle("BOARD", "Full Map layout active (99 winding-road tiles).");
            SetCameraMode(WebBoardCameraMode.FullMap);
            RefreshAllUI();
        }

        private void BindButtons()
        {
            if (camFullButton != null) camFullButton.onClick.AddListener(() => { PlayClick(); SetCameraMode(WebBoardCameraMode.FullMap); });
            if (camSpanishButton != null) camSpanishButton.onClick.AddListener(() => { PlayClick(); SetCameraMode(WebBoardCameraMode.Spanish); });
            if (camAmericanButton != null) camAmericanButton.onClick.AddListener(() => { PlayClick(); SetCameraMode(WebBoardCameraMode.American); });
            if (camJapaneseButton != null) camJapaneseButton.onClick.AddListener(() => { PlayClick(); SetCameraMode(WebBoardCameraMode.Japanese); });
            if (camMythButton != null) camMythButton.onClick.AddListener(() => { PlayClick(); SetCameraMode(WebBoardCameraMode.Myth); });
            if (camAutoButton != null) camAutoButton.onClick.AddListener(() => { PlayClick(); SetCameraMode(WebBoardCameraMode.Auto); });

            if (manualButton != null)
            {
                manualButton.onClick.AddListener(() =>
                {
                    PlayClick();
                    if (howToPlayUI == null) howToPlayUI = FindAnyObjectByType<HowToPlayUI>(FindObjectsInactive.Include);
                    if (howToPlayUI != null)
                    {
                        howToPlayUI.gameObject.SetActive(true);
                        howToPlayUI.ShowOverview();
                    }
                });
            }

            if (audioButton != null)
            {
                audioButton.onClick.AddListener(() =>
                {
                    if (PanahonAudioManager.Instance != null)
                    {
                        bool muted = PanahonAudioManager.Instance.ToggleMute();
                        if (!muted) PanahonAudioManager.Instance.PlayButtonClick();
                        UpdateAudioLabel(muted);
                    }
                });
            }

            if (menuButton != null)
            {
                menuButton.onClick.AddListener(() =>
                {
                    PlayClick();
                    if (mainMenuManager == null) mainMenuManager = FindAnyObjectByType<MainMenuManager>(FindObjectsInactive.Include);
                    if (mainMenuManager != null)
                    {
                        gameObject.SetActive(false);
                        mainMenuManager.ShowMainMenuScreen();
                    }
                });
            }

            if (rollDiceButton != null) rollDiceButton.onClick.AddListener(OnRollDicePreview);
            if (finishTurnButton != null) finishTurnButton.onClick.AddListener(OnFinishTurnPreview);
            if (restButton != null) restButton.onClick.AddListener(OnRestPreview);
            if (reverseTimeButton != null) reverseTimeButton.onClick.AddListener(() => { PlayClick(); AppendChronicle("ACTION", "Reverse Time (gameplay logic migration pending)."); });
            if (roleSkillButton != null) roleSkillButton.onClick.AddListener(() =>
            {
                PlayClick();
                var p = GetActiveCastaway();
                AppendChronicle("SKILL", $"{p?.Name} inspected {p?.Role?.ActiveName} (gameplay migration pending).");
            });
            if (returnRelicButton != null) returnRelicButton.onClick.AddListener(() => { PlayClick(); AppendChronicle("RELIC", "Return Relic (gameplay migration pending)."); });

            if (tabMissionButton != null) tabMissionButton.onClick.AddListener(() => { PlayClick(); activeHandTab = 0; RefreshHandPanel(); });
            if (tabCluesButton != null) tabCluesButton.onClick.AddListener(() => { PlayClick(); activeHandTab = 1; RefreshHandPanel(); });
            if (tabArtifactsButton != null) tabArtifactsButton.onClick.AddListener(() => { PlayClick(); activeHandTab = 2; RefreshHandPanel(); });
        }

        public void SetCameraMode(WebBoardCameraMode mode)
        {
            cameraMode = mode;
            EraType? focusEra = null;
            switch (mode)
            {
                case WebBoardCameraMode.Spanish: focusEra = EraType.SpanishEra; break;
                case WebBoardCameraMode.American: focusEra = EraType.AmericanEra; break;
                case WebBoardCameraMode.Japanese: focusEra = EraType.JapaneseEra; break;
                case WebBoardCameraMode.Myth: focusEra = EraType.MythLegendEra; break;
                case WebBoardCameraMode.Auto:
                    var active = GetActiveCastaway();
                    if (active != null) focusEra = active.CurrentEra;
                    break;
            }

            if (!focusEra.HasValue)
            {
                targetMapScale = Vector3.one;
                targetMapPos = Vector2.zero;
            }
            else
            {
                float scale = 1.82f;
                targetMapScale = new Vector3(scale, scale, 1f);
                float w = mapWrapperRect != null ? mapWrapperRect.rect.width : 920f;
                float h = mapWrapperRect != null ? mapWrapperRect.rect.height : 687f;
                if (w < 10f) w = 920f;
                if (h < 10f) h = 687f;

                float shiftX = w * 0.22f * scale;
                float shiftY = h * 0.22f * scale;

                switch (focusEra.Value)
                {
                    case EraType.SpanishEra:     targetMapPos = new Vector2(shiftX, -shiftY); break;
                    case EraType.AmericanEra:    targetMapPos = new Vector2(-shiftX, -shiftY); break;
                    case EraType.JapaneseEra:    targetMapPos = new Vector2(shiftX, shiftY); break;
                    case EraType.MythLegendEra:  targetMapPos = new Vector2(-shiftX, shiftY); break;
                }
            }
        }

        private void OnRollDicePreview()
        {
            PlayClick();
            var active = GetActiveCastaway();
            if (active == null) return;

            int roll = UnityEngine.Random.Range(1, 7);
            var tiles = WebMapLayoutCatalog.GetEraTiles(active.CurrentEra);
            if (tiles.Length > 0)
            {
                active.TileIndex = (active.TileIndex + roll) % tiles.Length;
                var landed = tiles[active.TileIndex];
                if (diceResultText != null) diceResultText.text = roll.ToString();
                if (phaseStatusText != null) phaseStatusText.text = $"Rolled {roll} → Tile #{active.TileIndex} ({landed.TileType})";
                AppendChronicle(active.Name, $"Rolled {roll} and moved to {active.CurrentEra} #{active.TileIndex} ({landed.TileType}).");
            }

            RefreshAllUI();
        }

        private void OnRestPreview()
        {
            PlayClick();
            var active = GetActiveCastaway();
            if (active == null) return;

            active.Energy = Mathf.Min(10, active.Energy + 3);
            AppendChronicle(active.Name, "Rested to recover +3 Energy.");
            OnFinishTurnPreview();
        }

        private void OnFinishTurnPreview()
        {
            PlayClick();
            if (castaways.Count == 0) return;

            currentTurnIndex = (currentTurnIndex + 1) % castaways.Count;
            if (currentTurnIndex == 0) roundNumber++;

            if (cameraMode == WebBoardCameraMode.Auto) SetCameraMode(WebBoardCameraMode.Auto);
            RefreshAllUI();
        }

        private void RefreshAllUI()
        {
            if (roundText != null) roundText.text = $"Round <color=#E8C547><b>{roundNumber}</b></color>";
            if (timelineFillImage != null) timelineFillImage.fillAmount = 0f;
            if (timelineValueText != null) timelineValueText.text = "0/10";

            for (int i = 0; i < dossierCards.Count; i++)
            {
                var w = dossierCards[i];
                if (w.Root == null) continue;
                bool activeSlot = i < castaways.Count;
                w.Root.SetActive(activeSlot);
                if (!activeSlot) continue;

                var c = castaways[i];
                bool isTurn = i == currentTurnIndex;
                if (w.LeftAccent != null) w.LeftAccent.color = c.Color;
                if (w.Portrait != null && c.Role?.PortraitSprite != null) w.Portrait.sprite = c.Role.PortraitSprite;
                if (w.NameText != null)
                {
                    string tag = c.IsAi ? "<color=#60A5FA>[BOT]</color>" : "<color=#34D399>[HUMAN]</color>";
                    w.NameText.text = $"{(isTurn ? "▶ " : "")}{c.Name} {tag}";
                    w.NameText.color = c.Color;
                }
                if (w.RoleText != null) w.RoleText.text = c.Role?.DisplayName.ToUpper() ?? "";
                if (w.PointsText != null) w.PointsText.text = $"{c.Points} PTS";
                if (w.EnergyFill != null) w.EnergyFill.fillAmount = c.Energy / 10f;
                if (w.EnergyText != null) w.EnergyText.text = $"{c.Energy}/10";
                if (w.ParadoxFill != null) w.ParadoxFill.fillAmount = c.Paradox / 5f;
                if (w.ParadoxText != null) w.ParadoxText.text = $"{c.Paradox}/5";
                if (w.EraCluesText != null) w.EraCluesText.text = $"Era: {FormatEraShort(c.CurrentEra)}   •   Clues: 0";
            }

            // Update Board Pawns
            for (int i = 0; i < playerPawns.Count; i++)
            {
                var pawn = playerPawns[i];
                if (pawn.Rect == null) continue;
                bool activeSlot = i < castaways.Count;
                pawn.Rect.gameObject.SetActive(activeSlot);
                if (!activeSlot) continue;

                var c = castaways[i];
                var tiles = WebMapLayoutCatalog.GetEraTiles(c.CurrentEra);
                if (tiles.Length > 0)
                {
                    var coord = tiles[Mathf.Clamp(c.TileIndex, 0, tiles.Length - 1)];
                    Vector2 anchor = new Vector2(coord.XPercent / 100f, 1f - (coord.YPercent / 100f));
                    pawn.Rect.anchorMin = anchor;
                    pawn.Rect.anchorMax = anchor;
                    pawn.Rect.anchoredPosition = new Vector2((i - 1.5f) * 5f, 8f);
                }

                if (pawn.Portrait != null && c.Role?.PortraitSprite != null) pawn.Portrait.sprite = c.Role.PortraitSprite;
                if (pawn.Pedestal != null) pawn.Pedestal.color = c.Color;
                if (pawn.BadgeText != null) pawn.BadgeText.text = $"P{i + 1}";
            }

            // Active Turn Panel
            var active = GetActiveCastaway();
            if (active != null)
            {
                if (activeTurnAccent != null) activeTurnAccent.color = active.Color;
                if (activeTurnPortrait != null && active.Role?.PortraitSprite != null) activeTurnPortrait.sprite = active.Role.PortraitSprite;
                if (activeTurnNameText != null)
                {
                    activeTurnNameText.text = active.Name;
                    activeTurnNameText.color = active.Color;
                }
                if (activeTurnLocationText != null)
                {
                    activeTurnLocationText.text = $"Location: <b>{active.CurrentEra.GetDisplayName()}</b> (Tile #{active.TileIndex})";
                }
                if (roleSkillButtonText != null)
                {
                    roleSkillButtonText.text = active.Role != null ? active.Role.ActiveName : "Role Skill";
                }
            }

            RefreshHandPanel();
        }

        private void RefreshHandPanel()
        {
            var active = GetActiveCastaway();
            if (active == null) return;

            if (viewingOwnerText != null)
            {
                viewingOwnerText.text = $"Viewing: <b>{active.Name}</b> ({active.Role?.DisplayName})";
                viewingOwnerText.color = active.Color;
            }

            if (handContentText == null) return;

            switch (activeHandTab)
            {
                case 0:
                    handContentText.text =
                        $"<color=#E8C547><b>Assigned Temporal Mission ({active.Role?.DisplayName})</b></color>\n" +
                        $"Gather <b>3 related Clue Cards</b>, acquire the displaced relic at an Artifact Space, and return it to its rightful timeline.\n" +
                        $"<i>Passive: {active.Role?.PassiveName} — {active.Role?.PassiveDescription}</i>";
                    break;
                case 1:
                    handContentText.text =
                        "<color=#4A90D9><b>Excavated Clue Cards (0)</b></color>\n" +
                        "Land on blue Clue Spaces (?) across the 4 eras to uncover hints and filter out Decoy Cards.";
                    break;
                case 2:
                    handContentText.text =
                        "<color=#B44ADE><b>Recovered Artifacts (0)</b></color>\n" +
                        "Once you hold 3 matching clues, visit an Artifact Pedestal (A) to claim the relic and return it to its home era.";
                    break;
            }
        }

        private RuntimeCastaway GetActiveCastaway()
        {
            if (castaways.Count == 0) return null;
            return castaways[Mathf.Clamp(currentTurnIndex, 0, castaways.Count - 1)];
        }

        private void AppendChronicle(string speaker, string message)
        {
            if (chronicleLogText == null) return;
            if (chronicleBuffer.Length > 0) chronicleBuffer.Insert(0, "\n");
            chronicleBuffer.Insert(0, $"<color=#E8C547>[{speaker}]</color> {message}");
            if (chronicleBuffer.Length > 1200) chronicleBuffer.Length = 1200;
            chronicleLogText.text = chronicleBuffer.ToString();
        }

        private void UpdateAudioLabel(bool muted)
        {
            if (audioButtonText != null) audioButtonText.text = muted ? "Audio Off" : "Audio On";
        }

        private static string FormatEraShort(EraType era)
        {
            switch (era)
            {
                case EraType.SpanishEra: return "Spanish";
                case EraType.AmericanEra: return "American";
                case EraType.JapaneseEra: return "Japanese";
                case EraType.MythLegendEra: return "Myth";
                default: return era.ToString();
            }
        }

        private static void PlayClick()
        {
            PanahonAudioManager.Instance?.PlayButtonClick();
        }
    }
}
