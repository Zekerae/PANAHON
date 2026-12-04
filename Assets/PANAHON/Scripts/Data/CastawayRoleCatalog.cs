using System;
using System.Collections.Generic;
using UnityEngine;

namespace Panahon.Data
{
    public enum CastawayRoleId
    {
        Historian = 0,
        Explorer = 1,
        Guardian = 2,
        Strategist = 3
    }

    public enum LobbySlotType
    {
        Human = 0,
        AI = 1,
        Closed = 2
    }

    public enum AIDifficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2
    }

    [Serializable]
    public class CastawayRoleDefinition
    {
        public CastawayRoleId RoleId;
        public string RoleKey;
        public string DisplayName;
        public string ShortTagline;
        public Color ThemeColor;
        public string PassiveName;
        public string PassiveDescription;
        public string ActiveName;
        public string ActiveDescription;
        public string PortraitAssetPath;
        public Sprite PortraitSprite;
    }

    [Serializable]
    public class LobbySlotConfig
    {
        public int SlotIndex;
        public LobbySlotType SlotType = LobbySlotType.Human;
        public string PlayerName = "Player 1";
        public CastawayRoleId RoleId = CastawayRoleId.Historian;
        public AIDifficulty Difficulty = AIDifficulty.Normal;
    }

    /// <summary>
    /// Shared session configuration populated by the Lobby before transitioning into Gameplay.
    /// </summary>
    public static class PanahonSessionConfig
    {
        public static bool PendingAutoLaunch { get; set; }
        public static bool IsOnlineMatch { get; set; }
        public static string RoomCode { get; set; } = string.Empty;
        public static List<LobbySlotConfig> ActiveSlots { get; } = new List<LobbySlotConfig>();

        public static void SetFromSlots(IEnumerable<LobbySlotConfig> slots, bool isOnline, string roomCode = "")
        {
            IsOnlineMatch = isOnline;
            RoomCode = roomCode ?? string.Empty;
            ActiveSlots.Clear();
            if (slots == null) return;

            foreach (var slot in slots)
            {
                if (slot != null && slot.SlotType != LobbySlotType.Closed)
                {
                    ActiveSlots.Add(new LobbySlotConfig
                    {
                        SlotIndex = slot.SlotIndex,
                        SlotType = slot.SlotType,
                        PlayerName = slot.PlayerName,
                        RoleId = slot.RoleId,
                        Difficulty = slot.Difficulty
                    });
                }
            }
        }
    }

    /// <summary>
    /// Canonical definitions of the 4 Castaway Roles migrated from PANAHON: Chrono Shift (Web v0.3).
    /// </summary>
    public static class CastawayRoleCatalog
    {
        public static readonly Color[] PlayerSlotColors =
        {
            new Color(0.906f, 0.298f, 0.235f), // #E74C3C Red
            new Color(0.204f, 0.596f, 0.859f), // #3498DB Blue
            new Color(0.180f, 0.800f, 0.443f), // #2ECC71 Green
            new Color(0.953f, 0.612f, 0.071f)  // #F39C12 Orange
        };

        public static readonly string[] BotNames =
        {
            "Bot Magellan",
            "Bot Rizal",
            "Bot Luna",
            "Bot Tandang Sora"
        };

        private static CastawayRoleDefinition[] cachedRoles;

        public static IReadOnlyList<CastawayRoleDefinition> AllRoles
        {
            get
            {
                if (cachedRoles == null)
                {
                    cachedRoles = CreateDefaults();
                }
                return cachedRoles;
            }
        }

        public static CastawayRoleDefinition GetRole(CastawayRoleId roleId)
        {
            return GetRole((int)roleId);
        }

        public static CastawayRoleDefinition GetRole(int index)
        {
            var roles = AllRoles;
            if (index < 0 || index >= roles.Count) return roles[0];
            return roles[index];
        }

        private static CastawayRoleDefinition[] CreateDefaults()
        {
            return new[]
            {
                new CastawayRoleDefinition
                {
                    RoleId = CastawayRoleId.Historian,
                    RoleKey = "HISTORIAN",
                    DisplayName = "The Historian",
                    ShortTagline = "Master of historical knowledge",
                    ThemeColor = new Color(0.906f, 0.298f, 0.235f),
                    PassiveName = "Decoy Discard",
                    PassiveDescription = "Discard a drawn Decoy Card (2 Turn CD)",
                    ActiveName = "Clue Decipher",
                    ActiveDescription = "Select 1 of 3 face-down Clue Cards to keep, shuffle the rest (3 Turn CD, 2 Energy)",
                    PortraitAssetPath = "Assets/PANAHON/GameAssets/Characters/Copy of librarian.png"
                },
                new CastawayRoleDefinition
                {
                    RoleId = CastawayRoleId.Explorer,
                    RoleKey = "EXPLORER",
                    DisplayName = "The Explorer",
                    ShortTagline = "Thrives on movement and discovery",
                    ThemeColor = new Color(0.204f, 0.596f, 0.859f),
                    PassiveName = "Chrono-Stride",
                    PassiveDescription = "Reduced Time Gate travel cost to 1 Energy",
                    ActiveName = "Momentum",
                    ActiveDescription = "Pause movement to interact with a tile, then continue remaining moves (2 Turn CD, 2 Energy)",
                    PortraitAssetPath = "Assets/PANAHON/GameAssets/Characters/Copy of adventurer.png"
                },
                new CastawayRoleDefinition
                {
                    RoleId = CastawayRoleId.Guardian,
                    RoleKey = "GUARDIAN",
                    DisplayName = "The Guardian",
                    ShortTagline = "Protects timeline stability",
                    ThemeColor = new Color(0.180f, 0.800f, 0.443f),
                    PassiveName = "Aegis Shield",
                    PassiveDescription = "Reduce any Hazard/Danger Card penalty by 1",
                    ActiveName = "Temporal Repair",
                    ActiveDescription = "Spend 2 Energy to reduce Paradox by 1, OR restore 1 Energy (3 Turn CD)",
                    PortraitAssetPath = "Assets/PANAHON/GameAssets/Characters/Copy of guardian.jpg"
                },
                new CastawayRoleDefinition
                {
                    RoleId = CastawayRoleId.Strategist,
                    RoleKey = "STRATEGIST",
                    DisplayName = "The Strategist",
                    ShortTagline = "Manipulates resources and controls spaces",
                    ThemeColor = new Color(0.953f, 0.612f, 0.071f),
                    PassiveName = "Trap Mastery",
                    PassiveDescription = "+1 Energy when someone triggers your Trap",
                    ActiveName = "Temporal Trap",
                    ActiveDescription = "Plant a Trap (Danger Tile) in your current tile (2 Turn CD, 2 Energy)",
                    PortraitAssetPath = "Assets/PANAHON/GameAssets/Characters/Copy of strategist.png"
                }
            };
        }
    }
}
