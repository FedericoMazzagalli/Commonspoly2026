# Security Specification — Commonspoly Online Services

## 1. Data Invariants
1. **Default-Deny Safety Net**: Every path not explicitly matched under `/databases/{database}/documents` is denied for all reads and writes.
2. **Ownership & Verified Identity**: Writes to `/leaderboard/{userId}`, `/dailyChallenges/{challengeDate}/entries/{userId}`, `/rooms/{roomId}`, and `/rooms/{roomId}/actions/{actionId}` require `request.auth != null && request.auth.token.email_verified == true`.
3. **Zero PII Exposure**: Public leaderboard and multiplayer collections contain strictly allowlisted non-PII gameplay keys (`keys().hasAll(...)` + `keys().hasOnly(...)`).
4. **Monotonic Personal Best (Global & Daily)**: Updates to `/leaderboard/{userId}` and `/dailyChallenges/{challengeDate}/entries/{userId}` are permitted only when strictly improving `efficiencyPct`, or faster `round`, or higher `totalCooperativeActions`, keeping `uid`, `challengeDate` (for daily), and `createdAt` immutable.
5. **Multiplayer Room Host Authority, Migration & Terminal State Locking**:
   - Room IDs must match `^room_[A-Z0-9]{4,8}$`.
   - Once a room reaches `status == 'FINISHED'`, all subsequent updates are rejected (`existing().status != 'FINISHED'`).
   - `roomCode`, `difficulty`, `rulesetMode`, `maxPlayers`, `isPublic`, and `createdAt` are immutable after room creation.
   - Only `hostUid` may advance `stateVersion`, `hostHeartbeatAt`, `phase`, `round`, `activePlayerIndex`, `activeModal`, `currentGlobalCardId`, `currentSituationCardId`, `weatherMode`, `weatherIntensityPct`, `activeCrisisId`, `activeCrisisTurns`, `activeDecisionId`, `activeDecisionVotesCount`, `disconnectedUids`, `recentChats` (max 12 timestamped entries), `tileStates`, `playersSummary`, `speculatorsSummary`, or `gameResult`.
   - The host may also synchronize the optional extended referendum/weather fields: `hasActiveDecisionVoteDetails`, `activeDecisionVoterIds` (max 8 unique member character IDs), `activeDecisionTrustAccumulated`, `activeDecisionRequiredTrust`, `hasActiveWeatherEventDetails`, `activeWeatherEvent` (bounded nested event payload), `turnsSinceLastWeatherEvent`, `lastWeatherKind`, `turnsSinceLastCrisis`, `lastCrisisId`, `weatherEventFrequencyMultiplier`, and `weatherMinCooldownTurns`.
   - Extended fields are optional for backward compatibility with already-created rooms. When a details flag is true, its associated fields must be present and internally consistent. A declared referendum voter must correspond to one of the room's player character IDs; the vote count must equal the voter list length. Weather events are limited to five unique tile IDs, four good types, known weather kinds/types/severities, and bounded text, modifier, and turn values.
   - Controlled Host Migration: An existing `memberUids` participant may claim `hostUid` only when the previous host has left `memberUids` or `request.time > existing().hostHeartbeatAt + duration.value(25, 's')`, setting `hostHeartbeatAt == request.time`. When the host leaves cleanly while members remain, `leaveMultiplayerRoom` transfers `hostUid` atomically to the next member.
   - **Presence lease per participant**: `rooms/{roomId}/presence/{uid}` stores exactly `uid`, `connected`, and `lastSeenAt`. A verified member may create/update only the document whose ID equals their own Auth UID; `lastSeenAt` must equal `request.time`. Only the current `hostUid` may list the collection, with a query limit of four. Clients refresh leases every 10 seconds; the host treats an explicit offline state or a lease older than 25 seconds as disconnected. No client may delete a presence record.
   - **Atomic seat handoff on simultaneous disconnects**: The host reconciles all expired leases in one room transaction, updates every affected `playersSummary.controller` to `BOT`, and writes the full `disconnectedUids` list with the same incremented `stateVersion`. A fresh lease removes the UID from `disconnectedUids`, but only the authenticated `ReclaimSeat` action may return the corresponding character to `HUMAN`.
   - Non-host guests may only join a `WAITING` room with capacity (`memberUids.size() < maxPlayers`), update their own `members` ready/character selection while `WAITING`, leave a non-finished room, or trigger a legitimate timed-out host migration.
6. **Master Gate & Zero-Get List Queries on Room Actions**:
   - New Unity clients write ten fields (the original eight action fields plus `resultStatus` and `resultCode`); the existing web client may continue writing the legacy eight-field document. Both formats validate authenticated membership, UID ownership, current host epoch and the bounded action payload.
   - A room member may check a not-yet-created action ID during the duplicate-safe create transaction. Once an action exists, document reads are limited to its owner and the current room host; a member cannot inspect another guest's action receipt.
   - Only the current `hostUid` may complete an action. The legacy web host may flip only `processed`; receipt-aware Unity hosts may additionally set `resultStatus` to `ACCEPTED` or `REJECTED` and a bounded `resultCode`. No client may alter the original action identity or payload.
   - `list` queries on `/rooms/{roomId}/actions` are restricted to the current room `hostUid`, require `processed == false`, and cap results at 25. The query intentionally omits the action's original `hostUid` filter so a successor can drain pending actions from a previous host epoch; rules perform one fixed parent-room lookup to verify current authority.
7. **Server Timestamp Integrity & Non-Deletable Logs**: All `createdAt`/`updatedAt`/`hostHeartbeatAt` timestamps must match `request.time` on mutation. Client deletes are denied across all collections.

## 2. Adversarial "Dirty Dozen" Payloads (Expected: PERMISSION_DENIED)
1. **Unauthenticated Create**: Writing `/leaderboard/user_1`, `/dailyChallenges/2026-11-22/entries/user_1`, or `/rooms/room_ABC123` with `request.auth == null`.
2. **Unverified Email Create**: Creating any record with `request.auth.token.email_verified == false`.
3. **UID Spoofing (Daily/Global Path Mismatch)**: User `uid_A` writing `/dailyChallenges/2026-11-22/entries/uid_B`.
4. **Shadow / Ghost Field Injection**: Adding `{ email: "leak@example.com" }` or `{ isAdmin: true }` to leaderboard or room documents.
5. **Daily Challenge Date Poisoning**: Writing `/dailyChallenges/not-a-date/entries/uid_A` or mismatching `incoming().challengeDate`.
6. **Daily Score Downgrade Attack**: Updating `/dailyChallenges/2026-11-22/entries/uid_A` with lower `efficiencyPct`.
7. **Multiplayer Room Premature Host Hijack**: Guest member attempting to take over `hostUid` while the host is still in `memberUids` and `hostHeartbeatAt` is fresh (`<= 25s`), or mutating `tileStates` during `PLAYING`.
8. **Terminal State Mutation**: Attempting to update `/rooms/room_ABC123` after `status == 'FINISHED'`.
9. **Capacity Overflow Join**: A 5th player attempting to join a `maxPlayers == 4` room.
10. **Non-Member Action Injection**: A user not in `room.memberUids` attempting to create `/rooms/room_ABC123/actions/act_1`.
11. **Guest Marking Action Processed**: A non-host room member attempting `updateDoc` `{ processed: true }` on `/rooms/room_ABC123/actions/act_1`.
12. **Client-Spoofed Timestamp & Delete Attack**: Passing `createdAt != request.time` or `hostHeartbeatAt != request.time`, or calling `deleteDoc` on any collection.
