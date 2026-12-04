using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Panahon.Core;
using Panahon.Data;
using Panahon.Networking;

namespace Panahon.UI.MainMenu
{
    public class MainMenuAssetRefs
    {
        public Sprite MapBackground;
        public AudioClip BgMusic;
        public List<Sprite> RolePortraits = new List<Sprite>(4);
        public Sprite EnergyIcon;
        public Sprite ParadoxIcon;
    }

    /// <summary>
    /// Builds the complete PANAHON: Chrono Shift Main Menu, Custom Lobby, Online Lobby,
    /// Rules & Field Manual, Settings, Toast, and Audio hierarchy on a Canvas.
    /// </summary>
    public static class MainMenuUIBuilder
    {
        private static readonly Color BgDark = new Color(0.039f, 0.039f, 0.071f, 1f);
        private static readonly Color PanelDark = new Color(0.065f, 0.070f, 0.115f, 0.95f);
        private static readonly Color CardDark = new Color(0.095f, 0.105f, 0.165f, 0.96f);
        private static readonly Color GlassBg = new Color(1f, 1f, 1f, 0.06f);
        private static readonly Color GoldAccent = new Color(0.910f, 0.773f, 0.278f, 1f);
        private static readonly Color GoldBorder = new Color(0.831f, 0.627f, 0.090f, 0.45f);
        private static readonly Color TextPrimary = new Color(0.910f, 0.894f, 0.863f, 1f);
        private static readonly Color TextSecondary = new Color(0.627f, 0.596f, 0.533f, 1f);

        private static Font cachedFont;
        private static Sprite cachedRoundedRect;
        private static Sprite cachedRadialGlow;

        private static Font DefaultFont
        {
            get
            {
                if (cachedFont == null)
                {
                    cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                                 ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                return cachedFont;
            }
        }

        private static Sprite RoundedRectSprite
        {
            get
            {
                if (cachedRoundedRect == null)
                {
                    cachedRoundedRect = Resources.Load<Sprite>("UI_RoundedRect") ?? CreateRoundedRectSprite(48, 12);
                }
                return cachedRoundedRect;
            }
        }

        private static Sprite RadialGlowSprite
        {
            get
            {
                if (cachedRadialGlow == null)
                {
                    cachedRadialGlow = Resources.Load<Sprite>("UI_RadialGlow") ?? CreateRadialGlowSprite(256);
                }
                return cachedRadialGlow;
            }
        }

        public static void EnsureWorkingEventSystem()
        {
            var es = Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (es == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            }

            var standalone = es.GetComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            System.Type newModuleType = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (newModuleType != null)
            {
                if (es.GetComponent(newModuleType) == null)
                {
                    if (standalone != null) Object.DestroyImmediate(standalone);
                    es.gameObject.AddComponent(newModuleType);
                }
            }
            else if (standalone == null)
            {
                es.gameObject.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }
        }

        public static MainMenuManager BuildMenuHierarchy(Canvas canvas, GameObject gameplayHUD = null, MainMenuAssetRefs assets = null)
        {
            if (assets == null)
            {
                var manifest = Resources.Load<PanahonAssetManifest>("PanahonAssetManifest");
                if (manifest != null) assets = manifest.ToMainMenuRefs();
            }

            EnsureWorkingEventSystem();
            EnsureAudioManager(assets);
            EnsureNetworkManager();

            Transform parent = canvas.transform;

            MainMenuManager existing = parent.GetComponentInChildren<MainMenuManager>(true);
            if (existing != null)
            {
                existing.ShowMainMenuScreen();
                return existing;
            }

            GameObject menuMgrObj = new GameObject("MainMenuManager");
            menuMgrObj.transform.SetParent(parent, false);
            MainMenuManager menuMgr = menuMgrObj.AddComponent<MainMenuManager>();

            // 1. Title / Main Menu Root Panel
            GameObject mainPanel = BuildTitleScreen(parent, assets,
                out Button btnSolo, out Button btnCustom, out Button btnOnline,
                out Button btnRules, out Button btnSettings, out Button btnAudio,
                out Text audioToggleTxt, out Button btnQuit, out Text statusTxt);

            // 2. Modals & Sub-screens
            CustomLobbyUI customLobby = BuildCustomLobbyPanel(parent, assets);
            LobbyRoomUI onlineLobby = BuildOnlineLobbyPanel(parent, assets);
            GameObject joinDialog = CreateJoinRoomDialog(parent);
            SettingsManager settingsMgr = BuildSettingsModal(parent);
            HowToPlayUI fieldManual = BuildFieldManualModal(parent);
            BuildPauseMenu(parent, settingsMgr, fieldManual, allowPause: gameplayHUD != null);
            BuildMissionPreviewModal(parent, out GameObject missionModal, out Text missionBodyTxt, out Button missionCloseBtn);
            ToastNotificationUI toastUI = BuildToastBanner(parent);

            // 3. Wire MainMenuManager
            SetPrivateField(menuMgr, "mainMenuPanel", mainPanel);
            SetPrivateField(menuMgr, "joinRoomDialogPanel", joinDialog);
            SetPrivateField(menuMgr, "customLobbyUI", customLobby);
            SetPrivateField(menuMgr, "lobbyRoomUI", onlineLobby);
            SetPrivateField(menuMgr, "settingsManager", settingsMgr);
            SetPrivateField(menuMgr, "howToPlayUI", fieldManual);
            SetPrivateField(menuMgr, "gameBoardCanvas", gameplayHUD);
            SetPrivateField(menuMgr, "missionPreviewModal", missionModal);
            SetPrivateField(menuMgr, "missionPreviewBodyText", missionBodyTxt);
            SetPrivateField(menuMgr, "missionPreviewCloseButton", missionCloseBtn);
            SetPrivateField(menuMgr, "toastNotification", toastUI);

            SetPrivateField(menuMgr, "playSoloButton", btnSolo);
            SetPrivateField(menuMgr, "customGameButton", btnCustom);
            SetPrivateField(menuMgr, "onlineMultiplayerButton", btnOnline);
            SetPrivateField(menuMgr, "howToPlayButton", btnRules);
            SetPrivateField(menuMgr, "settingsButton", btnSettings);
            SetPrivateField(menuMgr, "audioToggleButton", btnAudio);
            SetPrivateField(menuMgr, "audioToggleText", audioToggleTxt);
            SetPrivateField(menuMgr, "quitGameButton", btnQuit);
            SetPrivateField(menuMgr, "notificationBannerText", statusTxt);

            InputField codeInput = joinDialog.GetComponentInChildren<InputField>();
            Button confirmJoinBtn = joinDialog.transform.Find("Box/Btn_ConfirmJoin")?.GetComponent<Button>();
            Button cancelJoinBtn = joinDialog.transform.Find("Box/Btn_CancelJoin")?.GetComponent<Button>();
            SetPrivateField(menuMgr, "roomCodeInputField", codeInput);
            SetPrivateField(menuMgr, "confirmJoinButton", confirmJoinBtn);
            SetPrivateField(menuMgr, "cancelJoinButton", cancelJoinBtn);

            if (gameplayHUD != null) gameplayHUD.SetActive(false);
            mainPanel.SetActive(true);
            return menuMgr;
        }

        private static void EnsureAudioManager(MainMenuAssetRefs assets)
        {
            var audioMgr = Object.FindAnyObjectByType<PanahonAudioManager>();
            if (audioMgr == null)
            {
                GameObject audioObj = new GameObject("PanahonAudioManager");
                audioMgr = audioObj.AddComponent<PanahonAudioManager>();
            }
            if (assets != null && assets.BgMusic != null)
            {
                audioMgr.SetBgMusicClip(assets.BgMusic);
                SetPrivateField(audioMgr, "bgMusicClip", assets.BgMusic);
            }
        }

        private static void EnsureNetworkManager()
        {
            if (NetworkManager.Instance == null && Object.FindAnyObjectByType<NetworkManager>() == null)
            {
                GameObject netObj = new GameObject("NetworkManager");
                netObj.AddComponent<NetworkManager>();
                netObj.AddComponent<NetworkTurnSync>();
            }
        }

        // ==========================================
        // 1. TITLE / MAIN MENU SCREEN (Matches Web main.js & style.css)
        // ==========================================
        private static GameObject BuildTitleScreen(
            Transform parent, MainMenuAssetRefs assets,
            out Button btnSolo, out Button btnCustom, out Button btnOnline,
            out Button btnRules, out Button btnSettings, out Button btnAudio,
            out Text audioToggleTxt, out Button btnQuit, out Text statusTxt)
        {
            // Deep #0A0A12 dark base
            GameObject mainPanel = CreateStretchPanel("MainMenuPanel", parent, BgDark);

            // Soft circular #1A1025 radial glow in center (matches radial-gradient(ellipse at center, #1a1025 0%, #0a0a12 70%))
            GameObject radialBackdrop = CreateRect("WebTitleBackdrop", mainPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1400, 1000), Vector2.zero);
            Image radialImg = AddImage(radialBackdrop, new Color(0.18f, 0.10f, 0.28f, 0.65f));
            radialImg.sprite = RadialGlowSprite;
            radialImg.raycastTarget = false;

            // Subtle circular portal ambient glow behind logo (no sharp square!)
            GameObject portalGlow = CreateRect("PortalAmbientGlow", mainPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(820, 820), new Vector2(0, 60));
            Image portalImg = AddImage(portalGlow, new Color(0.91f, 0.77f, 0.28f, 0.08f));
            portalImg.sprite = RadialGlowSprite;
            portalImg.raycastTarget = false;
            var portalAnim = portalGlow.AddComponent<RotatingPortalGraphic>();
            SetPrivateField(portalAnim, "rotationSpeed", 0f);
            SetPrivateField(portalAnim, "pulseSpeed", 1.2f);
            SetPrivateField(portalAnim, "pulseAmplitude", 0.05f);

            // Centered Floating Content Container (NO box background, matching .title-content)
            GameObject content = CreateRect("TitleContent", mainPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(720, 720), Vector2.zero);

            // Title Logo: PANAHON
            GameObject titleObj = CreateRect("TitleLogo", content.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(680, 100), new Vector2(0, 245));
            Text logoTxt = AddText(titleObj, "PANAHON", 82, GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            AddTextGlow(logoTxt, new Color(0.91f, 0.77f, 0.28f, 0.45f));

            // Subtitle: CHRONO SHIFT
            GameObject subObj = CreateRect("TitleSubtitle", content.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(640, 32), new Vector2(0, 182));
            AddText(subObj, "C H R O N O   S H I F T", 18, TextSecondary, TextAnchor.MiddleCenter, FontStyle.Bold);

            // Acronym
            GameObject acronymObj = CreateRect("TitleAcronym", content.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(660, 26), new Vector2(0, 146));
            AddText(acronymObj, "Portal Anomaly Navigation and Historical Origin Network", 13, new Color(0.627f, 0.596f, 0.533f, 0.65f), TextAnchor.MiddleCenter);

            // Vertical Button Stack (matching .title-buttons in main.js)
            btnSolo = CreateMenuButton("PLAYER VS. AI (SOLO VS. BOTS)", content.transform, new Vector2(0, 62), 360, 50,
                new Color(0.435f, 0.212f, 0.875f, 0.95f), new Color(0.62f, 0.44f, 1.0f, 0.85f), Color.white, 13);

            btnCustom = CreateMenuButton("CUSTOM GAME", content.transform, new Vector2(0, -2), 360, 48,
                new Color(1f, 1f, 1f, 0.055f), new Color(1f, 1f, 1f, 0.14f), TextPrimary, 13);

            btnOnline = CreateMenuButton("ONLINE MULTIPLAYER", content.transform, new Vector2(0, -64), 360, 48,
                new Color(1f, 1f, 1f, 0.055f), new Color(1f, 1f, 1f, 0.14f), TextPrimary, 13);

            btnRules = CreateMenuButton("RULES & FIELD MANUAL", content.transform, new Vector2(0, -126), 360, 48,
                new Color(1f, 1f, 1f, 0.055f), new Color(1f, 1f, 1f, 0.14f), TextPrimary, 13);

            btnAudio = CreateMenuButton("AUDIO ON", content.transform, new Vector2(0, -186), 190, 38,
                new Color(1f, 1f, 1f, 0.05f), new Color(1f, 1f, 1f, 0.12f), TextPrimary, 12);
            audioToggleTxt = btnAudio.GetComponentInChildren<Text>();

            // Footer matching web version
            GameObject versionObj = CreateRect("VersionFooter", content.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(600, 26), new Vector2(0, -245));
            AddText(versionObj, "Pixel Crew • BSIT 3-8 • Version 0.3", 12, TextSecondary, TextAnchor.MiddleCenter);

            // Subtle corner utility buttons for Unity desktop (Settings + Quit) & status banner
            btnSettings = CreateMenuButton("SETTINGS", mainPanel.transform, new Vector2(0, 0), 116, 32,
                new Color(1f, 1f, 1f, 0.05f), new Color(1f, 1f, 1f, 0.12f), TextSecondary, 11);
            var setRt = btnSettings.GetComponent<RectTransform>();
            setRt.anchorMin = new Vector2(1f, 0f);
            setRt.anchorMax = new Vector2(1f, 0f);
            setRt.anchoredPosition = new Vector2(-192, 28);

            btnQuit = CreateMenuButton("QUIT", mainPanel.transform, new Vector2(0, 0), 96, 32,
                new Color(0.45f, 0.14f, 0.16f, 0.55f), new Color(0.91f, 0.30f, 0.24f, 0.35f), new Color(1f, 0.84f, 0.84f), 11);
            var quitRt = btnQuit.GetComponent<RectTransform>();
            quitRt.anchorMin = new Vector2(1f, 0f);
            quitRt.anchorMax = new Vector2(1f, 0f);
            quitRt.anchoredPosition = new Vector2(-72, 28);

            GameObject statusObj = CreateRect("StatusText", mainPanel.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(620, 24), new Vector2(326, 28));
            statusTxt = AddText(statusObj, "", 11, new Color(0.627f, 0.596f, 0.533f, 0.7f), TextAnchor.MiddleLeft);

            return mainPanel;
        }

        // ==========================================
        // 2. CUSTOM GAME LOBBY (PASS & PLAY / BOTS)
        // ==========================================
        private static CustomLobbyUI BuildCustomLobbyPanel(Transform parent, MainMenuAssetRefs assets)
        {
            GameObject root = CreateStretchPanel("CustomLobbyPanel", parent, BgDark);
            CustomLobbyUI lobbyUI = root.AddComponent<CustomLobbyUI>();

            if (assets != null && assets.RolePortraits != null)
            {
                lobbyUI.SetRolePortraits(assets.RolePortraits);
            }

            GameObject headerObj = CreateRect("LobbyTitle", root.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(700, 46), new Vector2(0, -34));
            AddText(headerObj, "MISSION BRIEFING", 30, GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);

            // Top Mode Tabs
            GameObject tabRow = CreateRect("ModeTabs", root.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(760, 38), new Vector2(0, -82));
            Button localTab = CreateMenuButton("PASS & PLAY (LOCAL / BOTS)", tabRow.transform, new Vector2(-192, 0), 372, 36,
                new Color(0.91f, 0.77f, 0.28f, 0.18f), GoldAccent, GoldAccent);
            localTab.interactable = false;

            Button onlineTab = CreateMenuButton("ONLINE MULTIPLAYER", tabRow.transform, new Vector2(192, 0), 372, 36,
                GlassBg, new Color(1f, 1f, 1f, 0.18f), TextSecondary);

            // Main Panel Box
            GameObject box = CreateRect("LobbyPanelBox", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1040, 620), new Vector2(0, -24));
            AddPanelFrame(box, PanelDark, GoldBorder);

            GameObject secTitle = CreateRect("SectionTitle", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(960, 26), new Vector2(0, -24));
            AddText(secTitle, "CUSTOM LOBBY: CONFIGURE CASTAWAY SLOTS (HUMAN / AI / CLOSED)", 13, TextSecondary, TextAnchor.MiddleLeft, FontStyle.Bold);

            // Preset Bar
            GameObject presetBar = CreateRect("PresetBar", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(960, 36), new Vector2(0, -60));
            Button p1v3 = CreateMenuButton("1 Player vs 3 Bots", presetBar.transform, new Vector2(-366, 0), 220, 32, GlassBg, new Color(1f, 1f, 1f, 0.16f), TextPrimary, 11);
            Button p2v2 = CreateMenuButton("2 Players vs 2 Bots", presetBar.transform, new Vector2(-122, 0), 220, 32, GlassBg, new Color(1f, 1f, 1f, 0.16f), TextPrimary, 11);
            Button p4h = CreateMenuButton("4 Humans (Pass & Play)", presetBar.transform, new Vector2(122, 0), 220, 32, GlassBg, new Color(1f, 1f, 1f, 0.16f), TextPrimary, 11);
            Button pShuffle = CreateMenuButton("Shuffle Roles", presetBar.transform, new Vector2(366, 0), 220, 32, GlassBg, GoldBorder, GoldAccent, 11);

            // 2x2 Slot Cards Grid
            List<CustomLobbySlotWidgets> widgets = new List<CustomLobbySlotWidgets>(4);
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float x = (col == 0) ? -245f : 245f;
                float y = (row == 0) ? 95f : -95f;

                var slotW = CreateCustomLobbySlotCard(box.transform, i, new Vector2(x, y), assets);
                widgets.Add(slotW);
            }

            // Footer
            Button btnBack = CreateMenuButton("BACK TO MENU", box.transform, new Vector2(-370, -264), 190, 42,
                GlassBg, new Color(1f, 1f, 1f, 0.2f), TextPrimary, 12);

            GameObject countObj = CreateRect("ActiveCount", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(240, 32), new Vector2(40, -264));
            Text countTxt = AddText(countObj, "Active Castaways: 4 / 4", 13, TextSecondary, TextAnchor.MiddleRight);

            Button btnLaunch = CreateMenuButton("LAUNCH MISSION (4 CASTAWAYS)", box.transform, new Vector2(320, -264), 300, 44,
                new Color(0.91f, 0.77f, 0.28f, 0.22f), GoldAccent, GoldAccent, 12);
            Text launchTxt = btnLaunch.GetComponentInChildren<Text>();

            SetPrivateField(lobbyUI, "preset1v3Button", p1v3);
            SetPrivateField(lobbyUI, "preset2v2Button", p2v2);
            SetPrivateField(lobbyUI, "preset4HumanButton", p4h);
            SetPrivateField(lobbyUI, "presetShuffleButton", pShuffle);
            SetPrivateField(lobbyUI, "slotWidgets", widgets);
            SetPrivateField(lobbyUI, "activeCastawaysCountText", countTxt);
            SetPrivateField(lobbyUI, "backButton", btnBack);
            SetPrivateField(lobbyUI, "switchToOnlineButton", onlineTab);
            SetPrivateField(lobbyUI, "launchMissionButton", btnLaunch);
            SetPrivateField(lobbyUI, "launchMissionButtonText", launchTxt);

            root.SetActive(false);
            return lobbyUI;
        }

        private static CustomLobbySlotWidgets CreateCustomLobbySlotCard(Transform parent, int index, Vector2 anchoredPos, MainMenuAssetRefs assets)
        {
            var w = new CustomLobbySlotWidgets();
            GameObject card = CreateRect($"CustomSlot_{index + 1}", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(470, 174), anchoredPos);
            AddPanelFrame(card, CardDark, new Color(1f, 1f, 1f, 0.14f));
            w.Root = card;

            GameObject stripe = CreateRect("AccentBorder", card.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6, 174), new Vector2(3, 0));
            w.AccentBorder = AddImage(stripe, CastawayRoleCatalog.PlayerSlotColors[index]);

            // Header row
            GameObject hdrObj = CreateRect("SlotHeader", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150, 24), new Vector2(94, -20));
            w.SlotHeaderText = AddText(hdrObj, $"SLOT {index + 1}", 12, CastawayRoleCatalog.PlayerSlotColors[index], TextAnchor.MiddleLeft, FontStyle.Bold);

            GameObject badgeObj = CreateRect("Badge", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(68, 20), new Vector2(205, -20));
            w.BadgeBackground = AddImage(badgeObj, new Color(0.2f, 0.5f, 0.9f, 0.25f));
            w.BadgeText = AddText(CreateStretchRect("Txt", badgeObj.transform), "HUMAN", 10, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

            w.SlotTypeDropdown = CreateDropdown("SlotTypeDropdown", card.transform, new Vector2(154, -20), 140, 26,
                new[] { "Human", "Computer (AI)", "Closed" }, new Vector2(1f, 1f));
            w.SlotTypeDropdown.GetComponent<RectTransform>().anchoredPosition = new Vector2(-84, -20);

            // Active Body Group
            GameObject activeGroup = CreateStretchRect("ActiveBody", card.transform);
            w.ActiveBodyGroup = activeGroup;

            GameObject portraitObj = CreateRect("Portrait", activeGroup.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(68, 68), new Vector2(50, 8));
            AddPanelFrame(portraitObj, new Color(0.05f, 0.06f, 0.1f, 0.9f), new Color(1f, 1f, 1f, 0.15f));
            GameObject portraitImgObj = CreateStretchPanel("Sprite", portraitObj.transform, Color.white);
            w.PortraitImage = portraitImgObj.GetComponent<Image>();
            w.PortraitImage.preserveAspect = true;
            if (assets != null && assets.RolePortraits != null && index < assets.RolePortraits.Count)
            {
                w.PortraitImage.sprite = assets.RolePortraits[index];
            }

            w.PlayerNameInput = CreateInputField("NameInput", activeGroup.transform, new Vector2(46, 20), 232, 28, $"Player {index + 1}", 12);

            w.AiDifficultyDropdown = CreateDropdown("DifficultyDropdown", activeGroup.transform, new Vector2(194, 20), 86, 28,
                new[] { "Easy", "Normal", "Hard" }, new Vector2(0.5f, 0.5f));
            w.AiDifficultyDropdown.GetComponent<RectTransform>().anchoredPosition = new Vector2(180, 20);

            var roles = CastawayRoleCatalog.AllRoles;
            string[] roleLabels = new string[roles.Count];
            for (int r = 0; r < roles.Count; r++) roleLabels[r] = $"{roles[r].DisplayName} ({roles[r].PassiveName})";

            w.RoleDropdown = CreateDropdown("RoleDropdown", activeGroup.transform, new Vector2(88, -16), 336, 28,
                roleLabels, new Vector2(0.5f, 0.5f));

            GameObject abObj = CreateRect("Abilities", activeGroup.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(430, 38), new Vector2(8, 22));
            w.AbilitiesSummaryText = AddText(abObj, "Active & Passive", 11, TextSecondary, TextAnchor.MiddleLeft);

            // Closed Body Group
            GameObject closedGroup = CreateStretchRect("ClosedBody", card.transform);
            AddText(CreateRect("ClosedMsg", closedGroup.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(380, 40), new Vector2(0, -10)),
                "Slot deactivated (will not participate in match)", 12, TextSecondary, TextAnchor.MiddleCenter);
            closedGroup.SetActive(false);
            w.ClosedBodyGroup = closedGroup;

            return w;
        }

        // ==========================================
        // 3. ONLINE MULTIPLAYER LOBBY
        // ==========================================
        private static LobbyRoomUI BuildOnlineLobbyPanel(Transform parent, MainMenuAssetRefs assets)
        {
            GameObject lobbyObj = CreateStretchPanel("LobbyRoomPanel", parent, BgDark);
            LobbyRoomUI lobbyUI = lobbyObj.AddComponent<LobbyRoomUI>();

            GameObject headerObj = CreateRect("LobbyTitle", lobbyObj.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(700, 46), new Vector2(0, -34));
            AddText(headerObj, "MISSION BRIEFING", 30, GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);

            GameObject tabRow = CreateRect("ModeTabs", lobbyObj.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(760, 38), new Vector2(0, -82));
            Button localTab = CreateMenuButton("PASS & PLAY (LOCAL / BOTS)", tabRow.transform, new Vector2(-192, 0), 372, 36,
                GlassBg, new Color(1f, 1f, 1f, 0.18f), TextSecondary);
            Button onlineTab = CreateMenuButton("ONLINE MULTIPLAYER", tabRow.transform, new Vector2(192, 0), 372, 36,
                new Color(0.91f, 0.77f, 0.28f, 0.18f), GoldAccent, GoldAccent);
            onlineTab.interactable = false;

            GameObject box = CreateRect("CenterBox", lobbyObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(960, 620), new Vector2(0, -24));
            AddPanelFrame(box, PanelDark, GoldBorder);

            // --- A. Pre-Room Setup Panel ---
            GameObject setupPanel = CreateStretchRect("SetupPanel", box.transform);

            Button tabHost = CreateMenuButton("HOST MISSION", setupPanel.transform, new Vector2(-195, 255), 370, 36,
                new Color(0.91f, 0.77f, 0.28f, 0.18f), GoldAccent, GoldAccent, 12);
            Button tabJoin = CreateMenuButton("JOIN ANOMALY", setupPanel.transform, new Vector2(195, 255), 370, 36,
                GlassBg, new Color(1f, 1f, 1f, 0.18f), TextPrimary, 12);

            AddText(CreateRect("NameLbl", setupPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(760, 22), new Vector2(0, 205)),
                "YOUR CASTAWAY CALLSIGN:", 11, TextSecondary, TextAnchor.MiddleLeft, FontStyle.Bold);
            InputField nameInput = CreateInputField("OnlineNameInput", setupPanel.transform, new Vector2(0, 174), 760, 36, "Temporal Castaway", 14);
            nameInput.text = "Temporal Castaway";

            AddText(CreateRect("RoleLbl", setupPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(760, 22), new Vector2(0, 130)),
                "CHOOSE YOUR CASTAWAY ROLE:", 11, TextSecondary, TextAnchor.MiddleLeft, FontStyle.Bold);

            Button[] roleBtns = new Button[4];
            List<Image> roleHighlights = new List<Image>(4);
            var roles = CastawayRoleCatalog.AllRoles;
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float rx = (col == 0) ? -192f : 192f;
                float ry = (row == 0) ? 74f : -8f;
                var role = roles[i];

                GameObject rCard = CreateRect($"RoleCard_{role.RoleKey}", setupPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(372, 70), new Vector2(rx, ry));
                Image rBg = AddPanelFrame(rCard, CardDark, new Color(role.ThemeColor.r, role.ThemeColor.g, role.ThemeColor.b, 0.45f));
                roleHighlights.Add(rBg);
                Button rBtn = rCard.AddComponent<Button>();
                roleBtns[i] = rBtn;

                GameObject avObj = CreateRect("Avatar", rCard.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(48, 48), new Vector2(34, 0));
                Image avImg = AddImage(avObj, Color.white);
                avImg.preserveAspect = true;
                if (assets != null && assets.RolePortraits != null && i < assets.RolePortraits.Count && assets.RolePortraits[i] != null)
                {
                    avImg.sprite = assets.RolePortraits[i];
                }

                AddText(CreateRect("Info", rCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(280, 54), new Vector2(30, 0)),
                    $"<b>{role.DisplayName}</b>\n<size=11><color=#A09888>{role.PassiveName} • {role.ActiveName}</color></size>", 13, TextPrimary, TextAnchor.MiddleLeft);
            }

            // Room Code input (visible on Join)
            GameObject joinCodeBox = CreateRect("JoinCodeContainer", setupPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(760, 70), new Vector2(0, -90));
            AddText(CreateRect("CodeLbl", joinCodeBox.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(760, 20), new Vector2(0, -10)),
                "ANOMALY ROOM CODE:", 11, TextSecondary, TextAnchor.MiddleLeft, FontStyle.Bold);
            InputField joinCodeInput = CreateInputField("JoinCodeInput", joinCodeBox.transform, new Vector2(0, -12), 760, 38, "e.g. KY72P", 16);

            // Cloud Relay Badge
            GameObject relayBadge = CreateRect("RelayBadge", setupPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(760, 44), new Vector2(0, -162));
            AddPanelFrame(relayBadge, new Color(0.23f, 0.51f, 0.96f, 0.12f), new Color(0.23f, 0.51f, 0.96f, 0.35f));
            AddText(CreateStretchRect("Txt", relayBadge.transform),
                "  Photon Fusion Cloud / Local Relay Ready • Configure App ID in Settings for live remote sessions.",
                11, new Color(0.55f, 0.78f, 1f), TextAnchor.MiddleLeft);

            Button btnSetupBack = CreateMenuButton("BACK", setupPanel.transform, new Vector2(-260, -242), 180, 42, GlassBg, new Color(1f, 1f, 1f, 0.2f), TextPrimary, 12);
            Button btnConnect = CreateMenuButton("CREATE ROOM", setupPanel.transform, new Vector2(240, -242), 240, 44,
                new Color(0.91f, 0.77f, 0.28f, 0.22f), GoldAccent, GoldAccent, 13);
            Text connectTxt = btnConnect.GetComponentInChildren<Text>();

            // --- B. Waiting Room Panel ---
            GameObject waitingPanel = CreateStretchRect("WaitingRoomPanel", box.transform);

            GameObject codeBanner = CreateRect("RoomCodeBanner", waitingPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(460, 66), new Vector2(258, -56));
            AddPanelFrame(codeBanner, CardDark, GoldBorder);
            Text codeTxt = AddText(CreateRect("RoomCodeText", codeBanner.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(340, 44), new Vector2(-42, 0)),
                "ANOMALY SYNC CODE: <color=#E8C547><b>PANAH</b></color>", 18, TextPrimary, TextAnchor.MiddleCenter);
            Button btnCopy = CreateMenuButton("COPY", codeBanner.transform, new Vector2(176, 0), 76, 32, GlassBg, GoldBorder, GoldAccent, 11);

            Text statusTxt = AddText(CreateRect("Status", waitingPanel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(880, 24), new Vector2(0, -104)),
                "Waiting for players to connect and select Castaways...", 12, new Color(0.55f, 0.85f, 1f), TextAnchor.MiddleCenter);

            Text crewHdr = AddText(CreateRect("CrewHeader", waitingPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(440, 24), new Vector2(258, -134)),
                "CONNECTED CREW (1/4)", 12, TextSecondary, TextAnchor.MiddleLeft, FontStyle.Bold);

            List<Text> nameTexts = new List<Text>();
            List<Text> charTexts = new List<Text>();
            List<Image> banners = new List<Image>();

            for (int i = 0; i < 4; i++)
            {
                float y = 112f - (i * 64f);
                GameObject slotObj = CreateRect($"Slot_{i + 1}", waitingPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(460, 54), new Vector2(-216, y));
                Image slotBg = AddPanelFrame(slotObj, CardDark, new Color(1f, 1f, 1f, 0.14f));
                banners.Add(slotBg);

                Text nTxt = AddText(CreateRect("Name", slotObj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(210, 36), new Vector2(118, 0)),
                    $"Slot {i + 1}: Waiting...", 13, TextPrimary, TextAnchor.MiddleLeft);
                nameTexts.Add(nTxt);

                Text cTxt = AddText(CreateRect("Role", slotObj.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(210, 36), new Vector2(-114, 0)),
                    "No Role Selected", 12, GoldAccent, TextAnchor.MiddleRight);
                charTexts.Add(cTxt);
            }

            // Crew Comms Chat Box (Right column)
            GameObject commsBox = CreateRect("CrewCommsBox", waitingPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(410, 370), new Vector2(246, 30));
            AddPanelFrame(commsBox, CardDark, new Color(1f, 1f, 1f, 0.14f));
            AddText(CreateRect("CommsHeader", commsBox.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(380, 26), new Vector2(0, -18)),
                "CREW COMMS  <color=#2ECC71>● LIVE</color>", 12, GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);

            GameObject chatLogObj = CreateRect("ChatLog", commsBox.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(380, 210), new Vector2(0, 28));
            AddPanelFrame(chatLogObj, new Color(0.04f, 0.05f, 0.08f, 0.85f), new Color(1f, 1f, 1f, 0.08f));
            Text chatLogTxt = AddText(CreateRect("Txt", chatLogObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(364, 196), Vector2.zero),
                "Crew Comms ready.", 11, TextPrimary, TextAnchor.LowerLeft);

            List<Button> chipBtns = new List<Button>();
            string[] chips = { "Ready!", "Need 1 more", "Target Artifact", "Chrono Shift!" };
            for (int c = 0; c < chips.Length; c++)
            {
                float cx = -142f + (c * 95f);
                Button chip = CreateMenuButton(chips[c], commsBox.transform, new Vector2(cx, -104), 90, 24, GlassBg, GoldBorder, GoldAccent, 9);
                chipBtns.Add(chip);
            }

            InputField chatIn = CreateInputField("ChatInput", commsBox.transform, new Vector2(-46, -150), 290, 32, "Transmit to crew...", 12);
            Button chatSend = CreateMenuButton("SEND", commsBox.transform, new Vector2(146, -150), 80, 32,
                new Color(0.91f, 0.77f, 0.28f, 0.22f), GoldAccent, GoldAccent, 11);

            Button btnReady = CreateMenuButton("<b>READY UP</b>", waitingPanel.transform, new Vector2(-150, -242), 200, 44,
                new Color(0.18f, 0.65f, 0.38f, 0.9f), new Color(0.18f, 0.8f, 0.44f), Color.white, 13);
            Button btnStart = CreateMenuButton("<b>LAUNCH MISSION</b>", waitingPanel.transform, new Vector2(90, -242), 220, 44,
                new Color(0.91f, 0.77f, 0.28f, 0.24f), GoldAccent, GoldAccent, 13);
            Button btnLeave = CreateMenuButton("LEAVE ROOM", waitingPanel.transform, new Vector2(330, -242), 160, 44,
                GlassBg, new Color(0.91f, 0.30f, 0.24f, 0.5f), new Color(1f, 0.75f, 0.75f), 12);

            waitingPanel.SetActive(false);

            // Wire fields
            SetPrivateField(lobbyUI, "setupPanel", setupPanel);
            SetPrivateField(lobbyUI, "waitingRoomPanel", waitingPanel);
            SetPrivateField(lobbyUI, "hostMissionTabButton", tabHost);
            SetPrivateField(lobbyUI, "joinAnomalyTabButton", tabJoin);
            SetPrivateField(lobbyUI, "onlineNameInput", nameInput);
            SetPrivateField(lobbyUI, "joinCodeContainer", joinCodeBox);
            SetPrivateField(lobbyUI, "joinRoomCodeInput", joinCodeInput);
            SetPrivateField(lobbyUI, "connectRoomButton", btnConnect);
            SetPrivateField(lobbyUI, "connectRoomButtonText", connectTxt);
            SetPrivateField(lobbyUI, "backToMenuButton", btnSetupBack);
            SetPrivateField(lobbyUI, "switchToLocalButton", localTab);

            SetPrivateField(lobbyUI, "roomCodeText", codeTxt);
            SetPrivateField(lobbyUI, "copyCodeButton", btnCopy);
            SetPrivateField(lobbyUI, "connectionStatusText", statusTxt);
            SetPrivateField(lobbyUI, "connectedCrewHeaderText", crewHdr);

            SetPrivateField(lobbyUI, "slotNameTexts", nameTexts);
            SetPrivateField(lobbyUI, "slotCharacterTexts", charTexts);
            SetPrivateField(lobbyUI, "slotReadyBanners", banners);

            SetPrivateField(lobbyUI, "selectMateoButton", roleBtns[0]);
            SetPrivateField(lobbyUI, "selectTalaButton", roleBtns[1]);
            SetPrivateField(lobbyUI, "selectAndresButton", roleBtns[2]);
            SetPrivateField(lobbyUI, "selectMayaButton", roleBtns[3]);
            SetPrivateField(lobbyUI, "roleCardHighlights", roleHighlights);

            SetPrivateField(lobbyUI, "chatLogText", chatLogTxt);
            SetPrivateField(lobbyUI, "chatInputField", chatIn);
            SetPrivateField(lobbyUI, "chatSendButton", chatSend);
            SetPrivateField(lobbyUI, "quickChipButtons", chipBtns);

            SetPrivateField(lobbyUI, "readyButton", btnReady);
            SetPrivateField(lobbyUI, "readyButtonText", btnReady.GetComponentInChildren<Text>());
            SetPrivateField(lobbyUI, "startGameButton", btnStart);
            SetPrivateField(lobbyUI, "leaveRoomButton", btnLeave);

            lobbyObj.SetActive(false);
            return lobbyUI;
        }

        // ==========================================
        // 4. RULES & FIELD MANUAL MODAL
        // ==========================================
        private static HowToPlayUI BuildFieldManualModal(Transform parent)
        {
            GameObject modal = CreateStretchPanel("HowToPlayModal", parent, new Color(0f, 0f, 0f, 0.85f));
            GameObject box = CreateRect("Box", modal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(820, 620), Vector2.zero);
            AddPanelFrame(box, PanelDark, GoldBorder);

            HowToPlayUI codexUI = modal.AddComponent<HowToPlayUI>();

            Button btnTab1 = CreateMenuButton("Overview", box.transform, new Vector2(-304, 266), 144, 34, GlassBg, GoldBorder, GoldAccent, 11);
            Button btnTab2 = CreateMenuButton("The 4 Eras", box.transform, new Vector2(-152, 266), 144, 34, GlassBg, GoldBorder, TextPrimary, 11);
            Button btnTab3 = CreateMenuButton("Castaway Roles", box.transform, new Vector2(0, 266), 144, 34, GlassBg, GoldBorder, TextPrimary, 11);
            Button btnTab4 = CreateMenuButton("Meters & Rules", box.transform, new Vector2(152, 266), 144, 34, GlassBg, GoldBorder, TextPrimary, 11);
            Button btnTab5 = CreateMenuButton("Scoring", box.transform, new Vector2(304, 266), 144, 34, GlassBg, GoldBorder, TextPrimary, 11);

            GameObject titleObj = CreateRect("Title", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(760, 36), new Vector2(0, -82));
            Text titleTxt = AddText(titleObj, "<b>PANAHON FIELD MANUAL (V0.3)</b>", 18, GoldAccent, TextAnchor.MiddleCenter);

            GameObject bodyBox = CreateRect("BodyScrollArea", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(760, 390), new Vector2(0, -18));
            AddPanelFrame(bodyBox, new Color(0.05f, 0.05f, 0.09f, 0.9f), new Color(1f, 1f, 1f, 0.08f));
            Text bodyTxt = AddText(CreateRect("BodyText", bodyBox.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(724, 364), Vector2.zero),
                "Loading field manual...", 13, TextPrimary, TextAnchor.UpperLeft);

            Button closeBtn = CreateMenuButton("UNDERSTOOD", box.transform, new Vector2(0, -264), 240, 42,
                new Color(0.91f, 0.77f, 0.28f, 0.22f), GoldAccent, GoldAccent, 12);

            SetPrivateField(codexUI, "tabOverviewButton", btnTab1);
            SetPrivateField(codexUI, "tabErasButton", btnTab2);
            SetPrivateField(codexUI, "tabCharactersButton", btnTab3);
            SetPrivateField(codexUI, "tabTilesButton", btnTab4);
            SetPrivateField(codexUI, "tabTimelineButton", btnTab5);
            SetPrivateField(codexUI, "contentTitleText", titleTxt);
            SetPrivateField(codexUI, "contentBodyText", bodyTxt);
            SetPrivateField(codexUI, "closeButton", closeBtn);

            modal.SetActive(false);
            return codexUI;
        }

        // ==========================================
        // 5. SETTINGS MODAL
        // ==========================================
        private static SettingsManager BuildSettingsModal(Transform parent)
        {
            GameObject modal = CreateStretchPanel("SettingsModal", parent, new Color(0f, 0f, 0f, 0.85f));
            GameObject box = CreateRect("Box", modal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(680, 580), Vector2.zero);
            AddPanelFrame(box, PanelDark, GoldBorder);

            SettingsManager settingsMgr = modal.AddComponent<SettingsManager>();

            AddText(CreateRect("Title", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(600, 44), new Vector2(0, -34)),
                "<b>GAME & NETWORK SETTINGS</b>", 20, GoldAccent, TextAnchor.MiddleCenter);

            // Audio section
            AddText(CreateRect("AudioHdr", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(600, 24), new Vector2(0, -76)),
                "AUDIO CONTROLS", 12, GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);

            Slider masterSlider = CreateSliderRow("Master Volume", box.transform, new Vector2(0, 174), 0.8f, out Text masterVal);
            Slider musicSlider = CreateSliderRow("Music Volume (BgMusic)", box.transform, new Vector2(0, 134), 0.7f, out Text musicVal);
            Slider sfxSlider = CreateSliderRow("SFX Volume", box.transform, new Vector2(0, 94), 0.9f, out Text sfxVal);
            Toggle muteToggle = CreateToggleRow("Mute All Audio", box.transform, new Vector2(-140, 54));
            Toggle fsToggle = CreateToggleRow("Fullscreen Display", box.transform, new Vector2(140, 54));

            AddText(CreateRect("QualityLbl", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(200, 28), new Vector2(-200, 14)),
                "Graphics Quality", 13, TextPrimary, TextAnchor.MiddleLeft);
            Dropdown qualityDd = CreateDropdown("QualityDropdown", box.transform, new Vector2(90, 14), 360, 30,
                QualitySettings.names.Length > 0 ? QualitySettings.names : new[] { "Low", "Medium", "High" }, new Vector2(0.5f, 0.5f));

            // Photon section
            AddText(CreateRect("NetHdr", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(600, 24), new Vector2(0, -36)),
                "PHOTON FUSION CLOUD RELAY", 12, GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);

            InputField appIdInput = CreateInputField("AppIdInput", box.transform, new Vector2(0, -74), 600, 36, "Paste Photon Fusion App ID (leave blank for Local/Offline)", 13);

            Dropdown regionDd = CreateDropdown("RegionDropdown", box.transform, new Vector2(-190, -124), 220, 34,
                new[] { "Asia", "US", "EU", "JP", "KR" }, new Vector2(0.5f, 0.5f));
            Button testBtn = CreateMenuButton("TEST CLOUD CONNECTION", box.transform, new Vector2(115, -124), 370, 34,
                new Color(0.20f, 0.50f, 0.78f, 0.85f), new Color(0.29f, 0.56f, 0.85f), Color.white, 11);

            Text statusTxt = AddText(CreateRect("PhotonStatus", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(600, 28), new Vector2(0, -166)),
                "Ready", 12, TextSecondary, TextAnchor.MiddleLeft);

            Button btnReset = CreateMenuButton("RESET DEFAULTS", box.transform, new Vector2(-150, -236), 210, 42,
                GlassBg, new Color(1f, 1f, 1f, 0.2f), TextPrimary, 12);
            Button btnClose = CreateMenuButton("SAVE & CLOSE", box.transform, new Vector2(150, -236), 210, 42,
                new Color(0.91f, 0.77f, 0.28f, 0.22f), GoldAccent, GoldAccent, 12);

            SetPrivateField(settingsMgr, "masterVolumeSlider", masterSlider);
            SetPrivateField(settingsMgr, "musicVolumeSlider", musicSlider);
            SetPrivateField(settingsMgr, "sfxVolumeSlider", sfxSlider);
            SetPrivateField(settingsMgr, "masterValueText", masterVal);
            SetPrivateField(settingsMgr, "musicValueText", musicVal);
            SetPrivateField(settingsMgr, "sfxValueText", sfxVal);
            SetPrivateField(settingsMgr, "muteToggle", muteToggle);
            SetPrivateField(settingsMgr, "fullscreenToggle", fsToggle);
            SetPrivateField(settingsMgr, "qualityDropdown", qualityDd);
            SetPrivateField(settingsMgr, "photonAppIdInput", appIdInput);
            SetPrivateField(settingsMgr, "photonRegionDropdown", regionDd);
            SetPrivateField(settingsMgr, "testPhotonButton", testBtn);
            SetPrivateField(settingsMgr, "photonStatusText", statusTxt);
            SetPrivateField(settingsMgr, "resetDefaultsButton", btnReset);
            SetPrivateField(settingsMgr, "closeButton", btnClose);

            modal.SetActive(false);
            return settingsMgr;
        }

        // ==========================================
        // 6. JOIN DIALOG, PAUSE MENU, MISSION PREVIEW, TOAST
        // ==========================================
        private static GameObject CreateJoinRoomDialog(Transform parent)
        {
            GameObject dialog = CreateStretchPanel("JoinRoomDialog", parent, new Color(0f, 0f, 0f, 0.75f));
            GameObject box = CreateRect("Box", dialog.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(460, 240), Vector2.zero);
            AddPanelFrame(box, PanelDark, GoldBorder);

            AddText(CreateRect("Title", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(400, 45), new Vector2(0, -36)),
                "<b>JOIN ANOMALY ROOM</b>\n<size=12>Enter the 5-character Room Code</size>", 16, TextPrimary, TextAnchor.MiddleCenter);

            CreateInputField("InputCode", box.transform, new Vector2(0, 10), 300, 44, "e.g. KY72P", 18);

            Button btnJoin = CreateMenuButton("CONFIRM & JOIN", box.transform, new Vector2(-95, -62), 165, 38,
                new Color(0.18f, 0.65f, 0.38f), new Color(0.18f, 0.80f, 0.44f), Color.white, 11);
            btnJoin.gameObject.name = "Btn_ConfirmJoin";

            Button btnCancel = CreateMenuButton("CANCEL", box.transform, new Vector2(95, -62), 145, 38,
                GlassBg, new Color(1f, 1f, 1f, 0.2f), TextPrimary, 11);
            btnCancel.gameObject.name = "Btn_CancelJoin";

            dialog.SetActive(false);
            return dialog;
        }

        private static void BuildPauseMenu(Transform parent, SettingsManager settingsMgr, HowToPlayUI codexUI, bool allowPause)
        {
            GameObject pauseObj = CreateStretchPanel("PauseMenu", parent, new Color(0f, 0f, 0f, 0.85f));
            PauseMenuUI pauseUI = pauseObj.AddComponent<PauseMenuUI>();

            GameObject box = CreateRect("Box", pauseObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(440, 390), Vector2.zero);
            AddPanelFrame(box, PanelDark, GoldBorder);

            AddText(CreateRect("Title", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(400, 50), new Vector2(0, -40)),
                "<b>GAME PAUSED</b>\n<size=12>PANAHON: Chrono Shift</size>", 20, GoldAccent, TextAnchor.MiddleCenter);

            Button btnResume = CreateMenuButton("RESUME", box.transform, new Vector2(0, 48), 300, 42, new Color(0.18f, 0.65f, 0.38f), new Color(0.18f, 0.8f, 0.44f), Color.white, 12);
            Button btnSettings = CreateMenuButton("SETTINGS", box.transform, new Vector2(0, -4), 300, 42, GlassBg, GoldBorder, TextPrimary, 12);
            Button btnCodex = CreateMenuButton("RULES & FIELD MANUAL", box.transform, new Vector2(0, -56), 300, 42, GlassBg, GoldBorder, TextPrimary, 12);
            Button btnQuit = CreateMenuButton("QUIT TO MAIN MENU", box.transform, new Vector2(0, -118), 300, 42, new Color(0.50f, 0.14f, 0.16f, 0.9f), new Color(0.91f, 0.30f, 0.24f), Color.white, 12);

            SetPrivateField(pauseUI, "pausePanel", pauseObj);
            SetPrivateField(pauseUI, "settingsManager", settingsMgr);
            SetPrivateField(pauseUI, "howToPlayUI", codexUI);
            SetPrivateField(pauseUI, "allowPauseInCurrentScene", allowPause);
            SetPrivateField(pauseUI, "resumeButton", btnResume);
            SetPrivateField(pauseUI, "settingsButton", btnSettings);
            SetPrivateField(pauseUI, "howToPlayButton", btnCodex);
            SetPrivateField(pauseUI, "quitToMenuButton", btnQuit);

            pauseObj.SetActive(false);
        }

        private static void BuildMissionPreviewModal(Transform parent, out GameObject modal, out Text bodyTxt, out Button closeBtn)
        {
            modal = CreateStretchPanel("MissionPreviewModal", parent, new Color(0f, 0f, 0f, 0.85f));
            GameObject box = CreateRect("Box", modal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(620, 420), Vector2.zero);
            AddPanelFrame(box, PanelDark, GoldAccent);

            AddText(CreateRect("Title", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(560, 44), new Vector2(0, -34)),
                "<b>CHRONO SHIFT ENGAGED</b>", 20, GoldAccent, TextAnchor.MiddleCenter);

            bodyTxt = AddText(CreateRect("Body", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(540, 240), new Vector2(0, -4)),
                "Crew ready.", 14, TextPrimary, TextAnchor.UpperLeft);

            closeBtn = CreateMenuButton("RETURN TO LOBBY", box.transform, new Vector2(0, -164), 240, 42,
                new Color(0.91f, 0.77f, 0.28f, 0.22f), GoldAccent, GoldAccent, 12);

            modal.SetActive(false);
        }

        private static ToastNotificationUI BuildToastBanner(Transform parent)
        {
            GameObject toastObj = CreateRect("ToastBanner", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(360, 72), new Vector2(-200, -56));
            AddPanelFrame(toastObj, new Color(0.08f, 0.09f, 0.14f, 0.96f), GoldBorder);
            toastObj.AddComponent<CanvasGroup>();
            ToastNotificationUI toast = toastObj.AddComponent<ToastNotificationUI>();

            GameObject stripe = CreateRect("AccentStripe", toastObj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(5, 72), new Vector2(2.5f, 0));
            Image stripeImg = AddImage(stripe, GoldAccent);

            Text titleTxt = AddText(CreateRect("Title", toastObj.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(320, 24), new Vector2(8, -18)),
                "Notice", 13, GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text msgTxt = AddText(CreateRect("Message", toastObj.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(320, 34), new Vector2(8, 22)),
                "Message", 11, TextPrimary, TextAnchor.MiddleLeft);

            SetPrivateField(toast, "backgroundImage", toastObj.GetComponent<Image>());
            SetPrivateField(toast, "accentStripeImage", stripeImg);
            SetPrivateField(toast, "titleText", titleTxt);
            SetPrivateField(toast, "messageText", msgTxt);

            toastObj.SetActive(false);
            return toast;
        }

        // ==========================================
        // UI PRIMITIVE HELPERS
        // ==========================================
        private static GameObject CreateStretchRect(string name, Transform parent)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return obj;
        }

        private static GameObject CreateStretchPanel(string name, Transform parent, Color color)
        {
            GameObject obj = CreateStretchRect(name, parent);
            AddImage(obj, color);
            return obj;
        }

        private static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Vector2 anchoredPos)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;
            return obj;
        }

        private static Image AddImage(GameObject obj, Color color)
        {
            Image img = obj.AddComponent<Image>();
            img.color = color;
            return img;
        }

        private static Image AddPanelFrame(GameObject obj, Color fillColor, Color borderColor)
        {
            Image img = AddImage(obj, fillColor);
            img.sprite = RoundedRectSprite;
            img.type = Image.Type.Sliced;
            Outline outline = obj.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.4f, 1.4f);
            return img;
        }

        private static Sprite CreateRoundedRectSprite(int size, int radius)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = 0f;
                    float dy = 0f;
                    if (x < radius) dx = radius - x - 0.5f;
                    else if (x >= size - radius) dx = x - (size - radius) + 0.5f;

                    if (y < radius) dy = radius - y - 0.5f;
                    else if (y >= size - radius) dy = y - (size - radius) + 0.5f;

                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = (dx > 0f && dy > 0f) ? Mathf.Clamp01(radius - dist + 0.5f) : 1f;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        private static Sprite CreateRadialGlowSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - half) / half;
                    float ny = (y + 0.5f - half) / half;
                    float d = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                    float alpha = Mathf.Pow(1f - d, 2.0f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Text AddText(GameObject obj, string text, int fontSize, Color color, TextAnchor alignment = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            Text t = obj.AddComponent<Text>();
            t.text = text;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = alignment;
            t.fontStyle = style;
            t.supportRichText = true;
            t.font = DefaultFont;
            return t;
        }

        private static void AddTextGlow(Text txt, Color glowColor)
        {
            Shadow s = txt.gameObject.AddComponent<Shadow>();
            s.effectColor = glowColor;
            s.effectDistance = new Vector2(0f, -3f);
        }

        private static Button CreateMenuButton(string label, Transform parent, Vector2 anchoredPos, float width, float height, Color bgColor, Color borderColor, Color textColor, int fontSize = 13)
        {
            string safeName = "Btn_" + label.Replace(" ", "_").Replace("(", "").Replace(")", "").Replace("&", "and").Replace("<b>", "").Replace("</b>", "").Replace("/", "_");
            GameObject btnObj = CreateRect(safeName, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(width, height), anchoredPos);
            Image bg = AddPanelFrame(btnObj, bgColor, borderColor);
            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = bg;

            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.18f, 1.12f, 0.95f, 1f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = cb;

            GameObject txtObj = CreateStretchRect("Text", btnObj.transform);
            AddText(txtObj, label, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            return btn;
        }

        private static InputField CreateInputField(string name, Transform parent, Vector2 anchoredPos, float width, float height, string placeholder, int fontSize)
        {
            GameObject inputObj = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(width, height), anchoredPos);
            AddPanelFrame(inputObj, new Color(0.04f, 0.05f, 0.09f, 0.92f), new Color(1f, 1f, 1f, 0.18f));
            InputField field = inputObj.AddComponent<InputField>();

            GameObject textObj = CreateStretchRect("Text", inputObj.transform);
            textObj.GetComponent<RectTransform>().offsetMin = new Vector2(10, 2);
            textObj.GetComponent<RectTransform>().offsetMax = new Vector2(-10, -2);
            Text txt = AddText(textObj, "", fontSize, TextPrimary, TextAnchor.MiddleLeft);
            field.textComponent = txt;

            GameObject phObj = CreateStretchRect("Placeholder", inputObj.transform);
            phObj.GetComponent<RectTransform>().offsetMin = new Vector2(10, 2);
            phObj.GetComponent<RectTransform>().offsetMax = new Vector2(-10, -2);
            Text phTxt = AddText(phObj, placeholder, fontSize, TextSecondary, TextAnchor.MiddleLeft, FontStyle.Italic);
            field.placeholder = phTxt;

            return field;
        }

        private static Dropdown CreateDropdown(string name, Transform parent, Vector2 anchoredPos, float width, float height, string[] options, Vector2 anchor)
        {
            GameObject ddObj = CreateRect(name, parent, anchor, anchor, new Vector2(width, height), anchoredPos);
            Image bg = AddPanelFrame(ddObj, new Color(0.05f, 0.06f, 0.10f, 0.96f), new Color(1f, 1f, 1f, 0.2f));

            Dropdown dd = ddObj.AddComponent<Dropdown>();
            dd.targetGraphic = bg;

            GameObject labelObj = CreateStretchRect("Label", ddObj.transform);
            labelObj.GetComponent<RectTransform>().offsetMin = new Vector2(8, 0);
            labelObj.GetComponent<RectTransform>().offsetMax = new Vector2(-24, 0);
            Text labelTxt = AddText(labelObj, options.Length > 0 ? options[0] : "", 11, TextPrimary, TextAnchor.MiddleLeft);
            dd.captionText = labelTxt;

            GameObject arrowObj = CreateRect("Arrow", ddObj.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(20, 20), new Vector2(-12, 0));
            AddText(arrowObj, "▼", 9, GoldAccent, TextAnchor.MiddleCenter);

            // Template
            GameObject templateObj = CreateRect("Template", ddObj.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0, 140), Vector2.zero);
            templateObj.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            AddPanelFrame(templateObj, new Color(0.07f, 0.08f, 0.13f, 0.99f), GoldBorder);
            ScrollRect sr = templateObj.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Clamped;

            GameObject viewportObj = CreateStretchPanel("Viewport", templateObj.transform, Color.clear);
            viewportObj.AddComponent<Mask>().showMaskGraphic = false;
            sr.viewport = viewportObj.GetComponent<RectTransform>();

            GameObject contentObj = CreateRect("Content", viewportObj.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0, 28), Vector2.zero);
            contentObj.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            sr.content = contentObj.GetComponent<RectTransform>();

            GameObject itemObj = CreateRect("Item", contentObj.transform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0, 28), Vector2.zero);
            Toggle itemToggle = itemObj.AddComponent<Toggle>();
            GameObject itemBg = CreateStretchPanel("Item Background", itemObj.transform, new Color(1f, 1f, 1f, 0.04f));
            GameObject itemCheck = CreateRect("Item Checkmark", itemObj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12, 12), new Vector2(10, 0));
            Image checkImg = AddImage(itemCheck, GoldAccent);
            GameObject itemLbl = CreateStretchRect("Item Label", itemObj.transform);
            itemLbl.GetComponent<RectTransform>().offsetMin = new Vector2(24, 0);
            itemLbl.GetComponent<RectTransform>().offsetMax = new Vector2(-8, 0);
            Text itemTxt = AddText(itemLbl, "Option", 11, TextPrimary, TextAnchor.MiddleLeft);

            itemToggle.targetGraphic = itemBg.GetComponent<Image>();
            itemToggle.graphic = checkImg;
            itemToggle.isOn = true;

            dd.template = templateObj.GetComponent<RectTransform>();
            dd.itemText = itemTxt;

            dd.ClearOptions();
            dd.AddOptions(new List<string>(options));
            templateObj.SetActive(false);

            return dd;
        }

        private static Slider CreateSliderRow(string label, Transform parent, Vector2 anchoredPos, float defaultVal, out Text valueTxt)
        {
            GameObject row = CreateRect("Row_" + label.Replace(" ", ""), parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(600, 32), anchoredPos);
            AddText(CreateRect("Label", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(210, 28), new Vector2(105, 0)),
                label, 13, TextPrimary, TextAnchor.MiddleLeft);

            GameObject sliderObj = CreateRect("Slider", row.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(300, 20), new Vector2(60, 0));
            Slider slider = sliderObj.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = defaultVal;

            GameObject bgObj = CreateRect("Background", sliderObj.transform, new Vector2(0f, 0.25f), new Vector2(1f, 0.75f), Vector2.zero, Vector2.zero);
            AddImage(bgObj, new Color(1f, 1f, 1f, 0.14f));

            GameObject fillArea = CreateRect("Fill Area", sliderObj.transform, new Vector2(0f, 0.25f), new Vector2(1f, 0.75f), new Vector2(-10, 0), Vector2.zero);
            GameObject fill = CreateStretchPanel("Fill", fillArea.transform, GoldAccent);
            slider.fillRect = fill.GetComponent<RectTransform>();

            GameObject handleArea = CreateStretchRect("Handle Slide Area", sliderObj.transform);
            handleArea.GetComponent<RectTransform>().offsetMin = new Vector2(6, 0);
            handleArea.GetComponent<RectTransform>().offsetMax = new Vector2(-6, 0);
            GameObject handle = CreateRect("Handle", handleArea.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16, 16), Vector2.zero);
            Image handleImg = AddImage(handle, Color.white);
            slider.targetGraphic = handleImg;
            slider.handleRect = handle.GetComponent<RectTransform>();

            valueTxt = AddText(CreateRect("Val", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(56, 28), new Vector2(-28, 0)),
                $"{Mathf.RoundToInt(defaultVal * 100f)}%", 12, GoldAccent, TextAnchor.MiddleRight);

            return slider;
        }

        private static Toggle CreateToggleRow(string label, Transform parent, Vector2 anchoredPos)
        {
            GameObject obj = CreateRect("Toggle_" + label.Replace(" ", ""), parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(260, 28), anchoredPos);
            Toggle toggle = obj.AddComponent<Toggle>();

            GameObject box = CreateRect("Background", obj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22, 22), new Vector2(14, 0));
            Image boxImg = AddPanelFrame(box, new Color(0.05f, 0.06f, 0.10f, 0.95f), GoldBorder);

            GameObject check = CreateRect("Checkmark", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(12, 12), Vector2.zero);
            Image checkImg = AddImage(check, GoldAccent);

            toggle.targetGraphic = boxImg;
            toggle.graphic = checkImg;

            AddText(CreateRect("Label", obj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(215, 28), new Vector2(22, 0)),
                label, 13, TextPrimary, TextAnchor.MiddleLeft);

            return toggle;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName,
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public);
            if (field != null)
            {
                field.SetValue(target, value);
            }
        }
    }
}
