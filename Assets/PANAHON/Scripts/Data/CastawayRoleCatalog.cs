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
        Strategist = 3,
        Rogue = 4,
        Chronomancer = 5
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
    public class WebArtifactDefinition
    {
        public string Id;
        public string Name;
        public string Nickname;
        public EraType Era;
        public string IconAssetPath;
        public string CardAssetPath;
    }

    [Serializable]
    public class LobbySlotConfig
    {
        public int SlotIndex;
        public LobbySlotType SlotType = LobbySlotType.Human;
        public string PlayerName = "Operative One";
        public CastawayRoleId RoleId = CastawayRoleId.Historian;
        public AIDifficulty Difficulty = AIDifficulty.Normal;
    }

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
    /// Canonical definitions of the 6 Castaway Roles and 16 Relics from PANAHON: Chrono Shift (origin/main 3f719a4).
    /// </summary>
    public static class CastawayRoleCatalog
    {
        public static readonly Color[] PlayerSlotColors =
        {
            new Color(0.906f, 0.298f, 0.235f), // Red
            new Color(0.204f, 0.596f, 0.859f), // Blue
            new Color(0.180f, 0.800f, 0.443f), // Green
            new Color(0.953f, 0.612f, 0.071f)  // Orange
        };

        public static readonly string[] BotNames =
        {
            "Bot Magellan",
            "Bot Explorer",
            "Bot Guardian",
            "Bot Strategist"
        };

        private static CastawayRoleDefinition[] cachedRoles;
        private static WebArtifactDefinition[] cachedArtifacts;

        public static IReadOnlyList<CastawayRoleDefinition> AllRoles => cachedRoles ?? (cachedRoles = CreateDefaults());
        public static IReadOnlyList<WebArtifactDefinition> AllArtifacts => cachedArtifacts ?? (cachedArtifacts = CreateArtifacts());

        public static CastawayRoleDefinition GetRole(CastawayRoleId roleId) => GetRole((int)roleId);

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
                    ActiveDescription = "Pause movement to interact with a tile, then continue moving (2 Turn CD, 2 Energy)",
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
                    PortraitAssetPath = "Assets/PANAHON/GameAssets/Characters/Copy of guardian.png"
                },
                new CastawayRoleDefinition
                {
                    RoleId = CastawayRoleId.Strategist,
                    RoleKey = "STRATEGIST",
                    DisplayName = "The Strategist",
                    ShortTagline = "Controls tactical territory and supply lines",
                    ThemeColor = new Color(0.953f, 0.612f, 0.071f),
                    PassiveName = "Supply Line",
                    PassiveDescription = "Grants +1 Energy whenever any operative survives a Danger Card",
                    ActiveName = "Command Post",
                    ActiveDescription = "Fortify tile (+2 Energy for you, 1 Energy toll for rivals, 2 Turn CD)",
                    PortraitAssetPath = "Assets/PANAHON/GameAssets/Characters/Copy of strategist.png"
                },
                new CastawayRoleDefinition
                {
                    RoleId = CastawayRoleId.Rogue,
                    RoleKey = "ROGUE",
                    DisplayName = "The Rogue",
                    ShortTagline = "Master of shadows, traps, and opportunism",
                    ThemeColor = new Color(0.608f, 0.349f, 0.714f),
                    PassiveName = "Trap Mastery",
                    PassiveDescription = "+1 Energy when someone triggers your Trap, and immune to traps",
                    ActiveName = "Temporal Trap",
                    ActiveDescription = "Plant a Trap (Danger Tile) in your current tile (2 Turn CD, 2 Energy)",
                    PortraitAssetPath = "Assets/PANAHON/GameAssets/Characters/rogue_128x128.png"
                },
                new CastawayRoleDefinition
                {
                    RoleId = CastawayRoleId.Chronomancer,
                    RoleKey = "CHRONOMANCER",
                    DisplayName = "The Chronomancer",
                    ShortTagline = "Bends the flow of time and alters destiny",
                    ThemeColor = new Color(0.102f, 0.737f, 0.612f),
                    PassiveName = "Temporal Foresight",
                    PassiveDescription = "Once per 3 turns, adjust rolled die result by +1 or -1 (1-6)",
                    ActiveName = "Time Stop",
                    ActiveDescription = "Skip the next turn of a chosen operative (3 Turn CD, 3 Energy)",
                    PortraitAssetPath = "Assets/PANAHON/GameAssets/Characters/chronomancer_128x128.png"
                }
            };
        }

        private static WebArtifactDefinition[] CreateArtifacts()
        {
            return new[]
            {
                new WebArtifactDefinition { Id = "sp_coin", Name = "1732 Silver Dos Mundos", Nickname = "Barya ng OG", Era = EraType.SpanishEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/spanish_coin.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/1.png" },
                new WebArtifactDefinition { Id = "sp_map", Name = "1734 Murillo Velarde Map", Nickname = "The Philippine Poneglyph", Era = EraType.SpanishEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/spanish_murillo_map.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/3.png" },
                new WebArtifactDefinition { Id = "sp_vase", Name = "Salvaged Ming Porcelain Cargo", Nickname = "Treasure Vase of the Deep Sea", Era = EraType.SpanishEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/spanish_porcelain_Vase.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/2.png" },
                new WebArtifactDefinition { Id = "sp_medallion", Name = "Gintong Relicario ng Intramuros", Nickname = "18 Carat Gold", Era = EraType.SpanishEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/spanish_medallion.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/4.png" },

                new WebArtifactDefinition { Id = "am_typewriter", Name = "Quezon's Underwood No. 5 Typewriter", Nickname = "The Executive Order", Era = EraType.AmericanEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/english_typewritter.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/5.png" },
                new WebArtifactDefinition { Id = "am_paper", Name = "El Renacimiento \"Aves de Rapiña\"", Nickname = "Pahina ng Tadhana", Era = EraType.AmericanEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/english_renacimiento_paper.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/6.png" },
                new WebArtifactDefinition { Id = "am_telephone", Name = "1905 Kellogg Magneto Telephone", Nickname = "Ang Teleponong Walang Private Chat", Era = EraType.AmericanEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/english_telephone.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/7.png" },
                new WebArtifactDefinition { Id = "am_cargo", Name = "Manila Port Sealed Cargo", Nickname = "Kargamentong Selyado", Era = EraType.AmericanEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/englisg_ratified_draft.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/8.png" },

                new WebArtifactDefinition { Id = "jp_marker", Name = "Kilometer 0 Death March Marker", Nickname = "Ruta ng Matatapang", Era = EraType.JapaneseEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/japanese_wooden_marker.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/9.png" },
                new WebArtifactDefinition { Id = "jp_belt", Name = "Senninbari Thousand-Stitch Belt", Nickname = "Ang Belt na Hand Made", Era = EraType.JapaneseEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/japanese_beltnijester.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/10.png" },
                new WebArtifactDefinition { Id = "jp_radio", Name = "SCR-300 Guerrilla Transceiver", Nickname = "Radyo ng Katipunan", Era = EraType.JapaneseEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/japanese_guerrilla_backpack.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/11.png" },
                new WebArtifactDefinition { Id = "jp_litter", Name = "Capas Camp \"Doongan\" Litter", Nickname = "Bamboo Express", Era = EraType.JapaneseEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/japanese_doongan_litter.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/12.png" },

                new WebArtifactDefinition { Id = "my_bulul", Name = "Cordillera Bulul Rice Guardian", Nickname = "The Rice Security Guard", Era = EraType.MythLegendEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/myth_cordillera_bulul.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/13.png" },
                new WebArtifactDefinition { Id = "my_agimat", Name = "Batu-Balani Agimat", Nickname = "Kwintas ni Ravillas", Era = EraType.MythLegendEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/myth_batubalani_agimat.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/14.png" },
                new WebArtifactDefinition { Id = "my_comb", Name = "Sudludan ni Maria Makiling", Nickname = "Suklay ni Diwata", Era = EraType.MythLegendEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/myth_kamagong_comb.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/15.png" },
                new WebArtifactDefinition { Id = "my_kris", Name = "Kris ng Datu", Nickname = "Lothar's Edge", Era = EraType.MythLegendEra, IconAssetPath = "Assets/PANAHON/GameAssets/Artifacts/Png/myth_knife.png", CardAssetPath = "Assets/PANAHON/GameAssets/Cards/UPDATED_ARTIFACT_CARDS/16.png" }
            };
        }
    }
}
