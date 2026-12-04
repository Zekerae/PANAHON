# P.A.N.A.H.O.N.: Chrono Shift — Unity Migration

Unity 6 (`6000.6.10f1`) migration of **PANAHON: Chrono Shift** (*Portal Anomaly Navigation and Historical Origin Network*), a Philippine historical time-travel strategy board game for up to 4 operatives across four timelines: **Spanish Era (1521–1898)**, **American Era (1898–1946)**, **Japanese Era (1942–1945)**, and **Myth & Legend (Pre-Colonial)**.

> **Current Migration Scope:** Complete **Duelyst-style Main Menu**, **Chrono Expedition Staging (Custom Lobby)**, **Online Lobby scaffolding**, **Field Manual / Artifact Codex / Data Bank / Directives modals**, **Settings & Audio**, **Board HUD preview (`Full Map.png`, 100 spaces across 4 eras)**, and full **Web Game Asset import (`Assets/PANAHON/GameAssets/`)**. Full turn-by-turn match rules and live multiplayer transport are scheduled for upcoming milestones.

---

## Quick Start (Unity Editor)

1. Open **`C:\Users\Ree\PANAHON`** in **Unity Hub** using **Unity `6000.6.10f1`**.
2. Wait for Unity to finish compiling scripts and syncing `Assets/PANAHON/Resources/PanahonAssetManifest.asset` (via `PanahonWebAssetManifestSync`).
3. Choose either workflow:
   - **Instant Runtime Preview:** Open your scene (e.g., `SampleScene.unity`) and press **Play** — `GameManager.Start()` detects legacy scenes missing `MainMenuPanel/DuelystTitleV3` and upgrades the runtime hierarchy automatically.
   - **Bake Scene in Editor:** Run **Tools > P.A.N.A.H.O.N. > Generate Web-Based Scene (Current Scene)** or **Tools > P.A.N.A.H.O.N. > Build Main Menu Scene**, then press **Play**.

### Unity Editor Menu Commands

- **Tools > P.A.N.A.H.O.N. > Generate Web-Based Scene (Current Scene)** — Rebuilds the active scene with the migrated Main Menu, Lobbies, Modals, and Web Game Board HUD.
- **Tools > P.A.N.A.H.O.N. > Build Main Menu Scene** — Generates a dedicated `Assets/PANAHON/Scenes/MainMenu.unity` scene and adds it to Build Settings.
- **Tools > P.A.N.A.H.O.N. > Setup Control Panel** *(or `Window > P.A.N.A.H.O.N. > Setup & Control Panel`)* — Opens the quick setup & configuration window.
- **Tools > P.A.N.A.H.O.N. > Reimport All Game Assets** — Reapplies crisp pixel-art (`FilterMode.Point`) & sprite import settings across `GameAssets/`.
- **Tools > P.A.N.A.H.O.N. > Sync Asset Manifest** — Refreshes `PanahonAssetManifest.asset` references and UI shape sprites.

---

## Migrated Features & Systems

### 1. Duelyst-Style Title Screen (`MainMenuUIBuilder` & `MainMenuManager`)
- **Animated Backdrop:** Slow-panning `Full Map.png` (`PanningMapBackdrop`) with umber/gold Duelyst framing, top-left `panahon_chrono_shift_logo.png`, and central **Chrono Orb** (`0 / TIMELINE STABLE`).
- **Top-Right Utility Bar:** `QUESTS` (*Chronosphere Directives*), `PROFILE`, `SETTINGS`, and `FRIENDS`.
- **Left Navigation & Play Drawer:**
  - **PLAY** expandable drawer: `PLAYER VS. AI`, `ONLINE MULTIPLAYER`, `CUSTOM GAME`, and `CHRONO OBSERVATORY` (4-Bot Spectator preset).
  - **COLLECTION (`16 RELICS`)**: Filterable Historical Artifact Codex (`TitleModalsUI`) covering all 16 artifacts across all 4 eras.
  - **DATA BANK (`104 CARDS`)**: Archival viewer for sample Clue, Event, and Danger cards.
  - **MANUAL (`FIELD GUIDE`)**: Tabbed Chrono Field Manual (`HowToPlayUI`) documenting timelines, all **6 Operative Archetypes**, Paradox/Energy meters, and FIFO scoring.

### 2. Lobbies & 6 Playable Castaway Roles (`CastawayRoleCatalog`)
- **Chrono Expedition Staging (`CustomLobbyUI`):** Horizontal 4-slot cadre setup supporting `Human Player`, `CPU Bot` (Easy / Standard / Hard AI), and `Deactivated`, plus 6 quick presets (`Solo (1 Human + 3 AI)`, `Rogue & Chronomancer`, `Dual Strike (2H + 2 AI)`, `Full Cadre (4 Humans)`, `Spectator Sim (AI Bots)`, and `Rebalance Roles`).
- **Online Multiplayer Lobby (`LobbyRoomUI` & `NetworkManager`):** Host/Join flow with 5-character room codes, 6-role selection, Waiting Room slots, Crew Comms chat, and Photon Fusion configuration hooks in Settings.
- **6 Operative Archetypes:**
  1. **The Historian** — *Decoy Discard* / *Clue Decipher*
  2. **The Explorer** — *Chrono-Stride* / *Momentum*
  3. **The Guardian** — *Aegis Shield* / *Temporal Repair*
  4. **The Strategist** — *Supply Line* / *Command Post*
  5. **The Rogue** — *Trap Mastery* / *Temporal Trap*
  6. **The Chronomancer** — *Temporal Foresight* / *Time Stop*

---

## Migrated Assets (`Assets/PANAHON/GameAssets/`)

All web assets from `PANAHON-Web-Based` (`origin/main` `3f719a4`) are imported under `Assets/PANAHON/GameAssets/`:

| Folder | Contents | File Count |
| --- | --- | ---: |
| `Artifacts/` | 16 Era Relic PNG icons (Spanish, American, Japanese, Myth) | 16 |
| `Audio/` | Background soundtrack (`BgMusic.mp3`) | 1 |
| `Branding/` | `panahon_chrono_shift_logo.png`, animated logo & Pixel Crew intro videos | 3 |
| `Cards/` | Updated Artifact, Clue, Event, Danger, and Player card artwork sets | 234 |
| `Characters/` | Castaway portraits (`Historian`, `Explorer`, `Guardian`, `Strategist`, `Rogue`, `Chronomancer`, extra sprites) | 8 |
| `Map/` | `Full Map.png` & `Full Map with Tiles.png` | 2 |
| `Metrics/` | `ENERGY.png` & `PARADOX METER.jpeg` | 2 |
| `Tiles/` | Board tile PNG icons | 7 |

---

## Project Structure

```text
Assets/PANAHON/
├── Scripts/
│   ├── Board/         # BoardTile, BoardPath, BoardManager, TimeGatePortal, TimeRiftQuadrantPortal
│   ├── Cards/         # CardDatabase, DeckManager
│   ├── Core/          # GameManager, TurnManager, TimelineManager, ParadoxManager, ScoreManager, PanahonAudioManager, CameraController
│   ├── Data/          # CastawayRoleCatalog (6 roles + 16 relics), WebMapLayoutCatalog (100 coords), PanahonAssetManifest, CardData SOs
│   ├── Networking/    # NetworkManager, NetworkPlayerSlot, NetworkTurnSync, PhotonFusionConfig
│   ├── Player/        # PlayerController, PlayerInventory
│   └── UI/
│       ├── MainMenu/  # MainMenuUIBuilder, MainMenuManager, CustomLobbyUI, LobbyRoomUI, HowToPlayUI, SettingsManager, TitleModalsUI, PanningMapBackdrop, PauseMenuUI, ToastNotificationUI
│       └── ...        # WebGameBoardBuilder, WebGameBoardController, ActionLogUI, CardModalUI, DiceRollerUI, PlayerHUDCard, TimelineMeterUI, etc.
├── Editor/            # PanahonSceneBuilder, PanahonMainMenuSceneBuilder, PanahonSetupWindow, PanahonAssetImporter, PanahonWebAssetManifestSync
├── GameAssets/        # Imported artwork, portraits, cards, map backgrounds, metrics, tiles, and audio
├── Resources/         # PanahonAssetManifest, PanahonConfig.json, generated UI shape sprites
├── Scenes/            # Generated Unity scenes (e.g. MainMenu.unity)
└── Documentation/     # Game design documentation & setup notes
```

---

## Version History

- **v3.0.0** — Synced **PANAHON: Chrono Shift** (`origin/main` `3f719a4`) into Unity `6000.6.10f1`: Duelyst Title Screen, Play Drawer, Chrono Orb, Artifact Codex (16 Relics), Data Bank (104 Cards), Directives/Profile/Friends modals, Field Manual, 6-role Expedition Staging & Online Lobby, Web Game Board HUD preview, and 273 imported assets.
- **v2.0.0** — 2.5D Tabletop refinement (Quads, Sprites, depth sorting).
- **v1.0.0** — Initial base game framework.
