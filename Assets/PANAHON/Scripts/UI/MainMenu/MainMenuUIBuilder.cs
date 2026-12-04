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
        public Sprite LogoSprite;
        public Sprite MapBackground;
        public AudioClip BgMusic;
        public List<Sprite> RolePortraits = new List<Sprite>(6);
        public Sprite EnergyIcon;
        public Sprite ParadoxIcon;
        public List<Sprite> ArtifactIcons = new List<Sprite>(16);
        public List<Sprite> SampleClueCards = new List<Sprite>();
        public List<Sprite> SampleEventCards = new List<Sprite>();
        public List<Sprite> SampleDangerCards = new List<Sprite>();
    }

    /// <summary>
    /// Builds the PANAHON: Chrono Shift Duelyst-style Title Screen, Modals (Collection, Data Bank, Quests,
    /// Field Manual, Settings, Profile/Friends/Notices), Chrono Expedition Staging (Custom Lobby),
    /// Online Multiplayer Lobby, Pause Menu, and Toast HUD to match origin/main (3f719a4).
    /// </summary>
    public static class MainMenuUIBuilder
    {
        // Authentic Duelyst Retro Palette (#14100D / #241913 / #C2974D / #5A422D / #F59E0B / #38BDF8)
        private static readonly Color BgDark = new Color(0.055f, 0.043f, 0.035f, 1f);
        private static readonly Color PanelDark = new Color(0.098f, 0.075f, 0.059f, 0.97f);
        private static readonly Color HeaderDark = new Color(0.145f, 0.106f, 0.078f, 0.98f);
        private static readonly Color CardDark = new Color(0.125f, 0.094f, 0.071f, 0.96f);
        private static readonly Color BtnDark = new Color(0.176f, 0.129f, 0.094f, 0.94f);
        private static readonly Color GlassBg = new Color(1f, 0.95f, 0.85f, 0.06f);
        private static readonly Color GoldAccent = new Color(0.961f, 0.720f, 0.180f, 1f);
        private static readonly Color GoldBorder = new Color(0.761f, 0.592f, 0.302f, 0.92f);
        private static readonly Color BronzeBorder = new Color(0.353f, 0.259f, 0.176f, 1f);
        private static readonly Color CyanAccent = new Color(0.220f, 0.741f, 0.973f, 1f);
        private static readonly Color TextPrimary = new Color(0.965f, 0.937f, 0.875f, 1f);
        private static readonly Color TextSecondary = new Color(0.722f, 0.651f, 0.565f, 1f);

        private static Font cachedFont;
        private static Sprite cachedRoundedRect;
        private static Sprite cachedRadialGlow;
        private static Sprite cachedCircle;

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
                    cachedRoundedRect = Resources.Load<Sprite>("UI_RoundedRect") ?? CreateRoundedRectSprite(48, 6);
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

        private static Sprite CircleSprite
        {
            get
            {
                if (cachedCircle == null)
                {
                    cachedCircle = Resources.Load<Sprite>("UI_Circle") ?? CreateCircleSprite(128);
                }
                return cachedCircle;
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

            // 1. Title / Main Menu Root Panel (Duelyst V3)
            GameObject mainPanel = BuildTitleScreen(parent, assets, menuMgr);

            // 2. Modals & Sub-screens
            CustomLobbyUI customLobby = BuildCustomLobbyPanel(parent, assets);
            LobbyRoomUI onlineLobby = BuildOnlineLobbyPanel(parent, assets);
            GameObject joinDialog = CreateJoinRoomDialog(parent);
            SettingsManager settingsMgr = BuildSettingsModal(parent);
            HowToPlayUI fieldManual = BuildFieldManualModal(parent);
            TitleModalsUI titleModals = BuildTitleModals(parent, assets);
            BuildPauseMenu(parent, settingsMgr, fieldManual, allowPause: gameplayHUD != null);
            BuildMissionPreviewModal(parent, out GameObject missionModal, out Text missionBodyTxt, out Button missionCloseBtn);
            ToastNotificationUI toastUI = BuildToastBanner(parent);

            // 3. Wire MainMenuManager Panels & Sub-controllers
            SetPrivateField(menuMgr, "mainMenuPanel", mainPanel);
            SetPrivateField(menuMgr, "joinRoomDialogPanel", joinDialog);
            SetPrivateField(menuMgr, "customLobbyUI", customLobby);
            SetPrivateField(menuMgr, "lobbyRoomUI", onlineLobby);
            SetPrivateField(menuMgr, "settingsManager", settingsMgr);
            SetPrivateField(menuMgr, "howToPlayUI", fieldManual);
            SetPrivateField(menuMgr, "titleModalsUI", titleModals);
            SetPrivateField(menuMgr, "gameBoardCanvas", gameplayHUD);
            SetPrivateField(menuMgr, "missionPreviewModal", missionModal);
            SetPrivateField(menuMgr, "missionPreviewBodyText", missionBodyTxt);
            SetPrivateField(menuMgr, "missionPreviewCloseButton", missionCloseBtn);
            SetPrivateField(menuMgr, "toastNotification", toastUI);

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
        // 1. DUELYST TITLE SCREEN (Matches TitleScreen.jsx / real_title_clean.png & real_title_drawer.png)
        // ==========================================
        private static GameObject BuildTitleScreen(Transform parent, MainMenuAssetRefs assets, MainMenuManager menuMgr)
        {
            GameObject mainPanel = CreateStretchPanel("MainMenuPanel", parent, BgDark);

            // Runtime upgrade marker checked by GameManager.Start()
            GameObject marker = CreateStretchRect("DuelystTitleV3", mainPanel.transform);

            // 1A. Panning Full Map Background
            GameObject mapContainer = CreateStretchRect("MapBackdropRoot", marker.transform);
            mapContainer.AddComponent<RectMask2D>();
            GameObject mapImgObj = CreateRect("PanningMapImage", mapContainer.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(2280, 1280), Vector2.zero);
            Image mapImg = AddImage(mapImgObj, new Color(0.52f, 0.48f, 0.44f, 1f));
            mapImg.raycastTarget = false;
            if (assets != null && assets.MapBackground != null)
            {
                mapImg.sprite = assets.MapBackground;
                mapImg.preserveAspect = false;
            }
            mapImgObj.AddComponent<PanningMapBackdrop>();

            // Left-to-right Duelyst scrim overlay (darker behind menu stack, clearer over map)
            GameObject scrimLeft = CreateRect("ScrimLeft", marker.transform, new Vector2(0f, 0f), new Vector2(0.46f, 1f), Vector2.zero, Vector2.zero);
            scrimLeft.GetComponent<RectTransform>().offsetMin = Vector2.zero;
            scrimLeft.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            Image scrimLeftImg = AddImage(scrimLeft, new Color(0.055f, 0.043f, 0.035f, 0.72f));
            scrimLeftImg.raycastTarget = false;

            GameObject scrimFull = CreateStretchPanel("ScrimFull", marker.transform, new Color(0.05f, 0.04f, 0.035f, 0.36f));
            scrimFull.GetComponent<Image>().raycastTarget = false;

            // 1B. Top-Right Utility Nav Bar: QUESTS | PROFILE | SETTINGS | FRIENDS
            GameObject topBar = CreateRect("TopRightUtilityBar", marker.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(680, 44), new Vector2(-374, -44));

            Button btnQuests = CreateUtilityNavButton("QUESTS", "[Q]", topBar.transform, new Vector2(-246, 0), 146);
            Button btnProfile = CreateUtilityNavButton("PROFILE", "[P]", topBar.transform, new Vector2(-88, 0), 146);
            Button btnSettings = CreateUtilityNavButton("SETTINGS", "[*]", topBar.transform, new Vector2(72, 0), 152);
            Button btnFriends = CreateUtilityNavButton("FRIENDS", "[+]", topBar.transform, new Vector2(236, 0), 152);

            // 1C. Left Column Brand Logo (panahon_chrono_shift_logo.png)
            GameObject logoBox = CreateRect("BrandLogoContainer", marker.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(460, 224), new Vector2(292, -168));
            if (assets != null && assets.LogoSprite != null)
            {
                Image logoImg = AddImage(logoBox, Color.white);
                logoImg.sprite = assets.LogoSprite;
                logoImg.preserveAspect = true;
                logoImg.raycastTarget = false;
            }
            else
            {
                AddPanelFrame(logoBox, new Color(0.11f, 0.08f, 0.06f, 0.85f), GoldBorder);
                AddText(CreateRect("LogoTitle", logoBox.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(440, 88), new Vector2(0, 24)),
                    "PANAHON", 64, GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
                AddText(CreateRect("LogoSub", logoBox.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(420, 28), new Vector2(0, -34)),
                    "C H R O N O   S H I F T", 16, TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            // 1D. Left Vertical Navigation Column + Expandable PLAY Drawer
            GameObject navCol = CreateRect("LeftNavColumn", marker.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(470, 560), new Vector2(296, -78));
            VerticalLayoutGroup navVlg = navCol.AddComponent<VerticalLayoutGroup>();
            navVlg.spacing = 14f;
            navVlg.childAlignment = TextAnchor.UpperLeft;
            navVlg.childControlWidth = true;
            navVlg.childControlHeight = false;
            navVlg.childForceExpandWidth = true;
            navVlg.childForceExpandHeight = false;

            // PLAY button
            Button btnPlayDrawer = CreateDuelystMainNavRow("PLAY", "▶", null, Color.clear, navCol.transform, out Text playArrowTxt);

            // Expandable Play Drawer panel (starts closed, toggled by MainMenuManager.TogglePlayDrawer)
            GameObject playDrawer = new GameObject("PlayDrawerPanel");
            playDrawer.transform.SetParent(navCol.transform, false);
            playDrawer.AddComponent<RectTransform>().sizeDelta = new Vector2(470, 294);
            AddPanelFrame(playDrawer, new Color(0.086f, 0.063f, 0.047f, 0.96f), GoldBorder);
            LayoutElement drawerLe = playDrawer.AddComponent<LayoutElement>();
            drawerLe.preferredHeight = 294;
            drawerLe.minHeight = 294;

            VerticalLayoutGroup drawerVlg = playDrawer.AddComponent<VerticalLayoutGroup>();
            drawerVlg.padding = new RectOffset(12, 12, 12, 12);
            drawerVlg.spacing = 8f;
            drawerVlg.childControlWidth = true;
            drawerVlg.childControlHeight = false;
            drawerVlg.childForceExpandWidth = true;
            drawerVlg.childForceExpandHeight = false;

            Button btnSolo = CreatePlaySubOption("PLAYER VS. AI", "SOLO EXPEDITION VS 3 AUTOMATED BOTS", new Color(0.85f, 0.58f, 0.98f), playDrawer.transform);
            Button btnOnline = CreatePlaySubOption("ONLINE MULTIPLAYER", "HOST OR JOIN PHOTON RELAY LOBBY", CyanAccent, playDrawer.transform);
            Button btnCustom = CreatePlaySubOption("CUSTOM GAME", "LOCAL PASS-AND-PLAY MATCH CONFIGURATION", new Color(0.45f, 0.68f, 0.98f), playDrawer.transform);
            Button btnObservatory = CreatePlaySubOption("CHRONO OBSERVATORY", "SPECTATE ONLINE MATCH OR 4-BOT AI SIMULATION", new Color(0.75f, 0.62f, 0.92f), playDrawer.transform);
            playDrawer.SetActive(false);

            // Primary stack buttons below Play
            Button btnCollection = CreateDuelystMainNavRow("COLLECTION", null, "16 RELICS", new Color(0.28f, 0.22f, 0.17f, 0.95f), navCol.transform, out _);
            Button btnDataBank = CreateDuelystMainNavRow("DATA BANK", null, "104 CARDS", new Color(0.08f, 0.30f, 0.44f, 0.95f), navCol.transform, out _);
            Button btnManual = CreateDuelystMainNavRow("MANUAL", null, "FIELD GUIDE", new Color(0.28f, 0.22f, 0.17f, 0.95f), navCol.transform, out _);

            // 1E. Center-Right Chrono Orb ("0 / TIMELINE STABLE" + Spinning Rings + Hourglass Badge)
            GameObject orbRoot = CreateRect("ChronoOrbCluster", marker.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(210, 210), new Vector2(-240, -14));

            GameObject countBadge = CreateRect("BreachCountBadge", orbRoot.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(28, 28), new Vector2(0, -14));
            Image cbImg = AddImage(countBadge, PanelDark);
            cbImg.sprite = CircleSprite;
            cbImg.raycastTarget = false;
            Outline cbOut = countBadge.AddComponent<Outline>();
            cbOut.effectColor = GoldBorder;
            AddText(CreateStretchRect("Txt", countBadge.transform), "0", 13, TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);

            GameObject orbLbl = CreateRect("TimelineStableLabel", orbRoot.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(220, 24), new Vector2(0, -40));
            AddText(orbLbl, "T I M E L I N E   S T A B L E", 11, TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);

            GameObject outerRing = CreateRect("OrbOuterRing", orbRoot.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(118, 118), new Vector2(0, -24));
            Image outerRingImg = AddImage(outerRing, new Color(0.961f, 0.720f, 0.180f, 0.38f));
            outerRingImg.sprite = CreateRingSprite(128, 0.88f, 0.96f);
            outerRingImg.raycastTarget = false;
            var animOuter = outerRing.AddComponent<RotatingPortalGraphic>();
            SetPrivateField(animOuter, "rotationSpeed", 16f);
            SetPrivateField(animOuter, "pulseSpeed", 1.2f);
            SetPrivateField(animOuter, "pulseAmplitude", 0.03f);

            GameObject innerRing = CreateRect("OrbInnerRing", orbRoot.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(88, 88), new Vector2(0, -24));
            Image innerRingImg = AddImage(innerRing, new Color(0.961f, 0.720f, 0.180f, 0.72f));
            innerRingImg.sprite = CreateRingSprite(128, 0.85f, 0.98f);
            innerRingImg.raycastTarget = false;
            var animInner = innerRing.AddComponent<RotatingPortalGraphic>();
            SetPrivateField(animInner, "rotationSpeed", -24f);
            SetPrivateField(animInner, "pulseSpeed", 1.6f);
            SetPrivateField(animInner, "pulseAmplitude", 0.02f);

            GameObject orbCore = CreateRect("OrbCore", orbRoot.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(64, 64), new Vector2(0, -24));
            Image coreImg = AddImage(orbCore, new Color(0.18f, 0.12f, 0.05f, 0.94f));
            coreImg.sprite = CircleSprite;
            coreImg.raycastTarget = false;
            GameObject coreGlow = CreateStretchPanel("CoreGlow", orbCore.transform, new Color(0.961f, 0.65f, 0.14f, 0.45f));
            coreGlow.GetComponent<Image>().sprite = RadialGlowSprite;
            coreGlow.GetComponent<Image>().raycastTarget = false;
            AddText(CreateStretchRect("HourglassIcon", orbCore.transform), "⌛", 24, GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);

            // 1F. Bottom-Left Version & Utility Links + Discreet Desktop Audio/Quit
            GameObject footerRow = CreateRect("BottomLeftFooter", marker.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(660, 28), new Vector2(394, 34));
            AddText(CreateRect("VerText", footerRow.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(290, 24), new Vector2(145, 0)),
                "Pixel Crew  •  BSIT 3-8  •  Version 0.3", 12, new Color(0.65f, 0.60f, 0.54f, 0.85f), TextAnchor.MiddleLeft);

            Button btnBugReport = CreateGhostTextButton("Bug Report", footerRow.transform, new Vector2(22, 0), 110);
            Button btnMapStudio = CreateGhostTextButton("Map Studio", footerRow.transform, new Vector2(140, 0), 110);

            Button btnAudio = CreateUtilityNavButton("AUDIO ON", null, marker.transform, new Vector2(0, 0), 118);
            var audioRt = btnAudio.GetComponent<RectTransform>();
            audioRt.anchorMin = new Vector2(1f, 0f);
            audioRt.anchorMax = new Vector2(1f, 0f);
            audioRt.anchoredPosition = new Vector2(-194, 34);
            Text audioToggleTxt = btnAudio.GetComponentInChildren<Text>();

            Button btnQuit = CreateMenuButton("QUIT", marker.transform, Vector2.zero, 94, 34,
                new Color(0.35f, 0.11f, 0.11f, 0.88f), new Color(0.86f, 0.32f, 0.27f, 0.72f), new Color(1f, 0.85f, 0.85f, 0.95f), 11);
            var quitRt = btnQuit.GetComponent<RectTransform>();
            quitRt.anchorMin = new Vector2(1f, 0f);
            quitRt.anchorMax = new Vector2(1f, 0f);
            quitRt.anchoredPosition = new Vector2(-78, 34);

            GameObject statusObj = CreateRect("StatusText", marker.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(540, 24), new Vector2(100, 34));
            Text statusTxt = AddText(statusObj, "", 11, TextSecondary, TextAnchor.MiddleCenter);

            // Wire Duelyst Main Menu refs into MainMenuManager
            SetPrivateField(menuMgr, "playDrawerToggleButton", btnPlayDrawer);
            SetPrivateField(menuMgr, "playDrawerPanel", playDrawer);
            SetPrivateField(menuMgr, "playDrawerArrowText", playArrowTxt);
            SetPrivateField(menuMgr, "spectatorObservatoryButton", btnObservatory);
            SetPrivateField(menuMgr, "collectionButton", btnCollection);
            SetPrivateField(menuMgr, "dataBankButton", btnDataBank);
            SetPrivateField(menuMgr, "questsButton", btnQuests);
            SetPrivateField(menuMgr, "profileButton", btnProfile);
            SetPrivateField(menuMgr, "friendsButton", btnFriends);
            SetPrivateField(menuMgr, "bugReportButton", btnBugReport);
            SetPrivateField(menuMgr, "mapStudioButton", btnMapStudio);

            SetPrivateField(menuMgr, "playSoloButton", btnSolo);
            SetPrivateField(menuMgr, "customGameButton", btnCustom);
            SetPrivateField(menuMgr, "onlineMultiplayerButton", btnOnline);
            SetPrivateField(menuMgr, "howToPlayButton", btnManual);
            SetPrivateField(menuMgr, "settingsButton", btnSettings);
            SetPrivateField(menuMgr, "audioToggleButton", btnAudio);
            SetPrivateField(menuMgr, "audioToggleText", audioToggleTxt);
            SetPrivateField(menuMgr, "quitGameButton", btnQuit);
            SetPrivateField(menuMgr, "notificationBannerText", statusTxt);

            return mainPanel;
        }

        private static Button CreateUtilityNavButton(string label, string prefixIcon, Transform parent, Vector2 anchoredPos, float width)
        {
            GameObject btnObj = CreateRect("Util_" + label.Replace(" ", ""), parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(width, 38), anchoredPos);
            Image bg = AddPanelFrame(btnObj, BtnDark, GoldBorder);
            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = bg;

            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.22f, 1.12f, 0.92f, 1f);
            cb.pressedColor = new Color(0.86f, 0.80f, 0.72f, 1f);
            btn.colors = cb;

            string text = string.IsNullOrEmpty(prefixIcon) ? label : $"<color=#C2974D>{prefixIcon}</color>  {label}";
            AddText(CreateStretchRect("Txt", btnObj.transform), text, 12, TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            return btn;
        }

        private static Button CreateDuelystMainNavRow(string title, string arrow, string tagLabel, Color tagBgColor, Transform parent, out Text arrowTxt)
        {
            GameObject rowObj = CreateRect("NavRow_" + title.Replace(" ", ""), parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(470, 58), Vector2.zero);
            LayoutElement le = rowObj.AddComponent<LayoutElement>();
            le.preferredHeight = 58;
            le.minHeight = 58;

            Image bg = AddPanelFrame(rowObj, new Color(0.165f, 0.122f, 0.086f, 0.93f), GoldBorder);
            Button btn = rowObj.AddComponent<Button>();
            btn.targetGraphic = bg;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.22f, 1.12f, 0.90f, 1f);
            cb.pressedColor = new Color(0.85f, 0.80f, 0.72f, 1f);
            btn.colors = cb;

            AddText(CreateRect("Chevron", rowObj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28, 40), new Vector2(28, 0)),
                ">", 16, TextSecondary, TextAnchor.MiddleCenter, FontStyle.Bold);

            AddText(CreateRect("Title", rowObj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(220, 40), new Vector2(162, 0)),
                title, 18, TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);

            arrowTxt = null;
            if (!string.IsNullOrEmpty(arrow))
            {
                GameObject arrObj = CreateRect("Arrow", rowObj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26, 26), new Vector2(158, 0));
                arrowTxt = AddText(arrObj, arrow, 12, TextSecondary, TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            if (!string.IsNullOrEmpty(tagLabel))
            {
                GameObject tagObj = CreateRect("PillTag", rowObj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(138, 24), new Vector2(310, 0));
                Image tagImg = AddPanelFrame(tagObj, tagBgColor, tagLabel == "104 CARDS" ? CyanAccent : BronzeBorder);
                tagImg.raycastTarget = false;
                Color tagTxtColor = tagLabel == "104 CARDS" ? new Color(0.75f, 0.95f, 1f) : TextSecondary;
                AddText(CreateStretchRect("Txt", tagObj.transform), tagLabel, 11, tagTxtColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            return btn;
        }

        private static Button CreatePlaySubOption(string title, string subtitle, Color accentColor, Transform parent)
        {
            GameObject btnObj = CreateRect("Sub_" + title.Replace(" ", ""), parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(440, 62), Vector2.zero);
            LayoutElement le = btnObj.AddComponent<LayoutElement>();
            le.preferredHeight = 62;
            le.minHeight = 62;

            Image bg = AddPanelFrame(btnObj, BtnDark, GoldBorder);
            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = bg;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.25f, 1.15f, 0.92f, 1f);
            cb.pressedColor = new Color(0.84f, 0.78f, 0.70f, 1f);
            btn.colors = cb;

            GameObject dot = CreateRect("Icon", btnObj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16, 16), new Vector2(24, 0));
            Image dotImg = AddImage(dot, accentColor);
            dotImg.sprite = CircleSprite;
            dotImg.raycastTarget = false;

            AddText(CreateRect("Title", btnObj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(374, 22), new Vector2(236, 12)),
                title, 14, TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            AddText(CreateRect("Sub", btnObj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(374, 24), new Vector2(236, -12)),
                subtitle, 10, TextSecondary, TextAnchor.MiddleLeft);

            return btn;
        }

        private static Button CreateGhostTextButton(string label, Transform parent, Vector2 anchoredPos, float width)
        {
            GameObject obj = CreateRect("Link_" + label.Replace(" ", ""), parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(width, 24), anchoredPos);
            Image hit = AddImage(obj, Color.clear);
            Button btn = obj.AddComponent<Button>();
            btn.targetGraphic = hit;
            AddText(CreateStretchRect("Txt", obj.transform), "•  " + label, 12, TextSecondary, TextAnchor.MiddleLeft);
            return btn;
        }

        // ==========================================
        // 2. TITLE MODALS (COLLECTION 16 RELICS, DATA BANK, QUESTS, INFO)
        // ==========================================
        private static TitleModalsUI BuildTitleModals(Transform parent, MainMenuAssetRefs assets)
        {
            GameObject host = CreateStretchRect("TitleModalsController", parent);
            TitleModalsUI ctrl = host.AddComponent<TitleModalsUI>();
            ctrl.SetAssetRefs(assets);

            // --- A. Collection (Historical Artifact Codex - 16 Relics) ---
            GameObject colModal = CreateStretchPanel("CollectionModal", host.transform, new Color(0f, 0f, 0f, 0.80f));
            GameObject colBox = CreateRect("Box", colModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1060, 740), Vector2.zero);
            AddPanelFrame(colBox, PanelDark, GoldBorder);

            BuildModalHeader(colBox.transform, "HISTORICAL ARTIFACT CODEX", "Archival repository of all 16 authentic Philippine historical relics across timelines",
                "16 RELICS CATALOGED", out Button colXBtn);

            GameObject filterRow = CreateRect("FilterRow", colBox.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1000, 38), new Vector2(0, -108));
            string[] filterLabels = { "All Relics (16)", "Spanish Era (4)", "American Era (4)", "Japanese Era (4)", "Myth & Legend (4)" };
            List<Button> filterBtns = new List<Button>(5);
            for (int f = 0; f < 5; f++)
            {
                float fx = -396f + f * 198f;
                Button fb = CreateMenuButton(filterLabels[f], filterRow.transform, new Vector2(fx, 0), 188, 32,
                    f == 0 ? new Color(0.961f, 0.720f, 0.180f, 0.20f) : BtnDark,
                    f == 0 ? GoldAccent : BronzeBorder,
                    f == 0 ? GoldAccent : TextPrimary, 11);
                filterBtns.Add(fb);
            }

            // Scrollable 4-column grid for all 16 relics
            GameObject colScrollObj = CreateRect("RelicsScroll", colBox.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1000, 500), new Vector2(0, -32));
            AddPanelFrame(colScrollObj, new Color(0.06f, 0.045f, 0.035f, 0.85f), BronzeBorder);
            ScrollRect colSr = colScrollObj.AddComponent<ScrollRect>();
            colSr.horizontal = false;
            colSr.scrollSensitivity = 28f;

            GameObject colViewport = CreateStretchPanel("Viewport", colScrollObj.transform, Color.clear);
            colViewport.AddComponent<Mask>().showMaskGraphic = false;
            colSr.viewport = colViewport.GetComponent<RectTransform>();

            GameObject colContent = CreateRect("Content", colViewport.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0, 800), Vector2.zero);
            colContent.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            colSr.content = colContent.GetComponent<RectTransform>();

            GridLayoutGroup colGrid = colContent.AddComponent<GridLayoutGroup>();
            colGrid.padding = new RectOffset(16, 16, 16, 16);
            colGrid.cellSize = new Vector2(230, 214);
            colGrid.spacing = new Vector2(14, 14);
            colGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            colGrid.constraintCount = 4;

            ContentSizeFitter colCsf = colContent.AddComponent<ContentSizeFitter>();
            colCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var artifacts = CastawayRoleCatalog.AllArtifacts;
            List<GameObject> relicCards = new List<GameObject>(artifacts.Count);
            List<EraType> relicEras = new List<EraType>(artifacts.Count);

            for (int i = 0; i < artifacts.Count; i++)
            {
                var art = artifacts[i];
                GameObject card = new GameObject($"RelicCard_{i + 1}");
                card.transform.SetParent(colContent.transform, false);
                AddPanelFrame(card, CardDark, BronzeBorder);

                GameObject iconBox = CreateRect("IconBox", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(82, 82), new Vector2(0, -52));
                AddPanelFrame(iconBox, new Color(0.07f, 0.055f, 0.045f, 0.9f), BronzeBorder);
                GameObject iconImgObj = CreateRect("Sprite", iconBox.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(68, 68), Vector2.zero);
                Image iconImg = AddImage(iconImgObj, Color.white);
                iconImg.preserveAspect = true;
                if (assets != null && assets.ArtifactIcons != null && i < assets.ArtifactIcons.Count && assets.ArtifactIcons[i] != null)
                {
                    iconImg.sprite = assets.ArtifactIcons[i];
                }

                AddText(CreateRect("Nick", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(210, 32), new Vector2(0, -14)),
                    art.Nickname.ToUpper(), 12, GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
                AddText(CreateRect("Name", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(210, 32), new Vector2(0, -44)),
                    art.Name, 11, TextPrimary, TextAnchor.MiddleCenter);

                Color eraColor = GetEraAccent(art.Era);
                GameObject eraBadge = CreateRect("EraBadge", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(150, 24), new Vector2(0, 22));
                AddPanelFrame(eraBadge, new Color(eraColor.r * 0.25f, eraColor.g * 0.25f, eraColor.b * 0.25f, 0.9f), eraColor);
                AddText(CreateStretchRect("Txt", eraBadge.transform), GetEraLabel(art.Era), 10, eraColor, TextAnchor.MiddleCenter, FontStyle.Bold);

                relicCards.Add(card);
                relicEras.Add(art.Era);
            }

            Button colCloseBtn = CreateMenuButton("CLOSE CODEX", colBox.transform, new Vector2(0, -330), 960, 42,
                BtnDark, GoldBorder, TextPrimary, 12);
            colModal.SetActive(false);

            // --- B. Historical Data Bank Modal (Clues, Events, Dangers) ---
            GameObject dbModal = CreateStretchPanel("DataBankModal", host.transform, new Color(0f, 0f, 0f, 0.80f));
            GameObject dbBox = CreateRect("Box", dbModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1060, 720), Vector2.zero);
            AddPanelFrame(dbBox, PanelDark, GoldBorder);

            BuildModalHeader(dbBox.transform, "HISTORICAL DATA BANK", "Archival repository of Clues, Historic Encounters, and Hazard Anomalies",
                "104 RECORDS ARCHIVED", out Button dbXBtn);

            GameObject dbTabs = CreateRect("CategoryTabs", dbBox.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(980, 40), new Vector2(0, -108));
            Button dbCluesBtn = CreateMenuButton("CLUES & DECOYS (64)", dbTabs.transform, new Vector2(-320, 0), 300, 36,
                new Color(0.961f, 0.720f, 0.180f, 0.22f), GoldAccent, GoldAccent, 12);
            Button dbEventsBtn = CreateMenuButton("HISTORICAL EVENTS (20)", dbTabs.transform, new Vector2(0, 0), 300, 36,
                BtnDark, BronzeBorder, TextPrimary, 12);
            Button dbDangersBtn = CreateMenuButton("HAZARDS & DANGERS (20)", dbTabs.transform, new Vector2(320, 0), 300, 36,
                BtnDark, BronzeBorder, TextPrimary, 12);

            GameObject dbGridArea = CreateRect("CardGrid", dbBox.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1000, 470), new Vector2(0, -28));
            AddPanelFrame(dbGridArea, new Color(0.06f, 0.045f, 0.035f, 0.85f), BronzeBorder);
            List<Image> dbCardImages = new List<Image>(8);
            List<Text> dbCardLabels = new List<Text>(8);

            for (int i = 0; i < 8; i++)
            {
                int col = i % 4;
                int row = i / 4;
                float cx = -354f + col * 236f;
                float cy = (row == 0) ? 114f : -114f;

                GameObject slot = CreateRect($"CardSlot_{i + 1}", dbGridArea.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(216, 212), new Vector2(cx, cy));
                AddPanelFrame(slot, CardDark, BronzeBorder);

                GameObject cardSpriteObj = CreateRect("CardArtwork", slot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(180, 152), new Vector2(0, 14));
                Image cardImg = AddImage(cardSpriteObj, Color.white);
                cardImg.preserveAspect = true;
                dbCardImages.Add(cardImg);

                Text lbl = AddText(CreateRect("Label", slot.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(196, 28), new Vector2(0, 18)),
                    $"Record #{i + 1}", 11, GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
                dbCardLabels.Add(lbl);
            }

            Button dbCloseBtn = CreateMenuButton("CLOSE DATA BANK", dbBox.transform, new Vector2(0, -318), 320, 42,
                BtnDark, GoldBorder, TextPrimary, 12);
            dbModal.SetActive(false);

            // --- C. Chronosphere Directives (Quests Modal) ---
            GameObject qModal = CreateStretchPanel("QuestsModal", host.transform, new Color(0f, 0f, 0f, 0.80f));
            GameObject qBox = CreateRect("Box", qModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(760, 560), Vector2.zero);
            AddPanelFrame(qBox, PanelDark, GoldBorder);

            BuildModalHeader(qBox.transform, "CHRONOSPHERE DIRECTIVES", "Daily operational mandates to keep spacetime entropy below critical breach",
                "4 DIRECTIVES", out Button qXBtn);

            string[] qTitles =
            {
                "Timeline Stabilizer",
                "Relic Excavation Unit",
                "Temporal Pathfinder",
                "Anomaly Containment"
            };
            string[] qDescs =
            {
                "Complete 1 Expedition match against AI or human operatives (+250 Chrono Shards)",
                "Collect 3 matching Artifact Clues in a single timeline run (+150 Chrono Shards)",
                "Traverse 4 Time Gates across distinct Philippine eras (+200 Chrono Shards)",
                "Clear a Hazard encounter using Aegis Shield or Strategist support (+175 Chrono Shards)"
            };
            string[] qProgs = { "1 / 1 COMPLETE", "2 / 3", "1 / 4", "0 / 1" };

            Button claimBtn1 = null;
            Text claimTxt1 = null;

            for (int q = 0; q < 4; q++)
            {
                float qy = 92f - q * 88f;
                GameObject qCard = CreateRect($"Directive_{q + 1}", qBox.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(690, 76), new Vector2(0, qy));
                AddPanelFrame(qCard, CardDark, q == 0 ? GoldAccent : BronzeBorder);

                AddText(CreateRect("Title", qCard.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(460, 24), new Vector2(246, -20)),
                    qTitles[q], 14, q == 0 ? GoldAccent : TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
                AddText(CreateRect("Desc", qCard.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(490, 32), new Vector2(261, -12)),
                    qDescs[q], 11, TextSecondary, TextAnchor.MiddleLeft);

                if (q == 0)
                {
                    claimBtn1 = CreateMenuButton("CLAIM REWARD", qCard.transform, new Vector2(260, 0), 146, 36,
                        new Color(0.961f, 0.720f, 0.180f, 0.24f), GoldAccent, GoldAccent, 11);
                    claimTxt1 = claimBtn1.GetComponentInChildren<Text>();
                }
                else
                {
                    GameObject pill = CreateRect("Progress", qCard.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(110, 28), new Vector2(-72, 0));
                    AddPanelFrame(pill, BtnDark, BronzeBorder);
                    AddText(CreateStretchRect("Txt", pill.transform), qProgs[q], 11, TextSecondary, TextAnchor.MiddleCenter, FontStyle.Bold);
                }
            }

            Button qCloseBtn = CreateMenuButton("ACKNOWLEDGE DIRECTIVES", qBox.transform, new Vector2(0, -234), 320, 42,
                new Color(0.961f, 0.720f, 0.180f, 0.18f), GoldAccent, GoldAccent, 12);
            qModal.SetActive(false);

            // --- D. Simple Info Modal (Profile, Friends, Bug Report, Map Studio) ---
            GameObject iModal = CreateStretchPanel("InfoModal", host.transform, new Color(0f, 0f, 0f, 0.80f));
            GameObject iBox = CreateRect("Box", iModal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(620, 380), Vector2.zero);
            AddPanelFrame(iBox, PanelDark, GoldBorder);

            Text iTitle = null;
            Text iSub = null;
            GameObject hdrBar = CreateRect("HeaderBar", iBox.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(620, 80), new Vector2(0, -40));
            AddImage(hdrBar, HeaderDark);
            AddImage(CreateRect("HdrRule", hdrBar.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(620, 2), Vector2.zero), BronzeBorder);
            iTitle = AddText(CreateRect("Title", hdrBar.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(480, 30), new Vector2(264, -24)),
                "OPERATIVE DOSSIER", 18, TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            iSub = AddText(CreateRect("Sub", hdrBar.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(480, 22), new Vector2(264, -52)),
                "Field Notice", 11, TextSecondary, TextAnchor.MiddleLeft);
            Button iXBtn = CreateMenuButton("X", hdrBar.transform, new Vector2(276, 0), 34, 34, BtnDark, GoldBorder, GoldAccent, 12);

            Text iBody = AddText(CreateRect("Body", iBox.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(560, 180), new Vector2(0, -10)),
                "Notice details...", 13, TextPrimary, TextAnchor.UpperLeft);

            Button iCloseBtn = CreateMenuButton("CLOSE", iBox.transform, new Vector2(0, -148), 220, 40,
                BtnDark, GoldBorder, GoldAccent, 12);
            iModal.SetActive(false);

            // Wire TitleModalsUI serialized fields
            SetPrivateField(ctrl, "collectionModal", colModal);
            SetPrivateField(ctrl, "collectionCloseBtn", colCloseBtn);
            SetPrivateField(ctrl, "collectionCloseXBtn", colXBtn);
            SetPrivateField(ctrl, "collectionFilterBtns", filterBtns);
            SetPrivateField(ctrl, "collectionCards", relicCards);
            SetPrivateField(ctrl, "collectionCardEras", relicEras);

            SetPrivateField(ctrl, "dataBankModal", dbModal);
            SetPrivateField(ctrl, "dataBankCloseBtn", dbCloseBtn);
            SetPrivateField(ctrl, "dataBankCloseXBtn", dbXBtn);
            SetPrivateField(ctrl, "dataTabCluesBtn", dbCluesBtn);
            SetPrivateField(ctrl, "dataTabEventsBtn", dbEventsBtn);
            SetPrivateField(ctrl, "dataTabDangersBtn", dbDangersBtn);
            SetPrivateField(ctrl, "dataCardImages", dbCardImages);
            SetPrivateField(ctrl, "dataCardLabels", dbCardLabels);

            SetPrivateField(ctrl, "questsModal", qModal);
            SetPrivateField(ctrl, "questsCloseBtn", qCloseBtn);
            SetPrivateField(ctrl, "questsCloseXBtn", qXBtn);
            SetPrivateField(ctrl, "claimQuest1Btn", claimBtn1);
            SetPrivateField(ctrl, "claimQuest1Text", claimTxt1);

            SetPrivateField(ctrl, "infoModal", iModal);
            SetPrivateField(ctrl, "infoTitleText", iTitle);
            SetPrivateField(ctrl, "infoSubtitleText", iSub);
            SetPrivateField(ctrl, "infoBodyText", iBody);
            SetPrivateField(ctrl, "infoCloseBtn", iCloseBtn);
            SetPrivateField(ctrl, "infoCloseXBtn", iXBtn);

            return ctrl;
        }

        private static void BuildModalHeader(Transform boxTransform, string title, string subtitle, string rightPill, out Button closeXBtn)
        {
            RectTransform boxRt = boxTransform.GetComponent<RectTransform>();
            float width = boxRt.sizeDelta.x;

            GameObject hdr = CreateRect("ModalHeader", boxTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(width, 80), new Vector2(0, -40));
            AddImage(hdr, HeaderDark);
            AddImage(CreateRect("BottomRule", hdr.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(width, 2), Vector2.zero), BronzeBorder);

            GameObject iconBox = CreateRect("HdrIcon", hdr.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(44, 44), new Vector2(42, 0));
            AddPanelFrame(iconBox, BtnDark, GoldBorder);
            AddText(CreateStretchRect("Txt", iconBox.transform), "★", 18, GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);

            AddText(CreateRect("Title", hdr.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(620, 28), new Vector2(388, 12)),
                title, 20, TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            AddText(CreateRect("Subtitle", hdr.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(680, 20), new Vector2(418, -14)),
                subtitle, 11, TextSecondary, TextAnchor.MiddleLeft);

            if (!string.IsNullOrEmpty(rightPill))
            {
                GameObject pill = CreateRect("HeaderBadge", hdr.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(190, 32), new Vector2(-168, 0));
                AddPanelFrame(pill, BtnDark, GoldBorder);
                AddText(CreateStretchRect("Txt", pill.transform), rightPill, 11, GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            closeXBtn = CreateMenuButton("X", hdr.transform, Vector2.zero, 36, 36, BtnDark, GoldBorder, GoldAccent, 13);
            RectTransform xRt = closeXBtn.GetComponent<RectTransform>();
            xRt.anchorMin = new Vector2(1f, 0.5f);
            xRt.anchorMax = new Vector2(1f, 0.5f);
            xRt.anchoredPosition = new Vector2(-36, 0);
        }

        // ==========================================
        // 3. CUSTOM GAME LOBBY (Matches latest_lobby_custom.png)
        // ==========================================
        private static CustomLobbyUI BuildCustomLobbyPanel(Transform parent, MainMenuAssetRefs assets)
        {
            GameObject root = CreateStretchPanel("CustomLobbyPanel", parent, new Color(0.03f, 0.024f, 0.02f, 0.88f));
            CustomLobbyUI lobbyUI = root.AddComponent<CustomLobbyUI>();
            if (assets != null && assets.RolePortraits != null)
            {
                lobbyUI.SetRolePortraits(assets.RolePortraits);
            }

            GameObject box = CreateRect("StagingFrame", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1140, 820), Vector2.zero);
            AddPanelFrame(box, PanelDark, GoldBorder);

            BuildModalHeader(box.transform, "CHRONO EXPEDITION STAGING",
                "Operative Cadre Configuration & Spacetime Timeline Synchronization", "4 OPERATIVES", out Button closeXBtn);

            // Mode tabs
            GameObject tabRow = CreateRect("ModeTabs", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1070, 40), new Vector2(0, -108));
            Button localTab = CreateMenuButton("LOCAL EXPEDITION", tabRow.transform, new Vector2(-270, 0), 526, 36,
                new Color(0.55f, 0.40f, 0.14f, 0.45f), GoldAccent, GoldAccent, 12);
            localTab.interactable = false;

            Button onlineTab = CreateMenuButton("ONLINE MULTIPLAYER", tabRow.transform, new Vector2(270, 0), 526, 36,
                BtnDark, BronzeBorder, TextPrimary, 12);

            // Section badge + active count
            GameObject dossierLbl = CreateRect("DossierBadge", box.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(270, 26), new Vector2(170, -148));
            AddPanelFrame(dossierLbl, BtnDark, GoldBorder);
            AddText(CreateStretchRect("Txt", dossierLbl.transform), "OPERATIVE CADRE DOSSIER", 11, GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);

            Text countTxt = AddText(CreateRect("ActiveCount", box.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(260, 26), new Vector2(-164, -148)),
                "4 / 4 OPERATIVES READY", 11, GoldAccent, TextAnchor.MiddleRight, FontStyle.Bold);

            // 6 Presets (matching LobbyScreen.jsx)
            GameObject presetBar = CreateRect("PresetBar", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1070, 74), new Vector2(0, -206));
            Button p1v3 = CreateMenuButton("Solo (1 Human + 3 AI)", presetBar.transform, new Vector2(-362, 18), 344, 30, BtnDark, GoldBorder, TextPrimary, 11);
            Button pRogueChrono = CreateMenuButton("Rogue & Chronomancer", presetBar.transform, new Vector2(0, 18), 344, 30, BtnDark, GoldBorder, GoldAccent, 11);
            Button p2v2 = CreateMenuButton("Dual Strike (2H + 2 AI)", presetBar.transform, new Vector2(362, 18), 344, 30, BtnDark, GoldBorder, TextPrimary, 11);
            Button p4h = CreateMenuButton("Full Cadre (4 Humans)", presetBar.transform, new Vector2(-362, -18), 344, 30, BtnDark, GoldBorder, TextPrimary, 11);
            Button pSpec = CreateMenuButton("Spectator Sim (AI Bots)", presetBar.transform, new Vector2(0, -18), 344, 30, BtnDark, GoldBorder, TextPrimary, 11);
            Button pShuffle = CreateMenuButton("Rebalance Roles", presetBar.transform, new Vector2(362, -18), 344, 30, BtnDark, GoldBorder, GoldAccent, 11);

            // 4 Wide Horizontal Slot Cards (matching latest_lobby_custom.png)
            List<CustomLobbySlotWidgets> widgets = new List<CustomLobbySlotWidgets>(4);
            for (int i = 0; i < 4; i++)
            {
                float y = 104f - i * 116f;
                var slotW = CreateCustomLobbyHorizontalCard(box.transform, i, new Vector2(0, y), assets);
                widgets.Add(slotW);
            }

            // Footer actions
            Button btnBack = CreateMenuButton("RETURN TO MENU", box.transform, new Vector2(-370, -372), 230, 42,
                BtnDark, BronzeBorder, TextPrimary, 12);
            Button btnLaunch = CreateMenuButton("LAUNCH EXPEDITION (4 OPERATIVES)", box.transform, new Vector2(210, -372), 510, 44,
                new Color(0.961f, 0.720f, 0.180f, 0.24f), GoldAccent, GoldAccent, 13);
            Text launchTxt = btnLaunch.GetComponentInChildren<Text>();

            SetPrivateField(lobbyUI, "preset1v3Button", p1v3);
            SetPrivateField(lobbyUI, "presetRogueChronoButton", pRogueChrono);
            SetPrivateField(lobbyUI, "preset2v2Button", p2v2);
            SetPrivateField(lobbyUI, "preset4HumanButton", p4h);
            SetPrivateField(lobbyUI, "presetSpectatorButton", pSpec);
            SetPrivateField(lobbyUI, "presetShuffleButton", pShuffle);
            SetPrivateField(lobbyUI, "slotWidgets", widgets);
            SetPrivateField(lobbyUI, "activeCastawaysCountText", countTxt);
            SetPrivateField(lobbyUI, "backButton", btnBack);
            SetPrivateField(lobbyUI, "closeXButton", closeXBtn);
            SetPrivateField(lobbyUI, "switchToOnlineButton", onlineTab);
            SetPrivateField(lobbyUI, "launchMissionButton", btnLaunch);
            SetPrivateField(lobbyUI, "launchMissionButtonText", launchTxt);

            root.SetActive(false);
            return lobbyUI;
        }

        private static CustomLobbySlotWidgets CreateCustomLobbyHorizontalCard(Transform parent, int index, Vector2 anchoredPos, MainMenuAssetRefs assets)
        {
            var w = new CustomLobbySlotWidgets();
            GameObject card = CreateRect($"CustomSlot_{index + 1}", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1070, 106), anchoredPos);
            AddPanelFrame(card, CardDark, BronzeBorder);
            w.Root = card;

            GameObject stripe = CreateRect("AccentBorder", card.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6, 106), new Vector2(3, 0));
            w.AccentBorder = AddImage(stripe, CastawayRoleCatalog.PlayerSlotColors[index]);

            // Left portrait box
            GameObject activeGroup = CreateStretchRect("ActiveBody", card.transform);
            w.ActiveBodyGroup = activeGroup;

            GameObject portraitObj = CreateRect("Portrait", activeGroup.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(72, 72), new Vector2(56, 0));
            AddPanelFrame(portraitObj, new Color(0.06f, 0.045f, 0.035f, 0.95f), BronzeBorder);
            GameObject portraitImgObj = CreateRect("Sprite", portraitObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60, 60), Vector2.zero);
            w.PortraitImage = AddImage(portraitImgObj, Color.white);
            w.PortraitImage.preserveAspect = true;
            if (assets != null && assets.RolePortraits != null && index < assets.RolePortraits.Count)
            {
                w.PortraitImage.sprite = assets.RolePortraits[index];
            }

            // Slot Header + Badge + SlotTypeDropdown (Top row of card)
            w.SlotHeaderText = AddText(CreateRect("SlotHeader", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(88, 22), new Vector2(150, -18)),
                $"SLOT {index + 1}", 11, CastawayRoleCatalog.PlayerSlotColors[index], TextAnchor.MiddleLeft, FontStyle.Bold);

            GameObject badgeObj = CreateRect("Badge", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(114, 22), new Vector2(238, -18));
            w.BadgeBackground = AddPanelFrame(badgeObj, BtnDark, GoldBorder);
            w.BadgeText = AddText(CreateStretchRect("Txt", badgeObj.transform), "OPERATIVE", 10, GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);

            w.SlotTypeDropdown = CreateDropdown("SlotTypeDropdown", card.transform, new Vector2(-106, -18), 184, 26,
                new[] { "Human Player", "CPU Bot", "Deactivated" }, new Vector2(1f, 1f));

            // Middle row inside ActiveBody: Name Input | Difficulty Dropdown (bots) | 6-Role Dropdown
            w.PlayerNameInput = CreateInputField("NameInput", activeGroup.transform, new Vector2(-292, 0), 272, 32, $"Operative {index + 1}", 12);

            w.AiDifficultyDropdown = CreateDropdown("DifficultyDropdown", activeGroup.transform, new Vector2(-62, 0), 168, 32,
                new[] { "Easy AI", "Standard AI", "Hard AI" }, new Vector2(0.5f, 0.5f));
            w.AiDifficultyDropdown.GetComponent<RectTransform>().anchoredPosition = new Vector2(-62, 0);

            var roles = CastawayRoleCatalog.AllRoles;
            string[] roleLabels = new string[roles.Count];
            for (int r = 0; r < roles.Count; r++) roleLabels[r] = $"{roles[r].DisplayName}";

            w.RoleDropdown = CreateDropdown("RoleDropdown", activeGroup.transform, new Vector2(274, 0), 482, 32,
                roleLabels, new Vector2(0.5f, 0.5f));

            // Bottom row: Passive / Active summary
            GameObject abObj = CreateRect("Abilities", activeGroup.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(936, 22), new Vector2(46, 16));
            w.AbilitiesSummaryText = AddText(abObj, "Passive & Active", 11, TextSecondary, TextAnchor.MiddleLeft);

            // Closed body
            GameObject closedGroup = CreateStretchRect("ClosedBody", card.transform);
            AddText(CreateRect("ClosedMsg", closedGroup.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(540, 30), new Vector2(0, -6)),
                "Slot deactivated (will not deploy into the timeline expedition)", 12, TextSecondary, TextAnchor.MiddleCenter);
            closedGroup.SetActive(false);
            w.ClosedBodyGroup = closedGroup;

            return w;
        }

        // ==========================================
        // 4. ONLINE MULTIPLAYER LOBBY (6 Roles + Duelyst Frame)
        // ==========================================
        private static LobbyRoomUI BuildOnlineLobbyPanel(Transform parent, MainMenuAssetRefs assets)
        {
            GameObject lobbyObj = CreateStretchPanel("LobbyRoomPanel", parent, new Color(0.03f, 0.024f, 0.02f, 0.88f));
            LobbyRoomUI lobbyUI = lobbyObj.AddComponent<LobbyRoomUI>();

            GameObject box = CreateRect("CenterBox", lobbyObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1140, 820), Vector2.zero);
            AddPanelFrame(box, PanelDark, GoldBorder);

            BuildModalHeader(box.transform, "CHRONO EXPEDITION STAGING",
                "Host an anomaly relay room or synchronize via 5-character peer code", "ONLINE RELAY", out Button closeXBtn);

            GameObject tabRow = CreateRect("ModeTabs", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1070, 40), new Vector2(0, -108));
            Button localTab = CreateMenuButton("LOCAL EXPEDITION", tabRow.transform, new Vector2(-270, 0), 526, 36,
                BtnDark, BronzeBorder, TextPrimary, 12);
            Button onlineTab = CreateMenuButton("ONLINE MULTIPLAYER", tabRow.transform, new Vector2(270, 0), 526, 36,
                new Color(0.55f, 0.40f, 0.14f, 0.45f), GoldAccent, GoldAccent, 12);
            onlineTab.interactable = false;

            GameObject innerBox = CreateRect("BodyArea", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1070, 640), new Vector2(0, -64));

            // --- A. Pre-Room Setup Panel ---
            GameObject setupPanel = CreateStretchRect("SetupPanel", innerBox.transform);

            Button tabHost = CreateMenuButton("HOST MISSION", setupPanel.transform, new Vector2(-264, 286), 520, 36,
                new Color(0.961f, 0.720f, 0.180f, 0.22f), GoldAccent, GoldAccent, 12);
            Button tabJoin = CreateMenuButton("JOIN ANOMALY", setupPanel.transform, new Vector2(264, 286), 520, 36,
                BtnDark, BronzeBorder, TextPrimary, 12);

            AddText(CreateRect("NameLbl", setupPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1050, 20), new Vector2(0, 240)),
                "YOUR CASTAWAY CALLSIGN:", 11, TextSecondary, TextAnchor.MiddleLeft, FontStyle.Bold);
            InputField nameInput = CreateInputField("OnlineNameInput", setupPanel.transform, new Vector2(0, 210), 1050, 36, "Temporal Castaway", 13);
            nameInput.text = "Temporal Castaway";

            AddText(CreateRect("RoleLbl", setupPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1050, 20), new Vector2(0, 170)),
                "CHOOSE YOUR CASTAWAY ROLE (6 ARCHETYPES):", 11, TextSecondary, TextAnchor.MiddleLeft, FontStyle.Bold);

            // 6 Role Cards (3 columns x 2 rows)
            var roles = CastawayRoleCatalog.AllRoles;
            List<Button> roleBtns = new List<Button>(roles.Count);
            List<Image> roleHighlights = new List<Image>(roles.Count);
            for (int i = 0; i < roles.Count; i++)
            {
                int col = i % 3;
                int row = i / 3;
                float rx = -354f + (col * 354f);
                float ry = (row == 0) ? 114f : 34f;
                var role = roles[i];

                GameObject rCard = CreateRect($"RoleCard_{role.RoleKey}", setupPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(342, 70), new Vector2(rx, ry));
                Image rBg = AddPanelFrame(rCard, CardDark, new Color(role.ThemeColor.r, role.ThemeColor.g, role.ThemeColor.b, 0.6f));
                roleHighlights.Add(rBg);
                Button rBtn = rCard.AddComponent<Button>();
                roleBtns.Add(rBtn);

                GameObject avObj = CreateRect("Avatar", rCard.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(48, 48), new Vector2(34, 0));
                Image avImg = AddImage(avObj, Color.white);
                avImg.preserveAspect = true;
                if (assets != null && assets.RolePortraits != null && i < assets.RolePortraits.Count && assets.RolePortraits[i] != null)
                {
                    avImg.sprite = assets.RolePortraits[i];
                }

                AddText(CreateRect("Info", rCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(262, 54), new Vector2(30, 0)),
                    $"<b>{role.DisplayName}</b>\n<size=10><color=#B8A690>{role.PassiveName} • {role.ActiveName}</color></size>", 12, TextPrimary, TextAnchor.MiddleLeft);
            }

            GameObject joinCodeBox = CreateRect("JoinCodeContainer", setupPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1050, 70), new Vector2(0, -64));
            AddText(CreateRect("CodeLbl", joinCodeBox.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1050, 20), new Vector2(0, -10)),
                "ANOMALY ROOM CODE:", 11, TextSecondary, TextAnchor.MiddleLeft, FontStyle.Bold);
            InputField joinCodeInput = CreateInputField("JoinCodeInput", joinCodeBox.transform, new Vector2(0, -12), 1050, 38, "e.g. KY72P", 16);

            GameObject relayBadge = CreateRect("RelayBadge", setupPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1050, 44), new Vector2(0, -152));
            AddPanelFrame(relayBadge, new Color(0.11f, 0.25f, 0.36f, 0.45f), CyanAccent);
            AddText(CreateStretchRect("Txt", relayBadge.transform),
                "  Photon Fusion Cloud / Local Relay Ready  •  Configure App ID in SETTINGS for remote matchmaking.",
                11, new Color(0.65f, 0.88f, 1f), TextAnchor.MiddleLeft);

            Button btnSetupBack = CreateMenuButton("RETURN TO MENU", setupPanel.transform, new Vector2(-370, -280), 230, 42, BtnDark, BronzeBorder, TextPrimary, 12);
            Button btnConnect = CreateMenuButton("CREATE ROOM", setupPanel.transform, new Vector2(210, -280), 510, 44,
                new Color(0.961f, 0.720f, 0.180f, 0.24f), GoldAccent, GoldAccent, 13);
            Text connectTxt = btnConnect.GetComponentInChildren<Text>();

            // --- B. Waiting Room Panel ---
            GameObject waitingPanel = CreateStretchRect("WaitingRoomPanel", innerBox.transform);

            GameObject codeBanner = CreateRect("RoomCodeBanner", waitingPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(540, 62), new Vector2(270, -34));
            AddPanelFrame(codeBanner, CardDark, GoldBorder);
            Text codeTxt = AddText(CreateRect("RoomCodeText", codeBanner.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(410, 40), new Vector2(-46, 0)),
                "ANOMALY SYNC CODE: <color=#F5B82E><b>PANAH</b></color>", 18, TextPrimary, TextAnchor.MiddleCenter);
            Button btnCopy = CreateMenuButton("COPY", codeBanner.transform, new Vector2(214, 0), 82, 32, BtnDark, GoldBorder, GoldAccent, 11);

            Text statusTxt = AddText(CreateRect("Status", waitingPanel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1000, 24), new Vector2(0, -82)),
                "Waiting for operatives to synchronize and select Castaways...", 12, CyanAccent, TextAnchor.MiddleCenter);

            Text crewHdr = AddText(CreateRect("CrewHeader", waitingPanel.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(500, 24), new Vector2(250, -114)),
                "CONNECTED CREW (1/4)", 12, TextSecondary, TextAnchor.MiddleLeft, FontStyle.Bold);

            List<Text> nameTexts = new List<Text>();
            List<Text> charTexts = new List<Text>();
            List<Image> banners = new List<Image>();

            for (int i = 0; i < 4; i++)
            {
                float y = 130f - (i * 70f);
                GameObject slotObj = CreateRect($"Slot_{i + 1}", waitingPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(540, 58), new Vector2(-260, y));
                Image slotBg = AddPanelFrame(slotObj, CardDark, BronzeBorder);
                banners.Add(slotBg);

                Text nTxt = AddText(CreateRect("Name", slotObj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(250, 36), new Vector2(138, 0)),
                    $"Slot {i + 1}: Waiting...", 13, TextPrimary, TextAnchor.MiddleLeft);
                nameTexts.Add(nTxt);

                Text cTxt = AddText(CreateRect("Role", slotObj.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(240, 36), new Vector2(-130, 0)),
                    "No Role Selected", 12, GoldAccent, TextAnchor.MiddleRight);
                charTexts.Add(cTxt);
            }

            // Crew Comms Chat Box
            GameObject commsBox = CreateRect("CrewCommsBox", waitingPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(490, 390), new Vector2(276, 16));
            AddPanelFrame(commsBox, CardDark, BronzeBorder);
            AddText(CreateRect("CommsHeader", commsBox.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(450, 26), new Vector2(0, -18)),
                "CREW COMMS  <color=#2ECC71>● LIVE</color>", 12, GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);

            GameObject chatLogObj = CreateRect("ChatLog", commsBox.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(454, 224), new Vector2(0, 28));
            AddPanelFrame(chatLogObj, new Color(0.05f, 0.04f, 0.03f, 0.9f), BronzeBorder);
            Text chatLogTxt = AddText(CreateRect("Txt", chatLogObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(436, 208), Vector2.zero),
                "Crew Comms ready.", 11, TextPrimary, TextAnchor.LowerLeft);

            List<Button> chipBtns = new List<Button>();
            string[] chips = { "Ready!", "Need 1 more", "Target Artifact", "Chrono Shift!" };
            for (int c = 0; c < chips.Length; c++)
            {
                float cx = -168f + (c * 112f);
                Button chip = CreateMenuButton(chips[c], commsBox.transform, new Vector2(cx, -110), 106, 24, BtnDark, GoldBorder, GoldAccent, 9);
                chipBtns.Add(chip);
            }

            InputField chatIn = CreateInputField("ChatInput", commsBox.transform, new Vector2(-50, -156), 344, 34, "Transmit to crew...", 12);
            Button chatSend = CreateMenuButton("SEND", commsBox.transform, new Vector2(174, -156), 94, 34,
                new Color(0.961f, 0.720f, 0.180f, 0.22f), GoldAccent, GoldAccent, 11);

            Button btnReady = CreateMenuButton("<b>READY UP</b>", waitingPanel.transform, new Vector2(-210, -280), 210, 44,
                new Color(0.18f, 0.65f, 0.38f, 0.9f), new Color(0.18f, 0.8f, 0.44f), Color.white, 13);
            Button btnStart = CreateMenuButton("<b>LAUNCH MISSION</b>", waitingPanel.transform, new Vector2(40, -280), 250, 44,
                new Color(0.961f, 0.720f, 0.180f, 0.24f), GoldAccent, GoldAccent, 13);
            Button btnLeave = CreateMenuButton("LEAVE ROOM", waitingPanel.transform, new Vector2(310, -280), 180, 44,
                BtnDark, new Color(0.91f, 0.30f, 0.24f, 0.7f), new Color(1f, 0.78f, 0.78f), 12);

            waitingPanel.SetActive(false);

            // Wire LobbyRoomUI fields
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
            SetPrivateField(lobbyUI, "closeXButton", closeXBtn);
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
            SetPrivateField(lobbyUI, "selectRogueButton", roleBtns.Count > 4 ? roleBtns[4] : null);
            SetPrivateField(lobbyUI, "selectChronomancerButton", roleBtns.Count > 5 ? roleBtns[5] : null);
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
        // 5. RULES & FIELD MANUAL MODAL (Matches latest_manual.png)
        // ==========================================
        private static HowToPlayUI BuildFieldManualModal(Transform parent)
        {
            GameObject modal = CreateStretchPanel("HowToPlayModal", parent, new Color(0f, 0f, 0f, 0.80f));
            GameObject box = CreateRect("Box", modal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(880, 660), Vector2.zero);
            AddPanelFrame(box, PanelDark, GoldBorder);

            HowToPlayUI codexUI = modal.AddComponent<HowToPlayUI>();

            BuildModalHeader(box.transform, "CHRONO FIELD MANUAL & CODEX",
                "Operational directives, operative protocols, and timeline stabilization rules", "DIRECTIVE V0.3", out Button xBtn);

            Text titleTxt = AddText(CreateRect("SubTitle", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(800, 26), new Vector2(0, -96)),
                "MISSION OBJECTIVE & TIMELINES", 13, GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);

            string[] tabLabels = { "Timeline Overview", "Operative Protocols", "Temporal Dynamics", "FIFO Victory Protocol" };
            Button[] tabBtns = new Button[4];
            List<Image> underlines = new List<Image>(5);

            GameObject tabStrip = CreateRect("TabStrip", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(810, 38), new Vector2(0, -132));
            for (int i = 0; i < 4; i++)
            {
                float tx = -303f + (i * 202f);
                Button tBtn = CreateMenuButton(tabLabels[i], tabStrip.transform, new Vector2(tx, 0), 194, 34,
                    i == 0 ? new Color(0.961f, 0.720f, 0.180f, 0.20f) : BtnDark,
                    i == 0 ? GoldAccent : BronzeBorder,
                    i == 0 ? GoldAccent : TextPrimary, 11);

                GameObject ulObj = CreateRect("Underline", tBtn.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(180, 2), Vector2.zero);
                Image ulImg = AddImage(ulObj, GoldAccent);
                ulObj.SetActive(i == 0);

                tabBtns[i] = tBtn;
                if (i == 1) underlines.Add(null); // slot 1 reserved for legacy tabErasButton
                underlines.Add(ulImg);
            }

            GameObject bodyCard = CreateRect("BodyFrame", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(810, 360), new Vector2(0, -34));
            AddPanelFrame(bodyCard, new Color(0.065f, 0.050f, 0.038f, 0.94f), BronzeBorder);
            Text bodyTxt = AddText(CreateRect("BodyText", bodyCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(770, 330), Vector2.zero),
                "Loading field manual...", 13, TextPrimary, TextAnchor.UpperLeft);

            Button closeBtn = CreateMenuButton("ACKNOWLEDGE DIRECTIVES", box.transform, new Vector2(0, -274), 320, 44,
                new Color(0.961f, 0.720f, 0.180f, 0.18f), GoldAccent, GoldAccent, 12);

            SetPrivateField(codexUI, "tabOverviewButton", tabBtns[0]);
            SetPrivateField(codexUI, "tabCharactersButton", tabBtns[1]);
            SetPrivateField(codexUI, "tabTilesButton", tabBtns[2]);
            SetPrivateField(codexUI, "tabTimelineButton", tabBtns[3]);
            SetPrivateField(codexUI, "tabUnderlines", underlines);
            SetPrivateField(codexUI, "contentTitleText", titleTxt);
            SetPrivateField(codexUI, "contentBodyText", bodyTxt);
            SetPrivateField(codexUI, "closeButton", closeBtn);
            SetPrivateField(codexUI, "secondaryCloseButton", xBtn);

            modal.SetActive(false);
            return codexUI;
        }

        // ==========================================
        // 6. SETTINGS MODAL
        // ==========================================
        private static SettingsManager BuildSettingsModal(Transform parent)
        {
            GameObject modal = CreateStretchPanel("SettingsModal", parent, new Color(0f, 0f, 0f, 0.82f));
            GameObject box = CreateRect("Box", modal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(700, 620), Vector2.zero);
            AddPanelFrame(box, PanelDark, GoldBorder);

            SettingsManager settingsMgr = modal.AddComponent<SettingsManager>();

            BuildModalHeader(box.transform, "GAME & RELAY SETTINGS", "Audio calibration, display options, and Photon Fusion configuration", "SYSTEM", out Button closeXBtn);
            if (closeXBtn != null) closeXBtn.onClick.AddListener(() => modal.SetActive(false));

            AddText(CreateRect("AudioHdr", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(620, 24), new Vector2(0, -104)),
                "AUDIO CONTROLS", 12, GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);

            Slider masterSlider = CreateSliderRow("Master Volume", box.transform, new Vector2(0, 160), 0.8f, out Text masterVal);
            Slider musicSlider = CreateSliderRow("Music Volume (BgMusic)", box.transform, new Vector2(0, 120), 0.7f, out Text musicVal);
            Slider sfxSlider = CreateSliderRow("SFX Volume", box.transform, new Vector2(0, 80), 0.9f, out Text sfxVal);
            Toggle muteToggle = CreateToggleRow("Mute All Audio", box.transform, new Vector2(-140, 40));
            Toggle fsToggle = CreateToggleRow("Fullscreen Display", box.transform, new Vector2(140, 40));

            AddText(CreateRect("QualityLbl", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(200, 28), new Vector2(-210, 0)),
                "Graphics Quality", 13, TextPrimary, TextAnchor.MiddleLeft);
            Dropdown qualityDd = CreateDropdown("QualityDropdown", box.transform, new Vector2(95, 0), 370, 30,
                QualitySettings.names.Length > 0 ? QualitySettings.names : new[] { "Low", "Medium", "High" }, new Vector2(0.5f, 0.5f));

            AddText(CreateRect("NetHdr", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(620, 24), new Vector2(0, -46)),
                "PHOTON FUSION CLOUD RELAY", 12, GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);

            InputField appIdInput = CreateInputField("AppIdInput", box.transform, new Vector2(0, -84), 620, 36, "Paste Photon Fusion App ID (leave blank for Local/Offline)", 13);

            Dropdown regionDd = CreateDropdown("RegionDropdown", box.transform, new Vector2(-195, -134), 230, 34,
                new[] { "Asia", "US", "EU", "JP", "KR" }, new Vector2(0.5f, 0.5f));
            Button testBtn = CreateMenuButton("TEST CLOUD CONNECTION", box.transform, new Vector2(120, -134), 370, 34,
                new Color(0.11f, 0.30f, 0.44f, 0.90f), CyanAccent, TextPrimary, 11);

            Text statusTxt = AddText(CreateRect("PhotonStatus", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(620, 28), new Vector2(0, -176)),
                "Ready", 12, TextSecondary, TextAnchor.MiddleLeft);

            Button btnReset = CreateMenuButton("RESET DEFAULTS", box.transform, new Vector2(-150, -252), 210, 42,
                BtnDark, BronzeBorder, TextPrimary, 12);
            Button btnClose = CreateMenuButton("SAVE & CLOSE", box.transform, new Vector2(150, -252), 210, 42,
                new Color(0.961f, 0.720f, 0.180f, 0.22f), GoldAccent, GoldAccent, 12);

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
        // 7. JOIN DIALOG, PAUSE MENU, MISSION PREVIEW, TOAST
        // ==========================================
        private static GameObject CreateJoinRoomDialog(Transform parent)
        {
            GameObject dialog = CreateStretchPanel("JoinRoomDialog", parent, new Color(0f, 0f, 0f, 0.78f));
            GameObject box = CreateRect("Box", dialog.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(460, 240), Vector2.zero);
            AddPanelFrame(box, PanelDark, GoldBorder);

            AddText(CreateRect("Title", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(400, 45), new Vector2(0, -36)),
                "<b>JOIN ANOMALY ROOM</b>\n<size=12>Enter the 5-character Room Code</size>", 16, TextPrimary, TextAnchor.MiddleCenter);

            CreateInputField("InputCode", box.transform, new Vector2(0, 10), 300, 44, "e.g. KY72P", 18);

            Button btnJoin = CreateMenuButton("CONFIRM & JOIN", box.transform, new Vector2(-95, -62), 165, 38,
                new Color(0.18f, 0.65f, 0.38f), new Color(0.18f, 0.80f, 0.44f), Color.white, 11);
            btnJoin.gameObject.name = "Btn_ConfirmJoin";

            Button btnCancel = CreateMenuButton("CANCEL", box.transform, new Vector2(95, -62), 145, 38,
                BtnDark, BronzeBorder, TextPrimary, 11);
            btnCancel.gameObject.name = "Btn_CancelJoin";

            dialog.SetActive(false);
            return dialog;
        }

        private static void BuildPauseMenu(Transform parent, SettingsManager settingsMgr, HowToPlayUI codexUI, bool allowPause)
        {
            GameObject pauseObj = CreateStretchPanel("PauseMenu", parent, new Color(0f, 0f, 0f, 0.84f));
            PauseMenuUI pauseUI = pauseObj.AddComponent<PauseMenuUI>();

            GameObject box = CreateRect("Box", pauseObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(440, 390), Vector2.zero);
            AddPanelFrame(box, PanelDark, GoldBorder);

            AddText(CreateRect("Title", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(400, 50), new Vector2(0, -40)),
                "<b>EXPEDITION PAUSED</b>\n<size=12>PANAHON: Chrono Shift</size>", 20, GoldAccent, TextAnchor.MiddleCenter);

            Button btnResume = CreateMenuButton("RESUME", box.transform, new Vector2(0, 48), 300, 42, new Color(0.961f, 0.720f, 0.180f, 0.22f), GoldAccent, GoldAccent, 12);
            Button btnSettings = CreateMenuButton("SETTINGS", box.transform, new Vector2(0, -4), 300, 42, BtnDark, GoldBorder, TextPrimary, 12);
            Button btnCodex = CreateMenuButton("FIELD MANUAL", box.transform, new Vector2(0, -56), 300, 42, BtnDark, GoldBorder, TextPrimary, 12);
            Button btnQuit = CreateMenuButton("RETURN TO MAIN MENU", box.transform, new Vector2(0, -118), 300, 42, new Color(0.45f, 0.14f, 0.14f, 0.9f), new Color(0.88f, 0.30f, 0.24f), Color.white, 12);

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
            modal = CreateStretchPanel("MissionPreviewModal", parent, new Color(0f, 0f, 0f, 0.84f));
            GameObject box = CreateRect("Box", modal.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(620, 420), Vector2.zero);
            AddPanelFrame(box, PanelDark, GoldAccent);

            AddText(CreateRect("Title", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(560, 44), new Vector2(0, -34)),
                "<b>CHRONO SHIFT ENGAGED</b>", 20, GoldAccent, TextAnchor.MiddleCenter);

            bodyTxt = AddText(CreateRect("Body", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(540, 240), new Vector2(0, -4)),
                "Crew ready.", 14, TextPrimary, TextAnchor.UpperLeft);

            closeBtn = CreateMenuButton("RETURN TO LOBBY", box.transform, new Vector2(0, -164), 240, 42,
                new Color(0.961f, 0.720f, 0.180f, 0.22f), GoldAccent, GoldAccent, 12);

            modal.SetActive(false);
        }

        private static ToastNotificationUI BuildToastBanner(Transform parent)
        {
            GameObject toastObj = CreateRect("ToastBanner", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(360, 72), new Vector2(-200, -96));
            AddPanelFrame(toastObj, PanelDark, GoldBorder);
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
        private static Color GetEraAccent(EraType era)
        {
            switch (era)
            {
                case EraType.SpanishEra: return new Color(0.906f, 0.298f, 0.235f);
                case EraType.AmericanEra: return new Color(0.286f, 0.565f, 0.851f);
                case EraType.JapaneseEra: return new Color(0.180f, 0.800f, 0.443f);
                default: return new Color(0.706f, 0.349f, 0.820f);
            }
        }

        private static string GetEraLabel(EraType era)
        {
            switch (era)
            {
                case EraType.SpanishEra: return "SPANISH ERA";
                case EraType.AmericanEra: return "AMERICAN ERA";
                case EraType.JapaneseEra: return "JAPANESE ERA";
                default: return "MYTH & LEGEND";
            }
        }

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
            outline.effectDistance = new Vector2(1.6f, 1.6f);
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

        private static Sprite CreateCircleSprite(int size)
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
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.Clamp01((1f - d) * half);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Sprite CreateRingSprite(int size, float innerRadius, float outerRadius)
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
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float outerAlpha = Mathf.Clamp01((outerRadius - d) * 24f);
                    float innerAlpha = Mathf.Clamp01((d - innerRadius) * 24f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, outerAlpha * innerAlpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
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

        private static Button CreateMenuButton(string label, Transform parent, Vector2 anchoredPos, float width, float height, Color bgColor, Color borderColor, Color textColor, int fontSize = 13)
        {
            string safeName = "Btn_" + label.Replace(" ", "_").Replace("(", "").Replace(")", "").Replace("&", "and").Replace("<b>", "").Replace("</b>", "").Replace("/", "_");
            GameObject btnObj = CreateRect(safeName, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(width, height), anchoredPos);
            Image bg = AddPanelFrame(btnObj, bgColor, borderColor);
            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = bg;

            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.20f, 1.12f, 0.92f, 1f);
            cb.pressedColor = new Color(0.85f, 0.80f, 0.72f, 1f);
            btn.colors = cb;

            GameObject txtObj = CreateStretchRect("Text", btnObj.transform);
            AddText(txtObj, label, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            return btn;
        }

        private static InputField CreateInputField(string name, Transform parent, Vector2 anchoredPos, float width, float height, string placeholder, int fontSize)
        {
            GameObject inputObj = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(width, height), anchoredPos);
            AddPanelFrame(inputObj, new Color(0.06f, 0.045f, 0.035f, 0.95f), BronzeBorder);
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
            Image bg = AddPanelFrame(ddObj, new Color(0.07f, 0.052f, 0.04f, 0.98f), GoldBorder);

            Dropdown dd = ddObj.AddComponent<Dropdown>();
            dd.targetGraphic = bg;

            GameObject labelObj = CreateStretchRect("Label", ddObj.transform);
            labelObj.GetComponent<RectTransform>().offsetMin = new Vector2(10, 0);
            labelObj.GetComponent<RectTransform>().offsetMax = new Vector2(-24, 0);
            Text labelTxt = AddText(labelObj, options.Length > 0 ? options[0] : "", 11, TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            dd.captionText = labelTxt;

            GameObject arrowObj = CreateRect("Arrow", ddObj.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(20, 20), new Vector2(-12, 0));
            AddText(arrowObj, "▼", 9, GoldAccent, TextAnchor.MiddleCenter);

            GameObject templateObj = CreateRect("Template", ddObj.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0, 170), Vector2.zero);
            templateObj.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            AddPanelFrame(templateObj, PanelDark, GoldBorder);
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
            GameObject itemBg = CreateStretchPanel("Item Background", itemObj.transform, GlassBg);
            GameObject itemCheck = CreateRect("Item Checkmark", itemObj.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12, 12), new Vector2(10, 0));
            Image checkImg = AddImage(itemCheck, GoldAccent);
            GameObject itemLbl = CreateStretchRect("Item Label", itemObj.transform);
            itemLbl.GetComponent<RectTransform>().offsetMin = new Vector2(26, 0);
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
            GameObject row = CreateRect("Row_" + label.Replace(" ", ""), parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(620, 32), anchoredPos);
            AddText(CreateRect("Label", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(220, 28), new Vector2(110, 0)),
                label, 13, TextPrimary, TextAnchor.MiddleLeft);

            GameObject sliderObj = CreateRect("Slider", row.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(300, 20), new Vector2(64, 0));
            Slider slider = sliderObj.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = defaultVal;

            GameObject bgObj = CreateRect("Background", sliderObj.transform, new Vector2(0f, 0.25f), new Vector2(1f, 0.75f), Vector2.zero, Vector2.zero);
            AddImage(bgObj, BronzeBorder);

            GameObject fillArea = CreateRect("Fill Area", sliderObj.transform, new Vector2(0f, 0.25f), new Vector2(1f, 0.75f), new Vector2(-10, 0), Vector2.zero);
            GameObject fill = CreateStretchPanel("Fill", fillArea.transform, GoldAccent);
            slider.fillRect = fill.GetComponent<RectTransform>();

            GameObject handleArea = CreateStretchRect("Handle Slide Area", sliderObj.transform);
            handleArea.GetComponent<RectTransform>().offsetMin = new Vector2(6, 0);
            handleArea.GetComponent<RectTransform>().offsetMax = new Vector2(-6, 0);
            GameObject handle = CreateRect("Handle", handleArea.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16, 16), Vector2.zero);
            Image handleImg = AddImage(handle, TextPrimary);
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
            Image boxImg = AddPanelFrame(box, BtnDark, GoldBorder);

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
