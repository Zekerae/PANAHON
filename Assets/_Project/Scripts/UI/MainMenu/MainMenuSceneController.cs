using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Panahon.V2.Audio;
using Panahon.V2.Core;
using Panahon.V2.Data;

namespace Panahon.V2.UI.MainMenu
{
    /// <summary>
    /// Drives MainMenu.unity with the Duelyst layout and scene transitions into Lobby.unity.
    /// </summary>
    public class MainMenuSceneController : MonoBehaviour
    {
        private ServiceContainer container;
        private AudioService audioService;
        private GameObject playDrawerPanel;
        private GameObject modalRoot;
        private GameObject settingsPanel;
        private Text modalTitleText;
        private Text modalBodyText;
        private Image audioBtnIcon;
        private RectTransform panningMapRect;
        private float panTimer;

        private void Start()
        {
            container = AppCompositionBootstrap.EnsureInitialized();
            container.TryGetService(out audioService);
            if (audioService != null) audioService.OnMuteChanged += HandleMuteChanged;
            BuildUi();
        }

        private void OnDestroy()
        {
            if (audioService != null) audioService.OnMuteChanged -= HandleMuteChanged;
        }

        private void HandleMuteChanged(bool muted)
        {
            if (audioBtnIcon != null) audioBtnIcon.sprite = DuelystUiPrimitives.GetPixelUtilityIcon(muted ? "SoundOff" : "SoundOn");
        }

        private void Update()
        {
            if (panningMapRect != null)
            {
                panTimer += Time.unscaledDeltaTime * 0.22f;
                panningMapRect.anchoredPosition = new Vector2(Mathf.Sin(panTimer) * 70f, Mathf.Cos(panTimer * 0.7f) * 40f);
            }
        }

        private void BuildUi()
        {
            Canvas canvas = DuelystUiPrimitives.CreateRootCanvas("MainMenuCanvas");
            DuelystUiPrimitives.CreateStretchPanel("Bg", canvas.transform, DuelystUiPrimitives.BgDark);

            var reg = container.Registry;

            // Panning Map Backdrop
            var mapMask = DuelystUiPrimitives.CreateStretchRect("MapMask", canvas.transform);
            mapMask.AddComponent<RectMask2D>();
            var mapObj = DuelystUiPrimitives.CreateRect("PanningMap", mapMask.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(2280, 1280), Vector2.zero);
            var mapImg = mapObj.AddComponent<Image>();
            mapImg.color = new Color(0.48f, 0.44f, 0.40f, 1f);
            mapImg.raycastTarget = false;
            if (reg != null && reg.FullMapSprite != null) mapImg.sprite = reg.FullMapSprite;
            panningMapRect = mapObj.GetComponent<RectTransform>();

            DuelystUiPrimitives.CreateStretchPanel("Scrim", canvas.transform, new Color(0.05f, 0.04f, 0.035f, 0.56f)).GetComponent<Image>().raycastTarget = false;

            // Keep the menu controls above the full-screen background and scrim.
            var safe = DuelystUiPrimitives.CreateSafeAreaRoot(canvas.transform);

            // Brand Logo Top-Left inside Safe Area
            var logoBox = DuelystUiPrimitives.CreateRect("LogoBox", safe, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(420, 200), new Vector2(250, -124));
            if (reg != null && reg.LogoSprite != null)
            {
                var logoImg = logoBox.AddComponent<Image>();
                logoImg.sprite = reg.LogoSprite;
                logoImg.preserveAspect = true;
                logoImg.raycastTarget = false;
            }
            else
            {
                DuelystUiPrimitives.AddText(logoBox, "PANAHON\n<size=18>CHRONO SHIFT</size>", 44, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            // Top-Right Utility Bar
            var topBar = DuelystUiPrimitives.CreateRect("TopRightBar", safe, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(420, 64), new Vector2(-230, -48));
            DuelystUiPrimitives.AddFrame(topBar, new Color(0.055f, 0.038f, 0.026f, 0.96f), new Color(0.77f, 0.52f, 0.22f, 0.88f));
            var questsButton = DuelystUiPrimitives.CreateButton("BtnQuests", "", topBar.transform, new Vector2(-135, 0), 54, 48, DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.TextPrimary, 12);
            DuelystUiPrimitives.ApplyPixelButtonSkin(questsButton, false);
            DuelystUiPrimitives.ApplyPixelButtonIcon(questsButton, "Quests", 26);
            questsButton.onClick.AddListener(() => ShowModal("CHRONOSPHERE DIRECTIVES", "1. Timeline Stabilizer — Complete 1 Expedition\n2. Relic Excavation Unit — Collect 3 matching Clues\n3. Temporal Pathfinder — Cross 4 Time Gates\n4. Anomaly Containment — Survive 1 Hazard"));
            var profileButton = DuelystUiPrimitives.CreateButton("BtnProfile", "", topBar.transform, new Vector2(-45, 0), 54, 48, DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.TextPrimary, 12);
            DuelystUiPrimitives.ApplyPixelButtonSkin(profileButton, false);
            DuelystUiPrimitives.ApplyPixelButtonIcon(profileButton, "Profile", 26);
            profileButton
                .onClick.AddListener(() => ShowModal("OPERATIVE PROFILE", $"Callsign: {container.Settings.Current.Callsign}\nPreferred Role: {container.Settings.Current.PreferredRole}\nPlatform: {container.Platform.CurrentPlatformTag}"));
            var menuSettingsButton = DuelystUiPrimitives.CreateButton("BtnSettings", "", topBar.transform, new Vector2(45, 0), 54, 48, DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.TextPrimary, 12);
            DuelystUiPrimitives.ApplyPixelButtonSkin(menuSettingsButton, false);
            DuelystUiPrimitives.ApplyPixelButtonIcon(menuSettingsButton, "Settings", 27);
            menuSettingsButton
                .onClick.AddListener(() =>
                {
                    audioService?.PlayButtonClick();
                    if (settingsPanel != null) settingsPanel.SetActive(true);
                });
            var friendsButton = DuelystUiPrimitives.CreateButton("BtnFriends", "", topBar.transform, new Vector2(135, 0), 54, 48, DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.TextPrimary, 12);
            DuelystUiPrimitives.ApplyPixelButtonSkin(friendsButton, false);
            DuelystUiPrimitives.ApplyPixelButtonIcon(friendsButton, "Friends", 27);
            friendsButton.onClick.AddListener(() => ShowModal("TIMELINE ALLIES", "Enter PLAY > ONLINE MULTIPLAYER to create or join a 5-character crossplay room across Windows, Linux, and Android."));

            // Left Vertical Nav Column
            var navCol = DuelystUiPrimitives.CreateRect("LeftNav", safe, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(450, 560), new Vector2(265, -72));
            var vlg = navCol.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;

            var btnPlay = CreateNavRow("BtnPlay", ">   PLAY", "▼", navCol.transform);
            btnPlay.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                if (playDrawerPanel != null) playDrawerPanel.SetActive(!playDrawerPanel.activeSelf);
            });

            playDrawerPanel = new GameObject("PlayDrawer");
            playDrawerPanel.transform.SetParent(navCol.transform, false);
            playDrawerPanel.AddComponent<RectTransform>().sizeDelta = new Vector2(450, 232);
            DuelystUiPrimitives.AddFrame(playDrawerPanel, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);
            playDrawerPanel.AddComponent<LayoutElement>().preferredHeight = 232;
            var dv = playDrawerPanel.AddComponent<VerticalLayoutGroup>();
            dv.padding = new RectOffset(10, 10, 10, 10);
            dv.spacing = 8f;
            dv.childControlWidth = true;
            dv.childControlHeight = false;

            AddDrawerItem("PLAYER VS. AI (1H + 3 BOT)", LobbyEntryMode.Local1v3, playDrawerPanel.transform);
            AddDrawerItem("ONLINE MULTIPLAYER (CROSSPLAY)", LobbyEntryMode.Online, playDrawerPanel.transform);
            AddDrawerItem("CUSTOM GAME (STAGING)", LobbyEntryMode.Custom, playDrawerPanel.transform);
            AddDrawerItem("CHRONO OBSERVATORY (4 BOTS)", LobbyEntryMode.Spectator, playDrawerPanel.transform);
            playDrawerPanel.SetActive(false);

            CreateNavRow("BtnCollection", ">   COLLECTION", "16 RELICS", navCol.transform).onClick.AddListener(ShowCollection);
            CreateNavRow("BtnDataBank", ">   DATA BANK", "100 CARDS", navCol.transform).onClick.AddListener(ShowDataBank);
            CreateNavRow("BtnManual", ">   MANUAL", "FIELD GUIDE", navCol.transform).onClick.AddListener(ShowManual);

            // Chrono Orb Cluster
            var orb = DuelystUiPrimitives.CreateRect("ChronoOrb", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(180, 140), new Vector2(-180, 0));
            DuelystUiPrimitives.AddFrame(orb, new Color(0.12f, 0.09f, 0.06f, 0.88f), DuelystUiPrimitives.GoldBorder);
            DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateStretchRect("OrbTxt", orb.transform),
                "<size=26><b>0</b></size>\n<size=11>TIMELINE STABLE</size>", 14, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleCenter);

            // Footer Utility Controls
            DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("VersionTxt", safe, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(460, 26), new Vector2(260, 24)),
                "Pixel Crew  •  BSIT 3-8  •  PANAHON V2 (Crossplay Port)", 12, DuelystUiPrimitives.TextSecondary, TextAnchor.MiddleLeft);

            var audioBtn = DuelystUiPrimitives.CreateButton("BtnAudio", "", safe, Vector2.zero, 56, 42,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.TextPrimary, 11);
            DuelystUiPrimitives.ApplyPixelButtonSkin(audioBtn, false);
            var aRt = audioBtn.GetComponent<RectTransform>();
            aRt.anchorMin = new Vector2(1f, 0f);
            aRt.anchorMax = new Vector2(1f, 0f);
            aRt.anchoredPosition = new Vector2(-120, 30);
            audioBtnIcon = DuelystUiPrimitives.ApplyPixelButtonIcon(audioBtn, audioService != null && audioService.IsMuted ? "SoundOff" : "SoundOn", 24);
            audioBtn.onClick.AddListener(() =>
            {
                audioService?.ToggleMute();
            });

            var quitBtn = DuelystUiPrimitives.CreateButton("BtnQuit", "", safe, Vector2.zero, 56, 42,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.TextPrimary, 11);
            DuelystUiPrimitives.ApplyPixelButtonSkin(quitBtn, false);
            var qRt = quitBtn.GetComponent<RectTransform>();
            qRt.anchorMin = new Vector2(1f, 0f);
            qRt.anchorMax = new Vector2(1f, 0f);
            qRt.anchoredPosition = new Vector2(-54, 30);
            DuelystUiPrimitives.ApplyPixelButtonIcon(quitBtn, "Exit", 24);
            quitBtn.onClick.AddListener(Application.Quit);

            BuildModalOverlay(safe);
            settingsPanel = ZoomSettingsPanelBuilder.Build(safe, container.Settings, () => audioService?.PlayButtonClick());
        }

        private Button CreateNavRow(string name, string title, string badge, Transform parent)
        {
            var btn = DuelystUiPrimitives.CreateButton(name, "", parent, Vector2.zero, 450, 56,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.TextPrimary, 16);
            DuelystUiPrimitives.ApplyPixelButtonSkin(btn, false);
            btn.gameObject.AddComponent<LayoutElement>().preferredHeight = 56;
            var txt = btn.GetComponentInChildren<Text>();
            txt.alignment = TextAnchor.MiddleLeft;
            txt.GetComponent<RectTransform>().offsetMin = new Vector2(20, 0);
            txt.text = $"<b>{title}</b>";

            if (!string.IsNullOrEmpty(badge))
            {
                var pill = DuelystUiPrimitives.CreateRect("Badge", btn.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(126, 24), new Vector2(-78, 0));
                DuelystUiPrimitives.AddFrame(pill, DuelystUiPrimitives.HeaderDark, DuelystUiPrimitives.BronzeBorder).raycastTarget = false;
                DuelystUiPrimitives.AddText(DuelystUiPrimitives.CreateStretchRect("Txt", pill.transform), badge, 10, DuelystUiPrimitives.CyanAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            return btn;
        }

        private void AddDrawerItem(string label, LobbyEntryMode mode, Transform drawer)
        {
            var btn = DuelystUiPrimitives.CreateButton("Play_" + mode, label, drawer, Vector2.zero, 430, 46,
                DuelystUiPrimitives.CardDark, DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.TextPrimary, 12);
            DuelystUiPrimitives.ApplyPixelButtonSkin(btn, false);
            btn.gameObject.AddComponent<LayoutElement>().preferredHeight = 46;
            btn.onClick.AddListener(() =>
            {
                audioService?.PlayButtonClick();
                container.Session.RequestedLobbyMode = mode;
                container.SceneLoader.LoadScene(SceneId.Lobby);
            });
        }

        private void BuildModalOverlay(Transform safe)
        {
            modalRoot = DuelystUiPrimitives.CreateStretchPanel("InfoModal", safe, new Color(0f, 0f, 0f, 0.82f));
            var box = DuelystUiPrimitives.CreateRect("Box", modalRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(820, 560), Vector2.zero);
            DuelystUiPrimitives.AddFrame(box, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);

            modalTitleText = DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("Title", box.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(760, 46), new Vector2(0, -34)),
                "TITLE", 20, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);

            modalBodyText = DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("Body", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(760, 390), new Vector2(0, -10)),
                "...", 13, DuelystUiPrimitives.TextPrimary, TextAnchor.UpperLeft);

            var closeButton = DuelystUiPrimitives.CreateButton("CloseModal", "CLOSE", box.transform, new Vector2(0, -242), 220, 40,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.GoldAccent, 12);
            DuelystUiPrimitives.ApplyPixelButtonSkin(closeButton, false);
            closeButton.onClick.AddListener(() => modalRoot.SetActive(false));

            modalRoot.SetActive(false);
        }

        private void ShowModal(string title, string body)
        {
            audioService?.PlayButtonClick();
            if (modalTitleText != null) modalTitleText.text = title;
            if (modalBodyText != null) modalBodyText.text = body;
            if (modalRoot != null) modalRoot.SetActive(true);
        }

        private void ShowCollection()
        {
            var sb = new StringBuilder();
            var arts = container.Registry != null ? container.Registry.Artifacts : null;
            if (arts != null)
            {
                for (int i = 0; i < arts.Count; i++)
                {
                    sb.AppendLine($"• <b>{arts[i].Nickname}</b> — {arts[i].DisplayName} ({arts[i].OriginEra})");
                }
            }
            ShowModal($"HISTORICAL ARTIFACT CODEX ({(arts != null ? arts.Count : 0)} RELICS)", sb.ToString());
        }

        private void ShowDataBank()
        {
            var reg = container.Registry;
            int clues = reg != null ? reg.Clues.Count : 0;
            int events = reg != null ? reg.Events.Count : 0;
            int dangers = reg != null ? reg.Dangers.Count : 0;
            ShowModal("HISTORICAL DATA BANK", $"Indexed ScriptableObject Card Catalog:\n• Clues & Decoys: {clues}\n• Historical Events: {events}\n• Hazards & Dangers: {dangers}\n• Total Card Assets: {clues + events + dangers}");
        }

        private void ShowManual()
        {
            var sb = new StringBuilder();
            sb.AppendLine("<b>Temporal Triangulation + FIFO Protocol:</b>");
            sb.AppendLine("1. Collect a matching Relic Clue in its Origin Era (Step 1).");
            sb.AppendLine("2. Scan a Time Gate portal (Step 2) & verify Displaced Era sightings (Step 3).");
            sb.AppendLine("3. Retrieve from Displaced Era and return to Origin Era Artifact Tile (FIFO Queue Rank #1..#4).");
            sb.AppendLine("4. If Shared Timeline Meter surpasses 5 (reaches 6), spacetime collapses for everyone.");
            ShowModal("CHRONO FIELD MANUAL & CODEX", sb.ToString());
        }
    }
}
