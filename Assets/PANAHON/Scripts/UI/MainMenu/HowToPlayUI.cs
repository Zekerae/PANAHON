using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Panahon.Core;

namespace Panahon.UI.MainMenu
{
    /// <summary>
    /// PANAHON Field Manual (V0.3) modal migrated from the web game's Rules & Guide modal.
    /// </summary>
    public class HowToPlayUI : MonoBehaviour
    {
        [Header("Tab Buttons")]
        [SerializeField] private Button tabOverviewButton;
        [SerializeField] private Button tabErasButton;
        [SerializeField] private Button tabCharactersButton;
        [SerializeField] private Button tabTilesButton;
        [SerializeField] private Button tabTimelineButton;

        [Header("Content Panels")]
        [SerializeField] private Text contentTitleText;
        [SerializeField] private Text contentBodyText;
        [SerializeField] private ScrollRect bodyScrollRect;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button secondaryCloseButton;

        private readonly Color activeTabColor = new Color(0.91f, 0.77f, 0.28f, 0.28f);
        private readonly Color inactiveTabColor = new Color(0.14f, 0.16f, 0.24f, 0.9f);

        private void Start()
        {
            if (tabOverviewButton != null) tabOverviewButton.onClick.AddListener(() => { PlayClick(); ShowOverview(); });
            if (tabErasButton != null) tabErasButton.onClick.AddListener(() => { PlayClick(); ShowEras(); });
            if (tabCharactersButton != null) tabCharactersButton.onClick.AddListener(() => { PlayClick(); ShowCharacters(); });
            if (tabTilesButton != null) tabTilesButton.onClick.AddListener(() => { PlayClick(); ShowTiles(); });
            if (tabTimelineButton != null) tabTimelineButton.onClick.AddListener(() => { PlayClick(); ShowTimeline(); });

            if (closeButton != null) closeButton.onClick.AddListener(CloseModal);
            if (secondaryCloseButton != null) secondaryCloseButton.onClick.AddListener(CloseModal);

            ShowOverview();
        }

        private void CloseModal()
        {
            PlayClick();
            gameObject.SetActive(false);
        }

        private void PlayClick()
        {
            if (PanahonAudioManager.Instance != null)
            {
                PanahonAudioManager.Instance.PlayButtonClick();
            }
        }

        public void ShowOverview()
        {
            HighlightTab(tabOverviewButton);
            SetContent("<b>PANAHON FIELD MANUAL (V0.3) — OVERVIEW</b>",
                "<color=#E8C547><b>About The Game</b></color>\n" +
                "<b>PANAHON: Chrono Shift</b> (Portal Anomaly Navigation and Historical Origin Network) is a cooperative and competitive tabletop time-travel game for up to 4 players.\n" +
                "Players take the role of <b>Temporal Castaways</b> responsible for correcting disturbances across Philippine history. Mysterious artifacts have been displaced from their original eras.\n\n" +
                "<color=#E8C547><b>The 4 Historical Timelines & 16 Artifacts</b></color>\n" +
                "• <color=#E8C547><b>Spanish Era (1521–1898):</b></color> 1732 Silver Dos Mundos, 1734 Murillo Velarde Map, Salvaged Ming Porcelain Cargo, Gintong Relicario ng Intramuros.\n" +
                "• <color=#4A90D9><b>American Era (1898–1946):</b></color> Quezon's Underwood No. 5 Typewriter, El Renacimiento \"Aves de Rapiña\", 1905 Kellogg Magneto Telephone, Manila Port Sealed Cargo.\n" +
                "• <color=#6DBF4E><b>Japanese Era (1942–1945):</b></color> Kilometer 0 Death March Marker, Senninbari Thousand-Stitch Belt, SCR-300 Guerrilla Transceiver, Capas Camp \"Doongan\" Litter.\n" +
                "• <color=#B44ADE><b>Myth / Legend Era (Pre-Colonial):</b></color> Cordillera Bulul Rice Guardian, Batu-Balani Agimat, Sudludan ni Maria Makiling, Kris ng Datu.");
        }

        public void ShowEras()
        {
            HighlightTab(tabErasButton);
            SetContent("<b>THE FOUR HISTORICAL TIMELINES</b>",
                "<color=#E8C547><b>1. Spanish Era (1521–1898)</b></color>\n" +
                "• Relics: Silver Dos Mundos, Murillo Velarde Map, Ming Porcelain Cargo, Gintong Relicario.\n" +
                "• Hazards: Volcano Eruption, Pirate Raid, Guardia Civil Patrol, Tropical Storm.\n\n" +
                "<color=#4A90D9><b>2. American Era (1898–1946)</b></color>\n" +
                "• Relics: Quezon Typewriter, El Renacimiento Issue, Kellogg Magneto Telephone, Manila Port Sealed Cargo.\n" +
                "• Hazards: Flash Flood, Nuclear Bomb, Earthquake, Constabulary Patrol.\n\n" +
                "<color=#6DBF4E><b>3. Japanese Era (1942–1945)</b></color>\n" +
                "• Relics: Death March Marker, Senninbari Belt, SCR-300 Guerrilla Transceiver, Capas Field Litter.\n" +
                "• Hazards: Japanese Patrol, Soldier Encounter, Checkpoint Raid, Earthquake.\n\n" +
                "<color=#B44ADE><b>4. Myth & Legend Era (Pre-Colonial)</b></color>\n" +
                "• Relics: Cordillera Bulul, Batu-Balani Agimat, Sudludan ni Maria Makiling, Kris ng Datu.\n" +
                "• Hazards: Manananggal Encounter, Kapre's Curse, Engkanto Illusion, Tiyanak Trap.");
        }

        public void ShowCharacters()
        {
            HighlightTab(tabCharactersButton);
            SetContent("<b>CASTAWAY ROLES (4 PLAYABLE ARCHETYPES)</b>",
                "<color=#E74C3C><b>1. The Historian</b></color> — <i>Master of historical knowledge</i>\n" +
                "• <b>Passive (Decoy Discard):</b> Discard a drawn Decoy Card (2 Turn CD).\n" +
                "• <b>Active (Clue Decipher):</b> Select 1 of 3 face-down Clue Cards to keep and shuffle the rest (Cost: 2 Energy, 3 Turn CD).\n\n" +
                "<color=#3498DB><b>2. The Explorer</b></color> — <i>Thrives on movement and discovery</i>\n" +
                "• <b>Passive (Chrono-Stride):</b> Reduced Time Gate travel cost to 1 Energy (instead of 2).\n" +
                "• <b>Active (Momentum):</b> Pause movement to interact with a tile, then continue moving remaining spaces (Cost: 2 Energy, 2 Turn CD).\n\n" +
                "<color=#2ECC71><b>3. The Guardian</b></color> — <i>Protects timeline stability</i>\n" +
                "• <b>Passive (Aegis Shield):</b> Reduce any Hazard/Danger Card penalty by 1.\n" +
                "• <b>Active (Temporal Repair):</b> Spend 2 Energy to reduce Paradox by 1, OR restore 1 Energy (3 Turn CD).\n\n" +
                "<color=#F39C12><b>4. The Strategist</b></color> — <i>Manipulates resources and controls spaces</i>\n" +
                "• <b>Passive (Trap Mastery):</b> Gain +1 Energy whenever another player triggers your Trap.\n" +
                "• <b>Active (Temporal Trap):</b> Plant a Danger Trap on your current tile (Cost: 2 Energy, 2 Turn CD).");
        }

        public void ShowTiles()
        {
            HighlightTab(tabTilesButton);
            SetContent("<b>METERS & CORE RULES</b>",
                "<color=#00B4D8><b>Energy System (0 – 10)</b></color>\n" +
                "Every player starts with 10 Energy. Moving through Time Gates costs 2 Energy (1 for The Explorer). Reaching 0 Energy makes a player <b>Stranded</b>; a stranded player can spend their turn <b>Resting</b> to recover +3 Energy.\n\n" +
                "<color=#F39C12><b>Individual Paradox Meter (0 – 5)</b></color>\n" +
                "• <b>Level 0–1:</b> Stable (+2 bonus points at game end).\n" +
                "• <b>Level 2:</b> Minor Friction (-1 Point penalty).\n" +
                "• <b>Level 3:</b> Temporal Strain (Immediate loss of 1 Energy).\n" +
                "• <b>Level 4:</b> Anomaly Trigger (Immediately draw a Danger Card).\n" +
                "• <b>Level 5 (Critical Breach):</b> +2 to Shared Timeline Meter, -3 Points, and meter resets to Level 2.\n\n" +
                "<color=#E74C3C><b>Shared Timeline Meter (0 – 10)</b></color>\n" +
                "<b>Losing Condition:</b> If the Shared Timeline Meter reaches 10, the timeline collapses and <b>all players immediately lose!</b>\n\n" +
                "<color=#E8C547><b>Artifact Acquisition Rule</b></color>\n" +
                "Players must gather at least <b>3 Clues</b> related to a specific artifact before attempting to acquire it from an Artifact Tile.");
        }

        public void ShowTimeline()
        {
            HighlightTab(tabTimelineButton);
            SetContent("<b>SCORING & VICTORY BREAKDOWN</b>",
                "Complete your assigned Mission and return displaced artifacts to their rightful eras before the Shared Timeline Meter hits 10!\n\n" +
                "<color=#E8C547><b>Point Values (Web V0.3 Rules):</b></color>\n" +
                "• Complete Assigned Mission: <color=#E8C547><b>+10 pts</b></color>\n" +
                "• Return Artifact to Correct Timeline: <color=#E8C547><b>+5 pts</b></color>\n" +
                "• Complete Optional Objective: <color=#E8C547><b>+2 pts</b></color>\n" +
                "• Collect Required Clues: <color=#E8C547><b>+1 pt each</b></color>\n" +
                "• Unused Energy Remaining: <color=#E8C547><b>+1 pt each</b></color>\n" +
                "• Paradox Level 0–1 (Stewardship): <color=#2ECC71><b>+2 pts</b></color>\n" +
                "• Paradox Level 4–5 Penalty: <color=#E74C3C><b>-3 pts</b></color>\n" +
                "• Mission Failure Penalty: <color=#E74C3C><b>-5 pts</b></color>\n\n" +
                "<i>Coordinate via Crew Comms or strategize solo against up to 3 AI Castaways!</i>");
        }

        private void HighlightTab(Button activeBtn)
        {
            var buttons = new List<Button>
            {
                tabOverviewButton, tabErasButton, tabCharactersButton, tabTilesButton, tabTimelineButton
            };

            foreach (var btn in buttons)
            {
                if (btn == null) continue;
                var img = btn.GetComponent<Image>();
                if (img != null)
                {
                    img.color = (btn == activeBtn) ? activeTabColor : inactiveTabColor;
                }
            }

            if (bodyScrollRect != null)
            {
                bodyScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void SetContent(string title, string body)
        {
            if (contentTitleText != null) contentTitleText.text = title;
            if (contentBodyText != null) contentBodyText.text = body;
        }
    }
}
