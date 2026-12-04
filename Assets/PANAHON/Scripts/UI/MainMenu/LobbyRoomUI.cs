using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Panahon.Core;
using Panahon.Data;
using Panahon.Networking;

namespace Panahon.UI.MainMenu
{
    public class LobbyRoomUI : MonoBehaviour
    {
        [Header("Mode & Pre-Room Setup")]
        [SerializeField] private GameObject setupPanel;
        [SerializeField] private GameObject waitingRoomPanel;
        [SerializeField] private Button hostMissionTabButton;
        [SerializeField] private Button joinAnomalyTabButton;
        [SerializeField] private InputField onlineNameInput;
        [SerializeField] private GameObject joinCodeContainer;
        [SerializeField] private InputField joinRoomCodeInput;
        [SerializeField] private Button connectRoomButton;
        [SerializeField] private Text connectRoomButtonText;
        [SerializeField] private Button backToMenuButton;
        [SerializeField] private Button closeXButton;
        [SerializeField] private Button switchToLocalButton;

        [Header("Room Info")]
        [SerializeField] private Text roomCodeText;
        [SerializeField] private Button copyCodeButton;
        [SerializeField] private Text connectionStatusText;
        [SerializeField] private Text connectedCrewHeaderText;

        [Header("Player Slots (4)")]
        [SerializeField] private List<Text> slotNameTexts = new List<Text>();
        [SerializeField] private List<Text> slotCharacterTexts = new List<Text>();
        [SerializeField] private List<Image> slotReadyBanners = new List<Image>();

        [Header("Character Selection Grid (6 Operative Archetypes)")]
        [SerializeField] private Button selectMateoButton;
        [SerializeField] private Button selectTalaButton;
        [SerializeField] private Button selectAndresButton;
        [SerializeField] private Button selectMayaButton;
        [SerializeField] private Button selectRogueButton;
        [SerializeField] private Button selectChronomancerButton;
        [SerializeField] private List<Image> roleCardHighlights = new List<Image>();

        [Header("Crew Comms (Lobby Chat)")]
        [SerializeField] private Text chatLogText;
        [SerializeField] private InputField chatInputField;
        [SerializeField] private Button chatSendButton;
        [SerializeField] private List<Button> quickChipButtons = new List<Button>();

        [Header("Actions")]
        [SerializeField] private Button readyButton;
        [SerializeField] private Text readyButtonText;
        [SerializeField] private Button startGameButton;
        [SerializeField] private Button leaveRoomButton;

        public event Action OnBackRequested;
        public event Action OnSwitchToLocalRequested;
        public event Action<string> OnToastRequested;

        private bool isJoinSubMode;
        private int selectedRoleIndex = 0;
        private readonly StringBuilder chatBuffer = new StringBuilder();

        private void Start()
        {
            BindActions();

            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.OnRoomJoined += HandleRoomJoined;
                NetworkManager.Instance.OnRoomLeft += HandleRoomLeft;
                NetworkManager.Instance.OnSlotsUpdated += UpdateSlotDisplays;
                NetworkManager.Instance.OnStatusMessage += HandleStatusMessage;

                if (!string.IsNullOrEmpty(NetworkManager.Instance.CurrentRoomCode))
                {
                    HandleRoomJoined(NetworkManager.Instance.CurrentRoomCode);
                }
            }

            ShowPreRoomSetup(false);
        }

        private void OnDestroy()
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.OnRoomJoined -= HandleRoomJoined;
                NetworkManager.Instance.OnRoomLeft -= HandleRoomLeft;
                NetworkManager.Instance.OnSlotsUpdated -= UpdateSlotDisplays;
                NetworkManager.Instance.OnStatusMessage -= HandleStatusMessage;
            }
        }

        private void BindActions()
        {
            if (hostMissionTabButton != null) hostMissionTabButton.onClick.AddListener(() => { PlayClick(); ShowPreRoomSetup(false); });
            if (joinAnomalyTabButton != null) joinAnomalyTabButton.onClick.AddListener(() => { PlayClick(); ShowPreRoomSetup(true); });
            if (connectRoomButton != null) connectRoomButton.onClick.AddListener(OnConnectRoomClicked);
            if (backToMenuButton != null) backToMenuButton.onClick.AddListener(() => { PlayClick(); OnBackRequested?.Invoke(); });
            if (closeXButton != null) closeXButton.onClick.AddListener(() => { PlayClick(); OnBackRequested?.Invoke(); });
            if (switchToLocalButton != null) switchToLocalButton.onClick.AddListener(() => { PlayClick(); OnSwitchToLocalRequested?.Invoke(); });

            if (selectMateoButton != null) selectMateoButton.onClick.AddListener(() => OnCharacterClicked(0));
            if (selectTalaButton != null) selectTalaButton.onClick.AddListener(() => OnCharacterClicked(1));
            if (selectAndresButton != null) selectAndresButton.onClick.AddListener(() => OnCharacterClicked(2));
            if (selectMayaButton != null) selectMayaButton.onClick.AddListener(() => OnCharacterClicked(3));
            if (selectRogueButton != null) selectRogueButton.onClick.AddListener(() => OnCharacterClicked(4));
            if (selectChronomancerButton != null) selectChronomancerButton.onClick.AddListener(() => OnCharacterClicked(5));

            if (readyButton != null) readyButton.onClick.AddListener(OnReadyClicked);
            if (startGameButton != null) startGameButton.onClick.AddListener(OnStartGameClicked);
            if (leaveRoomButton != null) leaveRoomButton.onClick.AddListener(OnLeaveRoomClicked);
            if (copyCodeButton != null) copyCodeButton.onClick.AddListener(OnCopyCodeClicked);

            if (chatSendButton != null) chatSendButton.onClick.AddListener(OnSendChatClicked);
            if (chatInputField != null)
            {
                chatInputField.onSubmit.AddListener(_ => OnSendChatClicked());
            }

            if (quickChipButtons != null)
            {
                foreach (var chip in quickChipButtons)
                {
                    if (chip == null) continue;
                    var chipRef = chip;
                    chip.onClick.AddListener(() =>
                    {
                        PlayClick();
                        var txt = chipRef.GetComponentInChildren<Text>();
                        if (txt != null) AppendChatMessage(GetPlayerDisplayName(), txt.text);
                    });
                }
            }
        }

        public void OpenLobbySetup(bool joinMode = false)
        {
            if (NetworkManager.Instance != null && !string.IsNullOrEmpty(NetworkManager.Instance.CurrentRoomCode))
            {
                ShowWaitingRoom();
            }
            else
            {
                ShowPreRoomSetup(joinMode);
            }
        }

        public void ShowPreRoomSetup(bool joinMode)
        {
            isJoinSubMode = joinMode;
            if (setupPanel != null) setupPanel.SetActive(true);
            if (waitingRoomPanel != null) waitingRoomPanel.SetActive(false);

            if (joinCodeContainer != null) joinCodeContainer.SetActive(isJoinSubMode);
            if (connectRoomButtonText != null)
            {
                connectRoomButtonText.text = isJoinSubMode ? "JOIN ROOM" : "CREATE ROOM";
            }

            SetSubTabVisual(hostMissionTabButton, !isJoinSubMode);
            SetSubTabVisual(joinAnomalyTabButton, isJoinSubMode);
            UpdateRoleHighlight();
        }

        private static void SetSubTabVisual(Button tabBtn, bool active)
        {
            if (tabBtn == null) return;
            var img = tabBtn.GetComponent<Image>();
            var outline = tabBtn.GetComponent<Outline>();
            var txt = tabBtn.GetComponentInChildren<Text>();
            if (img != null) img.color = active ? new Color(0.91f, 0.77f, 0.28f, 0.18f) : new Color(1f, 1f, 1f, 0.05f);
            if (outline != null) outline.effectColor = active ? new Color(0.91f, 0.77f, 0.28f, 0.9f) : new Color(1f, 1f, 1f, 0.14f);
            if (txt != null) txt.color = active ? new Color(0.91f, 0.77f, 0.28f, 1f) : new Color(0.627f, 0.596f, 0.533f, 1f);
        }

        private void ShowWaitingRoom()
        {
            if (setupPanel != null) setupPanel.SetActive(false);
            if (waitingRoomPanel != null) waitingRoomPanel.SetActive(true);
        }

        private void OnConnectRoomClicked()
        {
            PlayClick();
            if (NetworkManager.Instance == null) return;

            if (isJoinSubMode)
            {
                string code = joinRoomCodeInput != null ? joinRoomCodeInput.text.Trim().ToUpper() : "";
                if (string.IsNullOrEmpty(code))
                {
                    OnToastRequested?.Invoke("Enter a Room Code to join an Anomaly!");
                    HandleStatusMessage("Please enter a Room Code.");
                    return;
                }
                NetworkManager.Instance.JoinRoom(code);
            }
            else
            {
                NetworkManager.Instance.HostRoom();
            }
        }

        private void HandleRoomJoined(string roomCode)
        {
            ShowWaitingRoom();

            if (roomCodeText != null)
            {
                roomCodeText.text = $"ANOMALY SYNC CODE: <color=#E8C547><b>{roomCode}</b></color>";
            }

            if (startGameButton != null)
            {
                startGameButton.gameObject.SetActive(NetworkManager.Instance != null && NetworkManager.Instance.IsHost);
            }

            if (NetworkManager.Instance != null)
            {
                if (NetworkManager.Instance.LocalPlayer != null && !string.IsNullOrWhiteSpace(GetPlayerDisplayName()))
                {
                    NetworkManager.Instance.LocalPlayer.PlayerName = GetPlayerDisplayName();
                }
                NetworkManager.Instance.SelectCharacter(selectedRoleIndex);
            }

            chatBuffer.Clear();
            AppendChatMessage("SYSTEM", $"Connected to Room {roomCode}. Crew Comms Online.");
            OnToastRequested?.Invoke($"Connected to Room {roomCode}");
        }

        private void HandleRoomLeft()
        {
            ShowPreRoomSetup(isJoinSubMode);
        }

        private void UpdateSlotDisplays(List<NetworkPlayerSlot> slots)
        {
            int occupiedCount = 0;
            for (int i = 0; i < 4; i++)
            {
                if (i < slots.Count)
                {
                    var slot = slots[i];
                    if (slot.IsOccupied) occupiedCount++;

                    if (slotNameTexts != null && i < slotNameTexts.Count && slotNameTexts[i] != null)
                    {
                        string hostTag = slot.IsHost ? " [HOST]" : "";
                        string localTag = slot.IsLocal ? " (YOU)" : "";
                        slotNameTexts[i].text = slot.IsOccupied ? $"{slot.PlayerName}{hostTag}{localTag}" : $"<i>Slot {i + 1}: Open / Waiting...</i>";
                    }

                    if (slotCharacterTexts != null && i < slotCharacterTexts.Count && slotCharacterTexts[i] != null)
                    {
                        slotCharacterTexts[i].text = slot.SelectedCharacterIndex >= 0
                            ? CastawayRoleCatalog.GetRole(slot.SelectedCharacterIndex).DisplayName
                            : "No Role Selected";
                    }

                    if (slotReadyBanners != null && i < slotReadyBanners.Count && slotReadyBanners[i] != null)
                    {
                        slotReadyBanners[i].color = slot.IsReady
                            ? new Color(0.18f, 0.80f, 0.44f, 0.85f)
                            : (slot.IsOccupied ? new Color(0.91f, 0.77f, 0.28f, 0.55f) : new Color(0.20f, 0.22f, 0.28f, 0.45f));
                    }
                }
            }

            if (connectedCrewHeaderText != null)
            {
                connectedCrewHeaderText.text = $"CONNECTED CREW ({occupiedCount}/4)";
            }

            if (NetworkManager.Instance != null && NetworkManager.Instance.LocalPlayer != null && readyButtonText != null)
            {
                readyButtonText.text = NetworkManager.Instance.LocalPlayer.IsReady ? "<b>UNREADY</b>" : "<b>READY UP</b>";
            }
        }

        private void OnCharacterClicked(int characterIndex)
        {
            PlayClick();
            selectedRoleIndex = Mathf.Clamp(characterIndex, 0, CastawayRoleCatalog.AllRoles.Count - 1);
            UpdateRoleHighlight();

            if (NetworkManager.Instance != null && NetworkManager.Instance.CurrentState == NetworkState.InRoom)
            {
                NetworkManager.Instance.SelectCharacter(selectedRoleIndex);
            }
        }

        private void UpdateRoleHighlight()
        {
            if (roleCardHighlights == null) return;
            for (int i = 0; i < roleCardHighlights.Count; i++)
            {
                if (roleCardHighlights[i] == null) continue;
                bool selected = i == selectedRoleIndex;
                var role = CastawayRoleCatalog.GetRole(i);
                roleCardHighlights[i].color = selected
                    ? new Color(role.ThemeColor.r, role.ThemeColor.g, role.ThemeColor.b, 0.35f)
                    : new Color(1f, 1f, 1f, 0.06f);
            }
        }

        private void OnReadyClicked()
        {
            PlayClick();
            NetworkManager.Instance?.ToggleReady();
        }

        private void OnStartGameClicked()
        {
            PlayClick();
            NetworkManager.Instance?.StartGame();
        }

        private void OnLeaveRoomClicked()
        {
            PlayClick();
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.LeaveRoom();
            }
            else
            {
                ShowPreRoomSetup(isJoinSubMode);
            }
        }

        private void OnCopyCodeClicked()
        {
            PlayClick();
            if (NetworkManager.Instance != null && !string.IsNullOrEmpty(NetworkManager.Instance.CurrentRoomCode))
            {
                GUIUtility.systemCopyBuffer = NetworkManager.Instance.CurrentRoomCode;
                HandleStatusMessage("Room code copied to clipboard!");
                OnToastRequested?.Invoke($"Copied code: {NetworkManager.Instance.CurrentRoomCode}");
            }
        }

        private void OnSendChatClicked()
        {
            if (chatInputField == null) return;
            string msg = chatInputField.text.Trim();
            if (string.IsNullOrEmpty(msg)) return;

            PlayClick();
            AppendChatMessage(GetPlayerDisplayName(), msg);
            chatInputField.text = "";
            chatInputField.ActivateInputField();
        }

        private void AppendChatMessage(string sender, string text)
        {
            if (chatLogText == null) return;
            string time = DateTime.Now.ToString("HH:mm");
            string line = sender == "SYSTEM"
                ? $"<color=#8BE9FD>[{time}] {text}</color>"
                : $"<color=#E8C547><b>{sender}</b></color> <color=#7A7688>[{time}]</color>: {text}";

            if (chatBuffer.Length > 0) chatBuffer.AppendLine();
            chatBuffer.Append(line);
            chatLogText.text = chatBuffer.ToString();
        }

        private string GetPlayerDisplayName()
        {
            if (onlineNameInput != null && !string.IsNullOrWhiteSpace(onlineNameInput.text))
            {
                return onlineNameInput.text.Trim();
            }
            return "Temporal Castaway";
        }

        private void HandleStatusMessage(string msg)
        {
            if (connectionStatusText != null)
            {
                connectionStatusText.text = msg;
            }
        }

        private static void PlayClick()
        {
            PanahonAudioManager.Instance?.PlayButtonClick();
        }
    }
}
