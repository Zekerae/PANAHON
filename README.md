# P.A.N.A.H.O.N.: Chrono Shift — Native Unity 6 Port (Crossplay: Windows, Linux & Android)

Native Unity `6000.6.12f1` (URP `17.6.0`, InputSystem `1.20.1`, Test Framework `1.8.0`) port of **PANAHON: Chrono Shift** (*Portal Anomaly Navigation and Historical Origin Network*), rebuilt from `PANAHON-Web-Based` (`origin/main` `3f719a4`) using Spec-Driven Development (Phases 1–5 complete).

- **Specifications:** [SPECS/web-to-unity-mapping.md](SPECS/web-to-unity-mapping.md) & [SPECS/gameplay-and-netcode-spec.md](SPECS/gameplay-and-netcode-spec.md)
- **Target Platforms:** **Windows (`x64`)**, **Linux (`x64`)**, and **Android (`ARM64 IL2CPP`)** — full JSON-over-WebSocket crossplay (`Protocol v1.0.0`).

---

## Quick Start (Unity Editor)

1. Open the repository in **Unity Hub** using the project version in `ProjectSettings/ProjectVersion.txt` (**Unity `6000.6.12f1`**).
2. Open **`Assets/_Project/Scenes/Boot.unity`** *(Build Settings index `0`)* and press **Play** to run the full end-to-end flow:
   `Boot` -> `MainMenu` -> `Lobby` -> `Gameplay_{Spanish,American,Japanese,Myth}` -> `MatchSummary`.
3. **Standalone Scene Iteration:** Any Era scene (`Gameplay_Spanish`, `Gameplay_American`, `Gameplay_Japanese`, `Gameplay_Myth`), `Lobby`, or `MatchSummary` can also be opened and played directly in isolation — `AppCompositionBootstrap` and `SessionContext` auto-seed a mock 4-operative match.
4. **Rebuild All ScriptableObjects & 8 Scenes:** Run **`Tools > P.A.N.A.H.O.N. > Phase 2 > Build All ScriptableObjects & 8 Scenes`**.

### Turnover Archive

- The compact source handoff is `PANAHON-Unity-Handoff.zip` in the repository root. Extract it, then open the extracted project folder in Unity Hub with Unity `6000.6.12f1`.
- The archive contains the Unity project files, assets (including Git LFS artwork as full files), package manifest/lockfile, Project Settings, `.meta` files, and project documentation. It omits generated `Library`, `Temp`, `Logs`, local `UserSettings`, and Git history; Unity will recreate its import cache on first open.
- Allow the first asset import and package resolution to finish before opening `Assets/_Project/Scenes/Boot.unity` and pressing Play.

### Matching the Gameplay View Across Team Checkouts

- Start from `Assets/_Project/Scenes/Boot.unity` and press Play, or use the `Assets/_Project/Scenes/Gameplay_*.unity` scenes for direct gameplay testing. These scenes attach `EraSceneBootstrap`, which builds the perspective camera and 2.5D diorama at runtime.
- Do not start from `Assets/PANAHON/Scenes/MainMenu.unity` or the older scenes under `Assets/Scenes/`; those are legacy content and do not use the current gameplay flow.
- After pulling, let Unity finish importing and compiling before entering Play Mode. Confirm the teammate is on the same commit and Unity version listed in `ProjectSettings/ProjectVersion.txt`.

---

## Implemented Architecture (`Assets/_Project/`)

### 1. Decoupled 8-Scene Flow & Persistent Services
- **`Boot.unity`** — Initializes `DontDestroyOnLoad` `ServiceContainer`, `GameRegistrySO`, `SaveSettingsService` (`Application.persistentDataPath`), `PlatformAdapter` (Android landscape lock + 60 FPS cap), `AudioService`, `MultiplayerServiceRouter`, `TimeWarpTransitionOverlay`, `SceneLoader`, and `GameStateMachine`, then loads `MainMenu`.
- **`MainMenu.unity`** — Duelyst-style Title Screen with panning `Full Map.png`, `panahon_chrono_shift_logo.png`, Play Drawer (`Player vs AI`, `Online Multiplayer`, `Custom Game`, `Chrono Observatory`), Chrono Orb, Artifact Codex (`16 Relics`), Data Bank (`100 Cards`), Field Manual, Quests, Profile, and Settings. Utility controls use icon-only pixel-art buttons; navigation and drawer buttons share the matching pixel button frames.
- **`Lobby.unity`** — Chrono Expedition Staging (4 slots `Human / AI / Deactivated`, 6 unique roles with auto-swap, presets, starting Era selector) + Online LAN/Cloud WebSocket room hosting.
- **`Gameplay_Spanish.unity`, `Gameplay_American.unity`, `Gameplay_Japanese.unity`, `Gameplay_Myth.unity`** — Distinct 2.5D era dioramas with 25-node directed graphs (including Spanish crossroads & 6 junction rules), URP-safe materials, and a safe-area gameplay HUD. Pixel-art wood and parchment frames organize the header, operative roster, mission/log dossier, and action dock. Header utility controls use icon-only pixel-art buttons in a dark dock; the center plaque shows only the active operative and turn action. Operative cards show the name, role/clue count, and segmented health and energy. The dossier's built-in action tab says `FOCUS HERO`; event and manual dialogs reuse that tab for their button label and click target. These art-backed buttons animate their hover/press scale and tint, with a short press beat before modal actions resolve.
- **`MatchSummary.unity`** — FIFO placement leaderboard (`#1..#4`), Global Timeline Collapse debrief, Rematch (`Lobby`), and Return to `MainMenu`.

### 2. Core Gameplay Systems (`Panahon.V2.Gameplay`)
- **2.5D Camera Rotation & Spatial Validation:** `PerspectiveCameraMath`, `PerspectiveCameraRig` (discrete 90° yaw steps `North/East/South/West` with `GameState.CameraRotating` lock), `CrossPlatformCameraInput` (`Q`/`E` on PC, 2-finger swipe + `>= 48dp` HUD buttons on Android), and `SpatialMovementValidator` (walkable surface elevation snap + era bounds clamping).
- **Time Gate Chrono-Warp VFX:** `TimeWarpTransitionOverlay` (`DontDestroyOnLoad` overlay) renders spinning era-tinted concentric vortex rings, radial warp streaks, camera FOV tunnel kick, chronal flash, and animated timeline year-roll across Era scene transitions.
- **Temporal Triangulation & Artifact FIFO Return:** `TriangulationTracker` (3 steps: `OriginAnchor` -> Time Gate `RiftVector` -> Displaced `ImpactSighting`) + `ArtifactFifoService` (premature pickup `+1 Paradox`, Era Contamination `+1 Paradox`, strict First-In First-Out carry return queue, FIFO placement ranks `#1..#4`, and Cooperative Support actions for completed operatives).
- **Paradox & Timeline Stability:** `ParadoxSystem` enforcing web-parity thresholds (`Lv 2` Friction, `Lv 3` `-2 Energy`, `Lv 4` Danger Draw, `Lv 5` Critical Breach `+2 Timeline` + stun + reset to `Lv 2`; Shared Timeline Collapse when `> 5`).
- **Cards, 6 Roles & AI:** `DeckService` (64 Clues/Decoys with 3-card Face-Up Display & 3-card hand limit, 20 Events, 16 Dangers, Global Glitch randomization), `CardResolutionService`, `AbilityService` (`Historian`, `Explorer`, `Guardian`, `Strategist`, `Rogue`, `Chronomancer`, `Reverse Time`, `Rest`, `Trade`), `MatchEngine`, and `OperativeAiController`. Rest follows the web game rule: recover 3 Energy; it does not restore Health and cannot be used when the operative's turn is skipped. Strategist Supply Line grants +1 Energy to an operative who survives a Danger card.

### 3. Crossplay Networking (`Panahon.V2.Networking`)
- `IMultiplayerService` abstraction decoupled from gameplay logic.
- `LoopbackMultiplayerService` (offline/AI/tests), `WebSocketRelayMultiplayerService` (`ClientWebSocket`, `wss://`/`ws://`, `.ConfigureAwait(false)` deadlock-free, `CultureInfo.InvariantCulture` JSON, `protocolVersion` check), and `LocalLanHostRelayService` (pure `.NET` `TcpListener` + RFC 6455 WebSocket framing working natively on Windows, Linux, and Android).
- `MatchStateSynchronizer` with host-authoritative validation, Android `OnApplicationPause`/`OnApplicationFocus` auto-reconnect (`REJOIN_ROOM` + `REQUEST_SYNC`), and deterministic mid-match host migration.
- Android `Assets/Plugins/Android/res/xml/network_security_config.xml` enforcing `wss://` by default with scoped local LAN dev `ws://` exceptions.

---

## Automated Verification (Unity `6000.6.12f1` Test Runner)

- **EditMode (`Panahon.V2.Tests.EditMode`):** **24 / 24 Passed** in the last confirmed full run (`GameStateMachineTests`, `Phase2RegistryAndSceneSpecTests`, `PerspectiveCameraMathTests`, `ParadoxAndTimelineTests`, `ArtifactFifoAndTriangulationTests`, `DeckAndRoleAbilityTests`, `MultiplayerSyncTests`, and `VsAiFlowTests`).
- **PlayMode (`Panahon.V2.Tests.PlayMode`):** **5 / 5 Passed** (`SceneFlowAndCrossplayPlayModeTests`: `Boot -> MainMenu`, all 4 Era scenes standalone isolation, 90° camera rotation lock, Time Gate Chrono-Warp VFX transition, and `MatchSummary` standalone).
- These counts describe the last confirmed full run; rerun both suites after later code changes before treating them as verified.

## Project README Guideline

- Keep this README in sync with every project change. Update the relevant instructions or feature descriptions whenever gameplay rules, controls, UI labels, scenes, setup steps, supported platforms, networking, or verification workflows change.
- When a change does not affect documented behavior or workflows, review the README and leave it unchanged rather than adding implementation details that do not help contributors or players.
- After running tests, update the reported counts and coverage summary. Label older results as the last confirmed run until the suites have been rerun against the current code.

---

## Project Structure

```text
SPECS/
├── web-to-unity-mapping.md
└── gameplay-and-netcode-spec.md

Assets/_Project/
├── Resources/PanahonGameRegistry.asset
├── Scenes/{Boot,MainMenu,Lobby,Gameplay_Spanish,Gameplay_American,Gameplay_Japanese,Gameplay_Myth,MatchSummary}.unity
├── ScriptableObjects/{Balance,Eras,Roles,Artifacts,Cards/{Clues,Events,Dangers},Audio}/
├── Scripts/{Data,Core,Audio,Gameplay,Networking,UI,Editor}/
└── Tests/{EditMode,PlayMode}/

Assets/Plugins/Android/res/xml/network_security_config.xml
Assets/PANAHON/GameAssets/   # 273 imported web artwork, portrait, card, map, tile, and audio assets
```
