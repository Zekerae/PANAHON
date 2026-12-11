## Goal

Make a complete VS AI match playable end to end in Unity. One human player plus three AI bots, from lobby launch to win, collapse, or timer expiry. Match the web VS AI rules and feel. Defer everything else.

Target path uses the newer V2 project under [Assets/_Project](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project). The older single-scene web preview under [Assets/PANAHON](/C:/Users/Lenovo/Downloads/PANAHON/Assets/PANAHON) stays frozen. This matches the migration policy in [web-to-unity-mapping.md](/C:/Users/Lenovo/Downloads/PANAHON/SPECS/web-to-unity-mapping.md:38).

## Success Criteria

- A Solo match (1 human, 3 AI) can start from Boot, then MainMenu, then Lobby, then an era scene.
- Every turn completes without a stuck state. No turn waits forever for a modal or a choice.
- The human can roll, move, resolve tiles, pick clues, use abilities, warp, rest, return relics, and end the turn.
- AI bots take full turns on their own. They roll, move, resolve tiles, make choices, warp, use abilities, and end turns.
- The match ends correctly. All four missions complete for victory. Timeline meter above 5 for collapse. Forty minutes elapsed for time expiry. Results show on MatchSummary.
- Existing EditMode tests still pass. New tests cover initiative, timer, pending choices, warp rules, and a full bot-only soak run.
- No online play, new game modes, or polish work blocks the above.

## Audit: What Exists Today

Unity holds **two separate gameplay codebases**. They do not share rules. This is the main reason the game feels unplayable.

### Legacy system: [Assets/PANAHON/Scripts](/C:/Users/Lenovo/Downloads/PANAHON/Assets/PANAHON/Scripts)

- [WebGameBoardController.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/PANAHON/Scripts/UI/WebGameBoardController.cs:103) is a visual preview only. Its castaways live in a private inner class. Dice only moves a pawn icon. Rest always gives +3 energy. The timeline always shows 0/10. Clues always show 0. Reverse Time, role skill, and Return Relic only append a log line that says migration is pending ([WebGameBoardController.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/PANAHON/Scripts/UI/WebGameBoardController.cs:291)).
- [TurnManager.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/PANAHON/Scripts/Core/TurnManager.cs) and [PlayerController.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/PANAHON/Scripts/Player/PlayerController.cs) form an older prototype. It uses different characters, a 10-tile era loop, and a timeline limit of 10. Those rules contradict the web game. It is not wired to the web board HUD.
- [GameManager.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/PANAHON/Scripts/Core/GameManager.cs:63) upgrades old scenes to the web preview at runtime. Auto-start defaults to false.

### V2 system: [Assets/_Project/Scripts](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts)

This system already contains most of the web rules engine in pure C#. It is the correct base for VS AI.

| Area | State | Evidence |
|---|---|---|
| Scenes and build flow | Built | Boot, MainMenu, Lobby, four era scenes, MatchSummary in build settings |
| Match setup | Built | [LobbySceneController.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/UI/Lobby/LobbySceneController.cs:215) builds launch context. [SessionContext.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Core/SessionContext.cs:50) builds match state |
| Turn state machine | Built, partial | [GameStateMachine.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Core/GameStateMachine.cs:6) has Exploring phases: Initiative, RollDice, MoveSteps, PostMoveAction |
| Core engine | Built | [MatchEngine.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Match/MatchEngine.cs:64) rolls, steps, warps, rests, ends turns, writes logs |
| Decks | Built | [DeckService.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Cards/DeckService.cs:30) shuffles per-era decks, keeps 3 face-up clues, enforces a 3-card hand limit |
| Cards | Built, choice gap | [CardResolutionService.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Cards/CardResolutionService.cs:23) covers danger checks and event effects. Five choice events set `RequiresChoice` and stop. Nothing consumes that flag |
| Roles | Built | [AbilityService.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Roles/AbilityService.cs:37) covers all six roles, Reverse Time, Rest, and energy trade |
| Artifacts | Built | [ArtifactFifoService.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Artifacts/ArtifactFifoService.cs:45) covers triangulation-gated retrieval, contamination, FIFO return, placement ranks, and coop actions |
| Board data | Built | Four era assets hold 25 nodes each. Six role assets, 16 artifact assets, 64 clue assets, 20 event assets, and 16 danger assets sit under [ScriptableObjects](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/ScriptableObjects) |
| AI driver in scene | Built, skeletal AI | [EraSceneBootstrap.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/UI/Gameplay/EraSceneBootstrap.cs:94) steps AI every 0.65 seconds. [OperativeAiController.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/AI/OperativeAiController.cs:12) is 67 lines |
| Results | Built | `BuildResultSnapshot` ranks by FIFO placement, then progress. Game over loads MatchSummary |
| Tests | Built, unverified by me | Seven EditMode test files under [Tests](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Tests). The editor log shows no C# compile errors. I did not run the tests in this planning pass |

### Web reference: what VS AI actually does

- [gameEngine.js](</C:/VScodes/PANAHON 1/FULL WEB BASED/PANAHON-Web-Based/pahon-game/src/gameEngine.js>) in the web folder holds one `GameEngine` class with about 80 methods. Phases are rolling, moving, action, and card resolution.
- [aiPlayer.js](</C:/VScodes/PANAHON 1/FULL WEB BASED/PANAHON-Web-Based/panahon-game/src/aiPlayer.js>) holds a 675-line `AiController`. It acts one step at a time on a timer. It dismisses modals after a read delay. It rolls danger and event dice. It answers every pending choice. It uses abilities by role. It warps by mission phase. It helps teammates after it completes.
- [useTurnAutomation.js](</C:/VScodes/PANAHON 1/FULL WEB BASED/PANAHON-Web-Based/pahon-game/src/hooks/useTurnAutomation.js>) auto-moves the human step by step. It pauses auto-move when a pre-move decision exists. Pre-move decisions are Reverse Time and Chronomancer Temporal Foresight.
- [GameIntroModal.jsx](</C:/VScodes/PANAHON 1/FULL WEB BASED/PANAHON-Web-Based/pahon-game/src/components/game/GameIntroModal.jsx>) runs an initiative roll-off. [gameEngine.js](</C:/VScodes/PANAHON 1/FULL WEB BASED/PANAHON-Web-Based/pahon-game/src/gameEngine.js:371) then reorders players with `setPlayerTurnOrder`.
- Constants come from [gameData.js](</C:/VScodes/PANAHON 1/FULL WEB BASED/PANAHON-Web-Based/pahon-game/src/gameData.js:1415>): starting energy 10, gate cost 2 (Explorer 1), Reverse Time cost 3, max paradox 5, max timeline 5, 40-minute clock, 3 clues required, 3-card hand limit.

## Gaps That Block a Playable VS AI Match

Ranked by severity. Phase numbers below refer to the roadmap.

1. **No pending modal or choice layer in V2.** The web engine pauses at every decision. V2 resolves tiles instantly inside one step and auto-rolls danger dice with an internal roll. Choice events dead-end at `RequiresChoice`. See Phase 1.
2. **AI warp is almost unreachable.** AI checks for a Time Gate tile before a step. When a move ends, the engine switches to PostMoveAction. The AI then ends the turn. So bots likely never warp, and they can never finish missions that need another era. See Phase 3, and verify first in Phase 0.
3. **Humans can warp from anywhere.** Gate buttons in [EraSceneBootstrap.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/UI/Gameplay/EraSceneBootstrap.cs:299) call warp at any time in Exploring. The web game allows warp only on a Time Gate tile or through a gate choice. See Phase 1.
4. **Decks and dice reset on every era scene load.** A new engine creates a new deck service and a new seeded random on each warp. Decks reshuffle mid-match. The same roll sequence repeats. See Phase 1.
5. **Initiative roll-off is missing.** V2 resets to the Initiative sub-phase, then the engine constructor switches straight to RollDice. Player order stays in lobby slot order. See Phase 1.
6. **Match timer never ticks.** The snapshot holds 40 minutes in seconds. Nothing decrements it. Nothing ends the match at expiry. See Phase 1.
7. **Face-up clue choice is unused.** The deck service can take a face-up clue. Tile resolution always draws blind instead. See Phase 1. Verify the exact web draw rule in [gameEngine.js](</C:/VScodes/PANAHON 1/FULL WEB BASED/PANAHON-Web-Based/pahon-game/src/gameEngine.js:1228>) `drawClueCard` before coding.
8. **Explorer Momentum has no engine support.** The ability exists as a service method. The engine never calls it. There is no mid-move pause or mid-tile interact. See Phases 1 and 3.
9. **AI covers only a fraction of the web bot.** Missing: ability heuristics per role, Temporal Foresight targeting, artifact-stop choices, gate destination choices, Historian decipher picks, hand-limit discards, danger and event die rolls, modal read pacing, coop energy transfer, and difficulty handling. See Phase 3.
10. **Human controls are incomplete and ungated.** Buttons cover Roll, Step, Rest, End Turn, and warp. Missing: Reverse Time, Foresight, role ability, return-relic prompt, energy trade, coop actions, clue picks, discard picks, modal rolls, and choice panels. Buttons also lack turn-owner gating. Manual stepping contradicts the web auto-move feel. See Phase 2.
11. **Mission setup differs from web.** V2 assigns relics by fixed stride, places every operative in the focus era at tile 0, and rotates displaced eras by fixed offset. The web game shuffles missions and start eras, starts players on START tiles, and sets displaced era by index rule. See Phase 1.
12. **HUD shows too little to play.** The era HUD is one text strip plus a one-line log banner. A player cannot see the current tile kind, face-up clues, hand contents, triangulation step detail, or a drawn card. See Phase 2.
13. **Two rule systems still compile side by side.** Legacy scripts could hijack a scene that lacks the new title layout. The plan freezes legacy code and keeps it out of the build path. Deletion stays out of scope.

## Key Decisions

- **Use V2 as the only gameplay path.** Rejected alternative: finish the legacy single-scene web board. Reason: V2 already ports the web engine, services, data assets, scenes, and tests. The legacy board is a preview with wrong constants.
- **Keep per-era scenes.** Warp loads the destination era scene. Match state persists in session context. Rejected alternative: one tabletop scene like the web 2D board. Reason: the project spec already chose per-era 2.5D scenes, and the bootstrap already preserves snapshot state across loads.
- **Move decks and random generation into session scope.** One deck set and one roll stream per match, across scene loads. Rejected alternative: snapshot deck lists. Reason: services already own deck state. Lifetime fix is smaller than a data redesign.
- **Add a pending modal and choice layer to the engine.** This mirrors web `pendingModal`, `pendingChoice`, and `resolveChoice`. Rejected alternative: resolve everything instantly. Reason: instant resolution removes decisions that define the web game, for both human and AI.
- **Port the web AI branch by branch.** `executeAiStep` plus `handleAiChoice` become the Unity bot brain. Rejected alternative: write a new smarter bot. Reason: behavior parity is the top priority, and the web bot already handles every state.
- **Build a minimal functional HUD on the existing bootstrap.** Reuse the Duelyst primitives already in the era scene. Rejected alternative: port the legacy web board HUD. Reason: the legacy HUD binds to preview state, not to the V2 engine.
- **VS AI scope means 1 human + 3 AI first.** The engine supports other mixes. UI gating in Phases 2 and 3 targets the Solo preset. Two-human variants wait until after Phase 4.

## File-by-File Migration Mapping

Web root below means [panahon-game](</C:/VScodes/PANAHON 1/FULL WEB BASED/PANAHON-Web-Based/pahon-game>).

| Web source | Unity target | Action | Phase |
|---|---|---|---|
| `src/gameData.js` eras, tile layouts, connections, junction rules | [Era_Spanish.asset](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/ScriptableObjects/Eras/Era_Spanish.asset) and sibling era assets | Audit parity. Fill any missing connection or loop data | 1 |
| `src/gameData.js` `ROLES`, `ARTIFACTS` (16), clue, event, and danger tables | [ScriptableObjects](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/ScriptableObjects/Roles) | Audit parity against registry lists. Fix data only where a field is missing | 1 |
| `src/gameData.js` `GAME_CONSTANTS` and `SCORING` | [GameBalanceConfigSO](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/ScriptableObjects/Balance/GameBalanceConfig.asset) | Verify every constant. No hard-coded values in gameplay code | 1 |
| `src/gameEngine.js` `initGame` | [SessionContext.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Core/SessionContext.cs:50) | Port shuffled missions, shuffled start eras, START tile placement, displaced-era rule, unique-role guard | 1 |
| `src/gameEngine.js` `setPlayerTurnOrder` and initiative | [MatchEngine.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Match/MatchEngine.cs) plus a new initiative step in [EraSceneBootstrap.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/UI/Gameplay/EraSceneBootstrap.cs) | Add roll-off, reorder operatives, set first player | 1 |
| `src/gameEngine.js` timer and `endGame` | [MatchEngine.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Match/MatchEngine.cs) | Tick clock from the bootstrap. End match on expiry with time reason | 1 |
| `src/gameEngine.js` `resolveTile`, draw methods, `rollDangerDie`, `rollEventDie` | [CardResolutionService.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Cards/CardResolutionService.cs) and [DeckService.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Cards/DeckService.cs) | Make rolls explicit actions. Wire face-up picks and hand-limit discards. Execute the five choice events | 1 |
| `src/gameEngine.js` `pendingModal`, `pendingChoice`, `resolveChoice`, `dismissModal` | New pending state on [MatchStateModels.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Data/MatchStateModels.cs), consumed by [MatchEngine.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Match/MatchEngine.cs) | Create the pause layer. Engine stops until a roll, dismiss, or choice action arrives | 1 |
| `src/gameEngine.js` `handleTimeGate`, `travelToEra`, contamination | [MatchEngine.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Match/MatchEngine.cs:147) | Restrict warp to Time Gate tiles or gate choices. Keep cost and contamination rules | 1 |
| `src/gameEngine.js` `useActiveAbility`, `reverseTime`, `timeWarp`, `rest`, `tradeEnergy`, coop actions | [AbilityService.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Roles/AbilityService.cs) via engine actions | Expose each ability as a gated engine action. Add Explorer Momentum pause and interact | 1, 2 |
| `src/gameEngine.js` triangulation, FIFO return, placement queue | [TriangulationTracker.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Artifacts/TriangulationTracker.cs) and [ArtifactFifoService.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/Artifacts/ArtifactFifoService.cs) | Keep. Add return prompt as a post-move action, not silent auto-return only | 2 |
| `src/aiPlayer.js` `AiController` | [OperativeAiController.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Gameplay/AI/OperativeAiController.cs) | Rewrite branch by branch from `executeAiStep` and `handleAiChoice` | 3 |
| `src/hooks/useTurnAutomation.js` | Driver loop in [EraSceneBootstrap.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/UI/Gameplay/EraSceneBootstrap.cs:83) | Add step timer, human auto-move, pre-move decision pause, modal and choice pauses | 2, 3 |
| `src/components/game/GameIntroModal.jsx` | Initiative panel in era bootstrap HUD | Minimal roll-off panel. Human presses one button. Bots roll on the driver timer | 1, 2 |
| `src/components/game/GameActions.jsx`, `TurnActionModal.jsx`, `Modals.jsx` | New HUD panels beside [EraSceneBootstrap.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/UI/Gameplay/EraSceneBootstrap.cs): card modal, choice modal, face-up row | Build minimal functional versions only. No art parity work | 2 |
| `src/components/game/PlayerSidebar.jsx`, `PlayerHand.jsx`, `Dice.jsx`, `GameHeader.jsx` | HUD sections in era bootstrap | Active operative, dice result, timer, timeline, hand chips, mission steps | 2 |
| `src/components/EndGameScreen.jsx` | [MatchSummarySceneController.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/UI/Summary/MatchSummarySceneController.cs) | Verify FIFO rankings, collapse screen, rematch to Lobby | 4 |
| `src/components/LobbyScreen.jsx` presets | [LobbySceneController.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/UI/Lobby/LobbySceneController.cs:41) | Keep. Solo preset is the VS AI entry. Confirm difficulty values reach match state | 2 |
| `src/network.js`, `server.js`, `sessionManager.js`, chat, MapEditor, spectator hub | None in this plan | Deferred. Keep match state serializable for a later phase | Later |
| `src/sound.js` | [AudioService.cs](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Scripts/Audio/AudioService.cs) | Keep click sounds only. Full cue parity deferred | Later |

Legacy files under [Assets/PANAHON/Scripts](/C:/Users/Lenovo/Downloads/PANAHON/Assets/PANAHON/Scripts) get no new gameplay code in this plan. Art under [GameAssets](/C:/Users/Lenovo/Downloads/PANAHON/Assets/PANAHON/GameAssets) stays as the shared art source.

## Phased Roadmap

### Phase 0 — Baseline verification

Goal: prove the current state before any change.

1. Open the project in Unity 6000.6.12f1. Confirm a clean compile.
2. Run all EditMode tests from [Tests/EditMode](/C:/Users/Lenovo/Downloads/PANAHON/Assets/_Project/Tests/EditMode). Record pass and fail counts.
3. Play Boot to MainMenu to Lobby Solo to Gameplay_Spanish. Roll and step until the human turn ends.
4. Confirm three suspected bugs by observation: bot never warps, human can warp from any tile, decks reshuffle after a warp.
5. Write the observed results into the work log for later phases.

Exit criteria: test results recorded. Bug list confirmed or corrected. No code changes yet, except test fixes if compile breaks.

### Phase 1 — Core state and rules

Goal: one correct headless match loop. No new HUD art.

1. **Persist decks and rolls across scenes.** Move deck ownership and the seeded random into session scope. The engine receives them. Test: warp mid-match, then assert deck counts and the next rolls continue the same sequence.
2. **Initiative roll-off.** Port `setPlayerTurnOrder`. Each operative rolls d6. Highest roll starts. Reorder the operative list and remap the current player index. Test: seeded rolls produce the expected order and first player.
3. **Match timer.** Add an engine tick method. The bootstrap calls it once per frame. On expiry, end the match with a time reason and build rankings. Test: tick past zero ends the match once.
4. **Pending modal layer.** Add modal state for clue, event, danger, and paradox cards. Fields mirror the web shape: type, era, card id, player id, needs-roll flag. Tile resolution creates a modal and stops. New engine actions roll danger dice, roll event dice, and dismiss the modal. Group hazard logic follows the web `rollDangerDie` group result shape.
5. **Pending choice layer.** Add choice state for artifact stop, time gate pass, time gate travel, Historian decipher, hand-limit discard, and the five choice events. Port `resolveChoice` behavior branch by branch. Choice events in the card service must produce an executable choice, never a dead-end flag.
6. **Face-up clue picks.** Clue tile resolution offers the three face-up era clues. Taking one replenishes the row. Blind draw remains only where the web game uses it.
7. **Warp rule fix.** Allow warp only on a Time Gate tile or through a gate choice. Keep role cost, energy check, and contamination penalty.
8. **Mission setup parity.** Shuffle missions without repeats. Shuffle start eras. Start each operative on the START tile of the start era. Set displaced era by the web index rule.

Validation: EditMode tests for each numbered item. A headless scripted match with all-human operatives driven by direct engine calls reaches PostMoveAction and ends turns cleanly.

Risk: this phase touches save-like state shape. Keep new pending fields on the snapshot so a scene reload can rebuild the same modal or choice panel.

### Phase 2 — Player actions and turn flow

Goal: a human can finish full turns against inactive bots.

1. **Turn driver in the bootstrap.** One driver owns pacing. AI turns step on a timer (0.65s baseline). Human movement auto-steps (about 0.4s per tile), matching web feel.
2. **Pre-move decision pause.** Before the first auto-step, pause when Reverse Time is available (3 energy, cooldown ready) or when a Chronomancer can use Temporal Foresight. Show a small prompt with confirm and skip. Port the gate logic from `useTurnAutomation`.
3. **Button gating.** Every button checks turn owner, sub-phase, and pending state. Disabled means disabled. AI turns lock human buttons. Pending states lock everything except the relevant panel.
4. **Human action set.** Roll dice. Reverse Time. Temporal Foresight +1/−1. Role ability button with role-specific prompts: Historian decipher pick, Guardian repair target and mode, Strategist Command Post confirm, Rogue trap confirm, Chronomancer Time Stop target, Explorer Momentum toggle. Rest. Energy trade. Return relic action on an artifact tile. Coop stabilize and coop transfer for completed operatives. End turn.
5. **Momentum interact.** When Momentum is active, pause on clue, event, and artifact tiles mid-move. Offer interact or keep moving.
6. **Minimal HUD.** Active operative banner with portrait initial, name, and bot or human tag. Dice result. Current tile kind and index. Energy, paradox, and timeline as text bars. Mission artifact name plus triangulation step (0/3 to 3/3). Clue hand chips. Face-up clue row with Take buttons. Turn number, round, and match timer. Scrollable log fed by engine events. Card modal panel. Generic choice panel that renders title, body, and option buttons from pending choice data.

Validation: manual playtest, one full round with the human acting and bots driven by the Phase 3 stub replaced with simple auto-end. Also an EditMode test that illegal actions return false in wrong phases.

### Phase 3 — AI opponent

Goal: bots play complete, web-faithful turns with no human help.

1. **Modal branch.** Wait a short read delay (configurable; web uses about 4.2s for clues and 6s for events and dangers, scaled by speed). Roll danger and event dice when the bot is the roller. Never roll for a human in a group hazard. Dismiss after the delay.
2. **Choice branch.** Port `handleAiChoice` in full: artifact stop only for phase 2 retrieval or phase 3 restoration conditions; gate travel target by mission phase and triangulation flags; Historian decipher first-pick rule; hand-limit discard rule; event choice picks.
3. **Rolling branch.** Skip turn if flagged. Rest if energy is 0 or stranded. Explorer Momentum pre-roll at web probability. Then roll.
4. **Moving branch.** Chronomancer Foresight: choose +1 or −1 only when the adjusted landing tile is clue or artifact. Explorer mid-tile interact on valuable tiles. Step until moves run out.
5. **Action branch.** Return the carried artifact first when standing on its origin era artifact tile. Then per-role ability heuristics from the web bot. Then rest if stranded. Then end turn.
6. **Completed branch.** Coop stabilize when timeline meter is at least 3 and energy at least 2. Coop transfer 2 energy to a teammate under 3 energy. Rest under 3 energy. Otherwise end turn.
7. **Watchdog.** Any unknown phase resolves to a safe action: answer choice, dismiss modal, or end turn. Log the recovery. A bot turn must never stall.
8. **Warp fix verification.** Confirm bots warp on gate tiles toward the mission target era. Add a regression test with a bot placed on a Time Gate tile.
9. **Difficulty.** Read the web `aiDifficulty` branches during implementation. Map Easy to skip optional decisions (no foresight, no abilities, random choices). Keep Standard at web parity. Hard only if the web game defines it; otherwise leave the field unused.

Validation: the critical test of the whole plan. A 4-bot spectator soak with fast-forward stepping runs to victory or collapse within a step cap. Assert progress markers: clues drawn, triangulation steps advance, phases cycle, no pending state older than a fixed step budget. Then a 1-human + 3-bot soak where headless human turns use scripted legal actions.

### Phase 4 — Minimal playable UI and win/loss loop

Goal: finish real matches in the editor from Boot to summary.

1. Verify all three endings: all-complete victory with FIFO ranks 1–4, collapse above timeline 5, timer expiry. Each ending stops the driver and disables buttons.
2. Verify MatchSummary shows rankings, scores, and completion state. Rematch returns to Lobby. Menu returns to MainMenu.
3. Rebind test: force a scene reload while a modal or choice is pending (warp during PostMoveAction). Confirm the panel rebuilds from snapshot state.
4. Full manual playthrough: Boot to summary, Solo preset, at accelerated AI pacing. Fix blockers only. Note polish items without fixing them.

Exit criteria: one tester can finish a full Solo match with no console errors and no stuck turn. This completes the migration priority.

## Validation Plan

| Phase | Check | Expected evidence |
|---|---|---|
| 0 | Compile in editor. Run all EditMode tests | Zero C# errors. Test counts recorded |
| 0 | Manual Boot-to-era playtest | Bug list confirmed: warp, deck reset, bot behavior |
| 1 | New EditMode tests: persistence, initiative, timer, pending pause, warp gate, setup parity | All green in Test Runner |
| 1 | Headless scripted match by direct engine calls | Turns cycle. Pending states resolve only via actions |
| 2 | Manual human round in one era scene | All human actions respond. Wrong-phase actions stay disabled |
| 3 | 4-bot soak test with step cap | Match reaches victory or collapse. No stalled pending state |
| 3 | 1-human + 3-bot soak with scripted human | Rounds advance. Bots complete missions over time or collapse occurs |
| 4 | Full Boot-to-summary playtest at fast pacing | Clean finish. No errors. Summary ranks correct |

For the test runner command (when run from outside the editor):

```text
Unity.exe -batchmode -projectPath <project> -runTests -testPlatform EditMode -testResults <results.xml> -logFile <log>
```

**Highest-risk step:** Phase 3 soak test. It proves every pending state resolves for every role and every tile. A single dead-end choice event hangs real matches while unit tests still pass. Run it early in Phase 3, before difficulty work.

## Risks and Open Questions

- **Scene reload mid-choice.** Warp loads a new scene. The driver must rebuild panels from snapshot pending state. Phase 1 keeps pending data on the snapshot for this reason.
- **Data parity drift.** Era connections and junction behavior must match the web graph. Movement bugs hide in data, not code. Phase 1 audit compares node counts and outgoing connections per era.
- **Legacy code interference.** Two systems compile together. The plan adds nothing to legacy code and routes play through Boot. If a legacy bootstrap hijacks a V2 scene during Phase 0, that becomes a Phase 1 blocker to isolate.
- **Pacing feel.** Web delays (about 0.75s per AI step, several seconds per modal) make full matches slow. Unity keeps delays configurable with a speed multiplier. Default to web-like pacing. Tests use fast-forward.
- **Group hazard scope.** The web danger modal supports group rolls for hazards like the volcano card. Logic parity belongs in Phase 1. Special modal art stays deferred.
- **Open question: difficulty behavior.** The web bot code I read branches mainly on mission state, not on difficulty labels. Phase 3 step 9 verifies whether Easy and Hard change decisions. If they do not, Unity keeps web parity and ignores the label.
- **Open question: two-human support.** Solo is the target. The engine already supports any mix. HUD prompts assume one human. Multi-human prompts wait until after Phase 4.

## Non-Goals (Deferred Until VS AI Is Playable)

- Online multiplayer, Photon, relay servers, room codes, chat, and reconnect flows.
- Legacy system deletion or cleanup under [Assets/PANAHON/Scripts](/C:/Users/Lenovo/Downloads/PANAHON/Assets/PANAHON/Scripts).
- 2.5D camera rotation polish, era props, lighting, and tile art upgrades.
- Movement animation, card flip animation, and warp effects beyond the existing transition.
- Sound parity with the web `sound.js` cue set. Clicks and basic cues only.
- Map editor, custom maps, spectator hub, quests, profile, and collection screens.
- Android input, safe-area, and performance passes. Desktop editor playability comes first.
