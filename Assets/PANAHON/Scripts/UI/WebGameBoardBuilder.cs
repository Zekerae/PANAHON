using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Panahon.Data;
using Panahon.UI.MainMenu;

namespace Panahon.UI
{
    /// <summary>
    /// Builds the Web-Based PANAHON: Chrono Shift Game Screen hierarchy on a Canvas:
    /// Header + Left Castaway Dossiers + Center Full Map.png Board (99 winding-road tiles) + Right Command Center + Bottom Dossier.
    /// </summary>
    public static class WebGameBoardBuilder
    {
        private static readonly Color BgDark = new Color(0.039f, 0.039f, 0.071f, 1f);
        private static readonly Color PanelBg = new Color(0.059f, 0.059f, 0.098f, 0.94f);
        private static readonly Color CardBg = new Color(0.090f, 0.095f, 0.145f, 0.95f);
        private static readonly Color GlassBg = new Color(1f, 1f, 1f, 0.06f);
        private static readonly Color GoldAccent = new Color(0.910f, 0.773f, 0.278f, 1f);
        private static readonly Color GoldBorder = new Color(0.831f, 0.627f, 0.090f, 0.35f);
        private static readonly Color TextPrimary = new Color(0.910f, 0.894f, 0.863f, 1f);
        private static readonly Color TextSecondary = new Color(0.627f, 0.596f, 0.533f, 1f);

        private static Font cachedFont;
        private static Sprite cachedCircleSprite;
        private static Sprite cachedRoundedRectSprite;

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

        private static Sprite CircleSprite
        {
            get
            {
                if (cachedCircleSprite == null)
                {
                    cachedCircleSprite = Resources.Load<Sprite>("UI_Circle") ?? CreateCircleSprite(48);
                }
                return cachedCircleSprite;
            }
        }

        private static Sprite RoundedRectSprite
        {
            get
            {
                if (cachedRoundedRectSprite == null)
                {
                    cachedRoundedRectSprite = Resources.Load<Sprite>("UI_RoundedRect");
                }
                return cachedRoundedRectSprite;
            }
        }

        public static WebGameBoardController BuildWebGameplayHUD(Canvas canvas, PanahonAssetManifest manifest, HowToPlayUI howToPlayUI = null, MainMenuManager menuManager = null)
        {
            Transform parent = canvas.transform;
            var existing = parent.GetComponentInChildren<WebGameBoardController>(true);
            if (existing != null) return existing;

            GameObject hudRoot = CreateStretchRect("WebGameplayHUD", parent);
            AddImage(hudRoot, BgDark);

            WebGameBoardController controller = hudRoot.AddComponent<WebGameBoardController>();
            controller.SetExternalReferences(howToPlayUI, menuManager);

            // 1. Top Header (54px)
            BuildHeader(hudRoot.transform, controller);

            // 2. Left Panel: Temporal Castaways (270px)
            BuildLeftDossiers(hudRoot.transform, controller, manifest);

            // 3. Right Panel: Command Center & Timeline Chronicle (290px)
            BuildRightCommandPanel(hudRoot.transform, controller);

            // 4. Bottom Panel: Mission Dossier / Clues / Relics (154px)
            BuildBottomHandPanel(hudRoot.transform, controller);

            // 5. Center Board: Full Map.png + 99 Winding-Road Tiles + 4 Player Pawns
            BuildCenterBoard(hudRoot.transform, controller, manifest);

            return controller;
        }

        private static void BuildHeader(Transform root, WebGameBoardController ctrl)
        {
            GameObject header = CreateAnchorRect("GameHeader", root, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(0f, 0f));
            var hRt = header.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.sizeDelta = new Vector2(0f, 54f);
            hRt.anchoredPosition = Vector2.zero;
            AddFrame(header, PanelBg, new Color(1f, 1f, 1f, 0.1f));

            AddText(CreatePosRect("Title", header.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(280, 36), new Vector2(158, 0)),
                "<b><color=#E8C547><size=20>PANAHON</size></color></b>  <color=#A09888><size=11>CHRONO SHIFT</size></color>", 14, TextPrimary, TextAnchor.MiddleLeft);

            // Center Timeline Meter + Timer + Round
            AddText(CreatePosRect("TimelineLbl", header.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(150, 26), new Vector2(-245, 0)),
                "TIMELINE STABILITY:", 11, TextSecondary, TextAnchor.MiddleRight, FontStyle.Bold);

            GameObject barBg = CreatePosRect("TimelineBar", header.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(180, 14), new Vector2(-72, 0));
            AddFrame(barBg, new Color(0f, 0f, 0f, 0.55f), new Color(1f, 1f, 1f, 0.15f));
            GameObject barFill = CreateStretchRect("Fill", barBg.transform);
            Image fillImg = AddImage(barFill, new Color(0.18f, 0.80f, 0.44f));
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0f;

            Text tlVal = AddText(CreatePosRect("TimelineVal", header.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(54, 26), new Vector2(48, 0)),
                "0/10", 13, TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);

            Text timerTxt = AddText(CreatePosRect("Timer", header.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(90, 26), new Vector2(124, 0)),
                "40:00", 14, TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);

            Text roundTxt = AddText(CreatePosRect("Round", header.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(100, 26), new Vector2(218, 0)),
                "Round <color=#E8C547><b>1</b></color>", 13, TextSecondary, TextAnchor.MiddleLeft);

            // Right Header Buttons
            Button btnManual = CreateButton("Btn_Manual", header.transform, new Vector2(1f, 0.5f), new Vector2(-248, 0), 86, 32, GlassBg, GoldBorder, TextPrimary, "Manual", 11);
            Button btnAudio = CreateButton("Btn_Audio", header.transform, new Vector2(1f, 0.5f), new Vector2(-152, 0), 88, 32, GlassBg, new Color(1f, 1f, 1f, 0.18f), GoldAccent, "Audio On", 11);
            Button btnMenu = CreateButton("Btn_Menu", header.transform, new Vector2(1f, 0.5f), new Vector2(-56, 0), 88, 32, new Color(0.45f, 0.15f, 0.18f, 0.8f), new Color(0.91f, 0.30f, 0.24f, 0.6f), Color.white, "Menu", 11);

            SetField(ctrl, "timelineFillImage", fillImg);
            SetField(ctrl, "timelineValueText", tlVal);
            SetField(ctrl, "timerText", timerTxt);
            SetField(ctrl, "roundText", roundTxt);
            SetField(ctrl, "manualButton", btnManual);
            SetField(ctrl, "audioButton", btnAudio);
            SetField(ctrl, "audioButtonText", btnAudio.GetComponentInChildren<Text>());
            SetField(ctrl, "menuButton", btnMenu);
        }

        private static void BuildLeftDossiers(Transform root, WebGameBoardController ctrl, PanahonAssetManifest manifest)
        {
            GameObject leftPanel = new GameObject("LeftPanel_Dossiers");
            leftPanel.transform.SetParent(root, false);
            RectTransform rt = leftPanel.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(0f, 0f);
            rt.offsetMax = new Vector2(270f, -54f);
            AddFrame(leftPanel, PanelBg, new Color(1f, 1f, 1f, 0.1f));

            AddText(CreatePosRect("Header", leftPanel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(246, 28), new Vector2(0, -22)),
                "TEMPORAL CASTAWAYS", 11, TextSecondary, TextAnchor.MiddleLeft, FontStyle.Bold);

            List<WebPlayerDossierWidgets> cards = new List<WebPlayerDossierWidgets>(4);
            for (int i = 0; i < 4; i++)
            {
                float y = -114f - (i * 158f);
                GameObject card = CreatePosRect($"DossierCard_{i + 1}", leftPanel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(248, 146), new Vector2(0, y));
                AddFrame(card, CardBg, new Color(1f, 1f, 1f, 0.12f));

                var w = new WebPlayerDossierWidgets { Root = card };
                GameObject accent = CreatePosRect("Accent", card.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4, 146), new Vector2(2, 0));
                w.LeftAccent = AddImage(accent, CastawayRoleCatalog.PlayerSlotColors[i]);

                GameObject av = CreatePosRect("Avatar", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36, 36), new Vector2(28, -28));
                w.Portrait = AddImage(av, Color.white);
                w.Portrait.preserveAspect = true;
                if (manifest != null && manifest.RolePortraits != null && i < manifest.RolePortraits.Count)
                {
                    w.Portrait.sprite = manifest.RolePortraits[i];
                }

                w.NameText = AddText(CreatePosRect("Name", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(146, 22), new Vector2(124, -20)),
                    $"Player {i + 1}", 12, CastawayRoleCatalog.PlayerSlotColors[i], TextAnchor.MiddleLeft, FontStyle.Bold);
                w.RoleText = AddText(CreatePosRect("Role", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(146, 18), new Vector2(124, -38)),
                    CastawayRoleCatalog.GetRole(i).DisplayName.ToUpper(), 10, TextSecondary, TextAnchor.MiddleLeft);
                w.PointsText = AddText(CreatePosRect("Pts", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(56, 24), new Vector2(-34, -24)),
                    "0 PTS", 11, GoldAccent, TextAnchor.MiddleRight, FontStyle.Bold);

                // Energy row
                AddText(CreatePosRect("EnLbl", card.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(60, 18), new Vector2(42, -2)),
                    "Energy", 10, TextSecondary, TextAnchor.MiddleLeft);
                GameObject enBar = CreatePosRect("EnBar", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(90, 7), new Vector2(14, -2));
                AddImage(enBar, new Color(0f, 0f, 0f, 0.45f));
                Image enFill = AddImage(CreateStretchRect("Fill", enBar.transform), new Color(0.00f, 0.71f, 0.85f));
                enFill.type = Image.Type.Filled;
                enFill.fillMethod = Image.FillMethod.Horizontal;
                enFill.fillAmount = 1f;
                w.EnergyFill = enFill;
                w.EnergyText = AddText(CreatePosRect("EnVal", card.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(48, 18), new Vector2(-28, -2)),
                    "10/10", 10, new Color(0.00f, 0.71f, 0.85f), TextAnchor.MiddleRight, FontStyle.Bold);

                // Paradox row
                AddText(CreatePosRect("PxLbl", card.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(60, 18), new Vector2(42, -26)),
                    "Paradox", 10, TextSecondary, TextAnchor.MiddleLeft);
                GameObject pxBar = CreatePosRect("PxBar", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(90, 7), new Vector2(14, -26));
                AddImage(pxBar, new Color(0f, 0f, 0f, 0.45f));
                Image pxFill = AddImage(CreateStretchRect("Fill", pxBar.transform), new Color(0.18f, 0.80f, 0.44f));
                pxFill.type = Image.Type.Filled;
                pxFill.fillMethod = Image.FillMethod.Horizontal;
                pxFill.fillAmount = 0f;
                w.ParadoxFill = pxFill;
                w.ParadoxText = AddText(CreatePosRect("PxVal", card.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(48, 18), new Vector2(-28, -26)),
                    "0/5", 10, TextPrimary, TextAnchor.MiddleRight, FontStyle.Bold);

                w.EraCluesText = AddText(CreatePosRect("EraClues", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(226, 20), new Vector2(4, 16)),
                    "Era: Spanish   •   Clues: 0", 10, TextSecondary, TextAnchor.MiddleLeft);

                cards.Add(w);
            }

            SetField(ctrl, "dossierCards", cards);
        }

        private static void BuildRightCommandPanel(Transform root, WebGameBoardController ctrl)
        {
            GameObject rightPanel = new GameObject("RightPanel_Commands");
            rightPanel.transform.SetParent(root, false);
            RectTransform rt = rightPanel.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.offsetMin = new Vector2(-290f, 0f);
            rt.offsetMax = new Vector2(0f, -54f);
            AddFrame(rightPanel, PanelBg, new Color(1f, 1f, 1f, 0.1f));

            // 1. Current Turn Card
            GameObject turnCard = CreatePosRect("ActiveTurnCard", rightPanel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(266, 94), new Vector2(0, -58));
            AddFrame(turnCard, CardBg, new Color(1f, 1f, 1f, 0.12f));
            Image turnAccent = AddImage(CreatePosRect("Accent", turnCard.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4, 94), new Vector2(2, 0)), GoldAccent);
            AddText(CreatePosRect("Lbl", turnCard.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(160, 18), new Vector2(92, -16)), "CURRENT TURN", 10, TextSecondary, TextAnchor.MiddleLeft);
            Text turnName = AddText(CreatePosRect("TurnName", turnCard.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(180, 24), new Vector2(102, -36)), "Player 1", 15, GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            Image turnAvatar = AddImage(CreatePosRect("TurnAvatar", turnCard.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(40, 40), new Vector2(-30, -30)), Color.white);
            turnAvatar.preserveAspect = true;
            Text turnLoc = AddText(CreatePosRect("TurnLoc", turnCard.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(244, 24), new Vector2(4, 18)), "Location: Spanish Era (Tile #0)", 11, TextSecondary, TextAnchor.MiddleLeft);

            // 2. Movement & Dice Card
            GameObject diceCard = CreatePosRect("DiceCard", rightPanel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(266, 134), new Vector2(0, -182));
            AddFrame(diceCard, CardBg, new Color(1f, 1f, 1f, 0.12f));
            AddText(CreatePosRect("Hdr", diceCard.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(244, 20), new Vector2(0, -16)), "MOVEMENT & DICE", 10, GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);

            GameObject diceBox = CreatePosRect("DiceBox", diceCard.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(46, 46), new Vector2(36, 4));
            AddFrame(diceBox, new Color(0.04f, 0.05f, 0.09f), GoldAccent);
            Text diceRes = AddText(CreateStretchRect("Val", diceBox.transform), "?", 22, GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);

            Text phaseTxt = AddText(CreatePosRect("PhaseTxt", diceCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(180, 38), new Vector2(28, 4)), "Roll D6 to preview movement", 11, TextPrimary, TextAnchor.MiddleLeft);

            Button rollBtn = CreateButton("Btn_RollDice", diceCard.transform, new Vector2(0.5f, 0f), new Vector2(0, 24), 242, 34,
                new Color(0.91f, 0.77f, 0.28f, 0.22f), GoldAccent, GoldAccent, "ROLL MOVEMENT DIE", 11);

            // 3. Temporal Actions Card
            GameObject actCard = CreatePosRect("ActionsCard", rightPanel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(266, 184), new Vector2(0, -352));
            AddFrame(actCard, CardBg, new Color(1f, 1f, 1f, 0.12f));
            AddText(CreatePosRect("Hdr", actCard.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(244, 20), new Vector2(0, -16)), "TEMPORAL ACTIONS", 10, GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);

            Button revBtn = CreateButton("Btn_Reverse", actCard.transform, new Vector2(0.5f, 0.5f), new Vector2(-61, 28), 116, 42, GlassBg, new Color(1f, 1f, 1f, 0.18f), TextPrimary, "Reverse (-3 En)", 10);
            Button restBtn = CreateButton("Btn_Rest", actCard.transform, new Vector2(0.5f, 0.5f), new Vector2(61, 28), 116, 42, GlassBg, new Color(1f, 1f, 1f, 0.18f), TextPrimary, "Rest (+3 En)", 10);
            Button skillBtn = CreateButton("Btn_Skill", actCard.transform, new Vector2(0.5f, 0.5f), new Vector2(-61, -20), 116, 42, GlassBg, GoldBorder, GoldAccent, "Role Skill", 10);
            Button relicBtn = CreateButton("Btn_Relic", actCard.transform, new Vector2(0.5f, 0.5f), new Vector2(61, -20), 116, 42, GlassBg, new Color(1f, 1f, 1f, 0.18f), TextPrimary, "Return Relic", 10);
            Button endBtn = CreateButton("Btn_FinishTurn", actCard.transform, new Vector2(0.5f, 0f), new Vector2(0, 24), 240, 34,
                new Color(0.18f, 0.65f, 0.38f, 0.85f), new Color(0.18f, 0.80f, 0.44f), Color.white, "FINISH TURN", 11);

            // 4. Timeline Chronicle Card
            GameObject logCard = new GameObject("ChronicleCard");
            logCard.transform.SetParent(rightPanel.transform, false);
            RectTransform logRt = logCard.AddComponent<RectTransform>();
            logRt.anchorMin = new Vector2(0.5f, 0f);
            logRt.anchorMax = new Vector2(0.5f, 1f);
            logRt.pivot = new Vector2(0.5f, 0.5f);
            logRt.offsetMin = new Vector2(-133f, 12f);
            logRt.offsetMax = new Vector2(133f, -456f);
            AddFrame(logCard, CardBg, new Color(1f, 1f, 1f, 0.12f));
            AddText(CreatePosRect("Hdr", logCard.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(244, 20), new Vector2(0, -16)), "TIMELINE CHRONICLE", 10, GoldAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text logTxt = AddText(CreatePosRect("LogBody", logCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(244, 200), new Vector2(0, -12)),
                "Timeline Chronicle ready.", 10, TextSecondary, TextAnchor.UpperLeft);

            SetField(ctrl, "activeTurnAccent", turnAccent);
            SetField(ctrl, "activeTurnPortrait", turnAvatar);
            SetField(ctrl, "activeTurnNameText", turnName);
            SetField(ctrl, "activeTurnLocationText", turnLoc);
            SetField(ctrl, "diceResultText", diceRes);
            SetField(ctrl, "phaseStatusText", phaseTxt);
            SetField(ctrl, "rollDiceButton", rollBtn);
            SetField(ctrl, "reverseTimeButton", revBtn);
            SetField(ctrl, "restButton", restBtn);
            SetField(ctrl, "roleSkillButton", skillBtn);
            SetField(ctrl, "roleSkillButtonText", skillBtn.GetComponentInChildren<Text>());
            SetField(ctrl, "returnRelicButton", relicBtn);
            SetField(ctrl, "finishTurnButton", endBtn);
            SetField(ctrl, "chronicleLogText", logTxt);
        }

        private static void BuildBottomHandPanel(Transform root, WebGameBoardController ctrl)
        {
            GameObject bottom = new GameObject("BottomPanel_Dossier");
            bottom.transform.SetParent(root, false);
            RectTransform rt = bottom.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(270f, 0f);
            rt.offsetMax = new Vector2(-290f, 154f);
            AddFrame(bottom, PanelBg, new Color(1f, 1f, 1f, 0.1f));

            Button tabMission = CreateButton("Tab_Mission", bottom.transform, new Vector2(0f, 1f), new Vector2(88, -22), 146, 28, new Color(0.91f, 0.77f, 0.28f, 0.18f), GoldAccent, GoldAccent, "Mission Dossier", 11);
            Button tabClues = CreateButton("Tab_Clues", bottom.transform, new Vector2(0f, 1f), new Vector2(242, -22), 146, 28, GlassBg, new Color(1f, 1f, 1f, 0.18f), TextPrimary, "Clues (0)", 11);
            Button tabArtifacts = CreateButton("Tab_Relics", bottom.transform, new Vector2(0f, 1f), new Vector2(396, -22), 146, 28, GlassBg, new Color(1f, 1f, 1f, 0.18f), TextPrimary, "Relics (0)", 11);

            Text viewingTxt = AddText(CreatePosRect("ViewingOwner", bottom.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(340, 26), new Vector2(-184, -22)),
                "Viewing: Player 1", 11, TextSecondary, TextAnchor.MiddleRight);

            GameObject contentBox = new GameObject("HandContentBox");
            contentBox.transform.SetParent(bottom.transform, false);
            RectTransform cRt = contentBox.AddComponent<RectTransform>();
            cRt.anchorMin = Vector2.zero;
            cRt.anchorMax = Vector2.one;
            cRt.offsetMin = new Vector2(16, 12);
            cRt.offsetMax = new Vector2(-16, -42);
            AddFrame(contentBox, CardBg, new Color(1f, 1f, 1f, 0.08f));

            Text bodyTxt = AddText(CreateStretchRect("Body", contentBox.transform), "Mission Dossier", 12, TextPrimary, TextAnchor.MiddleLeft);
            bodyTxt.GetComponent<RectTransform>().offsetMin = new Vector2(14, 8);
            bodyTxt.GetComponent<RectTransform>().offsetMax = new Vector2(-14, -8);

            SetField(ctrl, "tabMissionButton", tabMission);
            SetField(ctrl, "tabCluesButton", tabClues);
            SetField(ctrl, "tabArtifactsButton", tabArtifacts);
            SetField(ctrl, "viewingOwnerText", viewingTxt);
            SetField(ctrl, "handContentText", bodyTxt);
        }

        private static void BuildCenterBoard(Transform root, WebGameBoardController ctrl, PanahonAssetManifest manifest)
        {
            GameObject boardArea = new GameObject("CenterBoardArea");
            boardArea.transform.SetParent(root, false);
            RectTransform bRt = boardArea.AddComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = new Vector2(270f, 154f);
            bRt.offsetMax = new Vector2(-290f, -54f);

            GameObject viewport = CreateStretchRect("BoardViewport", boardArea.transform);
            viewport.GetComponent<RectTransform>().offsetMin = new Vector2(12, 12);
            viewport.GetComponent<RectTransform>().offsetMax = new Vector2(-12, -12);
            viewport.AddComponent<RectMask2D>();

            // Map Wrapper preserving 1024:765 aspect ratio
            GameObject mapWrapper = new GameObject("BoardMapWrapper");
            mapWrapper.transform.SetParent(viewport.transform, false);
            RectTransform mapRt = mapWrapper.AddComponent<RectTransform>();
            mapRt.anchorMin = new Vector2(0.5f, 0.5f);
            mapRt.anchorMax = new Vector2(0.5f, 0.5f);
            mapRt.pivot = new Vector2(0.5f, 0.5f);
            mapRt.sizeDelta = new Vector2(920f, 687f);

            Image mapImg = AddFrame(mapWrapper, Color.white, GoldBorder);
            if (manifest != null)
            {
                mapImg.sprite = manifest.FullMapSprite != null ? manifest.FullMapSprite : manifest.FullMapWithTilesSprite;
            }
            if (mapImg.sprite == null)
            {
                mapImg.color = new Color(0.11f, 0.13f, 0.19f, 1f);
            }

            // Path Connector Lines Layer
            GameObject pathsLayer = CreateStretchRect("PathLinesLayer", mapWrapper.transform);
            BuildPathLines(pathsLayer.transform, mapRt.sizeDelta);

            // 99 Circular Tile Nodes Layer
            GameObject tilesLayer = CreateStretchRect("TilesLayer", mapWrapper.transform);
            BuildAllEraTileNodes(tilesLayer.transform);

            // 4 Player Pawns Layer
            GameObject pawnsLayer = CreateStretchRect("PawnsLayer", mapWrapper.transform);
            List<WebPlayerPawnWidget> pawns = BuildPlayerPawns(pawnsLayer.transform, manifest);

            // Camera Focus Bar (top-right inside boardArea)
            GameObject camBar = CreatePosRect("CameraFocusBar", boardArea.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(468, 34), new Vector2(-246, -24));
            AddFrame(camBar, new Color(0.04f, 0.04f, 0.08f, 0.88f), new Color(1f, 1f, 1f, 0.14f));

            Button bFull = CreateButton("Cam_Full", camBar.transform, new Vector2(0.5f, 0.5f), new Vector2(-190, 0), 74, 24, GlassBg, GoldBorder, GoldAccent, "Full Map", 10);
            Button bSpa = CreateButton("Cam_Spanish", camBar.transform, new Vector2(0.5f, 0.5f), new Vector2(-112, 0), 70, 24, GlassBg, new Color(1f, 1f, 1f, 0.14f), TextPrimary, "Spanish", 10);
            Button bAme = CreateButton("Cam_American", camBar.transform, new Vector2(0.5f, 0.5f), new Vector2(-36, 0), 74, 24, GlassBg, new Color(1f, 1f, 1f, 0.14f), TextPrimary, "American", 10);
            Button bJpn = CreateButton("Cam_Japanese", camBar.transform, new Vector2(0.5f, 0.5f), new Vector2(40, 0), 74, 24, GlassBg, new Color(1f, 1f, 1f, 0.14f), TextPrimary, "Japanese", 10);
            Button bMyth = CreateButton("Cam_Myth", camBar.transform, new Vector2(0.5f, 0.5f), new Vector2(114, 0), 64, 24, GlassBg, new Color(1f, 1f, 1f, 0.14f), TextPrimary, "Myth", 10);
            Button bAuto = CreateButton("Cam_Auto", camBar.transform, new Vector2(0.5f, 0.5f), new Vector2(186, 0), 70, 24, GlassBg, new Color(1f, 1f, 1f, 0.14f), TextPrimary, "Auto", 10);

            SetField(ctrl, "mapWrapperRect", mapRt);
            SetField(ctrl, "playerPawns", pawns);
            SetField(ctrl, "camFullButton", bFull);
            SetField(ctrl, "camSpanishButton", bSpa);
            SetField(ctrl, "camAmericanButton", bAme);
            SetField(ctrl, "camJapaneseButton", bJpn);
            SetField(ctrl, "camMythButton", bMyth);
            SetField(ctrl, "camAutoButton", bAuto);
        }

        private static void BuildPathLines(Transform parent, Vector2 mapSize)
        {
            EraType[] eras = { EraType.SpanishEra, EraType.AmericanEra, EraType.JapaneseEra, EraType.MythLegendEra };
            Vector2 nexusPx = new Vector2(
                (WebMapLayoutCatalog.CentralNexusPercent.x / 100f - 0.5f) * mapSize.x,
                (0.5f - WebMapLayoutCatalog.CentralNexusPercent.y / 100f) * mapSize.y);

            foreach (var era in eras)
            {
                var tiles = WebMapLayoutCatalog.GetEraTiles(era);
                Color pathColor = new Color(1f, 1f, 1f, 0.35f);

                for (int i = 0; i < tiles.Length; i++)
                {
                    var a = tiles[i];
                    var b = tiles[(i + 1) % tiles.Length];
                    Vector2 pA = ToMapPixels(a.XPercent, a.YPercent, mapSize);
                    Vector2 pB = ToMapPixels(b.XPercent, b.YPercent, mapSize);
                    CreateUILine(parent, $"Line_{era}_{i}", pA, pB, 2.5f, pathColor);

                    if (a.TileType == WebTileType.TimeGate)
                    {
                        CreateUILine(parent, $"NexusLink_{era}", pA, nexusPx, 2.5f, new Color(0f, 0.9f, 1f, 0.65f));
                    }
                }
            }
        }

        private static void BuildAllEraTileNodes(Transform parent)
        {
            EraType[] eras = { EraType.SpanishEra, EraType.AmericanEra, EraType.JapaneseEra, EraType.MythLegendEra };
            foreach (var era in eras)
            {
                var tiles = WebMapLayoutCatalog.GetEraTiles(era);
                for (int i = 0; i < tiles.Length; i++)
                {
                    var t = tiles[i];
                    GameObject node = new GameObject($"Space_{era}_{i}_{t.TileType}");
                    node.transform.SetParent(parent, false);
                    RectTransform rt = node.AddComponent<RectTransform>();
                    Vector2 anchor = new Vector2(t.XPercent / 100f, 1f - (t.YPercent / 100f));
                    rt.anchorMin = anchor;
                    rt.anchorMax = anchor;
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(22f, 22f);
                    rt.anchoredPosition = Vector2.zero;

                    Image discImg = AddImage(node, WebMapLayoutCatalog.GetTileDiscColor(t.TileType));
                    discImg.sprite = CircleSprite;
                    Outline discRim = node.AddComponent<Outline>();
                    discRim.effectColor = WebMapLayoutCatalog.GetTileBorderColor(t.TileType);
                    discRim.effectDistance = new Vector2(1.4f, 1.4f);
                    AddText(CreateStretchRect("Symbol", node.transform), WebMapLayoutCatalog.GetTileSymbol(t.TileType), 10, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                }
            }
        }

        private static List<WebPlayerPawnWidget> BuildPlayerPawns(Transform parent, PanahonAssetManifest manifest)
        {
            List<WebPlayerPawnWidget> pawns = new List<WebPlayerPawnWidget>(4);
            for (int i = 0; i < 4; i++)
            {
                GameObject pawnObj = new GameObject($"PlayerPawn_{i + 1}");
                pawnObj.transform.SetParent(parent, false);
                RectTransform rt = pawnObj.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(30f, 36f);

                Image pedestal = AddFrame(CreatePosRect("Pedestal", pawnObj.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(24f, 8f), new Vector2(0f, 4f)),
                    CastawayRoleCatalog.PlayerSlotColors[i], Color.white);

                Image portrait = AddImage(CreatePosRect("Sprite", pawnObj.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(26f, 26f), new Vector2(0f, 2f)), Color.white);
                portrait.preserveAspect = true;
                if (manifest != null && manifest.RolePortraits != null && i < manifest.RolePortraits.Count)
                {
                    portrait.sprite = manifest.RolePortraits[i];
                }

                GameObject badgeBg = CreatePosRect("Badge", pawnObj.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(20f, 11f), new Vector2(0f, 4f));
                AddImage(badgeBg, CastawayRoleCatalog.PlayerSlotColors[i]);
                Text badgeTxt = AddText(CreateStretchRect("Txt", badgeBg.transform), $"P{i + 1}", 8, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

                pawns.Add(new WebPlayerPawnWidget
                {
                    Rect = rt,
                    Portrait = portrait,
                    Pedestal = pedestal,
                    BadgeText = badgeTxt
                });
            }
            return pawns;
        }

        private static Vector2 ToMapPixels(float xPct, float yPct, Vector2 mapSize)
        {
            return new Vector2((xPct / 100f - 0.5f) * mapSize.x, (0.5f - yPct / 100f) * mapSize.y);
        }

        private static void CreateUILine(Transform parent, string name, Vector2 start, Vector2 end, float thickness, Color color)
        {
            GameObject lineObj = new GameObject(name);
            lineObj.transform.SetParent(parent, false);
            RectTransform rt = lineObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            Vector2 delta = end - start;
            rt.sizeDelta = new Vector2(delta.magnitude, thickness);
            rt.anchoredPosition = (start + end) * 0.5f;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
            Image img = AddImage(lineObj, color);
            img.raycastTarget = false;
        }

        // --- UI Helpers ---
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

        private static GameObject CreateAnchorRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size, Vector2 pos)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return obj;
        }

        private static GameObject CreatePosRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Vector2 anchoredPos)
        {
            return CreateAnchorRect(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), size, anchoredPos);
        }

        private static Image AddImage(GameObject obj, Color color)
        {
            Image img = obj.AddComponent<Image>();
            img.color = color;
            return img;
        }

        private static Image AddFrame(GameObject obj, Color fillColor, Color borderColor)
        {
            Image img = AddImage(obj, fillColor);
            if (RoundedRectSprite != null)
            {
                img.sprite = RoundedRectSprite;
                img.type = Image.Type.Sliced;
            }
            Outline outline = obj.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.2f, 1.2f);
            return img;
        }

        private static Sprite CreateCircleSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[size * size];
            float half = size * 0.5f;
            float radius = half - 1.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float dy = y + 0.5f - half;
                    float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.8f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Text AddText(GameObject obj, string text, int fontSize, Color color, TextAnchor alignment, FontStyle style = FontStyle.Normal)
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

        private static Button CreateButton(string name, Transform parent, Vector2 anchor, Vector2 pos, float w, float h, Color bg, Color border, Color txtCol, string label, int fontSize)
        {
            GameObject obj = CreateAnchorRect(name, parent, anchor, anchor, new Vector2(0.5f, 0.5f), new Vector2(w, h), pos);
            Image img = AddFrame(obj, bg, border);
            Button btn = obj.AddComponent<Button>();
            btn.targetGraphic = img;
            AddText(CreateStretchRect("Text", obj.transform), label, fontSize, txtCol, TextAnchor.MiddleCenter, FontStyle.Bold);
            return btn;
        }

        private static void SetField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName,
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public);
            if (field != null) field.SetValue(target, value);
        }
    }
}
