using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Panahon.Core;
using Panahon.Data;

namespace Panahon.UI.MainMenu
{
    /// <summary>
    /// Controller for the Duelyst Title Screen auxiliary modals:
    /// Quests (Chronosphere Directives), Profile, Friends, Collection (16 Relics), Data Bank (Cards), and Bug/Studio notices.
    /// </summary>
    public class TitleModalsUI : MonoBehaviour
    {
        [Header("Collection (16 Relics)")]
        [SerializeField] private GameObject collectionModal;
        [SerializeField] private Button collectionCloseBtn;
        [SerializeField] private Button collectionCloseXBtn;
        [SerializeField] private List<Button> collectionFilterBtns = new List<Button>();
        [SerializeField] private List<GameObject> collectionCards = new List<GameObject>();
        [SerializeField] private List<EraType> collectionCardEras = new List<EraType>();

        [Header("Data Bank (Cards)")]
        [SerializeField] private GameObject dataBankModal;
        [SerializeField] private Button dataBankCloseBtn;
        [SerializeField] private Button dataBankCloseXBtn;
        [SerializeField] private Button dataTabCluesBtn;
        [SerializeField] private Button dataTabEventsBtn;
        [SerializeField] private Button dataTabDangersBtn;
        [SerializeField] private List<Image> dataCardImages = new List<Image>();
        [SerializeField] private List<Text> dataCardLabels = new List<Text>();

        [Header("Quests / Directives")]
        [SerializeField] private GameObject questsModal;
        [SerializeField] private Button questsCloseBtn;
        [SerializeField] private Button questsCloseXBtn;
        [SerializeField] private Button claimQuest1Btn;
        [SerializeField] private Text claimQuest1Text;

        [Header("Simple Info Modals (Profile / Friends / Notice)")]
        [SerializeField] private GameObject infoModal;
        [SerializeField] private Text infoTitleText;
        [SerializeField] private Text infoSubtitleText;
        [SerializeField] private Text infoBodyText;
        [SerializeField] private Button infoCloseBtn;
        [SerializeField] private Button infoCloseXBtn;

        private MainMenuAssetRefs assetRefs;

        private void Start()
        {
            if (collectionCloseBtn != null) collectionCloseBtn.onClick.AddListener(() => { PlayClick(); collectionModal?.SetActive(false); });
            if (collectionCloseXBtn != null) collectionCloseXBtn.onClick.AddListener(() => { PlayClick(); collectionModal?.SetActive(false); });

            for (int i = 0; i < collectionFilterBtns.Count; i++)
            {
                int filterIdx = i;
                if (collectionFilterBtns[i] != null)
                {
                    collectionFilterBtns[i].onClick.AddListener(() => { PlayClick(); FilterCollection(filterIdx); });
                }
            }

            if (dataBankCloseBtn != null) dataBankCloseBtn.onClick.AddListener(() => { PlayClick(); dataBankModal?.SetActive(false); });
            if (dataBankCloseXBtn != null) dataBankCloseXBtn.onClick.AddListener(() => { PlayClick(); dataBankModal?.SetActive(false); });
            if (dataTabCluesBtn != null) dataTabCluesBtn.onClick.AddListener(() => { PlayClick(); ShowDataBankCategory(0); });
            if (dataTabEventsBtn != null) dataTabEventsBtn.onClick.AddListener(() => { PlayClick(); ShowDataBankCategory(1); });
            if (dataTabDangersBtn != null) dataTabDangersBtn.onClick.AddListener(() => { PlayClick(); ShowDataBankCategory(2); });

            if (questsCloseBtn != null) questsCloseBtn.onClick.AddListener(() => { PlayClick(); questsModal?.SetActive(false); });
            if (questsCloseXBtn != null) questsCloseXBtn.onClick.AddListener(() => { PlayClick(); questsModal?.SetActive(false); });
            if (claimQuest1Btn != null)
            {
                claimQuest1Btn.onClick.AddListener(() =>
                {
                    PanahonAudioManager.Instance?.PlayNotificationChirp();
                    claimQuest1Btn.interactable = false;
                    if (claimQuest1Text != null) claimQuest1Text.text = "CLAIMED";
                });
            }

            if (infoCloseBtn != null) infoCloseBtn.onClick.AddListener(() => { PlayClick(); infoModal?.SetActive(false); });
            if (infoCloseXBtn != null) infoCloseXBtn.onClick.AddListener(() => { PlayClick(); infoModal?.SetActive(false); });
        }

        public void SetAssetRefs(MainMenuAssetRefs refs) => assetRefs = refs;

        public void OpenQuests()
        {
            if (questsModal != null) questsModal.SetActive(true);
        }

        public void OpenCollection()
        {
            if (collectionModal != null)
            {
                collectionModal.SetActive(true);
                FilterCollection(0);
            }
        }

        public void OpenDataBank()
        {
            if (dataBankModal != null)
            {
                dataBankModal.SetActive(true);
                ShowDataBankCategory(0);
            }
        }

        public void OpenProfile()
        {
            ShowInfo("OPERATIVE PROFILE", "Field Credentials & Active Loadout",
                "<color=#E8C547><b>Callsign:</b></color> Operative One\n" +
                "<color=#E8C547><b>Preferred Role:</b></color> The Historian\n" +
                "<color=#E8C547><b>Clearance Rank:</b></color> Temporal Archivist — Tier I\n\n" +
                "Your profile preferences carry into Local Expeditions and Online Multiplayer lobbies.");
        }

        public void OpenFriends()
        {
            ShowInfo("TIMELINE ALLIES", "Squadron Links & Room Codes",
                "Use <b>PLAY > ONLINE MULTIPLAYER</b> to host a 5-character room code or join an ally's anomaly frequency.\n\n" +
                "<i>Photon Fusion Cloud Relay settings can be configured anytime in SETTINGS.</i>");
        }

        public void OpenBugReport()
        {
            ShowInfo("REPORT TEMPORAL GLITCH", "Pixel Crew • BSIT 3-8 • Version 0.3",
                "Found a visual discrepancy or gameplay issue during the Unity migration?\n\n" +
                "Note your active scene, selected role, and console log details for the Pixel Crew dev team.");
        }

        public void OpenMapStudioNotice()
        {
            ShowInfo("CARTOGRAPHY STUDIO", "Map Editor Reference",
                "In Unity, all 100 map coordinates and layouts live in <b>WebMapLayoutCatalog.cs</b>.\n" +
                "Use <b>Tools > P.A.N.A.H.O.N.</b> in the Unity Editor menu bar to rebuild or inspect scenes.");
        }

        private void ShowInfo(string title, string subtitle, string body)
        {
            if (infoModal == null) return;
            if (infoTitleText != null) infoTitleText.text = title;
            if (infoSubtitleText != null) infoSubtitleText.text = subtitle;
            if (infoBodyText != null) infoBodyText.text = body;
            infoModal.SetActive(true);
        }

        private void FilterCollection(int filterIdx)
        {
            for (int i = 0; i < collectionCards.Count; i++)
            {
                if (collectionCards[i] == null) continue;
                bool show = filterIdx == 0 || (i < collectionCardEras.Count && (int)collectionCardEras[i] == (filterIdx - 1));
                collectionCards[i].SetActive(show);
            }
        }

        private void ShowDataBankCategory(int cat)
        {
            if (assetRefs == null)
            {
                var manifest = Resources.Load<PanahonAssetManifest>("PanahonAssetManifest");
                if (manifest != null) assetRefs = manifest.ToMainMenuRefs();
            }

            List<Sprite> src = null;
            string prefix = "Clue";
            if (cat == 0) { src = assetRefs?.SampleClueCards; prefix = "Clue Record"; }
            else if (cat == 1) { src = assetRefs?.SampleEventCards; prefix = "Historical Event"; }
            else { src = assetRefs?.SampleDangerCards; prefix = "Hazard Anomaly"; }

            for (int i = 0; i < dataCardImages.Count; i++)
            {
                bool has = src != null && i < src.Count && src[i] != null;
                if (dataCardImages[i] != null)
                {
                    dataCardImages[i].gameObject.SetActive(has);
                    if (has) dataCardImages[i].sprite = src[i];
                }
                if (i < dataCardLabels.Count && dataCardLabels[i] != null)
                {
                    dataCardLabels[i].gameObject.SetActive(has);
                    if (has) dataCardLabels[i].text = $"{prefix} #{i + 1}";
                }
            }
        }

        private static void PlayClick() => PanahonAudioManager.Instance?.PlayButtonClick();
    }
}
