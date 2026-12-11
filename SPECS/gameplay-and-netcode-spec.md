# PANAHON: Chrono Shift — Gameplay, Scene & Netcode Technical Specification

- **Target Unity Version:** Unity `6000.6.12f1` (URP `17.6.0`, InputSystem `1.20.1`, Test Framework `1.8.0`)
- **Target Platforms:** `PC (Windows x64, Linux x64) + Android (ARM64 IL2CPP)` — Crossplay
- **Authoritative Parity Baseline:** `PANAHON-Web-Based` (`origin/main` commit `3f719a4`)
- **Root Workspace:** `C:\Users\Ree\PANAHON` -> `Assets/_Project/`

---

## 1. Folder Structure & Assembly Architecture

```text
Assets/_Project/
├── Scenes/
│   ├── Boot.unity
│   ├── MainMenu.unity
│   ├── Lobby.unity
│   ├── Gameplay_Spanish.unity
│   ├── Gameplay_American.unity
│   ├── Gameplay_Japanese.unity
│   ├── Gameplay_Myth.unity
│   └── MatchSummary.unity
├── Scripts/
│   ├── Core/               # Panahon.V2.Core.asmdef (GameStateMachine, SceneLoader, BootLoader, SaveSettingsService)
│   ├── Data/               # Panahon.V2.Data.asmdef (ScriptableObjects, Balance, Serialization DTOs, Enums)
│   ├── Gameplay/           # Panahon.V2.Gameplay.asmdef (Camera, Spatial, Triangulation, FIFO, Paradox, Cards, Roles, AI)
│   ├── Networking/         # Panahon.V2.Networking.asmdef (IMultiplayerService, Loopback, WebSocketRelay, LocalLanRelay, Sync)
│   ├── Audio/              # Panahon.V2.Audio.asmdef (AudioService, SFX dispatch)
│   ├── UI/                 # Panahon.V2.UI.asmdef (MainMenu, Lobby, Gameplay HUD, Summary controllers)
│   └── Editor/             # Panahon.V2.Editor.asmdef (Scene generators, SO asset importers, Build Settings helper)
├── ScriptableObjects/
│   ├── Balance/            # GameBalanceConfig.asset, ParadoxRuleSet.asset
│   ├── Eras/               # Era_Spanish.asset, Era_American.asset, Era_Japanese.asset, Era_Myth.asset
│   ├── Roles/              # Role_{Historian,Explorer,Guardian,Strategist,Rogue,Chronomancer}.asset
│   ├── Artifacts/          # 16 ArtifactDefinitionSO assets
│   ├── Cards/              # 64 Clue/Decoy, 20 Event, 16 Danger CardDefinitionSO assets
│   └── Audio/              # AudioCatalog.asset
├── Prefabs/
│   ├── Core/               # PersistentBootstrap.prefab
│   ├── World/              # EraTile2_5D.prefab, Pawn2_5D.prefab, TimeGatePortal.prefab, CommandPost.prefab, Trap.prefab
│   └── UI/                 # GameplayHUD.prefab, CardModal.prefab, ChoiceModal.prefab, DiceOverlay.prefab, FifoStrip.prefab
├── Art/                    # Stylized 2.5D materials, URP lighting profiles, references/links to GameAssets sprites
├── Audio/                  # AudioMixer + imported BGM/SFX clips
├── UI/                     # Shared styles, fonts, sprite frames
└── Tests/
    ├── EditMode/           # Panahon.V2.Tests.EditMode.asmdef (StateMachine, Math, FIFO, Paradox, Decks, Serialization)
    └── PlayMode/           # Panahon.V2.Tests.PlayMode.asmdef (Scene flows, Camera rotation collision, 2-client sync)
```

**Dependency Rules (Strict DAG):**
- `Panahon.V2.Data` -> Engine types only.
- `Panahon.V2.Core` -> `Data`.
- `Panahon.V2.Audio` -> `Core`, `Data`.
- `Panahon.V2.Gameplay` -> `Core`, `Data`. *(Never references concrete transport or Canvas MonoBehaviours!)*
- `Panahon.V2.Networking` -> `Core`, `Data`, `Gameplay`.
- `Panahon.V2.UI` -> `Core`, `Data`, `Gameplay`, `Networking`, `Audio`.

*(Keeping `Panahon.V2.*` assembly names avoids symbol/asmdef collisions with `Assets/PANAHON/Panahon.Scripts.asmdef` while legacy scenes are retired in Phase 2–5.)*

---

## 2. Scene Architecture & Transition Contracts

1. **`Boot.unity`**
   - Contains `BootLoader` and creates the persistent `DontDestroyOnLoad` `PersistentBootstrap` rig holding: `GameBalanceConfigSO`, `SaveSettingsService`, `AudioService`, `MultiplayerServiceRouter`, `SceneLoader`, `SessionContext`, and the centralized `GameStateMachine` (`Initializing`).
   - Immediately loads `MainMenu.unity` (with optional skippable intro video hook matching `BootSequence.jsx` when pressing Esc or Enter while the intro video is playing no buttons are visible).
2. **`MainMenu.unity`**
   - Displays the Duelyst Title Screen, Play Drawer (`Player vs AI`, `Online Multiplayer`, `Custom Game`, `Chrono Observatory`), Chrono Orb (`0 / TIMELINE STABLE`), Collection (`16 Relics`), Data Bank (`104 Cards`), Field Manual, Settings, Quests/Directives, Profile, and Friends.
   - `MainMenuController` pushes a requested preset mode into `SessionContext` and invokes `SceneLoader.LoadScene(SceneId.Lobby)` (or Quick Solo direct configure -> Era load).
3. **`Lobby.unity`**
   - Hosts both **Local Expedition Staging** (6 presets, 4 slots `Human / AI / Closed`, 6 unique roles, difficulty dropdown) and **Online Relay Room** (Host/Join 5-char room code, role selection, ready state, Crew Comms chat, spectator support).
   - Emits an immutable `MatchLaunchContext` (deterministic seed, player slot roster, assigned missions, starting eras, displaced eras) into `SessionContext` and loads the starting `Gameplay_<Era>.unity`.
4. **`Gameplay_Spanish.unity`, `Gameplay_American.unity`, `Gameplay_Japanese.unity`, `Gameplay_Myth.unity`**
   - **Standalone Isolation Support:** Every Era scene contains an `EraSceneBootstrap` component. If opened directly in Unity Editor without booting from `Boot.unity`, `EraSceneBootstrap` auto-spawns a local `PersistentBootstrap` and seeds a mock 4-player `MatchState` centered on that Era so designers/tests can iterate in isolation.
   - **Per-Era Differentiation:** Each scene loads its matching `EraDefinitionSO`, sets URP 2D/2.5D ambient lighting/fog/color grading, spawns era-specific environmental landmarks around the 25-node 2.5D tile layout, and instantiates the shared `GameplayHUD.prefab` + `PerspectiveCameraRig`.
   - **Time Gate Era Transition:** Warping to another era puts `GameStateMachine` into `EraTransition`, broadcasts the warp action/state snapshot, updates `MatchState` inside `SessionContext`, loads the destination `Gameplay_<Era>.unity` asynchronously, restores pawns/modifiers/camera alignment, and returns to `Exploring`.
5. **`MatchSummary.unity`**
   - Reads `MatchResultSnapshot` from `SessionContext` (`isCollapse`, `endReason`, sorted FIFO placement ranks `#1..#4`, artifacts returned, paradox totals, hazard counters, score breakdown).
   - Provides **Rematch** (`SceneLoader.LoadScene(SceneId.Lobby)` preserving room/mode) and **Main Menu** (`SceneLoader.LoadScene(SceneId.MainMenu)`, cleaning up network channel cleanly).

---

## 3. Centralized Game State Machine (`GameStateMachine`)

All gameplay actions, camera rotations, modals, card draws, and era warps pass through a single authoritative `GameStateMachine` so input, UI, audio, and multiplayer synchronization never race.

### 3.1 Primary States (Spec-Required)
- `Initializing` — Scene/match bootstrap & network state hydration.
- `Exploring` — Active turn progression (`ExploringSubPhase`: `Initiative`, `RollDice`, `MoveSteps`, `PostMoveAction`).
- `CameraRotating` — Discrete 90° perspective transition in progress (~0.28s). **Locks** movement steps, tile triggers, card resolution, ability execution, and era warps.
- `EventResolution` — Resolving modal choices (`ClueDisplay`, `EventCard`, `DangerCard`, `GroupHazard`, `ArtifactInteraction`, `ParadoxNode`, `ChoicePrompt`). **Locks** movement and turn end until dismissed/rolled cleanly.
- `EraTransition` — Asynchronous Time Gate warp across `Gameplay_<Era>.unity` scenes. **Locks** all player/AI actions until destination scene reports ready.
- `Victory` — All operatives completed missions OR match timer ended without Collapse. Transitions cleanly to `MatchSummary.unity`.
- `GameOver` — Shared `TimelineMeter > 5` (**Global Timeline Collapse**). Overrides individual progress; all operatives lose cleanly and transition to `MatchSummary.unity`.

### 3.2 Guarded Transition Matrix

| From State | Allowed To States | Guard Conditions |
| :--- | :--- | :--- |
| `Initializing` | `Exploring`, `GameOver` | Valid `MatchState` initialized or rehydrated |
| `Exploring` | `CameraRotating`, `EventResolution`, `EraTransition`, `Victory`, `GameOver` | `CameraRotating` only when not already rotating; `EraTransition` only on valid Time Gate / teleport with sufficient Energy & non-duplicate target era |
| `CameraRotating` | `Exploring`, `GameOver` | Released only after rotation quaternion finishes AND `SpatialMovementValidator.ValidateAllOperativesPostRotation()` succeeds |
| `EventResolution` | `Exploring`, `EraTransition`, `Victory`, `GameOver` | All pending choices & `modalQueue` items resolved; human D6 rolls cannot be auto-skipped |
| `EraTransition` | `Exploring`, `EventResolution`, `GameOver` | Target Era scene loaded + pawns placed on destination `TimeGate`/`Start` tile + contamination checked |
| `Victory` / `GameOver` | `Initializing` | Only on explicit Match Restart / Return to Lobby |

**Idempotency Guards:**
- Artifact pickup marks `(playerId, artifactId)` atomically in `MatchState`; duplicate pickup attempts during network retries or double-clicks are rejected (`AlreadyCarried` / `AlreadyRestored`).
- Trap and Command Post triggers clear/apply once per landing step (`TileStepResolutionId`).

---

## 4. 2.5D Camera Rotation & Spatial Puzzle Specification

```csharp
public enum CardinalView { North = 0, East = 90, South = 180, West = 270 }
```

1. **Discrete 90° Rotation & Dual Platform Bindings (`PerspectiveCameraRig` + `PanahonInputActions.inputactions`):**
   - **PC (Windows / Linux):** `Q` / `E` rotate 90°, Mouse right/middle-drag pan, Scroll-wheel zoom, Left-click tile/button select.
   - **Android (Touch):** Dedicated `>= 48dp` HUD Rotate Left/Right buttons + 2-finger horizontal swipe for 90° yaw, 1-finger drag pan, 2-finger pinch zoom, Tap select.
   - Rotating transitions `GameStateMachine` to `CameraRotating`, updates `CurrentView = (CurrentView +/- 1) mod 4`, and smoothly slerps the camera pivot around the active Era board center over `0.28s` (`AnimationCurve.EaseInOut`).
2. **2.5D Diorama & Depth/Elevation Alignment (`EraGridWorld`):**
   - Each of the 25 Era tiles from `WebMapLayoutCatalog` is mapped onto an authored 2.5D `(x, y, z)` grid node (`EraNodeData`) with a defined `ElevationLevel` (`0, 1, 2`) and `WalkableSurface`.
   - Environmental props/walls tag depth layers so occluding tall foreground structures fade cleanly (`RendererFadeGroup`) or project cleanly along the active cardinal axis without hiding player pawns or interactive tiles.
3. **Camera-Relative Movement & Graph Navigation:**
   - Directed path traversal follows `GetNextTileIndex(player, era, currentIdx, dir, stepsTaken)` so `Forward` (+1, or `-1` under `Reverse Time`) strictly respects `pathConnections` & `junctionRules` (`currentIdx:prev`).
   - Directional keyboard/gamepad input (`WASD`/Arrows) projects movement prompts into the active camera's screen-right/screen-forward basis (`cam.right`, `Vector3.ProjectOnPlane(cam.forward, Vector3.up)`), highlighting candidate next nodes from the current perspective.
4. **Post-Rotation Position & Collision Validation (`SpatialMovementValidator`):**
   - Immediately on `CameraRotating` completion (and after every move/warp), validate every active operative pawn:
     1. Clamp `TileIndex` inside `[0, 24]` on a valid `WalkableSurface`.
     2. Cast downward/local snap to the node's canonical `(x, surfaceTopY, z)` anchor so no pawn clips into walls, floats off-surface, or stalls out-of-bounds.
     3. Check horizontal overlap (`Physics.CheckCapsule` / bounding box vs obstacle colliders) and resolve cleanly to the nearest unobstructed node offset if stacked with another player pawn (`SlotSpreadOffset[0..3]`).

---

## 5. Timeline Progression, Paradox Tiles & Artifact FIFO Return

### 5.1 Temporal Triangulation & 4-Phase Relic Loop
Every player receives a unique Mission Relic (`originEra != displacedEra`, `displacedEra` selected from the other 3 eras):
1. **Phase 1 — Triangulation:**
   - `Step 1 (OriginAnchor)`: Draw matching `artifactId` clue card in `originEra`.
   - `Step 2 (RiftVector)`: Pass through or land on a `TimeGate` tile (`CheckTemporalScan`).
   - `Step 3 (ImpactSighting)`: Draw any non-decoy clue card in `displacedEra`.
   - *Guard:* Attempting to access an Artifact Tile before all 3 milestones are reached (`ImpactSighting == false && clueCount < 3`) inflicts **`+1 Paradox`** and opens the incomplete triangulation warning.
2. **Phase 2 — Retrieval:** Land on an `Artifact` tile in `displacedEra` after Triangulation -> relic enters `player.CarriedArtifactQueue` (FIFO queue) and `MissionPhase = 3`.
3. **Phase 3 — Transport & Era Contamination:** Traveling via Time Gate into any era that is **neither** `originEra` **nor** `displacedEra` triggers **Era Contamination** (`+1 Paradox`).
4. **Phase 4 — FIFO Return Protocol (`ArtifactFifoService`):**
   - **Carry FIFO Enforcement:** Every player maintains an explicit ordered FIFO queue of retrieved artifacts (`Queue<ArtifactFifoEntry>`). Attempting to return a relic out of FIFO order (when carrying multiple relics) is rejected; only `Peek()` (oldest retrieved relic) can be returned next, and the HUD displays `[1st -> 2nd -> ...]` queue slots clearly.
   - **Match Placement FIFO Queue (`PlacementQueue`):** Landing on an `Artifact` tile in the front artifact's `originEra` dequeues it, marks `player.Completed = true`, appends `player.Id` to `MatchState.PlacementQueue`, locks `PlacementRank = PlacementQueue.Count` (`1st..4th`), and switches the player to **Cooperative Support Mode** (`CoopStabilizeTimeline` / `CoopTransferEnergy`).

### 5.2 Paradox Escalation & Timeline Collapse
- **Paradox Tile (`ParadoxTileBehaviour`):** Stepping on a Paradox Node adds `+1 Paradox` and enters `EventResolution` with consequence feedback.
- **Individual Paradox Meter (`0..5`):**
  - `0–1`: Stable (`+2` end-score bonus).
  - `2`: Minor Friction (HUD alert).
  - `3`: Temporal Strain -> immediate `-2 Energy`.
  - `4`: Anomaly Trigger -> immediate Danger Card draw from current Era deck.
  - `5`: Critical Breach -> `+2 TimelineMeter`, `SkipNextTurn = true` (stunned), Paradox resets to `2`.
- **Shared Timeline Meter (`0..5`, Collapse at `>= 6`):**
  - Exceeding `5` (`timelineMeter > 5`) triggers **Global Lose Override**: transitions `GameStateMachine` immediately to `GameOver` (`collapse`), `Winner = null`, and loads `MatchSummary.unity` showing total defeat.

---

## 6. `ScriptableObject` Data Architecture (`Assets/_Project/ScriptableObjects/`)

| ScriptableObject Type | Asset Count | Key Fields |
| --- | :---: | --- |
| `GameBalanceConfigSO` | 1 | Starting/Max Energy (`10`), Gate Cost (`2`/`1`), Reverse Cost/CD (`3`/`2`), Max Paradox (`5`), Timeline Breach Limit (`5`), Match Minutes (`40`), Clue Hand Limit (`3`), Scoring table |
| `EraDefinitionSO` | 4 | `EraId`, DisplayName, YearSpan, `SceneName`, ThemeColor, AmbientLight, 25 `TileType` slots, 25 2.5D local positions + elevations, `EdgeConnection[]` graph, `JunctionRule[]` |
| `RoleDefinitionSO` | 6 | `RoleId`, RoleKey, DisplayName, ThemeColor, Portrait, Passive/Active Ids, Cooldowns, EnergyCosts |
| `ArtifactDefinitionSO` | 16 | `Id`, Name, Nickname, Category, `OriginEra`, IconSprite, CardSprite |
| `ClueCardSO` | 64 | `Id`, `Era`, `ArtifactId` (or null), `IsDecoy`, CardSprite |
| `EventCardSO` | 20 | `Id`, Name, Description, `Era`, `EffectKind` enum, NumericParams, `NeedsD6Roll`, `RollPassMin`, `VfxTag`, `SfxTag`, CardSprite |
| `DangerCardSO` | 16 | `Id`, Name, Nickname, Description, `Era`, `IsGroupHazard`, `CheckKind` enum (`Gte`/`Lte`/`Exact`/`Even`/`Odd`), Threshold, `FailEffectKind`, Params, `VfxTag`, `SfxTag`, CardSprite |
| `AudioCatalogSO` | 1 | `BgMusic` clip + list of `(string CueId, AudioClip Clip, float DefaultVolume)` mapped to `sound.js` cue names |

---

## 7. Multiplayer Architecture & Synchronization (`IMultiplayerService`)

### 7.1 Decoupled Service Interface (`Panahon.V2.Networking`)

```csharp
public interface IMultiplayerService
{
    bool IsOnline { get; }
    bool IsHost { get; }
    bool IsSpectator { get; }
    string RoomCode { get; }
    int LocalPlayerId { get; }
    IReadOnlyList<NetworkRosterEntry> Roster { get; }

    Task<string> HostRoomAsync(string playerName, CastawayRoleId roleId, CancellationToken ct = default);
    Task<IReadOnlyList<NetworkRosterEntry>> JoinRoomAsync(string roomCode, string playerName, CastawayRoleId roleId, CancellationToken ct = default);
    Task SpectateRoomAsync(string roomCode, string observerName, CancellationToken ct = default);
    Task LeaveRoomAsync();
    void SelectRole(CastawayRoleId roleId);
    void SetReady(bool isReady);
    Task StartMatchAsync(MatchLaunchContext launchContext);
    void SendAction(MultiplayerActionEnvelope action);
    void BroadcastStateSnapshot(MatchStateSnapshot snapshot);
    void SendChat(string text);
    void RequestSync();

    event Action<string> OnRoomCreated;
    event Action<string, IReadOnlyList<NetworkRosterEntry>> OnRoomJoined;
    event Action<IReadOnlyList<NetworkRosterEntry>> OnRosterChanged;
    event Action<MatchLaunchContext, MatchStateSnapshot> OnMatchStarted;
    event Action<MultiplayerActionEnvelope> OnActionReceived;
    event Action<MatchStateSnapshot> OnStateSnapshotReceived;
    event Action<ChatEnvelope> OnChatReceived;
    event Action<int> OnHostMigrated;
    event Action<string> OnRoomClosed;
    event Action<string> OnError;
}
```

### 7.2 Transport Implementations
1. **`LoopbackMultiplayerService`:** Zero-latency in-process service for Solo vs AI, Pass & Play, 4-Bot Observatory, and automated EditMode/PlayMode unit tests.
2. **`WebSocketRelayMultiplayerService`:** Uses .NET `System.Net.WebSockets.ClientWebSocket` speaking the exact UTF-8 JSON message protocol of `PANAHON-Web-Based/panahon-game/server.js` (`CREATE_ROOM`, `JOIN_ROOM`, `SPECTATE_ROOM`, `LEAVE_ROOM`, `REJOIN_ROOM`, `START_GAME`, `GAME_ACTION`, `STATE_UPDATE`, `REQUEST_SYNC`, `CHAT_MESSAGE`, `PING`/`PONG`), supporting `wss://` TLS relays across Windows, Linux, and Android.
3. **`LocalLanHostRelayService`:** Pure cross-platform .NET `System.Net.Sockets.TcpListener` + minimal RFC 6455 WebSocket handshake/framing inside Unity (avoiding desktop-only HTTP listener APIs that lack reliable Android IL2CPP support) so any Windows, Linux, or Android build can connect over LAN (`ws://<host-ip>:3001`) without requiring an external Node.js process.

### 7.3 Authoritative Action & Reconnect/Migration Rules
- **Action Parity:** `MultiplayerActionType` covers all 20 web gameplay actions (`SET_TURN_ORDER`, `SKIP_TURN`, `ROLL_DICE`, `ROLL_DANGER_DIE`, `ROLL_EVENT_DIE`, `MOVE_STEP`, `MOVE_TO_TILE`, `END_TURN`, `USE_ABILITY`, `INTERACT_MOMENTUM`, `RESOLVE_CHOICE`, `DISMISS_MODAL`, `TIME_WARP`, `REVERSE_TIME`, `ADJUST_FORESIGHT`, `REST`, `TRADE_ENERGY`, `RETURN_ARTIFACT`, `COOP_STABILIZE_TIMELINE`, `COOP_TRANSFER_ENERGY`) plus `INITIATIVE_ROLL` and `CAMERA_ROTATED`.
- **Host-Authoritative Execution:** Guests send `MultiplayerActionEnvelope(sequenceId, senderPlayerId, actionType, payloadJson)` -> Host validates turn ownership, `GameStateMachine` state, and idempotency -> Host executes deterministically, increments `StateVersion`, and broadcasts `MatchStateSnapshot` (`STATE_UPDATE`).
- **Heartbeat & Disconnects:** Client sends `PING` every 20s; missed `PONG` marks connection stale and triggers auto-reconnect + `REJOIN_ROOM` -> `REQUEST_SYNC` -> full `MatchStateSnapshot` rehydration (restoring current era scene, tile traps/command posts, FIFO queue, and paradox levels).
- **Host Migration (In-Game vs. Lobby):**
  - Pre-match Lobby: if Host leaves, room closes cleanly with `ROOM_CLOSED` (matching `server.js`).
  - Active Match (LAN/Relay Host Migration extension): if Host drops mid-match, connected clients run deterministic election (`min(connected playerId)`); new Host promotes `IsHost = true`, fires `OnHostMigrated`, takes over AI bot execution and action validation, and broadcasts the latest `MatchStateSnapshot`.

### 7.4 Crossplay Platform Guarantees (Windows, Linux, Android)
- **Wire Compatibility & Culture Safety:** All JSON payloads serialize numeric timestamps in UTC epoch milliseconds (`DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()`), format numbers with `CultureInfo.InvariantCulture`, and include `protocolVersion` checked on `CREATE_ROOM`/`JOIN_ROOM` so mismatched clients fail loudly rather than desyncing.
- **Android Network Security & Permissions:** Android manifest declares `android.permission.INTERNET` and `android.permission.ACCESS_NETWORK_STATE`. Production cloud relay connects over encrypted `wss://`; dev LAN testing uses an Android `network_security_config.xml` allowing cleartext `ws://` strictly on private LAN ranges (`127.0.0.1`, `10.0.0.0/8`, `192.168.0.0/16`) while rejecting unencrypted public URLs.
- **Android Background / Focus Resume:** `MatchStateSynchronizer` hooks `OnApplicationPause(bool paused)` and `OnApplicationFocus(bool focused)` (no-op on focus/pause on PC desktop if user alt-tabs without socket drop; active socket liveness probe on Android resume). When an Android operative switches apps and returns, the client automatically re-establishes the WebSocket if dropped and sends `REJOIN_ROOM` + `REQUEST_SYNC` so pawns, FIFO queue, and Era scene re-sync seamlessly.

---

## 8. Cross-Platform Build, UI & Portability Standards

1. **Responsive UI & Safe Area (`SafeAreaPanel`):**
   - Lock mobile orientation to Landscape (`ScreenOrientation.LandscapeLeft` / `LandscapeRight`).
   - Wrap top/bottom/side HUD anchors in `SafeAreaPanel` (reading `Screen.safeArea`) so notched/pill-punch Android displays never clip corner buttons, dossiers, or the FIFO queue strip.
   - Use adaptive `CanvasScaler` (`ScaleWithScreenSize`, `1920x1080`, `matchWidthOrHeight = 0.5f`) verified across `16:9` (PC), `21:9` (ultrawide PC), and `20:9` (Android mobile), with minimum `48dp` touch targets on mobile HUD actions.
2. **Case-Sensitive Filesystem Discipline:**
   - Linux builds and Android APKs are strictly case-sensitive. Every `Resources.Load<T>(...)`, `SceneLoader` scene name (`Boot`, `MainMenu`, `Lobby`, `Gameplay_Spanish`, `Gameplay_American`, `Gameplay_Japanese`, `Gameplay_Myth`, `MatchSummary`), and asset path must use exact canonical casing, forward slashes in Unity asset paths, and `Path.Combine` + `Application.persistentDataPath` for local saves/logs.
3. **URP Quality Tiers & Video Codec Fallback:**
   - Maintain `URP_PC` quality tier (Windows D3D11/Vulkan, Linux Vulkan/OpenGL Core) and `URP_Mobile` quality tier (Android Vulkan/GLES3.2, ASTC compressed sprites, 60 FPS cap).
   - `BootLoader` wires `VideoPlayer.errorReceived` on `PixelCrewIntro.mp4`: if minimal Linux desktop environments lack system H.264 codecs or fail hardware decode, immediately fall back to the animated Sprite/UI intro sequence without blocking boot.

---

## 9. NUnit & Integration Test Plan (`Assets/_Project/Tests/`)

| Suite | Mode | Key Assertions |
| --- | :--- | :--- |
| `GameStateMachineTests` | EditMode | Valid transitions succeed; movement/ability/warp blocked during `CameraRotating`, `EventResolution`, `EraTransition`, `Victory`, `GameOver` |
| `PerspectiveCameraMathTests` | EditMode | 90° cardinal basis vectors map inputs predictably across `0°/90°/180°/270°`; `SpatialMovementValidator` snaps pawns onto surface bounds cleanly |
| `ArtifactFifoAndTriangulationTests` | EditMode | Steps 1->2->3 required before pickup; premature access gives `+1 Paradox`; contamination triggers on foreign era; FIFO Carry & Placement queues enforce strict order; duplicate return rejected |
| `ParadoxAndTimelineTests` | EditMode | Paradox Lv2/3 (`-2E`)/4 (Danger)/5 (`+2 Timeline`, stun, reset to `2`); Shared Timeline `>5` forces `GameOver` collapse regardless of completed players |
| `DeckAndRoleAbilityTests` | EditMode | Face-up 3-card replenishment; 3-card hand limit; Historian Decipher; Explorer Momentum; Guardian Repair; Strategist Supply Line & Command Post; Rogue Trap & immunity; Chronomancer Foresight & Time Stop |
| `MultiplayerSyncTests` | EditMode + PlayMode | Full JSON serialization roundtrip of `MatchStateSnapshot` (`InvariantCulture`, traps, command posts, triangulation, FIFO queues); `protocolVersion` mismatch rejected cleanly; invalid turn action rejected by host; reconnect `REQUEST_SYNC` restores identical state; host migration promotes lowest connected ID |
| `SafeAreaAndTouchInputTests` | PlayMode | Simulated Android notch `safeArea` insets clamp corner HUD safely; touch 2-finger swipe & HUD rotate triggers `CameraRotating` lock identically to `Q`/`E` |
| `SceneFlowPlayModeTests` | PlayMode | `Boot -> MainMenu -> Lobby -> Gameplay_Spanish -> TimeGate EraTransition -> MatchSummary` with zero console errors; each of the 4 Era scenes runs standalone in isolation |
| `CrossplayIntegrationGate` | Manual / Device Build | **Phase 5 Gate:** Windows/Linux PC Host <-> Android ARM64 Client (and Android Host <-> PC Client) complete room join, dice/move/FIFO artifact return, and Android background/resume `REQUEST_SYNC` recovery without desync |
