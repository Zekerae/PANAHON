using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Panahon.V2.Data;
using Panahon.V2.UI.Boot;
using Panahon.V2.UI.Gameplay;
using Panahon.V2.UI.Lobby;
using Panahon.V2.UI.MainMenu;
using Panahon.V2.UI.Summary;

namespace Panahon.V2.Editor
{
    /// <summary>
    /// Phase 2 Editor builder generating all ScriptableObject catalogs, PanahonGameRegistry.asset,
    /// the 8 clean decoupled Unity scenes under Assets/_Project/Scenes/, and EditorBuildSettings.
    /// </summary>
    public static class PanahonProjectPhase2Builder
    {
        private const string SoRoot = "Assets/_Project/ScriptableObjects";
        private const string ResourcesRoot = "Assets/_Project/Resources";
        private const string ScenesRoot = "Assets/_Project/Scenes";
        private const string RegistryPath = ResourcesRoot + "/PanahonGameRegistry.asset";
        private const string AssetsBase = "Assets/PANAHON/GameAssets";

        [MenuItem("Tools/P.A.N.A.H.O.N./Phase 2/Build All ScriptableObjects & 8 Scenes", false, 100)]
        public static void BuildAllInteractive()
        {
            BuildAll();
            EditorUtility.DisplayDialog(
                "PANAHON Phase 2 Complete",
                "Generated all ScriptableObjects (4 Eras, 6 Roles, 16 Artifacts, 100 Cards, AudioCatalog, PanahonGameRegistry) and all 8 scenes (Boot -> MainMenu -> Lobby -> 4 Era Scenes -> MatchSummary).",
                "OK");
        }

        public static void BuildAllPhase2AssetsAndScenesBatch()
        {
            BuildAll();
        }

        public static GameRegistrySO BuildAll()
        {
            EnsureFolders();

            var balance = CreateOrUpdateAsset<GameBalanceConfigSO>($"{SoRoot}/Balance/GameBalanceConfig.asset", cfg =>
            {
                cfg.MaxPlayers = 4;
                cfg.StartingEnergy = 10;
                cfg.MaxEnergy = 10;
                cfg.RestEnergyRecovery = 3;
                cfg.TimeGateCost = 2;
                cfg.TimeGateCostExplorer = 1;
                cfg.TimeWarpCost = 2;
                cfg.ReverseTimeCost = 3;
                cfg.ReverseTimeCooldown = 2;
                cfg.MaxParadox = 5;
                cfg.MaxTimelineBreach = 5;
                cfg.GameTimeMinutes = 40;
                cfg.RequiredCluesForArtifact = 3;
                cfg.MaxClueHandSize = 3;
                cfg.FaceUpClueCount = 3;
                cfg.ScoreCompleteMission = 10;
                cfg.ScoreReturnArtifactCorrect = 5;
                cfg.ScoreOptionalObjective = 2;
                cfg.ScorePerClue = 1;
                cfg.ScorePerUnusedEnergy = 1;
                cfg.ScoreParadoxLowBonus = 2;
                cfg.ScoreParadoxMid = 0;
                cfg.ScoreParadoxHighPenalty = -3;
                cfg.ScoreMissionFailurePenalty = -5;
            });

            var paradoxRules = CreateOrUpdateAsset<ParadoxRuleSetSO>($"{SoRoot}/Balance/ParadoxRuleSet.asset", r =>
            {
                r.MinorFrictionThreshold = 2;
                r.TemporalStrainThreshold = 3;
                r.TemporalStrainEnergyLoss = 2;
                r.AnomalyTriggerThreshold = 4;
                r.CriticalBreachThreshold = 5;
                r.CriticalBreachTimelinePenalty = 2;
                r.CriticalBreachResetLevel = 2;
                r.CriticalBreachStunsOperative = true;
                r.PrematureArtifactParadoxPenalty = 1;
                r.EraContaminationParadoxPenalty = 1;
                r.WrongEraReturnParadoxPenalty = 1;
                r.WrongEraReturnTimelinePenalty = 1;
            });

            var audioCatalog = CreateOrUpdateAsset<AudioCatalogSO>($"{SoRoot}/Audio/AudioCatalog.asset", a =>
            {
                a.BgMusic = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AssetsBase}/Audio/BgMusic.mp3");
            });

            var eras = BuildAllEras();
            var roles = BuildAllRoles();
            var artifacts = BuildAllArtifacts();
            var clues = BuildAllCluesAndDecoys(artifacts);
            var events = BuildAllEvents();
            var dangers = BuildAllDangers();

            var registry = CreateOrUpdateAsset<GameRegistrySO>(RegistryPath, reg =>
            {
                reg.BalanceConfig = balance;
                reg.ParadoxRules = paradoxRules;
                reg.AudioCatalog = audioCatalog;
                reg.LogoSprite = LoadSprite($"{AssetsBase}/Branding/panahon_chrono_shift_logo.png");
                reg.FullMapSprite = LoadSprite($"{AssetsBase}/Map/Full Map.png");
                reg.FullMapWithTilesSprite = LoadSprite($"{AssetsBase}/Map/Full Map with Tiles.png");
                reg.EnergyIcon = LoadSprite($"{AssetsBase}/Metrics/ENERGY.png");
                reg.ParadoxIcon = LoadSprite($"{AssetsBase}/Metrics/PARADOX METER.jpeg");
                reg.EmptyTileSprite = LoadSprite($"{AssetsBase}/Tiles/empty_tile.png");
                reg.ClueTileSprite = LoadSprite($"{AssetsBase}/Tiles/clue_tile.png");
                reg.ArtifactTileSprite = LoadSprite($"{AssetsBase}/Tiles/artifact_tile.png");
                reg.EventTileSprite = LoadSprite($"{AssetsBase}/Tiles/event_tile.png");
                reg.DangerTileSprite = LoadSprite($"{AssetsBase}/Tiles/danger_tile.png");
                reg.TimeGateTileSprite = LoadSprite($"{AssetsBase}/Tiles/portal_tile.png");
                reg.ParadoxTileSprite = LoadSprite($"{AssetsBase}/Tiles/paradox_tile.png");
                reg.Eras = eras;
                reg.Roles = roles;
                reg.Artifacts = artifacts;
                reg.Clues = clues;
                reg.Events = events;
                reg.Dangers = dangers;
            });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            BuildAllEightScenes(eras);
            AssetDatabase.SaveAssets();
            Debug.Log("[PANAHON V2] Phase 2 ScriptableObjects and 8 scenes built successfully.");
            return registry;
        }

        private static List<EraDefinitionSO> BuildAllEras()
        {
            var list = new List<EraDefinitionSO>(4);

            // Spanish Era (25 tiles, mario_party path with branching crossroads & 6 junction rules)
            TileKind[] spanishTiles =
            {
                TileKind.Empty, TileKind.Event, TileKind.Empty, TileKind.Danger, TileKind.Empty,
                TileKind.TimeGate, TileKind.Clue, TileKind.Event, TileKind.Empty, TileKind.Event,
                TileKind.Clue, TileKind.Paradox, TileKind.Event, TileKind.Empty, TileKind.Danger,
                TileKind.Empty, TileKind.Clue, TileKind.Empty, TileKind.Empty, TileKind.Danger,
                TileKind.Empty, TileKind.Empty, TileKind.Clue, TileKind.Danger, TileKind.Artifact
            };
            Vector2[] spanishCoords =
            {
                new Vector2(45.9f, 17.6f), new Vector2(44.7f, 22.5f), new Vector2(42.9f, 26.9f), new Vector2(41.0f, 31.4f), new Vector2(43.5f, 34.4f),
                new Vector2(45.4f, 38.6f), new Vector2(37.6f, 29.5f), new Vector2(35.7f, 24.7f), new Vector2(34.1f, 20.0f), new Vector2(32.0f, 15.9f),
                new Vector2(28.6f, 14.1f), new Vector2(25.1f, 13.5f), new Vector2(21.7f, 12.9f), new Vector2(18.4f, 14.5f), new Vector2(17.3f, 18.6f),
                new Vector2(13.9f, 19.2f), new Vector2(10.5f, 19.2f), new Vector2(6.8f, 18.6f), new Vector2(4.2f, 21.8f), new Vector2(3.6f, 26.5f),
                new Vector2(5.0f, 31.6f), new Vector2(8.7f, 35.2f), new Vector2(13.4f, 35.4f), new Vector2(17.1f, 32.3f), new Vector2(17.8f, 25.1f)
            };
            var spanishJunctions = new List<JunctionRuleData>
            {
                new JunctionRuleData { NodeIndex = 3, FromNodeIndex = 2, TargetNodeIndex = 4 },
                new JunctionRuleData { NodeIndex = 3, FromNodeIndex = 5, TargetNodeIndex = 6 },
                new JunctionRuleData { NodeIndex = 3, FromNodeIndex = 6, TargetNodeIndex = 2 },
                new JunctionRuleData { NodeIndex = 6, FromNodeIndex = 3, TargetNodeIndex = 7 },
                new JunctionRuleData { NodeIndex = 6, FromNodeIndex = 7, TargetNodeIndex = 3 },
                new JunctionRuleData { NodeIndex = 0, FromNodeIndex = 1, TargetNodeIndex = 1 }
            };
            list.Add(BuildEraAsset(EraId.Spanish, "spanish", "Spanish Era", "1521-1898",
                new Color(0.906f, 0.298f, 0.235f), new Color(0.32f, 0.22f, 0.16f), new Color(0.11f, 0.06f, 0.04f),
                14, "mario_party", spanishTiles, spanishCoords, new Vector2(25f, 25f), spanishJunctions, true));

            // American Era (25 tiles, loop)
            TileKind[] americanTiles =
            {
                TileKind.Empty, TileKind.Empty, TileKind.Clue, TileKind.Paradox, TileKind.Empty,
                TileKind.Event, TileKind.Empty, TileKind.Clue, TileKind.Danger, TileKind.Event,
                TileKind.Empty, TileKind.Danger, TileKind.Event, TileKind.TimeGate, TileKind.Clue,
                TileKind.Empty, TileKind.Danger, TileKind.Empty, TileKind.Clue, TileKind.Empty,
                TileKind.Event, TileKind.Danger, TileKind.Artifact, TileKind.Empty, TileKind.Empty
            };
            Vector2[] americanCoords =
            {
                new Vector2(93.3f, 24.6f), new Vector2(92.5f, 29.5f), new Vector2(91.5f, 34.0f), new Vector2(89.0f, 37.0f), new Vector2(85.0f, 37.6f),
                new Vector2(82.0f, 35.8f), new Vector2(78.5f, 33.6f), new Vector2(75.0f, 34.2f), new Vector2(71.5f, 34.8f), new Vector2(67.5f, 35.5f),
                new Vector2(63.5f, 35.5f), new Vector2(59.8f, 34.5f), new Vector2(56.4f, 36.8f), new Vector2(53.0f, 43.5f), new Vector2(56.8f, 27.5f),
                new Vector2(60.5f, 26.0f), new Vector2(64.0f, 27.0f), new Vector2(65.5f, 24.5f), new Vector2(69.5f, 22.0f), new Vector2(74.0f, 20.0f),
                new Vector2(78.5f, 20.5f), new Vector2(82.5f, 22.5f), new Vector2(83.5f, 26.5f), new Vector2(82.5f, 31.8f), new Vector2(88.0f, 28.0f)
            };
            list.Add(BuildEraAsset(EraId.American, "american", "American Era", "1898-1946",
                new Color(0.286f, 0.565f, 0.851f), new Color(0.16f, 0.24f, 0.34f), new Color(0.04f, 0.07f, 0.12f),
                0, "loop", americanTiles, americanCoords, new Vector2(73f, 28f), new List<JunctionRuleData>(), false));

            // Japanese Era (25 tiles, loop)
            TileKind[] japaneseTiles =
            {
                TileKind.Empty, TileKind.Empty, TileKind.Danger, TileKind.Clue, TileKind.Paradox,
                TileKind.Event, TileKind.Empty, TileKind.Event, TileKind.Empty, TileKind.Clue,
                TileKind.Event, TileKind.Empty, TileKind.Danger, TileKind.Artifact, TileKind.Danger,
                TileKind.TimeGate, TileKind.Empty, TileKind.Empty, TileKind.Clue, TileKind.Danger,
                TileKind.Empty, TileKind.Event, TileKind.Empty, TileKind.Clue, TileKind.Empty
            };
            Vector2[] japaneseCoords =
            {
                new Vector2(7.7f, 88.0f), new Vector2(7.2f, 94.2f), new Vector2(13.5f, 91.5f), new Vector2(16.8f, 84.7f), new Vector2(20.3f, 79.9f),
                new Vector2(24.8f, 78.2f), new Vector2(28.9f, 79.9f), new Vector2(32.2f, 86.3f), new Vector2(35.4f, 92.3f), new Vector2(39.6f, 93.7f),
                new Vector2(43.6f, 91.6f), new Vector2(45.9f, 86.0f), new Vector2(45.6f, 78.4f), new Vector2(43.5f, 72.5f), new Vector2(42.4f, 66.4f),
                new Vector2(44.6f, 60.5f), new Vector2(38.7f, 59.6f), new Vector2(32.7f, 60.5f), new Vector2(27.8f, 63.1f), new Vector2(22.4f, 61.8f),
                new Vector2(17.4f, 60.1f), new Vector2(11.1f, 59.9f), new Vector2(8.4f, 63.5f), new Vector2(7.6f, 70.7f), new Vector2(7.5f, 80.2f)
            };
            list.Add(BuildEraAsset(EraId.Japanese, "japanese", "Japanese Era", "1942-1945",
                new Color(0.180f, 0.800f, 0.443f), new Color(0.14f, 0.28f, 0.20f), new Color(0.04f, 0.09f, 0.06f),
                0, "loop", japaneseTiles, japaneseCoords, new Vector2(26f, 77f), new List<JunctionRuleData>(), false));

            // Myth & Legend Era (25 tiles, loop)
            TileKind[] mythTiles =
            {
                TileKind.Empty, TileKind.Clue, TileKind.Paradox, TileKind.Event, TileKind.Danger,
                TileKind.Artifact, TileKind.Danger, TileKind.Event, TileKind.Empty, TileKind.Clue,
                TileKind.Danger, TileKind.Empty, TileKind.Event, TileKind.Danger, TileKind.Empty,
                TileKind.Event, TileKind.Empty, TileKind.TimeGate, TileKind.Empty, TileKind.Empty,
                TileKind.Clue, TileKind.Empty, TileKind.Empty, TileKind.Clue, TileKind.Empty
            };
            Vector2[] mythCoords =
            {
                new Vector2(89.6f, 37.3f), new Vector2(89.1f, 46.5f), new Vector2(90.3f, 54.0f), new Vector2(89.4f, 85.0f), new Vector2(85.7f, 87.8f),
                new Vector2(81.5f, 87.6f), new Vector2(78.0f, 83.9f), new Vector2(74.8f, 80.8f), new Vector2(68.2f, 86.9f), new Vector2(65.6f, 92.5f),
                new Vector2(61.2f, 93.9f), new Vector2(57.0f, 91.2f), new Vector2(53.8f, 85.5f), new Vector2(51.2f, 77.6f), new Vector2(53.0f, 70.0f),
                new Vector2(57.4f, 62.5f), new Vector2(58.1f, 56.5f), new Vector2(56.6f, 50.8f), new Vector2(59.5f, 46.5f), new Vector2(63.7f, 46.5f),
                new Vector2(68.4f, 45.8f), new Vector2(71.8f, 52.0f), new Vector2(73.9f, 58.2f), new Vector2(74.4f, 66.5f), new Vector2(82.5f, 45.0f)
            };
            list.Add(BuildEraAsset(EraId.Myth, "myth", "Myth/Legend Era", "Pre-Colonial",
                new Color(0.706f, 0.349f, 0.820f), new Color(0.24f, 0.14f, 0.32f), new Color(0.08f, 0.04f, 0.12f),
                0, "loop", mythTiles, mythCoords, new Vector2(71f, 67f), new List<JunctionRuleData>(), false));

            return list;
        }

        private static EraDefinitionSO BuildEraAsset(
            EraId eraId, string eraKey, string displayName, string years,
            Color accent, Color ambient, Color backdropTint,
            int loopTarget, string pathMode, TileKind[] tiles, Vector2[] coords,
            Vector2 centerPercent, List<JunctionRuleData> junctions, bool spanishBranches)
        {
            return CreateOrUpdateAsset<EraDefinitionSO>($"{SoRoot}/Eras/Era_{eraId}.asset", era =>
            {
                era.EraId = eraId;
                era.EraKey = eraKey;
                era.DisplayName = displayName;
                era.YearSpan = years;
                era.SceneName = eraId.ToSceneId().ToSceneName();
                era.PrimaryAccentColor = accent;
                era.AmbientLightColor = ambient;
                era.BackdropTintColor = backdropTint;
                era.DefaultLoopTarget = loopTarget;
                era.PathMode = pathMode;
                era.Nodes = new List<EraTileNodeData>(25);
                era.JunctionRules = new List<JunctionRuleData>(junctions);

                for (int i = 0; i < 25; i++)
                {
                    int[] outgoing = i < 24 ? new[] { i + 1 } : new[] { loopTarget };
                    if (spanishBranches)
                    {
                        if (i == 3) outgoing = new[] { 4, 6, 2 };
                        else if (i == 5) outgoing = new[] { 3 };
                        else if (i == 6) outgoing = new[] { 7, 3 };
                        else if (i == 14) outgoing = new[] { 15, 13 };
                        else if (i == 24) outgoing = new[] { 14 };
                    }

                    Vector2 pct = coords[i];
                    int elevation = (tiles[i] == TileKind.Artifact || tiles[i] == TileKind.TimeGate) ? 2 : (tiles[i] == TileKind.Paradox ? 1 : 0);
                    Vector3 pos3d = new Vector3((pct.x - centerPercent.x) * 0.42f, elevation * 0.25f, (centerPercent.y - pct.y) * 0.42f);

                    era.Nodes.Add(new EraTileNodeData
                    {
                        Index = i,
                        TileKind = tiles[i],
                        MapPercentPosition = pct,
                        WorldPosition2_5D = pos3d,
                        ElevationLevel = elevation,
                        OutgoingConnections = outgoing
                    });
                }
            });
        }

        private static List<RoleDefinitionSO> BuildAllRoles()
        {
            var specs = new[]
            {
                (OperativeRoleId.Historian, "HISTORIAN", "The Historian", "Master of historical knowledge", new Color(0.906f, 0.298f, 0.235f),
                    "Decoy Discard", "Discard a drawn Decoy Card (2 Turn CD)", 2,
                    "Clue Decipher", "Select 1 of 3 face-down Clue Cards to keep, shuffle the rest", 2, 3, "Copy of librarian.png"),
                (OperativeRoleId.Explorer, "EXPLORER", "The Explorer", "Thrives on movement and discovery", new Color(0.204f, 0.596f, 0.859f),
                    "Chrono-Stride", "Reduced Time Gate travel cost to 1 Energy", 0,
                    "Momentum", "Pause movement to interact with a tile, then continue moving", 2, 2, "Copy of adventurer.png"),
                (OperativeRoleId.Guardian, "GUARDIAN", "The Guardian", "Protects timeline stability", new Color(0.180f, 0.800f, 0.443f),
                    "Aegis Shield", "Reduce any Hazard/Danger Card penalty by 1", 0,
                    "Temporal Repair", "Spend 2 Energy to reduce Paradox by 1, OR restore 1 Energy", 2, 3, "Copy of guardian.png"),
                (OperativeRoleId.Strategist, "STRATEGIST", "The Strategist", "Controls tactical territory and supply lines", new Color(0.953f, 0.612f, 0.071f),
                    "Supply Line", "Grants +1 Energy whenever any operative survives a Danger Card", 0,
                    "Command Post", "Fortify tile (+2 Energy for you, 1 Energy toll for rivals)", 2, 2, "Copy of strategist.png"),
                (OperativeRoleId.Rogue, "ROGUE", "The Rogue", "Master of shadows, traps, and opportunism", new Color(0.608f, 0.349f, 0.714f),
                    "Trap Mastery", "+1 Energy when someone triggers your Trap, and immune to traps", 0,
                    "Temporal Trap", "Plant a Trap (Danger Tile) in your current tile", 2, 2, "rogue_128x128.png"),
                (OperativeRoleId.Chronomancer, "CHRONOMANCER", "The Chronomancer", "Bends the flow of time and alters destiny", new Color(0.102f, 0.737f, 0.612f),
                    "Temporal Foresight", "Once per 3 turns, adjust rolled die result by +1 or -1 (1-6)", 3,
                    "Time Stop", "Skip the next turn of a chosen operative", 3, 3, "chronomancer_128x128.png")
            };

            var list = new List<RoleDefinitionSO>(specs.Length);
            foreach (var s in specs)
            {
                list.Add(CreateOrUpdateAsset<RoleDefinitionSO>($"{SoRoot}/Roles/Role_{s.Item1}.asset", role =>
                {
                    role.RoleId = s.Item1;
                    role.RoleKey = s.Item2;
                    role.DisplayName = s.Item3;
                    role.Tagline = s.Item4;
                    role.ThemeColor = s.Item5;
                    role.PassiveName = s.Item6;
                    role.PassiveDescription = s.Item7;
                    role.PassiveCooldown = s.Item8;
                    role.ActiveName = s.Item9;
                    role.ActiveDescription = s.Item10;
                    role.ActiveEnergyCost = s.Item11;
                    role.ActiveCooldown = s.Item12;
                    role.PortraitSprite = LoadSprite($"{AssetsBase}/Characters/{s.Item13}");
                }));
            }
            return list;
        }

        private static List<ArtifactDefinitionSO> BuildAllArtifacts()
        {
            var specs = new[]
            {
                ("sp_coin", "1732 Silver Dos Mundos", "Barya ng OG", "Currency", EraId.Spanish, "spanish_coin.png", 1),
                ("sp_map", "1734 Murillo Velarde Map", "The Philippine Poneglyph", "Map", EraId.Spanish, "spanish_murillo_map.png", 3),
                ("sp_vase", "Salvaged Ming Porcelain Cargo", "Treasure Vase of the Deep Sea", "Vessel", EraId.Spanish, "spanish_porcelain_Vase.png", 2),
                ("sp_medallion", "Gintong Relicario ng Intramuros", "18 Carat Gold", "Medallion", EraId.Spanish, "spanish_medallion.png", 4),

                ("am_typewriter", "Quezon's Underwood No. 5 Typewriter", "The Executive Order", "Device", EraId.American, "english_typewritter.png", 5),
                ("am_paper", "El Renacimiento \"Aves de Rapiña\"", "Pahina ng Tadhana", "Document", EraId.American, "english_renacimiento_paper.png", 6),
                ("am_telephone", "1905 Kellogg Magneto Telephone", "Ang Teleponong Walang Private Chat", "Communication", EraId.American, "english_telephone.png", 7),
                ("am_cargo", "Manila Port Sealed Cargo", "Kargamentong Selyado", "Cargo", EraId.American, "englisg_ratified_draft.png", 8),

                ("jp_marker", "Kilometer 0 Death March Marker", "Ruta ng Matatapang", "Memorial", EraId.Japanese, "japanese_wooden_marker.png", 10),
                ("jp_belt", "Senninbari Thousand-Stitch Belt", "Ang Belt na Hand Made", "Wearable", EraId.Japanese, "japanese_beltnijester.png", 9),
                ("jp_radio", "SCR-300 Guerrilla Transceiver", "Radyo ng Katipunan", "Device", EraId.Japanese, "japanese_guerrilla_backpack.png", 11),
                ("jp_litter", "Capas Camp \"Doongan\" Litter", "Bamboo Express", "Transport", EraId.Japanese, "japanese_doongan_litter.png", 12),

                ("my_bulul", "Cordillera Bulul Rice Guardian", "The Rice Security Guard", "Idol", EraId.Myth, "myth_cordillera_bulul.png", 13),
                ("my_agimat", "Batu-Balani Agimat", "Kwintas ni Ravillas", "Amulet", EraId.Myth, "myth_batubalani_agimat.png", 14),
                ("my_comb", "Sudludan ni Maria Makiling", "Suklay ni Diwata", "Enchanted Item", EraId.Myth, "myth_kamagong_comb.png", 15),
                ("my_kris", "Kris ng Datu", "Lothar's Edge", "Weapon", EraId.Myth, "myth_knife.png", 16)
            };

            var list = new List<ArtifactDefinitionSO>(16);
            foreach (var s in specs)
            {
                list.Add(CreateOrUpdateAsset<ArtifactDefinitionSO>($"{SoRoot}/Artifacts/{s.Item1}.asset", a =>
                {
                    a.ArtifactId = s.Item1;
                    a.DisplayName = s.Item2;
                    a.Nickname = s.Item3;
                    a.Category = s.Item4;
                    a.OriginEra = s.Item5;
                    a.IconSprite = LoadSprite($"{AssetsBase}/Artifacts/Png/{s.Item6}");
                    a.CardSprite = LoadSprite($"{AssetsBase}/Cards/UPDATED_ARTIFACT_CARDS/{s.Item7}.png");
                }));
            }
            return list;
        }

        private static List<ClueCardSO> BuildAllCluesAndDecoys(List<ArtifactDefinitionSO> artifacts)
        {
            var list = new List<ClueCardSO>(64);
            for (int eraIdx = 0; eraIdx < 4; eraIdx++)
            {
                EraId era = (EraId)eraIdx;
                for (int artOffset = 0; artOffset < 4; artOffset++)
                {
                    var art = artifacts[eraIdx * 4 + artOffset];
                    for (int c = 0; c < 3; c++)
                    {
                        int cardNum = eraIdx * 12 + artOffset * 3 + c + 1;
                        string cid = $"clue_{era.ToEraKey()}_{artOffset}_{c}";
                        list.Add(CreateOrUpdateAsset<ClueCardSO>($"{SoRoot}/Cards/Clues/{cid}.asset", so =>
                        {
                            so.CardId = cid;
                            so.Era = era;
                            so.ArtifactId = art.ArtifactId;
                            so.ArtifactName = art.DisplayName;
                            so.IsDecoy = false;
                            so.Description = $"Clue about {art.DisplayName}";
                            so.CardSprite = LoadSprite($"{AssetsBase}/Cards/UPDATED_CLUE_CARDS/{cardNum}.png");
                        }));
                    }
                }

                for (int d = 0; d < 4; d++)
                {
                    int decoyNum = eraIdx * 4 + d + 1;
                    string did = $"decoy_{era.ToEraKey()}_{d}";
                    list.Add(CreateOrUpdateAsset<ClueCardSO>($"{SoRoot}/Cards/Clues/{did}.asset", so =>
                    {
                        so.CardId = did;
                        so.Era = era;
                        so.ArtifactId = string.Empty;
                        so.ArtifactName = string.Empty;
                        so.IsDecoy = true;
                        so.Description = "Decoy - This clue leads nowhere!";
                        so.CardSprite = LoadSprite($"{AssetsBase}/Cards/UPDATED_DECOY_CARD/{decoyNum}.png");
                    }));
                }
            }
            return list;
        }

        private static List<EventCardSO> BuildAllEvents()
        {
            var specs = new[]
            {
                ("evt_sp_1", "Paldoooo", "Gain +2 Energy and draw 1 Clue Card.", EraId.Spanish, EventEffectKind.GainEnergyAndDrawClue, 2, 1, false, 0, "gold_coins", "galleonBell", 3),
                ("evt_sp_2", "Fiesta now, problem later", "Gain +2 Energy and +1 Individual Paradox.", EraId.Spanish, EventEffectKind.GainEnergyAndParadox, 2, 1, false, 0, "fiesta_confetti_paradox", "guitarFlourish", 2),
                ("evt_sp_3", "Marites Network", "Request 1-for-1 Clue trade (or +2 Energy if denied).", EraId.Spanish, EventEffectKind.MaritesTrade, 2, 0, false, 0, "whispering_shadow", "fanSnap", 1),
                ("evt_sp_4", "Safe ka rito sa Intra", "Sanctuary Shield: negate next Danger Card drawn.", EraId.Spanish, EventEffectKind.SanctuaryShield, 1, 0, false, 0, "sanctuary_shield", "cathedralChime", 4),
                ("evt_sp_5", "Ay nag-glitch", "Global Temporal Disturbance for 2 turns.", EraId.Spanish, EventEffectKind.GlobalTemporalGlitch, 2, 0, false, 0, "rgb_chromatic_split", "crtDistortion", 5),

                ("evt_am_1", "Updated ka dapat dito ah!", "Peek top 3 Clue Cards of current era.", EraId.American, EventEffectKind.PeekTopClues, 3, 0, false, 0, "sepia_ticker_tape", "morseCode", 8),
                ("evt_am_2", "Thomas and Friends", "Immediately advance 3 spaces forward at 0 Energy.", EraId.American, EventEffectKind.FreeAdvanceSteps, 3, 0, false, 0, "train_smoke", "trainWhistle", 7),
                ("evt_am_3", "You're Passed! Passed Away...", "Gain +2 Energy and skip next turn.", EraId.American, EventEffectKind.GainEnergyAndSkipNextTurn, 2, 1, false, 0, "detention_badge", "schoolBell", 10),
                ("evt_am_4", "Free SHIPping fee", "Recover +1 Energy.", EraId.American, EventEffectKind.GainEnergy, 1, 0, false, 0, "cyan_energy_ripple", "foghorn", 9),
                ("evt_am_5", "Ay nag-glitch", "Global Temporal Disturbance for 2 turns.", EraId.American, EventEffectKind.GlobalTemporalGlitch, 2, 0, false, 0, "rgb_chromatic_split", "crtDistortion", 6),

                ("evt_jp_1", "Secret Chismis", "Choose 1 specific Clue Card from current era deck.", EraId.Japanese, EventEffectKind.SecretChismisPick, 1, 0, false, 0, "classified_folder", "radioDialStatic", 12),
                ("evt_jp_2", "Radyo patrol, iwas gulo", "Decrease Shared Timeline Meter by -1.", EraId.Japanese, EventEffectKind.ReduceTimelineMeter, -1, 0, false, 0, "timeline_cooling_waves", "radioBroadcast", 14),
                ("evt_jp_3", "Kayamanan ng Buwaya", "Gain +3 Energy (capped at 10).", EraId.Japanese, EventEffectKind.GainEnergy, 3, 0, false, 0, "golden_crate_burst", "crateCrack", 13),
                ("evt_jp_4", "HIDEous plan", "Skip 2 turns to restore Energy 10 OR Paradox 0.", EraId.Japanese, EventEffectKind.HideousPlanChoice, 2, 10, false, 0, "dimmed_spotlight", "trapdoorLatch", 15),
                ("evt_jp_5", "Ay nag-glitch", "Global Temporal Disturbance for 2 turns.", EraId.Japanese, EventEffectKind.GlobalTemporalGlitch, 2, 0, false, 0, "rgb_chromatic_split", "crtDistortion", 11),

                ("evt_my_1", "Diwata Pares blessing", "Gain +2 Energy and cleanse -2 Paradox.", EraId.Myth, EventEffectKind.CleanseParadoxAndGainEnergy, 2, -2, false, 0, "forest_fireflies", "kulintangChord", 17),
                ("evt_my_2", "Anito Grab", "Optional: spend 2 Energy to draw 1 Clue Card.", EraId.Myth, EventEffectKind.AnitoGrabExchange, 2, 1, false, 0, "cyan_spirit_wisps", "spiritWisp", 18),
                ("evt_my_3", "Healing for everything", "Restore +2 Energy in Myth or +1 in other eras.", EraId.Myth, EventEffectKind.HealAllOperativesMythBonus, 2, 1, false, 0, "water_ripple", "waterRipple", 19),
                ("evt_my_4", "Bato-bato sa langit", "Roll D6: on 4-6, pick any Era to draw 1 Clue Card.", EraId.Myth, EventEffectKind.BatoBatoRollChooseEra, 4, 1, true, 4, "floating_rune_stones", "runeBeam", 20),
                ("evt_my_5", "Ay nag-glitch", "Global Temporal Disturbance for 2 turns.", EraId.Myth, EventEffectKind.GlobalTemporalGlitch, 2, 0, false, 0, "rgb_chromatic_split", "crtDistortion", 16)
            };

            var list = new List<EventCardSO>(20);
            foreach (var s in specs)
            {
                list.Add(CreateOrUpdateAsset<EventCardSO>($"{SoRoot}/Cards/Events/{s.Item1}.asset", e =>
                {
                    e.CardId = s.Item1;
                    e.CardName = s.Item2;
                    e.Description = s.Item3;
                    e.Era = s.Item4;
                    e.EffectKind = s.Item5;
                    e.PrimaryValue = s.Item6;
                    e.SecondaryValue = s.Item7;
                    e.NeedsD6Roll = s.Item8;
                    e.RollPassMin = s.Item9;
                    e.VfxTag = s.Item10;
                    e.SfxTag = s.Item11;
                    e.CardSprite = LoadSprite($"{AssetsBase}/Cards/UPDATED EVENT CARDS/{s.Item12}.png");
                }));
            }
            return list;
        }

        private static List<DangerCardSO> BuildAllDangers()
        {
            var specs = new[]
            {
                ("dng_sp_1", "Bulkang galit", "Group Hazard!", "All 4 players roll D6: 6 escapes, 1-5 loses 3 Energy.", EraId.Spanish, true, DangerCheckKind.Exact, 6, DangerFailEffectKind.LoseEnergy, 3, 0, "falling_ash", "volcanoRumble", 2),
                ("dng_sp_2", "Tulisan sa Dagat", "Pirate Corsairs", "Roll 4-6 safe; 1-3 lose 1 Clue and 1 Energy.", EraId.Spanish, false, DangerCheckKind.GreaterOrEqual, 4, DangerFailEffectKind.LoseClueAndEnergy, 1, 1, "cutlass_slash", "cannonBlast", 1),
                ("dng_sp_3", "Huli ka, Indio!", "Guardia Civil Patrol", "Odd safe; Even skips next turn.", EraId.Spanish, false, DangerCheckKind.Odd, 0, DangerFailEffectKind.SkipNextTurn, 1, 0, "amber_torchlight", "guardWhistle", 4),
                ("dng_sp_4", "Bagyong Espanya", "Tropical Storm", "Roll 1-4 safe; 5-6 lose 1 Energy and +1 Paradox.", EraId.Spanish, false, DangerCheckKind.LessOrEqual, 4, DangerFailEffectKind.LoseEnergyAndParadox, 1, 1, "whipping_rain", "thunderclap", 3),

                ("dng_am_1", "Basa na ba ang lahat", "Surging Floodwater", "Odd safe; Even moves 3 spaces backward.", EraId.American, false, DangerCheckKind.Odd, 0, DangerFailEffectKind.MoveBackSpaces, 3, 0, "floodwater_wave", "floodSplash", 5),
                ("dng_am_2", "Goodbye, Philippines!", "Explosive Payload", "Roll 5-6 defuse; 1-4 Shared Timeline +1.", EraId.American, false, DangerCheckKind.GreaterOrEqual, 5, DangerFailEffectKind.IncreaseTimelineMeter, 1, 0, "orange_shockwave", "airRaidSiren", 8),
                ("dng_am_3", "Lindol-lindulan", "Seismic Tremor", "Even safe; Odd lose 1 Energy and +1 Paradox.", EraId.American, false, DangerCheckKind.Even, 0, DangerFailEffectKind.LoseEnergyAndParadox, 1, 1, "cracking_pavement", "earthquakeRumble", 7),
                ("dng_am_4", "Patrol de Albino", "Curfew Patrol", "Roll 1-2 safe; 3-6 skip next turn.", EraId.American, false, DangerCheckKind.LessOrEqual, 2, DangerFailEffectKind.SkipNextTurn, 1, 0, "police_flashing", "policeSiren", 6),

                ("dng_jp_1", "Tagu-taguan sa Hapon", "Searchlight Evasion", "Roll 3-6 safe; 1-2 skip next turn.", EraId.Japanese, false, DangerCheckKind.GreaterOrEqual, 3, DangerFailEffectKind.SkipNextTurn, 1, 0, "sweeping_searchlight", "marchingBoots", 10),
                ("dng_jp_2", "Surpresa pero Sundalo", "Garrison Ambush", "Roll 1-3 safe; 4-6 move 3 spaces backward.", EraId.Japanese, false, DangerCheckKind.LessOrEqual, 3, DangerFailEffectKind.MoveBackSpaces, 3, 0, "bayonet_glint", "bayonetAlarm", 12),
                ("dng_jp_3", "Inspection Reveal: Kabado", "Kempeitai Checkpoint", "Odd safe; Even reveal hand & discard 1 Mission Clue.", EraId.Japanese, false, DangerCheckKind.Odd, 0, DangerFailEffectKind.RevealHandAndLoseMissionClue, 1, 0, "red_ink_stamp", "heartbeatStamp", 9),
                ("dng_jp_4", "Gumalawgaw si Earth", "Ground Tremor", "Even safe; Odd move 2 spaces backward.", EraId.Japanese, false, DangerCheckKind.Even, 0, DangerFailEffectKind.MoveBackSpaces, 2, 0, "falling_rocks", "rockCrumble", 11),

                ("dng_my_1", "Gojo na Lumilipad", "Manananggal Swoop", "Even safe; Odd lose 2 Energy.", EraId.Myth, false, DangerCheckKind.Even, 0, DangerFailEffectKind.LoseEnergy, 2, 0, "bat_shadow", "nightHowl", 16),
                ("dng_my_2", "Isoy break na Kapre", "Enchanted Balete Tree", "Roll 4-6 safe; 1-3 lose 2 Energy and move 2 back.", EraId.Myth, false, DangerCheckKind.GreaterOrEqual, 4, DangerFailEffectKind.LoseEnergyAndMoveBack, 2, 2, "cigar_smoke", "kapreLaughter", 15),
                ("dng_my_3", "Scammer na Engkanto", "Trickster Illusion", "Roll 1-2 safe; 3-6 convert 1 valid Clue into Decoy.", EraId.Myth, false, DangerCheckKind.LessOrEqual, 2, DangerFailEffectKind.ConvertClueToDecoy, 1, 0, "trickster_mirage", "tricksterGlitch", 14),
                ("dng_my_4", "Baby ama", "Tiyanak Wail", "Odd safe; Even lose 2 Energy and +1 Paradox.", EraId.Myth, false, DangerCheckKind.Odd, 0, DangerFailEffectKind.LoseEnergyAndParadox, 2, 1, "red_claw_scratch", "babySnarl", 13)
            };

            var list = new List<DangerCardSO>(16);
            foreach (var s in specs)
            {
                list.Add(CreateOrUpdateAsset<DangerCardSO>($"{SoRoot}/Cards/Dangers/{s.Item1}.asset", d =>
                {
                    d.CardId = s.Item1;
                    d.CardName = s.Item2;
                    d.Nickname = s.Item3;
                    d.Description = s.Item4;
                    d.Era = s.Item5;
                    d.IsGroupHazard = s.Item6;
                    d.CheckKind = s.Item7;
                    d.CheckThreshold = s.Item8;
                    d.FailEffectKind = s.Item9;
                    d.PrimaryPenalty = s.Item10;
                    d.SecondaryPenalty = s.Item11;
                    d.VfxTag = s.Item12;
                    d.SfxTag = s.Item13;
                    d.CardSprite = LoadSprite($"{AssetsBase}/Cards/UPDATED DANGER CARDS/{s.Item14}.png");
                }));
            }
            return list;
        }

        private static void BuildAllEightScenes(List<EraDefinitionSO> eras)
        {
            var scenePaths = new List<EditorBuildSettingsScene>(8);

            scenePaths.Add(CreateBootScene(SceneId.Boot));
            scenePaths.Add(CreateControllerScene<MainMenuSceneController>(SceneId.MainMenu, "MainMenuRoot", new Color(0.055f, 0.043f, 0.035f)));
            scenePaths.Add(CreateControllerScene<LobbySceneController>(SceneId.Lobby, "LobbyRoot", new Color(0.055f, 0.043f, 0.035f)));

            for (int i = 0; i < eras.Count; i++)
            {
                scenePaths.Add(CreateEraScene(eras[i]));
            }

            scenePaths.Add(CreateControllerScene<MatchSummarySceneController>(SceneId.MatchSummary, "MatchSummaryRoot", new Color(0.04f, 0.05f, 0.08f)));

            EditorBuildSettings.scenes = scenePaths.ToArray();
        }

        private static EditorBuildSettingsScene CreateBootScene(SceneId sceneId)
        {
            return CreateControllerScene<BootSceneController>(sceneId, "BootLoaderRoot", new Color(0.04f, 0.03f, 0.025f));
        }

        private static EditorBuildSettingsScene CreateControllerScene<T>(SceneId sceneId, string rootName, Color bg) where T : MonoBehaviour
        {
            string path = sceneId.ToScenePath();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateSceneCamera(bg, orthographic: true);
            new GameObject(rootName).AddComponent<T>();
            EditorSceneManager.SaveScene(scene, path);
            return new EditorBuildSettingsScene(path, true);
        }

        private static EditorBuildSettingsScene CreateEraScene(EraDefinitionSO era)
        {
            SceneId id = era.EraId.ToSceneId();
            string path = id.ToScenePath();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateSceneCamera(era.BackdropTintColor, orthographic: false);

            var lightObj = new GameObject("EraDirectionalLight");
            var light = lightObj.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = era.AmbientLightColor * 2.2f + new Color(0.4f, 0.4f, 0.4f);
            light.intensity = 1.05f;
            lightObj.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            var rootObj = new GameObject($"EraBootstrap_{era.EraId}");
            var bootstrap = rootObj.AddComponent<EraSceneBootstrap>();
            var field = typeof(EraSceneBootstrap).GetField("sceneEra", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field != null) field.SetValue(bootstrap, era.EraId);

            EditorSceneManager.SaveScene(scene, path);
            return new EditorBuildSettingsScene(path, true);
        }

        private static void CreateSceneCamera(Color clearColor, bool orthographic)
        {
            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<Camera>();
            camObj.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = clearColor;
            cam.orthographic = orthographic;
        }

        private static Sprite LoadSprite(string assetPath)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static T CreateOrUpdateAsset<T>(string assetPath, Action<T> configure) where T : ScriptableObject
        {
            string dir = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            var asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            configure?.Invoke(asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                ResourcesRoot, ScenesRoot,
                $"{SoRoot}/Balance", $"{SoRoot}/Eras", $"{SoRoot}/Roles",
                $"{SoRoot}/Artifacts", $"{SoRoot}/Cards/Clues", $"{SoRoot}/Cards/Events",
                $"{SoRoot}/Cards/Dangers", $"{SoRoot}/Audio"
            };
            foreach (string d in dirs)
            {
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            }
        }
    }
}
