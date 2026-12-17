# Persistence parity audit

Audit date: 2026-12-17  
Target branch: `unity-port-foundation`  
Reference implementation: `src/utils/gameStorage.ts` and `src/store/gameEngine.ts`

## Executive finding

The TypeScript game has a local, versioned save/load implementation. The Unity port currently has **no equivalent disk persistence service**: the inspected Unity tree contains domain state, network snapshot mapping/application, and snapshot tests, but no local save repository, save DTO/codec, or resume flow. The network snapshot is not a substitute for a complete local save.

This document records the parity contract before implementing a codec. It does not claim that local persistence is implemented.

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

1. **No local save/load path exists yet.** The Unity session creates a fresh game in `Start()`; there is no corresponding local resume path in the inspected presentation code.
2. **Do not use the multiplayer snapshot as a save file.** `CommonspolySnapshotMapper` intentionally emits a compact room document and clamps/omits local state. It does not carry the deterministic RNG state, full deck contents/cursors, setup rolls, complete player identity/history, all tile metadata, or every pending decision payload.
3. **Pending UI choices need an explicit contract.** `CommonspolyGameSession` has a private `PendingChoice` and a temporary tragedy-selection set. Some decisions are represented in `GameState`, but presentation-only pending choice/selection is not automatically part of the domain snapshot. Persist only choices that are required to resume a rules decision; reconstruct purely visual state.
4. **Card IDs must be rehydrated.** Persist stable IDs, then resolve against the installed official catalogs. Never serialize delegates or trust arbitrary executable content from a save.
5. **Preserve deterministic continuation.** A Unity save must retain `RandomSeed`, `RandomState`, both deck ID arrays, and both cursors. A round-trip must produce the same next random values and card draws as the uninterrupted state.
6. **Version and validate the format.** Add a schema version, reject malformed/incompatible payloads without partially mutating the active game, and define explicit migration behavior. Do not silently clamp corrupted game state into a different valid-looking match.
7. **Choose the serializer deliberately.** Unity's built-in `JsonUtility` does not faithfully represent nullable value types and dictionaries used by the domain. Do not serialize `GameState` directly with it and claim a lossless round-trip. The implementation must use explicit DTO fields for nullable values and map them back, or adopt a verified serializer available in the project's package manifest.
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

## Verification status

This is a source audit and implementation contract only. No Unity Editor compilation, runtime save/load, or NUnit execution was performed as part of this audit.
