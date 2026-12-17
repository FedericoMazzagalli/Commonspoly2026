# Persistence parity audit

Audit date: 2026-12-17  
Target branch: `unity-port-foundation`  
Reference implementation: `src/utils/gameStorage.ts` and `src/store/gameEngine.ts`

## Executive finding

The TypeScript game has a local, versioned save/load implementation. The Unity port now has an initial local persistence implementation in `CommonspolyLocalSaveStore.cs`. The versioned DTO codec stores the full `GameState` with explicit presence flags for nullable fields; the session resumes matching non-online modes and checkpoints after state refreshes, application pause, and application quit. The network snapshot remains separate and is not used as a substitute for a complete local save.

This document records the parity contract, the currently published implementation, and the remaining validation work.

## Original implementation contract

The original client stores one save under `commonspoly_saved_game_v1` with schema version 2 (and accepts version 1). Its payload includes:

- save timestamp, auto-resume flag, pending-round-advance flag, autosave reason/count and last player who ended a turn;
- phase, round, active player, players, speculators, tiles, setup configuration and dice;
- active modal and pending neighborhood decision / speculator attack payload;
- current global and situation card IDs, rehydrated from the official card catalogs on load;
- logs, speculator action logs, cooperative chat, result, player statistics, performance history, turn history and bounded replay frames;
- visual/audio preferences and weather/crisis state.

It also creates player and tile-ownership summary snapshots for save metadata. Supported autosave reasons are `TURN_END`, `ROUND_END`, `GAME_OVER`, `MANUAL`, and `CHECKPOINT`. Lifecycle saves increment the autosave counter. If storage quota is exceeded, it retries with shorter logs and fewer replay frames.

Load validation rejects unsupported versions, empty player lists, and undersized/missing boards. Transient animation phases (`DICE_ROLLING`, `MOVE_ANIMATING`) are normalized to a safe player-ready phase. Card behavior is not serialized as executable functions: card IDs are restored against the official catalogs. A missing active global card clears the modal and safely returns from the global-card phase.

## Unity domain coverage

`GameState` already contains important deterministic and resumable data:

- phase, mode, round, active player, dice, difficulty, ruleset and setup rolls;
- players, speculators and all board tiles;
- result and result details;
- random seed and current random state;
- global/situation deck ID lists, cursors and currently presented card IDs;
- pending detention rescue and Agora vote;
- crisis, weather, advanced weather configuration and neighborhood decision;
- speculator action records.

The domain objects are marked serializable and `GameState.DeepClone()` copies these fields. This is useful groundwork, but cloning is not serialization and does not provide durable storage or schema migration.

## Gaps and implementation constraints

1. **Local save/load is implemented as a first slice, but still needs runtime validation.** `CommonspolyGameSession.Start()` attempts to restore a saved Solo or LocalMultiplayer session when the saved mode matches the configured mode. Online sessions bypass local persistence.
2. **Do not use the multiplayer snapshot as a save file.** `CommonspolySnapshotMapper` intentionally emits a compact room document and clamps/omits local state. It does not carry the deterministic RNG state, full deck contents/cursors, setup rolls, complete player identity/history, all tile metadata, or every pending decision payload.
3. **Pending UI choices need an explicit contract.** `CommonspolyGameSession` has a private `PendingChoice` and a temporary tragedy-selection set. Some decisions are represented in `GameState`, but presentation-only pending choice/selection is not automatically part of the domain snapshot. Persist only choices that are required to resume a rules decision; reconstruct purely visual state.
4. **Card IDs must be rehydrated.** Persist stable IDs, then resolve against the installed official catalogs. Never serialize delegates or trust arbitrary executable content from a save.
5. **Preserve deterministic continuation.** A Unity save must retain `RandomSeed`, `RandomState`, both deck ID arrays, and both cursors. A round-trip must produce the same next random values and card draws as the uninterrupted state.
6. **Version and validate the format.** Add a schema version, reject malformed/incompatible payloads without partially mutating the active game, and define explicit migration behavior. Do not silently clamp corrupted game state into a different valid-looking match.
7. **Choose the serializer deliberately.** Unity's built-in `JsonUtility` does not faithfully represent nullable value types and dictionaries used by the domain. The current codec uses explicit DTO fields and presence flags for nullable values; any future domain fields must be added to the DTO and round-trip tests.
8. **Keep local and online recovery distinct.** Online rooms must resume from the authoritative server snapshot/transaction flow. A local save must not override a newer authoritative multiplayer state.

## Required round-trip coverage before calling persistence complete

- initial setup and mid-turn state;
- global card awaiting acknowledgement;
- situation card awaiting resolution;
- pending Agora vote and detention rescue;
- neighborhood decision with its vote list and trust totals;
- active crisis and weather event;
- round transition and game-over terminal state;
- all player/speculator/tile fields;
- non-default ruleset, mode and difficulty;
- deterministic RNG and both deck cursors;
- unsupported schema, truncated JSON, missing catalogs/IDs and invalid indices;
- save/load must not mutate the source state, and failed loads must leave the current session untouched.

## Implementation update — 2026-12-17

The first persistence slice is now published:

- `CommonspolyGameSaveCodec` uses schema version 1 and Unity `JsonUtility` over dedicated DTOs. Nullable value types are encoded as a presence flag plus a primitive value rather than relying on unsupported nullable serialization. On load, deck and active-card IDs are checked against the official catalogs.
- Persisted fields cover every field in the current `GameState`: player and speculator state, all board-tile metadata, setup rolls, results, RNG seed/state, full deck ID arrays and cursors, pending card IDs, pending Agora/rescue flags, crisis/weather state, reputation history, speculator action history, and neighborhood decisions.
- `CommonspolyLocalSaveStore` now writes a versioned JSON file under `Application.persistentDataPath`, using a temporary file, verification, and a `.bak` recovery copy. Invalid new checkpoints cannot replace the previous primary save. The previous `PlayerPrefs`-stored Unity save is migrated on first successful restore. The session stages local checkpoints from `RefreshView` and flushes on initial startup, focus loss, application pause, and quit.
- The session restores local games only when the saved mode matches the configured mode. A corrupt, auto-resume-disabled, or mode-mismatched prior save is preserved rather than silently overwritten; the pause menu exposes an explicit discard-and-continue action. Online multiplayer remains server-authoritative and is deliberately excluded from local autosave.
- Transient `DiceRolling` and `MoveAnimating` phases are normalized to `PlayerTurnReady` on load. Pending choices are reconstructed from the restored domain state; transient tragedy selection is cleared. A saved `RoundTransition` is completed by the session loop after resume, and inconsistent round boundaries with unresolved decisions are rejected.

Editor tests were added in `CommonspolyLocalSaveStoreTests.cs` for full-state round-trip, nullable fields, RNG continuation, deck cursor continuity, active-card catalog references, exact deck integrity, pending rescue and round-transition phases, unsupported schema rejection, invalid positions, auto-resume policy, transient-phase normalization, online-save rejection, pending neighborhood-vote reconstruction, invalid situation-card state, inconsistent round boundaries, file backup recovery, invalid-checkpoint preservation, legacy PlayerPrefs migration, large-file writes, and file save/load/clear.

## Manual resume menu — 2026-12-17

The main menu's saved-match panel reads the file through the same validated codec as gameplay and displays a local Solo or Local Multiplayer save only when its phase and roster are resumable. The **Continue Match** action re-reads the save immediately before scene loading, queues the saved mode/player roster/difficulty as a one-shot launch request, and sets an explicit manual-resume flag. The gameplay session consumes that flag and passes it to TryLoad, so an intentional manual resume can proceed even when the stored automatic-resume policy is disabled. Online saves, unsupported phases, invalid rosters, and completed matches are rejected. New launch-configuration tests cover accepted Solo/local rosters, explicit force-resume propagation, and rejected phases/online mode.

## Platform storage references

- Unity 6.3 `Application.persistentDataPath`: https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/application/persistentdatapath
- Unity 6.3 `PlayerPrefs` platform storage and Web limit: https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/playerprefs
- Unity 6.3 Web template `autoSyncPersistentDataPath` behavior: https://docs.unity.com/en-us/engine/6000.3/manual/platform-specific/webgl/building-distribution/templates/web-templates-build-configuration
- Unity 6.3 Web .NET file I/O restrictions: https://docs.unity.com/en-us/engine/6000.3/manual/platform-specific/webgl/develop/web-dotnet-api-support
- Unity WebGL JavaScript plug-ins and `.jslib` functions: https://docs.unity.com/en-us/engine/6000.3/manual/platform-specific/webgl/develop

## Remaining limitations

- Schema version 1 is a new Unity format. There is no migration from the browser game's TypeScript LocalStorage payload; those schemas are not binary- or field-compatible.
- The main menu now exposes a validated **Continue Match** entry for one local save. It shows the saved mode, round, and participant count; disables the action for missing/corrupt/incompatible saves; and excludes online and completed matches. Selecting it requests an explicit manual restore, even if automatic resume is disabled. Save-slot selection, deletion controls, and a richer autosave history panel are still not implemented.
- The file backend avoids the 1 MB PlayerPrefs value limit on WebGL. WebGL still depends on browser IndexedDB quotas and user storage settings, so real browser quota tests remain necessary. Unity's WebGL filesystem writes need persistence synchronization; a `.jslib` bridge calls `FS.syncfs(false, ...)`, serializes overlapping requests, and reports completion/errors to the session. The Web build template should leave `autoSyncPersistentDataPath` unset/false while this explicit bridge is used. `Application.persistentDataPath` maps to IndexedDB-backed storage on Web and to the app's persistent files directory on Android/desktop. Console platform path and certification checks remain pending.
- The Web platform does not support `OnApplicationQuit`. The session also requests IDBFS synchronization at startup, on focus loss, and on pause; browser-close recovery still needs hands-on WebGL validation.
- Local file saves are not cloud backups. Online matches must recover from their authoritative room service.
- The codec and Editor tests have not yet been executed by Unity in this environment. No Unity compilation or test pass is claimed. The current GitHub repository has no Unity-specific Actions workflow that can validate this assembly.
## Follow-up parity review — 2026-12-17

A direct review of the TypeScript save implementation (src/utils/gameStorage.ts) against the Unity envelope and domain model confirms that the remaining metadata must not be fabricated from unrelated Unity fields.

| Original payload field | Unity status after this review |
|---|---|
| savedAt | Present as envelope savedAtUtc. |
| autoResumeOnReload | Present and enforced by the codec. |
| pendingRoundAdvance | Not a separate envelope field. Unity represents the resumable boundary with GamePhase.RoundTransition; the session resolves that phase after restore. |
| autosaveReason | Not stored. Unity currently checkpoints from session lifecycle callbacks, without a reason contract. |
| autosaveCount | Not stored. A count cannot be reconstructed reliably from the current primary/backup rotation. |
| lastEndedTurnBy | Not stored. The active player at checkpoint time is not necessarily the player who ended the previous turn. |
| player autosave summary | Not stored as a separate denormalized snapshot; the full player domain state is stored. |
| tile ownership summary | Not stored separately; ownership/state is represented by the complete tile records. |
| storage-quota retry with reduced logs/replay | Not implemented as a compact retry policy. The file backend removes the browser LocalStorage 1 MB value ceiling, but device/browser quotas still apply. |

### Safe implementation decision

Do not add guessed values for the missing fields. In particular, do not label every lifecycle checkpoint as TURN_END, increment an autosave counter on every file write, or infer lastEndedTurnBy from the active player. Those would produce plausible-looking but semantically incorrect metadata.

The Unity port also cannot directly consume the original browser payload: its schema, object model, card references, and state fields differ. A future cross-port importer needs an explicit versioned mapping and validation layer; it must reject unsupported or lossy conversions rather than silently starting a partially reconstructed match.

### Next implementation slice

Introduce an explicit save context at the session boundary with a closed reason enum (CHECKPOINT, TURN_END, ROUND_END, GAME_OVER, MANUAL). Increment the lifecycle counter only for the three lifecycle reasons, preserve it across primary/backup recovery, and capture the ended-turn player ID at the actual turn transition. Derive pendingRoundAdvance from the domain phase rather than storing a second potentially contradictory flag. Add round-trip, migration-default, backup-recovery, and reason-transition tests before exposing these values in the main-menu metadata panel.

This review is a source-level parity audit only. It does not claim that Unity compilation, Editor tests, or target-platform builds were executed.
## Source-level metadata contract — verified against the original implementation

The original implementation has now been inspected at the exact write boundary in src/utils/gameStorage.ts and at the autosave scheduling points in src/store/gameEngine.ts. This supersedes the earlier shorthand that described lastEndedTurnBy as a player ID: it is a display label/name in the source implementation, not a stable player identifier.

| Field / behavior | Exact source contract | Unity port gap / constraint |
|---|---|---|
| autosaveReason | TURN_END, ROUND_END, GAME_OVER, MANUAL, CHECKPOINT. | Unity currently writes only implicit lifecycle checkpoints; explicit reason propagation is not implemented. |
| autosaveCount | Increments only for TURN_END, ROUND_END, GAME_OVER; CHECKPOINT and MANUAL preserve the prior count. | Must be read from the prior valid envelope and carried forward across primary/backup recovery. |
| lastEndedTurnBy | Set from endedTurnBy at the turn/ronda/game-over scheduling site; otherwise preserve the previous label. Source values include player display names and system labels such as Especuladores and Victoria Comunitaria. | Do not model this as a PlayerState ID. Use an opaque display label unless a separate stable ID is explicitly added. |
| pendingRoundAdvance | Separate boolean from the engine ref; it is passed into storage independently of the visible phase. | It cannot safely be inferred solely from GamePhase.RoundTransition. The Unity rules/session need an explicit equivalent of the pending-advance latch or a proven one-to-one state mapping. |
| compact snapshots | Source writes playerStats and tileOwnership snapshots in addition to the full state. | Unity has full player/tile records but no matching summary DTO; summaries should be derived from the authoritative state when needed, not treated as a second source of truth. |
| size limits | Source bounds logs (600), speculator action logs (120), chat (40), and replay frames (MAX_REPLAY_FRAMES). | Unity currently persists speculator action logs but does not carry equivalent chat/replay payloads in GameState. A reduced-size retry requires explicit optional-data priorities and must not drop authoritative state. |

### Verified autosave scheduling points

Source scheduling sites in gameEngine.ts are: game-start CHECKPOINT (line 687), GAME_OVER at victory/round-20 closure (lines 822 and 869), TURN_END for speculators (line 2727), ROUND_END (line 2802), and TURN_END for a player turn (line 2986). A beforeunload safety write uses CHECKPOINT (gameStorage scheduling effect). These are semantic reasons, not synonyms for every file write.

### Implementation guardrails

1. Preserve the source reason enum and count semantics exactly; do not increment for pause, focus loss, quit, initial startup, or manual save.
2. Preserve lastEndedTurnBy as a label for parity, and only set it at the same semantic transition as the source.
3. Model pending round advance as an explicit latch if Unity requires it; do not conflate it with RoundTransition without proving equivalence in rules tests.
4. Treat player/tile summaries as derived display metadata. The serialized GameState remains authoritative.
5. If storage is full, never discard core GameState, deck/RNG state, unresolved choices, or the current authoritative card reference. Any compact retry may remove only optional presentation/history data that Unity actually owns.

This is a source inspection and parity specification update, not an implementation claim. Unity compilation, NUnit execution, browser storage tests, and platform builds remain unrun.

## Implementation update — 2026-12-17

The first metadata integration slice is now present on `unity-port-foundation` (source-level review only; Unity/NUnit remain unexecuted):

- The version-1 save envelope now has additive fields `autosaveReason`, `lastEndedTurnBy`, `autosaveCount`, and `pendingRoundAdvance`. Older version-1 saves remain readable because absent fields default to CHECKPOINT / null / zero / false.
- The session supplies CHECKPOINT for lifecycle writes and explicit TURN_END, ROUND_END, and GAME_OVER at the corresponding transition boundaries. The counter increments only for the three lifecycle reasons.
- A checkpoint with no new ended-turn label preserves the prior label. The label remains display text, not a player ID.
- `TryLoad` now has a metadata-returning overload. Metadata is parsed only after full state validation and follows whichever slot (primary or backup) actually restored. Legacy PlayerPrefs migration also returns the envelope metadata.
- The session persists the separate pending-round latch. Its verified Unity equivalent is the speculator detention-rescue interruption: it is true while `Phase == SpeculatorTurn` and `PendingDetentionRescue` are both true, then cleared when rescue/skip resolves. It is not inferred from `RoundTransition`; that phase independently drives the Unity round-completion recovery path.
- Editor tests were added for metadata defaults/round-trip, reason-specific count semantics, checkpoint label preservation, pending-latch metadata, and backup metadata recovery.

The metadata-returning load path validates the complete serialized GameState before trusting metadata. If primary is corrupt, the restored metadata comes from the valid backup; a checkpoint cannot inherit metadata from a corrupt slot.

Remaining work: verify all source scheduling sites and labels (including distinct victory/system labels), inspect duplicate transition writes, add failure-path tests for invalid primary plus valid backup and legacy metadata migration, and run the Unity Editor/NUnit suite plus platform runtime checks. No compile, NUnit, WebGL browser, or platform build result is claimed.

### Label and latch refinement — 2026-12-17

A final comparison against the original scheduling sites corrected the display labels to match source semantics:

- Player turn: the active player's display name.
- Speculator turn: `Especuladores`.
- Round boundary: `Fin Ronda N`.
- Game over: `Victoria Comunitaria` for victory; `Cierre de Ronda 20` for the round-limit result.

A checkpoint with no new label preserves the last label, matching the source storage helper. The separate `pendingRoundAdvance` latch is true only while a speculator detention rescue is pending (`SpeculatorTurn && PendingDetentionRescue`) and is cleared as soon as rescue/skip resolves. Unity's subsequent `RoundTransition` is a separate state-machine step and is never used to fabricate the latch.

### Recovery and transition verification — 2026-12-17

A further source-level review of the Unity session confirms that `AdvanceTurn` records `TURN_END`, and when that transition reaches `RoundTransition`, `FinishRound` separately records `ROUND_END` after applying the round boundary. These are two distinct source-defined lifecycle events, not duplicate writes of the same event. `FinishRound` suppresses its `ROUND_END` write if the resulting state is `GameOver`; the terminal transition is instead recorded as `GAME_OVER` by the turn-flow handler. Rescue resolution and skip write ordinary `CHECKPOINT` saves and therefore do not increment the lifecycle counter.

A regression test now covers migration of a legacy PlayerPrefs envelope containing non-default metadata (`ROUND_END`, label, count, and pending-round latch). It verifies that the metadata is returned from `TryLoad`, the persistent file is created, and the legacy key is removed after successful migration.

Current validation remains source-level only. The new NUnit test has been added but has not been executed in Unity; compilation, Editor/NUnit execution, browser IndexedDB tests, and target-platform builds are still pending.

### Crash-safe backup rotation and pending-round coherence — 2026-12-17

A failure-path review found that the previous writer rotated any existing primary file into `.bak`, even when that primary was corrupt. In the specific case where `.bak` was the only valid checkpoint, the next save could therefore overwrite the recoverable backup with the corrupt primary. The writer now validates the current primary envelope before rotation. A valid primary may replace the older backup; an invalid primary is removed only after the replacement temp file has been fully written and validated, while the existing backup is kept intact. If the final temp-to-primary move fails, that backup remains available for recovery.

The same review tightened `pendingRoundAdvance` semantics. In Unity it represents the speculator detention-rescue interruption and must be consistent with `Phase == SpeculatorTurn && PendingDetentionRescue`. New writes reject a mismatched explicit latch, metadata reads reject a stored `true` latch without the corresponding domain state, and temporary-file verification plus legacy migration use the same metadata validation. A legacy envelope with the field absent/default-false remains readable; when its domain state itself records the pending rescue, the session can still reconstruct the latch from that state.

New Editor tests cover: preserving a valid `.bak` while replacing a corrupt primary, proving the old backup can still restore after a second primary corruption, rejecting an inconsistent pending-round save, rejecting inconsistent latch metadata, and keeping the valid rescue-state metadata round-trip and legacy migration paths. The test source now has 26 `[Test]` cases in `CommonspolyLocalSaveStoreTests.cs`. These have not been executed in Unity; static source checks only confirm balanced C# braces and presence of the new cases. Compilation, NUnit, browser storage, and platform builds remain pending.

### Interrupted temporary-file recovery and WebGL startup hydration — 2026-12-17

The local file loader now checks a complete `.tmp` candidate after the primary slot fails validation and before falling back to `.bak`. This covers a process interruption after the writer flushed and verified the temporary JSON but before the final rename completed. A valid temporary candidate is promoted through the same verified writer, while the prior valid backup is retained when the primary slot is corrupt. An invalid/incomplete `.tmp` is ignored so ordinary backup recovery can proceed. New Editor coverage checks both a complete temporary candidate taking precedence over an older backup and an incomplete candidate being ignored.

The WebGL entry points now wait for IDBFS population before reading `Application.persistentDataPath`. `CommonspolyPersistentStorageBootstrap` gates the main-menu saved-game panel and local launch controls, and the gameplay session also gates its own startup for direct scene launches. The `.jslib` bridge serializes populate and flush operations: startup uses `FS.syncfs(true)` to load the IndexedDB contents into the in-memory filesystem, while post-save persistence continues to use `FS.syncfs(false)`. A failed startup hydration is surfaced to the player and blocks local writes in that session, avoiding accidental overwrite of an IndexedDB save that could not be read. The queue handles unavailable FS, asynchronous errors, and synchronous exceptions without leaving later requests permanently queued.

A standalone Node.js contract harness is included at `UnityPort/Tests/WebGLPersistentStorageHarness.js`. Four checks passed locally: populate-before-flush ordering, asynchronous error propagation with queue continuation, missing filesystem reporting, and synchronous startup failure without stranding the subsequent flush. This is a mocked bridge test, not a real browser/IndexedDB run.

References: Unity 6.0 Web template configuration documents that `autoSyncPersistentDataPath` must be enabled for automatic persistence, and that manual sync is required when it is disabled: https://docs.unity.com/en-us/engine/6000.0/manual/platform-specific/webgl/building-distribution/templates/web-templates-build-configuration. Emscripten documents `FS.syncfs(true)` as populating the in-memory filesystem from persistent storage and `FS.syncfs(false)` as persisting in-memory changes: https://emscripten.org/docs/api_reference/Filesystem-API.html#idbfs.

The C# code has received source-level inspection only. Unity compilation and Editor/NUnit tests remain unexecuted. Browser integration with an actual IndexedDB store, reload, quota failure, and tab-close timing remains required before marking WebGL persistence complete.

The Node.js harness is wired into `.github/workflows/commonspoly-webgl-storage.yml` for pushes and pull requests targeting `unity-port-foundation`. This CI job verifies only the mocked JavaScript IDBFS bridge contract; it does not compile Unity assemblies or replace browser-level storage validation.

### WebGL callback retention and CI result — 2026-12-17

The two methods called by JavaScript `SendMessage` (`OnWebGlStorageInitComplete` on the bootstrap component and `OnWebGlStorageSyncComplete` on the session) are now decorated with Unity's `Preserve` attribute so IL2CPP managed-code stripping does not remove their string-dispatched callbacks.

The first GitHub Actions attempt exposed a harness-format issue: the root package declares ES modules, while the harness initially used CommonJS `require`. The harness was converted to native Node ES module imports. The corrected workflow run `50112640167` on commit `57970fbc80b91a9cfa57bfef5d5479607bb708ea` completed successfully, and its log reports all four bridge checks passing. Later changes in this slice affect only the C# callback retention and documentation; the JavaScript bridge/harness pair is unchanged. This green job validates the mocked IDBFS bridge queue only, not C# compilation or a browser runtime.
