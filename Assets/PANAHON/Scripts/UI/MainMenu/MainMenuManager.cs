using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Panahon.Networking;
using Panahon.Core;
using Panahon.Data;

namespace Panahon.UI.MainMenu
{
    public class MainMenuManager : MonoBehaviour
    {
        [Header("Main Menu Root Panels")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject joinRoomDialogPanel;
        [SerializeField] private CustomLobbyUI customLobbyUI;
        [SerializeField] private LobbyRoomUI lobbyRoomUI;
        [SerializeField] private SettingsManager settingsManager;
        [SerializeField] private HowToPlayUI howToPlayUI;
        [SerializeField] private GameObject gameBoardCanvas;
        [SerializeField] private GameObject missionPreviewModal;
        [SerializeField] private Text missionPreviewBodyText;
        [SerializeField] private Button missionPreviewCloseButton;
        [SerializeField] private ToastNotificationUI toastNotification;

        [Header("Main Menu Buttons")]
        [SerializeField] private Button playSoloButton;
        [SerializeField] private Button customGameButton;
        [SerializeField] private Button onlineMultiplayerButton;
        [SerializeField] private Button hostGameButton;
        [SerializeField] private Button joinGameButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button howToPlayButton;
        [SerializeField] private Button audioToggleButton;
        [SerializeField] private Text audioToggleText;
        [SerializeField] private Button quitGameButton;

        [Header("Join Room Dialog")]
        [SerializeField] private InputField roomCodeInputField;
        [SerializeField] private Button confirmJoinButton;
        [SerializeField] private Button cancelJoinButton;

        [Header("Status & Feedback")]
        [SerializeField] private Text notificationBannerText;

        private void Start()
        {
            BindButtons();

            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.OnGameStartRequested += HandleGameStartRequested;
                NetworkManager.Instance.OnStatusMessage += ShowNotification;
            }

            if (PanahonAudioManager.Instance != null)
            {
                PanahonAudioManager.Instance.OnMuteChanged += UpdateAudioToggleLabel;
                UpdateAudioToggleLabel(PanahonAudioManager.Instance.IsMuted);
            }

            ShowMainMenuScreen();
        }

        private void OnDestroy()
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.OnGameStartRequested -= HandleGameStartRequested;
                NetworkManager.Instance.OnStatusMessage -= ShowNotification;
            }

            if (PanahonAudioManager.Instance != null)
            {
                PanahonAudioManager.Instance.OnMuteChanged -= UpdateAudioToggleLabel;
            }
        }

        private void BindButtons()
        {
            if (playSoloButton != null) playSoloButton.onClick.AddListener(OnPlaySoloClicked);
            if (customGameButton != null) customGameButton.onClick.AddListener(OnCustomGameClicked);
            if (onlineMultiplayerButton != null) onlineMultiplayerButton.onClick.AddListener(OnOnlineMultiplayerClicked);
            if (hostGameButton != null) hostGameButton.onClick.AddListener(OnHostGameClicked);
            if (joinGameButton != null) joinGameButton.onClick.AddListener(OnJoinGameClicked);
            if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsClicked);
            if (howToPlayButton != null) howToPlayButton.onClick.AddListener(OnHowToPlayClicked);
            if (audioToggleButton != null) audioToggleButton.onClick.AddListener(OnAudioToggleClicked);
            if (quitGameButton != null) quitGameButton.onClick.AddListener(OnQuitClicked);

            if (confirmJoinButton != null) confirmJoinButton.onClick.AddListener(OnConfirmJoinClicked);
            if (cancelJoinButton != null) cancelJoinButton.onClick.AddListener(() =>
            {
                PlayClick();
                if (joinRoomDialogPanel != null) joinRoomDialogPanel.SetActive(false);
            });

            if (missionPreviewCloseButton != null)
            {
                missionPreviewCloseButton.onClick.AddListener(() =>
                {
                    PlayClick();
                    if (missionPreviewModal != null) missionPreviewModal.SetActive(false);
                });
            }

            if (customLobbyUI != null)
            {
                customLobbyUI.OnBackRequested += ShowMainMenuScreen;
                customLobbyUI.OnSwitchToOnlineRequested += () => OpenOnlineLobby(false);
                customLobbyUI.OnLaunchMissionRequested += HandleCustomMissionLaunch;
            }

            if (lobbyRoomUI != null)
            {
                lobbyRoomUI.OnBackRequested += ShowMainMenuScreen;
                lobbyRoomUI.OnSwitchToLocalRequested += OpenCustomLobby;
                lobbyRoomUI.OnToastRequested += msg => ShowToast("Online Lobby", msg, ToastType.Info);
            }
        }

        public void ShowMainMenuScreen()
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
            if (joinRoomDialogPanel != null) joinRoomDialogPanel.SetActive(false);
            if (customLobbyUI != null) customLobbyUI.gameObject.SetActive(false);
            if (lobbyRoomUI != null) lobbyRoomUI.gameObject.SetActive(false);
            if (settingsManager != null) settingsManager.gameObject.SetActive(false);
            if (howToPlayUI != null) howToPlayUI.gameObject.SetActive(false);
            if (missionPreviewModal != null) missionPreviewModal.SetActive(false);

            ShowNotification("");
        }

        private void OnPlaySoloClicked()
        {
            PlayClick();
            if (customLobbyUI != null)
            {
                if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
                customLobbyUI.gameObject.SetActive(true);
                customLobbyUI.ApplySoloVsBotsPreset();
                ShowToast("Solo vs. Bots", "Configured 1 Human vs. 3 AI Castaways. Customize or Launch!", ToastType.Info);
            }
            else if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.HostRoom("SOLO");
                NetworkManager.Instance.AutoFillRemainingSlotsWithAI();
                NetworkManager.Instance.StartGame();
            }
            else
            {
                LaunchGameBoard();
            }
        }

        private void OnCustomGameClicked()
        {
            PlayClick();
            OpenCustomLobby();
        }

        private void OpenCustomLobby()
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (lobbyRoomUI != null) lobbyRoomUI.gameObject.SetActive(false);
            if (customLobbyUI != null)
            {
                customLobbyUI.gameObject.SetActive(true);
                customLobbyUI.RefreshUI();
            }
        }

        private void OnOnlineMultiplayerClicked()
        {
            PlayClick();
            OpenOnlineLobby(false);
        }

        private void OpenOnlineLobby(bool joinMode)
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (customLobbyUI != null) customLobbyUI.gameObject.SetActive(false);
            if (lobbyRoomUI != null)
            {
                lobbyRoomUI.gameObject.SetActive(true);
                lobbyRoomUI.OpenLobbySetup(joinMode);
            }
        }

        private void OnHostGameClicked()
        {
            PlayClick();
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.HostRoom();
            }

            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (lobbyRoomUI != null) lobbyRoomUI.gameObject.SetActive(true);
        }

        private void OnJoinGameClicked()
        {
            PlayClick();
            if (joinRoomDialogPanel != null)
            {
                joinRoomDialogPanel.SetActive(true);
                if (roomCodeInputField != null)
                {
                    roomCodeInputField.text = "";
                    roomCodeInputField.Select();
                }
            }
        }

        private void OnConfirmJoinClicked()
        {
            PlayClick();
            string code = roomCodeInputField != null ? roomCodeInputField.text.Trim() : "";
            if (string.IsNullOrEmpty(code))
            {
                ShowNotification("Please enter a room code!");
                return;
            }

            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.JoinRoom(code);
            }

            if (joinRoomDialogPanel != null) joinRoomDialogPanel.SetActive(false);
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (lobbyRoomUI != null) lobbyRoomUI.gameObject.SetActive(true);
        }

        private void OnSettingsClicked()
        {
            PlayClick();
            if (settingsManager != null)
            {
                settingsManager.gameObject.SetActive(true);
                settingsManager.LoadSettings();
            }
        }

        private void OnHowToPlayClicked()
        {
            PlayClick();
            if (howToPlayUI != null)
            {
                howToPlayUI.gameObject.SetActive(true);
                howToPlayUI.ShowOverview();
            }
        }

        private void OnAudioToggleClicked()
        {
            if (PanahonAudioManager.Instance != null)
            {
                bool muted = PanahonAudioManager.Instance.ToggleMute();
                if (!muted) PanahonAudioManager.Instance.PlayButtonClick();
                UpdateAudioToggleLabel(muted);
                ShowToast("Audio", muted ? "Game audio muted." : "Game audio enabled.", ToastType.Info);
            }
        }

        private void UpdateAudioToggleLabel(bool muted)
        {
            if (audioToggleText != null)
            {
                audioToggleText.text = muted ? "AUDIO OFF" : "AUDIO ON";
            }
        }

        private void OnQuitClicked()
        {
            PlayClick();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void HandleCustomMissionLaunch(List<LobbySlotConfig> configuredSlots)
        {
            PanahonAudioManager.Instance?.PlayPortalWhoosh();
            PanahonSessionConfig.SetFromSlots(configuredSlots, false);

            // If a gameplay board canvas is wired in this scene, launch directly.
            if (gameBoardCanvas != null)
            {
                LaunchGameBoard();
                return;
            }

            // If SampleScene is in Build Settings, transition straight to it.
            if (Application.CanStreamedLevelBeLoaded("SampleScene"))
            {
                PanahonSessionConfig.PendingAutoLaunch = true;
                SceneManager.LoadScene("SampleScene");
                return;
            }

            // Otherwise, show the Mission Ready / Migration Status modal in the MainMenu scene.
            ShowMissionPreviewModal(configuredSlots, false, "");
        }

        private void HandleGameStartRequested()
        {
            var list = new List<LobbySlotConfig>();
            if (NetworkManager.Instance != null)
            {
                foreach (var s in NetworkManager.Instance.PlayerSlots)
                {
                    if (!s.IsOccupied) continue;
                    list.Add(new LobbySlotConfig
                    {
                        SlotIndex = s.SlotIndex,
                        SlotType = s.PlayerId.StartsWith("AI_") ? LobbySlotType.AI : LobbySlotType.Human,
                        PlayerName = s.PlayerName,
                        RoleId = (CastawayRoleId)Mathf.Clamp(s.SelectedCharacterIndex, 0, 3),
                        Difficulty = AIDifficulty.Normal
                    });
                }
            }
            PanahonSessionConfig.SetFromSlots(list, true, NetworkManager.Instance?.CurrentRoomCode ?? "");

            if (gameBoardCanvas != null)
            {
                LaunchGameBoard();
                return;
            }

            if (Application.CanStreamedLevelBeLoaded("SampleScene"))
            {
                PanahonSessionConfig.PendingAutoLaunch = true;
                SceneManager.LoadScene("SampleScene");
                return;
            }

            ShowMissionPreviewModal(list, true, NetworkManager.Instance?.CurrentRoomCode ?? "");
        }

        private void ShowMissionPreviewModal(List<LobbySlotConfig> activeList, bool isOnline, string roomCode)
        {
            if (missionPreviewModal == null)
            {
                ShowToast("Chrono Shift Engaged", "Crew configured! Board gameplay migration coming next.", ToastType.Success);
                return;
            }

            if (missionPreviewBodyText != null)
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine(isOnline
                    ? $"<color=#E8C547><b>Online Mission Ready (Room: {roomCode})</b></color>"
                    : "<color=#E8C547><b>Local / Solo Mission Ready</b></color>");
                sb.AppendLine();
                sb.AppendLine("<b>Configured Castaway Roster:</b>");
                foreach (var s in activeList)
                {
                    if (s.SlotType == LobbySlotType.Closed) continue;
                    var role = CastawayRoleCatalog.GetRole(s.RoleId);
                    string tag = s.SlotType == LobbySlotType.AI ? $"BOT ({s.Difficulty})" : "HUMAN";
                    sb.AppendLine($"• Slot {s.SlotIndex + 1} [{tag}]: <b>{s.PlayerName}</b> — <color=#8BE9FD>{role.DisplayName}</color>");
                }
                sb.AppendLine();
                sb.AppendLine("<color=#A09888><i>Gameplay board & turn engine migration will connect here next!</i></color>");
                missionPreviewBodyText.text = sb.ToString();
            }

            missionPreviewModal.SetActive(true);
        }

        public void LaunchGameBoard()
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (customLobbyUI != null) customLobbyUI.gameObject.SetActive(false);
            if (lobbyRoomUI != null) lobbyRoomUI.gameObject.SetActive(false);
            if (settingsManager != null) settingsManager.gameObject.SetActive(false);
            if (howToPlayUI != null) howToPlayUI.gameObject.SetActive(false);
            if (missionPreviewModal != null) missionPreviewModal.SetActive(false);

            if (gameBoardCanvas != null)
            {
                gameBoardCanvas.SetActive(true);
                var webBoard = gameBoardCanvas.GetComponent<WebGameBoardController>();
                if (webBoard != null)
                {
                    webBoard.SetExternalReferences(howToPlayUI, this);
                    webBoard.InitializeFromSessionConfig();
                    return;
                }
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.InitializeGame();
            }
        }

        public void ShowNotification(string msg)
        {
            if (notificationBannerText != null)
            {
                notificationBannerText.text = msg;
            }
            Debug.Log($"[PANAHON Menu] {msg}");
        }

        public void ShowToast(string title, string message, ToastType type = ToastType.Info)
        {
            if (toastNotification != null)
            {
                toastNotification.Show(title, message, type);
            }
            ShowNotification($"{title}: {message}");
        }

        private static void PlayClick()
        {
            PanahonAudioManager.Instance?.PlayButtonClick();
        }
    }
}
