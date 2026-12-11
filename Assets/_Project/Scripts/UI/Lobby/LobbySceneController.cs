using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Panahon.V2.Audio;
using Panahon.V2.Core;
using Panahon.V2.Data;
using Panahon.V2.Networking;

namespace Panahon.V2.UI.Lobby
{
    /// <summary>
    /// Drives Lobby.unity: Local Expedition Staging (6 roles, presets, Focus Era) & Online Relay Room.
    /// </summary>
    public class LobbySceneController : MonoBehaviour
    {
        private ServiceContainer container;
        private AudioService audioService;
        private IMultiplayerService netService;

        private readonly List<LobbySlotSetup> slots = new List<LobbySlotSetup>(4);
        private readonly List<Text> slotSummaryTexts = new List<Text>(4);
        private readonly List<Dropdown> roleDropdowns = new List<Dropdown>(4);
        private readonly List<Dropdown> typeDropdowns = new List<Dropdown>(4);

        private Dropdown startEraDropdown;
        private Text onlineStatusText;
        private bool suppressCallbacks;

        private void Start()
        {
            container = AppCompositionBootstrap.EnsureInitialized();
            container.TryGetService(out audioService);
            container.TryGetService(out netService);

            ApplyPreset(container.Session.RequestedLobbyMode);
            BuildUi();
            RefreshSlotUi();
        }

        public void ApplyPreset(LobbyEntryMode mode)
        {
            slots.Clear();
            switch (mode)
            {
                case LobbyEntryMode.Spectator:
                    slots.Add(new LobbySlotSetup { SlotIndex = 0, SlotKind = LobbySlotKind.Ai, PlayerName = "Bot Historian", RoleId = OperativeRoleId.Historian });
                    slots.Add(new LobbySlotSetup { SlotIndex = 1, SlotKind = LobbySlotKind.Ai, PlayerName = "Bot Explorer", RoleId = OperativeRoleId.Explorer });
                    slots.Add(new LobbySlotSetup { SlotIndex = 2, SlotKind = LobbySlotKind.Ai, PlayerName = "Bot Guardian", RoleId = OperativeRoleId.Guardian });
                    slots.Add(new LobbySlotSetup { SlotIndex = 3, SlotKind = LobbySlotKind.Ai, PlayerName = "Bot Strategist", RoleId = OperativeRoleId.Strategist });
                    break;
                default:
                    slots.Add(new LobbySlotSetup { SlotIndex = 0, SlotKind = LobbySlotKind.Human, PlayerName = container != null ? container.Settings.Current.Callsign : "Operative One", RoleId = OperativeRoleId.Historian });
                    slots.Add(new LobbySlotSetup { SlotIndex = 1, SlotKind = LobbySlotKind.Ai, PlayerName = "Bot Explorer", RoleId = OperativeRoleId.Explorer });
                    slots.Add(new LobbySlotSetup { SlotIndex = 2, SlotKind = LobbySlotKind.Ai, PlayerName = "Bot Guardian", RoleId = OperativeRoleId.Guardian });
                    slots.Add(new LobbySlotSetup { SlotIndex = 3, SlotKind = LobbySlotKind.Ai, PlayerName = "Bot Strategist", RoleId = OperativeRoleId.Strategist });
                    break;
            }
        }

        private void BuildUi()
        {
            Canvas canvas = DuelystUiPrimitives.CreateRootCanvas("LobbyCanvas");
            DuelystUiPrimitives.CreateStretchPanel("Bg", canvas.transform, DuelystUiPrimitives.BgDark);
            var safe = DuelystUiPrimitives.CreateSafeAreaRoot(canvas.transform);

            var frame = DuelystUiPrimitives.CreateRect("LobbyBox", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1140, 820), Vector2.zero);
            DuelystUiPrimitives.AddFrame(frame, DuelystUiPrimitives.PanelDark, DuelystUiPrimitives.GoldBorder);

            DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("Hdr", frame.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(740, 44), new Vector2(404, -40)),
                "CHRONO EXPEDITION STAGING", 24, DuelystUiPrimitives.GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);

            // Presets
            var pBar = DuelystUiPrimitives.CreateRect("PresetBar", frame.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1060, 42), new Vector2(0, -104));
            AddPresetButton("Solo (1H + 3 AI)", pBar.transform, -395, () => { ApplyPreset(LobbyEntryMode.Local1v3); RefreshSlotUi(); });
            AddPresetButton("Rogue & Chronomancer", pBar.transform, -132, ApplyRogueChronoPreset);
            AddPresetButton("4-Bot Observatory", pBar.transform, 132, () => { ApplyPreset(LobbyEntryMode.Spectator); RefreshSlotUi(); });
            AddPresetButton("Host Crossplay Room", pBar.transform, 395, HostRelayRoom);

            string[] roleOptions = { "The Historian", "The Explorer", "The Guardian", "The Strategist", "The Rogue", "The Chronomancer" };
            string[] typeOptions = { "Human Player", "CPU Bot", "Deactivated" };

            for (int i = 0; i < 4; i++)
            {
                int slotIdx = i;
                float y = 136f - (i * 116f);
                var card = DuelystUiPrimitives.CreateRect($"SlotCard_{i + 1}", frame.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1060, 102), new Vector2(0, y));
                DuelystUiPrimitives.AddFrame(card, DuelystUiPrimitives.CardDark, DuelystUiPrimitives.BronzeBorder);

                Text sumTxt = DuelystUiPrimitives.AddText(
                    DuelystUiPrimitives.CreateRect("Summary", card.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(460, 72), new Vector2(252, 0)),
                    $"Slot {i + 1}", 13, DuelystUiPrimitives.TextPrimary, TextAnchor.MiddleLeft);
                slotSummaryTexts.Add(sumTxt);

                var typeDd = DuelystUiPrimitives.CreateDropdown("TypeDd", card.transform, new Vector2(90, 0), 190, 34, typeOptions);
                typeDd.onValueChanged.AddListener(val => OnSlotTypeChanged(slotIdx, val));
                typeDropdowns.Add(typeDd);

                var roleDd = DuelystUiPrimitives.CreateDropdown("RoleDd", card.transform, new Vector2(345, 0), 290, 34, roleOptions);
                roleDd.onValueChanged.AddListener(val => OnRoleChanged(slotIdx, (OperativeRoleId)val));
                roleDropdowns.Add(roleDd);
            }

            // Bottom Staging Bar
            DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("EraLbl", frame.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(220, 30), new Vector2(-300, 102)),
                "STARTING ERA SCENE:", 12, DuelystUiPrimitives.TextSecondary, TextAnchor.MiddleLeft, FontStyle.Bold);
            startEraDropdown = DuelystUiPrimitives.CreateDropdown("StartEraDd", frame.transform, new Vector2(-60, -308), 280, 36,
                new[] { "Spanish Era (1521-1898)", "American Era (1898-1946)", "Japanese Era (1942-1945)", "Myth & Legend" });

            onlineStatusText = DuelystUiPrimitives.AddText(
                DuelystUiPrimitives.CreateRect("NetStatus", frame.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(440, 30), new Vector2(290, 102)),
                "Mode: Local / Crossplay Ready", 12, DuelystUiPrimitives.CyanAccent, TextAnchor.MiddleRight);

            DuelystUiPrimitives.CreateButton("BtnBack", "BACK TO MENU", frame.transform, new Vector2(-360, -366), 240, 44,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.BronzeBorder, DuelystUiPrimitives.TextPrimary, 12)
                .onClick.AddListener(() =>
                {
                    audioService?.PlayButtonClick();
                    container.SceneLoader.LoadScene(SceneId.MainMenu);
                });

            DuelystUiPrimitives.CreateButton("BtnLaunch", "LAUNCH EXPEDITION", frame.transform, new Vector2(220, -366), 480, 46,
                new Color(0.961f, 0.720f, 0.180f, 0.24f), DuelystUiPrimitives.GoldAccent, new Color(0.24f, 0.16f, 0.09f, 1f), 14)
                .onClick.AddListener(LaunchMatch);
        }

        private void AddPresetButton(string label, Transform parent, float x, Action onClick)
        {
            DuelystUiPrimitives.CreateButton("Preset_" + label, label, parent, new Vector2(x, 0), 248, 34,
                DuelystUiPrimitives.BtnDark, DuelystUiPrimitives.GoldBorder, DuelystUiPrimitives.TextPrimary, 11)
                .onClick.AddListener(() => { audioService?.PlayButtonClick(); onClick?.Invoke(); });
        }

        private void ApplyRogueChronoPreset()
        {
            ApplyPreset(LobbyEntryMode.Custom);
            slots[2].RoleId = OperativeRoleId.Rogue;
            slots[2].PlayerName = "Bot Rogue";
            slots[3].RoleId = OperativeRoleId.Chronomancer;
            slots[3].PlayerName = "Bot Chronomancer";
            RefreshSlotUi();
        }

        private async void HostRelayRoom()
        {
            if (container != null && container.TryGetService<MultiplayerServiceRouter>(out var router) && router != null)
            {
                try
                {
                    string code = await router.HostLocalLanMatchAsync(slots[0].PlayerName, slots[0].RoleId, 3001);
                    netService = router.Active;
                    container.RegisterService<IMultiplayerService>(netService);
                    if (onlineStatusText != null)
                    {
                        onlineStatusText.text = $"LAN WS Room: {code} (Port {router.EmbeddedLanRelay.BoundPort} • {container.Platform.CurrentPlatformTag})";
                    }
                    return;
                }
                catch (Exception ex)
                {
                    if (onlineStatusText != null) onlineStatusText.text = $"LAN Host Fallback: {ex.Message}";
                }
            }

            if (netService == null) return;
            string fallbackCode = await netService.HostRoomAsync(slots[0].PlayerName, slots[0].RoleId);
            if (onlineStatusText != null)
            {
                onlineStatusText.text = $"Room Code: {fallbackCode} ({container.Platform.CurrentPlatformTag} Host)";
            }
        }

        private void OnSlotTypeChanged(int slotIdx, int value)
        {
            if (suppressCallbacks || slotIdx < 0 || slotIdx >= slots.Count) return;
            slots[slotIdx].SlotKind = (LobbySlotKind)value;
            RefreshSlotUi();
        }

        private void OnRoleChanged(int slotIdx, OperativeRoleId newRole)
        {
            if (suppressCallbacks || slotIdx < 0 || slotIdx >= slots.Count) return;
            OperativeRoleId prevRole = slots[slotIdx].RoleId;
            for (int i = 0; i < slots.Count; i++)
            {
                if (i != slotIdx && slots[i].RoleId == newRole)
                {
                    slots[i].RoleId = prevRole;
                }
            }
            slots[slotIdx].RoleId = newRole;
            RefreshSlotUi();
        }

        private void RefreshSlotUi()
        {
            suppressCallbacks = true;
            for (int i = 0; i < slots.Count; i++)
            {
                if (i < typeDropdowns.Count) typeDropdowns[i].value = (int)slots[i].SlotKind;
                if (i < roleDropdowns.Count) roleDropdowns[i].value = (int)slots[i].RoleId;
                if (i < slotSummaryTexts.Count)
                {
                    var roleDef = container != null && container.Registry != null ? container.Registry.GetRole(slots[i].RoleId) : null;
                    string roleName = roleDef != null ? roleDef.DisplayName : slots[i].RoleId.ToString();
                    string abilities = roleDef != null ? $"{roleDef.PassiveName} / {roleDef.ActiveName}" : "";
                    slotSummaryTexts[i].text = $"<b>SLOT {i + 1}: {slots[i].PlayerName}</b>  [{slots[i].SlotKind}]\n<color=#B8A690>{roleName} — {abilities}</color>";
                }
            }
            suppressCallbacks = false;
        }

        private void LaunchMatch()
        {
            audioService?.PlayButtonClick();
            EraId chosenEra = startEraDropdown != null ? (EraId)startEraDropdown.value : EraId.Spanish;

            var launch = new MatchLaunchContext
            {
                MatchSeed = UnityEngine.Random.Range(1000, 999999),
                IsOnlineMatch = netService != null && netService.IsOnline,
                IsSpectator = container.Session.RequestedLobbyMode == LobbyEntryMode.Spectator,
                RoomCode = netService != null ? netService.RoomCode : string.Empty,
                InitialFocusEra = chosenEra,
                Slots = new List<LobbySlotSetup>(slots)
            };

            container.StateMachine.ResetMatch(ExploringSubPhase.Initiative);
            container.Session.InitializeMatchFromLaunch(launch, chosenEra);
            container.SceneLoader.LoadScene(chosenEra.ToSceneId(), container.StateMachine);
        }
    }
}
