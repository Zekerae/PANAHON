using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Panahon.Core;
using Panahon.Data;

namespace Panahon.UI.MainMenu
{
    [Serializable]
    public class CustomLobbySlotWidgets
    {
        public GameObject Root;
        public Image AccentBorder;
        public Image PortraitImage;
        public Text SlotHeaderText;
        public Text BadgeText;
        public Image BadgeBackground;
        public Dropdown SlotTypeDropdown;
        public InputField PlayerNameInput;
        public Dropdown AiDifficultyDropdown;
        public Dropdown RoleDropdown;
        public Text AbilitiesSummaryText;
        public GameObject ActiveBodyGroup;
        public GameObject ClosedBodyGroup;
    }

    /// <summary>
    /// Warcraft-III style Custom Game / Solo vs. Bots / Pass & Play lobby migrated from main.js.
    /// </summary>
    public class CustomLobbyUI : MonoBehaviour
    {
        [Header("Presets")]
        [SerializeField] private Button preset1v3Button;
        [SerializeField] private Button preset2v2Button;
        [SerializeField] private Button preset4HumanButton;
        [SerializeField] private Button presetShuffleButton;

        [Header("Role Portraits")]
        [SerializeField] private List<Sprite> rolePortraits = new List<Sprite>();

        [Header("Slot Widgets (4)")]
        [SerializeField] private List<CustomLobbySlotWidgets> slotWidgets = new List<CustomLobbySlotWidgets>();

        [Header("Footer Actions")]
        [SerializeField] private Text activeCastawaysCountText;
        [SerializeField] private Button backButton;
        [SerializeField] private Button switchToOnlineButton;
        [SerializeField] private Button launchMissionButton;
        [SerializeField] private Text launchMissionButtonText;

        public event Action OnBackRequested;
        public event Action OnSwitchToOnlineRequested;
        public event Action<List<LobbySlotConfig>> OnLaunchMissionRequested;

        private readonly List<LobbySlotConfig> slots = new List<LobbySlotConfig>(4);
        private bool isRefreshing;

        private void Awake()
        {
            InitializeDefault1v3();
        }

        private void Start()
        {
            BindEvents();
            RefreshUI();
        }

        public void SetRolePortraits(List<Sprite> sprites)
        {
            rolePortraits = sprites ?? new List<Sprite>();
            RefreshUI();
        }

        public void ApplySoloVsBotsPreset()
        {
            InitializeDefault1v3();
            RefreshUI();
        }

        private void InitializeDefault1v3()
        {
            slots.Clear();
            slots.Add(new LobbySlotConfig { SlotIndex = 0, SlotType = LobbySlotType.Human, PlayerName = "Player 1", RoleId = CastawayRoleId.Historian, Difficulty = AIDifficulty.Normal });
            slots.Add(new LobbySlotConfig { SlotIndex = 1, SlotType = LobbySlotType.AI, PlayerName = "Bot Explorer", RoleId = CastawayRoleId.Explorer, Difficulty = AIDifficulty.Normal });
            slots.Add(new LobbySlotConfig { SlotIndex = 2, SlotType = LobbySlotType.AI, PlayerName = "Bot Guardian", RoleId = CastawayRoleId.Guardian, Difficulty = AIDifficulty.Normal });
            slots.Add(new LobbySlotConfig { SlotIndex = 3, SlotType = LobbySlotType.AI, PlayerName = "Bot Strategist", RoleId = CastawayRoleId.Strategist, Difficulty = AIDifficulty.Normal });
        }

        private void BindEvents()
        {
            if (preset1v3Button != null)
            {
                preset1v3Button.onClick.AddListener(() =>
                {
                    PlayClick();
                    slots[0] = new LobbySlotConfig { SlotIndex = 0, SlotType = LobbySlotType.Human, PlayerName = "Player 1", RoleId = CastawayRoleId.Explorer, Difficulty = AIDifficulty.Normal };
                    slots[1] = new LobbySlotConfig { SlotIndex = 1, SlotType = LobbySlotType.AI, PlayerName = "Bot Magellan", RoleId = CastawayRoleId.Historian, Difficulty = AIDifficulty.Normal };
                    slots[2] = new LobbySlotConfig { SlotIndex = 2, SlotType = LobbySlotType.AI, PlayerName = "Bot Rizal", RoleId = CastawayRoleId.Guardian, Difficulty = AIDifficulty.Normal };
                    slots[3] = new LobbySlotConfig { SlotIndex = 3, SlotType = LobbySlotType.AI, PlayerName = "Bot Luna", RoleId = CastawayRoleId.Strategist, Difficulty = AIDifficulty.Normal };
                    RefreshUI();
                });
            }

            if (preset2v2Button != null)
            {
                preset2v2Button.onClick.AddListener(() =>
                {
                    PlayClick();
                    slots[0] = new LobbySlotConfig { SlotIndex = 0, SlotType = LobbySlotType.Human, PlayerName = "Player 1", RoleId = CastawayRoleId.Explorer, Difficulty = AIDifficulty.Normal };
                    slots[1] = new LobbySlotConfig { SlotIndex = 1, SlotType = LobbySlotType.Human, PlayerName = "Player 2", RoleId = CastawayRoleId.Historian, Difficulty = AIDifficulty.Normal };
                    slots[2] = new LobbySlotConfig { SlotIndex = 2, SlotType = LobbySlotType.AI, PlayerName = "Bot Rizal", RoleId = CastawayRoleId.Guardian, Difficulty = AIDifficulty.Normal };
                    slots[3] = new LobbySlotConfig { SlotIndex = 3, SlotType = LobbySlotType.AI, PlayerName = "Bot Luna", RoleId = CastawayRoleId.Strategist, Difficulty = AIDifficulty.Normal };
                    RefreshUI();
                });
            }

            if (preset4HumanButton != null)
            {
                preset4HumanButton.onClick.AddListener(() =>
                {
                    PlayClick();
                    slots[0] = new LobbySlotConfig { SlotIndex = 0, SlotType = LobbySlotType.Human, PlayerName = "Player 1", RoleId = CastawayRoleId.Explorer, Difficulty = AIDifficulty.Normal };
                    slots[1] = new LobbySlotConfig { SlotIndex = 1, SlotType = LobbySlotType.Human, PlayerName = "Player 2", RoleId = CastawayRoleId.Historian, Difficulty = AIDifficulty.Normal };
                    slots[2] = new LobbySlotConfig { SlotIndex = 2, SlotType = LobbySlotType.Human, PlayerName = "Player 3", RoleId = CastawayRoleId.Guardian, Difficulty = AIDifficulty.Normal };
                    slots[3] = new LobbySlotConfig { SlotIndex = 3, SlotType = LobbySlotType.Human, PlayerName = "Player 4", RoleId = CastawayRoleId.Strategist, Difficulty = AIDifficulty.Normal };
                    RefreshUI();
                });
            }

            if (presetShuffleButton != null)
            {
                presetShuffleButton.onClick.AddListener(() =>
                {
                    PlayClick();
                    List<CastawayRoleId> shuffled = new List<CastawayRoleId>
                    {
                        CastawayRoleId.Historian, CastawayRoleId.Explorer, CastawayRoleId.Guardian, CastawayRoleId.Strategist
                    };
                    for (int i = shuffled.Count - 1; i > 0; i--)
                    {
                        int swapIdx = UnityEngine.Random.Range(0, i + 1);
                        (shuffled[i], shuffled[swapIdx]) = (shuffled[swapIdx], shuffled[i]);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        slots[i].RoleId = shuffled[i];
                        if (slots[i].SlotType == LobbySlotType.AI)
                        {
                            slots[i].PlayerName = CastawayRoleCatalog.BotNames[i];
                        }
                    }
                    RefreshUI();
                });
            }

            for (int i = 0; i < slotWidgets.Count && i < 4; i++)
            {
                int idx = i;
                var w = slotWidgets[i];

                if (w.SlotTypeDropdown != null)
                {
                    w.SlotTypeDropdown.onValueChanged.AddListener(val =>
                    {
                        if (isRefreshing) return;
                        PlayClick();
                        var newType = (LobbySlotType)val;
                        slots[idx].SlotType = newType;
                        if (newType == LobbySlotType.AI && (string.IsNullOrWhiteSpace(slots[idx].PlayerName) || slots[idx].PlayerName.StartsWith("Player")))
                        {
                            slots[idx].PlayerName = CastawayRoleCatalog.BotNames[idx];
                        }
                        else if (newType == LobbySlotType.Human && (string.IsNullOrWhiteSpace(slots[idx].PlayerName) || slots[idx].PlayerName.StartsWith("Bot")))
                        {
                            slots[idx].PlayerName = $"Player {idx + 1}";
                        }
                        RefreshUI();
                    });
                }

                if (w.PlayerNameInput != null)
                {
                    w.PlayerNameInput.onValueChanged.AddListener(val =>
                    {
                        if (isRefreshing) return;
                        slots[idx].PlayerName = val;
                    });
                }

                if (w.AiDifficultyDropdown != null)
                {
                    w.AiDifficultyDropdown.onValueChanged.AddListener(val =>
                    {
                        if (isRefreshing) return;
                        slots[idx].Difficulty = (AIDifficulty)val;
                    });
                }

                if (w.RoleDropdown != null)
                {
                    w.RoleDropdown.onValueChanged.AddListener(val =>
                    {
                        if (isRefreshing) return;
                        PlayClick();
                        slots[idx].RoleId = (CastawayRoleId)val;
                        RefreshUI();
                    });
                }
            }

            if (backButton != null)
            {
                backButton.onClick.AddListener(() =>
                {
                    PlayClick();
                    OnBackRequested?.Invoke();
                });
            }

            if (switchToOnlineButton != null)
            {
                switchToOnlineButton.onClick.AddListener(() =>
                {
                    PlayClick();
                    OnSwitchToOnlineRequested?.Invoke();
                });
            }

            if (launchMissionButton != null)
            {
                launchMissionButton.onClick.AddListener(() =>
                {
                    PlayClick();
                    OnLaunchMissionRequested?.Invoke(slots);
                });
            }
        }

        public void RefreshUI()
        {
            isRefreshing = true;
            int activeCount = 0;

            for (int i = 0; i < slotWidgets.Count && i < slots.Count; i++)
            {
                var w = slotWidgets[i];
                var s = slots[i];
                bool isClosed = s.SlotType == LobbySlotType.Closed;
                bool isAi = s.SlotType == LobbySlotType.AI;
                if (!isClosed) activeCount++;

                var role = CastawayRoleCatalog.GetRole(s.RoleId);
                Color slotColor = isClosed ? new Color(0.35f, 0.38f, 0.44f) : CastawayRoleCatalog.PlayerSlotColors[i];

                if (w.AccentBorder != null) w.AccentBorder.color = slotColor;
                if (w.SlotHeaderText != null)
                {
                    w.SlotHeaderText.text = isClosed ? $"SLOT {i + 1} • CLOSED" : $"SLOT {i + 1}";
                    w.SlotHeaderText.color = slotColor;
                }

                if (w.BadgeText != null)
                {
                    w.BadgeText.text = isClosed ? "CLOSED" : (isAi ? "BOT" : "HUMAN");
                    w.BadgeText.color = isClosed ? new Color(0.75f, 0.75f, 0.78f) : (isAi ? new Color(0.38f, 0.65f, 0.98f) : new Color(0.20f, 0.83f, 0.60f));
                }

                if (w.BadgeBackground != null)
                {
                    w.BadgeBackground.color = isClosed
                        ? new Color(0.2f, 0.22f, 0.25f, 0.5f)
                        : (isAi ? new Color(0.23f, 0.51f, 0.96f, 0.2f) : new Color(0.06f, 0.73f, 0.51f, 0.2f));
                }

                if (w.SlotTypeDropdown != null) w.SlotTypeDropdown.value = (int)s.SlotType;
                if (w.ActiveBodyGroup != null) w.ActiveBodyGroup.SetActive(!isClosed);
                if (w.ClosedBodyGroup != null) w.ClosedBodyGroup.SetActive(isClosed);

                if (!isClosed)
                {
                    if (w.PlayerNameInput != null) w.PlayerNameInput.text = s.PlayerName;
                    if (w.AiDifficultyDropdown != null)
                    {
                        w.AiDifficultyDropdown.gameObject.SetActive(isAi);
                        w.AiDifficultyDropdown.value = (int)s.Difficulty;
                    }
                    if (w.RoleDropdown != null) w.RoleDropdown.value = (int)s.RoleId;

                    if (w.PortraitImage != null)
                    {
                        int roleIdx = (int)s.RoleId;
                        if (rolePortraits != null && roleIdx >= 0 && roleIdx < rolePortraits.Count && rolePortraits[roleIdx] != null)
                        {
                            w.PortraitImage.sprite = rolePortraits[roleIdx];
                            w.PortraitImage.color = Color.white;
                        }
                    }

                    if (w.AbilitiesSummaryText != null)
                    {
                        w.AbilitiesSummaryText.text =
                            $"<color=#E8C547><b>Active:</b></color> {role.ActiveName}  •  <color=#8BE9FD><b>Passive:</b></color> {role.PassiveName}";
                    }
                }
            }

            if (activeCastawaysCountText != null)
            {
                activeCastawaysCountText.text = $"Active Castaways: <color=#E8C547><b>{activeCount} / 4</b></color>";
            }

            if (launchMissionButton != null)
            {
                launchMissionButton.interactable = activeCount > 0;
            }

            if (launchMissionButtonText != null)
            {
                launchMissionButtonText.text = $"LAUNCH MISSION ({activeCount} CASTAWAY{(activeCount == 1 ? "" : "S")})";
            }

            isRefreshing = false;
        }

        private static void PlayClick()
        {
            PanahonAudioManager.Instance?.PlayButtonClick();
        }
    }
}
