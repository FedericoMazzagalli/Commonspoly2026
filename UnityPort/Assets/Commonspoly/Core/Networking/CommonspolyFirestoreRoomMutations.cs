using System;
using System.Collections.Generic;
using Commonspoly.Core.Data;

namespace Commonspoly.Core.Networking
{
    /// <summary>
    /// Marker for Firestore FieldValue.ServerTimestamp. A concrete Firestore
    /// adapter must translate this exact singleton to the provider SDK's
    /// server-side timestamp transform; it must never serialize it as client time.
    /// </summary>
    public sealed class CommonspolyFirestoreServerTimestamp
    {
        public static readonly CommonspolyFirestoreServerTimestamp Value =
            new CommonspolyFirestoreServerTimestamp();

        private CommonspolyFirestoreServerTimestamp() { }
    }

    /// <summary>
    /// Builds allowlisted Firestore field patches for room operations.
    /// A Firestore adapter must apply each patch inside a transaction and rely
    /// on firestore.rules for final authorization using request.time.
    /// </summary>
    public static class CommonspolyFirestoreRoomMutations
    {
        public static bool TryBuildSnapshotUpdate(
            NetworkRoomDescriptor room,
            NetworkGameSnapshot snapshot,
            string authenticatedUid,
            out Dictionary<string, object> fields,
            out string rejection)
        {
            return TryBuildSnapshotUpdate(
                room, snapshot, authenticatedUid, null, out fields, out rejection);
        }

        public static bool TryBuildSnapshotUpdate(
            NetworkRoomDescriptor room,
            NetworkGameSnapshot snapshot,
            string authenticatedUid,
            IList<string> disconnectedUids,
            out Dictionary<string, object> fields,
            out string rejection)
        {
            fields = null;
            rejection = null;

            if (!ValidateRoomAndHost(room, authenticatedUid, out rejection))
                return false;
            if (room.Status != NetworkRoomStatus.Playing)
                return Reject("ROOM_NOT_PLAYING", out rejection);
            if (snapshot == null)
                return Reject("SNAPSHOT_MISSING", out rejection);
            if (snapshot.RoomId != room.RoomId || snapshot.HostUid != authenticatedUid)
                return Reject("SNAPSHOT_AUTHORITY_MISMATCH", out rejection);
            if (snapshot.StateVersion != room.StateVersion + 1 ||
                snapshot.StateVersion < 1 || snapshot.StateVersion > 999999)
                return Reject("SNAPSHOT_VERSION_NOT_NEXT", out rejection);
            if (snapshot.Status != NetworkRoomStatus.Playing &&
                snapshot.Status != NetworkRoomStatus.Finished)
                return Reject("INVALID_SNAPSHOT_STATUS", out rejection);

            if (disconnectedUids != null)
            {
                if (disconnectedUids.Count > CommonspolyRoomLifecycleRules.MaximumMembers)
                    return Reject("DISCONNECTED_LIST_TOO_LARGE", out rejection);

                var uniqueDisconnected = new HashSet<string>();
                for (int i = 0; i < disconnectedUids.Count; i++)
                {
                    string uid = disconnectedUids[i];
                    if (!IsValidUid(uid) || uid == authenticatedUid ||
                        !room.MemberUids.Contains(uid) || !uniqueDisconnected.Add(uid))
                        return Reject("INVALID_DISCONNECTED_MEMBER", out rejection);
                }
            }

            try
            {
                fields = CommonspolyFirestoreWireMapper.ToRoomSnapshotFields(snapshot);
                if (disconnectedUids != null)
                    fields["disconnectedUids"] = new List<string>(disconnectedUids);
                fields["hostHeartbeatAt"] = CommonspolyFirestoreServerTimestamp.Value;
                fields["updatedAt"] = CommonspolyFirestoreServerTimestamp.Value;
                return true;
            }
            catch (Exception exception)
            {
                fields = null;
                return Reject("SNAPSHOT_MAPPING_FAILED: " + exception.Message, out rejection);
            }
        }

        /// <summary>
        /// Starts a room from WAITING to PLAYING with its complete initial match
        /// snapshot in one allowlisted host mutation. The caller must evaluate this
        /// builder inside a transaction against the current room document.
        /// </summary>
        public static bool TryBuildLaunchRoomUpdate(
            NetworkRoomDescriptor room,
            NetworkGameSnapshot initialSnapshot,
            string authenticatedUid,
            out Dictionary<string, object> fields,
            out string rejection)
        {
            fields = null;
            rejection = null;

            if (!ValidateRoomAndHost(room, authenticatedUid, out rejection))
                return false;
            if (room.Status != NetworkRoomStatus.Waiting)
                return Reject("ROOM_NOT_WAITING", out rejection);
            if (room.StateVersion < 1 || room.StateVersion >= 999999)
                return Reject("ROOM_VERSION_LIMIT_REACHED", out rejection);
            if (initialSnapshot == null)
                return Reject("LAUNCH_SNAPSHOT_MISSING", out rejection);
            if (initialSnapshot.RoomId != room.RoomId ||
                initialSnapshot.HostUid != authenticatedUid)
                return Reject("LAUNCH_SNAPSHOT_AUTHORITY_MISMATCH", out rejection);
            if (initialSnapshot.StateVersion != room.StateVersion + 1 ||
                initialSnapshot.Status != NetworkRoomStatus.Playing ||
                initialSnapshot.Round != 1 ||
                initialSnapshot.ActivePlayerIndex != 0 ||
                initialSnapshot.Phase != "PLAYER_TURN_READY" ||
                initialSnapshot.ActiveModal != "NONE" ||
                initialSnapshot.GameResult != "NONE")
                return Reject("INVALID_INITIAL_LAUNCH_SNAPSHOT", out rejection);
            if (initialSnapshot.Players == null ||
                initialSnapshot.Players.Count != 4 ||
                initialSnapshot.Speculators == null ||
                initialSnapshot.Speculators.Count < 1 ||
                initialSnapshot.Speculators.Count > 3 ||
                initialSnapshot.TileStates == null ||
                initialSnapshot.TileStates.Count != CommonspolySnapshotMapper.TileStateCount)
                return Reject("INCOMPLETE_INITIAL_LAUNCH_SNAPSHOT", out rejection);

            List<Commonspoly.Core.Domain.PlayerState> officialCharacters =
                OfficialCharacterCatalog.CreateCharacters();
            var playersById = new Dictionary<string, NetworkPlayerSummary>();
            int humanCount = 0;
            for (int i = 0; i < initialSnapshot.Players.Count; i++)
            {
                NetworkPlayerSummary player = initialSnapshot.Players[i];
                if (player == null || string.IsNullOrWhiteSpace(player.Id) ||
                    playersById.ContainsKey(player.Id) ||
                    !officialCharacters.Exists(character => character.Id == player.Id))
                    return Reject("INVALID_LAUNCH_PLAYER_ROSTER", out rejection);
                if (player.Controller == "HUMAN")
                    humanCount++;
                else if (player.Controller != "BOT")
                    return Reject("INVALID_LAUNCH_PLAYER_CONTROLLER", out rejection);
                playersById.Add(player.Id, player);
            }

            // Every registered room member must appear as a HUMAN in the same
            // room order; no unregistered human seats may be added.
            if (humanCount != room.Members.Count)
                return Reject("LAUNCH_HUMAN_COUNT_MISMATCH", out rejection);

            for (int i = 0; i < room.Members.Count; i++)
            {
                NetworkMemberInfo member = room.Members[i];
                NetworkPlayerSummary player;
                if (member == null ||
                    !playersById.TryGetValue(member.CharacterId, out player) ||
                    player.Controller != "HUMAN")
                    return Reject("LAUNCH_ROOM_MEMBER_NOT_HUMAN", out rejection);
            }

            for (int i = 0; i < initialSnapshot.TileStates.Count; i++)
            {
                string tileState = initialSnapshot.TileStates[i];
                if (tileState != "PRIVATE" && tileState != "PUBLIC" &&
                    tileState != "COMMON" && tileState != "NONE")
                    return Reject("INVALID_LAUNCH_TILE_STATE", out rejection);
            }

            for (int i = 0; i < initialSnapshot.Speculators.Count; i++)
                if (initialSnapshot.Speculators[i] == null)
                    return Reject("INVALID_LAUNCH_SPECULATOR", out rejection);

            try
            {
                fields = CommonspolyFirestoreWireMapper.ToRoomSnapshotFields(initialSnapshot);
                fields["hostHeartbeatAt"] = CommonspolyFirestoreServerTimestamp.Value;
                fields["updatedAt"] = CommonspolyFirestoreServerTimestamp.Value;
                return true;
            }
            catch (Exception exception)
            {
                fields = null;
                return Reject("LAUNCH_SNAPSHOT_MAPPING_FAILED: " + exception.Message, out rejection);
            }
        }

        public static bool TryBuildHeartbeatUpdate(
            NetworkRoomDescriptor room,
            string authenticatedUid,
            out Dictionary<string, object> fields,
            out string rejection)
        {
            fields = null;
            rejection = null;
            if (!ValidateRoomAndHost(room, authenticatedUid, out rejection))
                return false;
            if (room.Status == NetworkRoomStatus.Finished)
                return Reject("ROOM_FINISHED", out rejection);

            fields = new Dictionary<string, object>
            {
                { "hostHeartbeatAt", CommonspolyFirestoreServerTimestamp.Value },
                { "updatedAt", CommonspolyFirestoreServerTimestamp.Value }
            };
            return true;
        }

        /// <summary>
        /// Prepares the same takeover mutation used by the web game. This method
        /// deliberately does not decide whether 25 seconds have elapsed: only
        /// Firestore security rules can authorize the claim against request.time.
        /// The caller must read the room and apply this patch transactionally.
        /// </summary>
        public static bool TryBuildHostTakeoverUpdate(
            NetworkRoomDescriptor room,
            NetworkGameSnapshot latestSnapshot,
            string authenticatedUid,
            out Dictionary<string, object> fields,
            out string rejection)
        {
            fields = null;
            rejection = null;

            if (room == null)
                return Reject("ROOM_DESCRIPTOR_MISSING", out rejection);
            if (room.Status == NetworkRoomStatus.Finished)
                return Reject("ROOM_FINISHED", out rejection);
            if (!IsValidUid(authenticatedUid) || room.MemberUids == null ||
                !room.MemberUids.Contains(authenticatedUid))
                return Reject("HOST_CLAIM_REQUIRES_ROOM_MEMBER", out rejection);
            if (string.IsNullOrWhiteSpace(room.HostUid) || room.HostUid == authenticatedUid)
                return Reject("HOST_CLAIM_NOT_REQUIRED", out rejection);
            if (room.StateVersion < 1 || room.StateVersion >= 999999)
                return Reject("HOST_CLAIM_VERSION_LIMIT_REACHED", out rejection);
            if (!ValidateMembership(room, out rejection))
                return false;
            if (latestSnapshot == null)
                return Reject("HOST_CLAIM_SNAPSHOT_MISSING", out rejection);
            if (latestSnapshot.RoomId != room.RoomId ||
                latestSnapshot.HostUid != room.HostUid ||
                latestSnapshot.StateVersion != room.StateVersion ||
                latestSnapshot.Status != room.Status ||
                latestSnapshot.Round != room.Round ||
                latestSnapshot.ActivePlayerIndex != room.ActivePlayerIndex)
                return Reject("HOST_CLAIM_SNAPSHOT_NOT_CURRENT", out rejection);
            if (latestSnapshot.Players == null || latestSnapshot.Players.Count < 1 ||
                latestSnapshot.Players.Count > CommonspolySnapshotMapper.MaximumPlayers)
                return Reject("HOST_CLAIM_PLAYER_SNAPSHOT_INVALID", out rejection);

            var snapshotPlayerIds = new HashSet<string>();
            for (int i = 0; i < latestSnapshot.Players.Count; i++)
            {
                var player = latestSnapshot.Players[i];
                if (player == null || string.IsNullOrWhiteSpace(player.Id) ||
                    !snapshotPlayerIds.Add(player.Id))
                    return Reject("HOST_CLAIM_PLAYER_ROSTER_INVALID", out rejection);
            }

            try
            {
                var nextMembers = new List<Dictionary<string, object>>();
                string previousHostCharacterId = null;
                for (int i = 0; i < room.Members.Count; i++)
                {
                    var member = room.Members[i];
                    var updatedMember = CopyMember(member);
                    updatedMember.IsHost = updatedMember.Uid == authenticatedUid;
                    if (updatedMember.Uid == room.HostUid)
                        previousHostCharacterId = updatedMember.CharacterId;
                    nextMembers.Add(CommonspolyFirestoreWireMapper.ToMemberFields(updatedMember));
                }

                var disconnected = new List<string>();
                if (room.DisconnectedUids != null)
                {
                    for (int i = 0; i < room.DisconnectedUids.Count; i++)
                    {
                        var uid = room.DisconnectedUids[i];
                        if (!string.IsNullOrWhiteSpace(uid) &&
                            uid != authenticatedUid && !disconnected.Contains(uid))
                            disconnected.Add(uid);
                    }
                }

                if (!string.IsNullOrWhiteSpace(room.HostUid) &&
                    !disconnected.Contains(room.HostUid))
                {
                    if (disconnected.Count >= CommonspolyRoomLifecycleRules.MaximumMembers)
                        disconnected.RemoveAt(0);
                    disconnected.Add(room.HostUid);
                }

                if (string.IsNullOrWhiteSpace(previousHostCharacterId) ||
                    !snapshotPlayerIds.Contains(previousHostCharacterId))
                    return Reject("HOST_CLAIM_PREVIOUS_HOST_CHARACTER_MISSING", out rejection);

                var migratedSnapshot = CopySnapshot(latestSnapshot);
                for (int i = 0; i < migratedSnapshot.Players.Count; i++)
                {
                    if (migratedSnapshot.Players[i].Id == previousHostCharacterId)
                        migratedSnapshot.Players[i].Controller = "BOT";
                }

                var mappedSnapshot = CommonspolyFirestoreWireMapper.ToRoomSnapshotFields(migratedSnapshot);
                fields = new Dictionary<string, object>
                {
                    { "hostUid", authenticatedUid },
                    { "hostHeartbeatAt", CommonspolyFirestoreServerTimestamp.Value },
                    { "members", nextMembers },
                    { "disconnectedUids", disconnected },
                    { "playersSummary", mappedSnapshot["playersSummary"] },
                    { "stateVersion", room.StateVersion + 1 },
                    { "updatedAt", CommonspolyFirestoreServerTimestamp.Value }
                };
                return true;
            }
            catch (Exception exception)
            {
                fields = null;
                return Reject("HOST_CLAIM_MAPPING_FAILED: " + exception.Message, out rejection);
            }
        }

        public static bool TryBuildJoinUpdate(
            NetworkRoomDescriptor room,
            string authenticatedUid,
            string displayAlias,
            string characterId,
            out Dictionary<string, object> fields,
            out string rejection)
        {
            fields = null;
            rejection = null;
            if (room == null)
                return Reject("ROOM_DESCRIPTOR_MISSING", out rejection);
            if (room.Status != NetworkRoomStatus.Waiting)
                return Reject("ROOM_NOT_WAITING", out rejection);
            if (!ValidateMembership(room, out rejection))
                return false;
            if (!IsValidUid(authenticatedUid) || room.MemberUids.Contains(authenticatedUid))
                return Reject("INVALID_OR_EXISTING_MEMBER", out rejection);
            if (room.MemberUids.Count >= room.MaxPlayers ||
                room.MemberUids.Count >= CommonspolyRoomLifecycleRules.MaximumMembers)
                return Reject("ROOM_FULL", out rejection);
            if (string.IsNullOrWhiteSpace(displayAlias) || displayAlias.Trim().Length > 32)
                return Reject("INVALID_DISPLAY_ALIAS", out rejection);
            if (!IsOfficialCharacter(characterId))
                return Reject("INVALID_CHARACTER_ID", out rejection);
            for (int i = 0; i < room.Members.Count; i++)
                if (room.Members[i].CharacterId == characterId)
                    return Reject("CHARACTER_ALREADY_SELECTED", out rejection);

            var nextUids = new List<string>(room.MemberUids) { authenticatedUid };
            var nextMembers = new List<Dictionary<string, object>>();
            for (int i = 0; i < room.Members.Count; i++)
                nextMembers.Add(CommonspolyFirestoreWireMapper.ToMemberFields(
                    CopyMember(room.Members[i])));

            nextMembers.Add(CommonspolyFirestoreWireMapper.ToMemberFields(
                new NetworkMemberInfo
                {
                    Uid = authenticatedUid,
                    DisplayAlias = displayAlias.Trim(),
                    CharacterId = characterId,
                    Ready = false,
                    IsHost = false
                }));

            fields = new Dictionary<string, object>
            {
                { "memberUids", nextUids },
                { "members", nextMembers },
                { "updatedAt", CommonspolyFirestoreServerTimestamp.Value }
            };
            return true;
        }

        public static bool TryBuildMemberSelectionUpdate(
            NetworkRoomDescriptor room,
            string authenticatedUid,
            string characterId,
            bool ready,
            out Dictionary<string, object> fields,
            out string rejection)
        {
            fields = null;
            rejection = null;
            if (room == null)
                return Reject("ROOM_DESCRIPTOR_MISSING", out rejection);
            if (room.Status != NetworkRoomStatus.Waiting)
                return Reject("ROOM_NOT_WAITING", out rejection);
            if (!ValidateMembership(room, out rejection))
                return false;
            if (!IsValidUid(authenticatedUid) || !room.MemberUids.Contains(authenticatedUid))
                return Reject("NOT_ROOM_MEMBER", out rejection);
            if (!IsOfficialCharacter(characterId))
                return Reject("INVALID_CHARACTER_ID", out rejection);

            bool found = false;
            for (int i = 0; i < room.Members.Count; i++)
            {
                if (room.Members[i].Uid == authenticatedUid)
                    found = true;
                else if (room.Members[i].CharacterId == characterId)
                    return Reject("CHARACTER_ALREADY_SELECTED", out rejection);
            }
            if (!found)
                return Reject("NOT_ROOM_MEMBER", out rejection);

            var nextMembers = new List<Dictionary<string, object>>();
            for (int i = 0; i < room.Members.Count; i++)
            {
                NetworkMemberInfo member = CopyMember(room.Members[i]);
                if (member.Uid == authenticatedUid)
                {
                    member.CharacterId = characterId;
                    member.Ready = ready;
                }
                nextMembers.Add(CommonspolyFirestoreWireMapper.ToMemberFields(member));
            }

            fields = new Dictionary<string, object>
            {
                { "members", nextMembers },
                { "updatedAt", CommonspolyFirestoreServerTimestamp.Value }
            };
            return true;
        }

        public static bool TryBuildLeaveUpdate(
            NetworkRoomDescriptor room,
            string authenticatedUid,
            out Dictionary<string, object> fields,
            out string rejection)
        {
            fields = null;
            rejection = null;
            if (room == null)
                return Reject("ROOM_DESCRIPTOR_MISSING", out rejection);
            if (room.Status == NetworkRoomStatus.Finished)
                return Reject("ROOM_FINISHED", out rejection);
            if (!ValidateMembership(room, out rejection))
                return false;
            if (!IsValidUid(authenticatedUid) || !room.MemberUids.Contains(authenticatedUid))
                return Reject("NOT_ROOM_MEMBER", out rejection);

            bool wasHost = room.HostUid == authenticatedUid;
            var nextUids = new List<string>();
            var nextMembers = new List<Dictionary<string, object>>();
            for (int i = 0; i < room.MemberUids.Count; i++)
            {
                if (room.MemberUids[i] == authenticatedUid)
                    continue;

                nextUids.Add(room.MemberUids[i]);
                NetworkMemberInfo member = CopyMember(room.Members[i]);
                nextMembers.Add(CommonspolyFirestoreWireMapper.ToMemberFields(member));
            }

            string nextHostUid = room.HostUid;
            if (wasHost && nextUids.Count > 0)
                nextHostUid = nextUids[0];

            if (wasHost)
            {
                for (int i = 0; i < nextMembers.Count; i++)
                {
                    var member = new NetworkMemberInfo
                    {
                        Uid = nextUids[i],
                        DisplayAlias = nextMembers[i]["displayAlias"] as string,
                        CharacterId = nextMembers[i]["characterId"] as string,
                        Ready = nextMembers[i]["ready"] is bool && (bool)nextMembers[i]["ready"],
                        IsHost = nextUids[i] == nextHostUid
                    };
                    nextMembers[i] = CommonspolyFirestoreWireMapper.ToMemberFields(member);
                }
            }

            var disconnected = new List<string>();
            if (room.DisconnectedUids != null)
            {
                for (int i = 0; i < room.DisconnectedUids.Count; i++)
                    if (room.DisconnectedUids[i] != authenticatedUid &&
                        !disconnected.Contains(room.DisconnectedUids[i]))
                        disconnected.Add(room.DisconnectedUids[i]);
            }

            fields = new Dictionary<string, object>
            {
                { "memberUids", nextUids },
                { "members", nextMembers },
                { "hostUid", nextHostUid },
                { "status", nextUids.Count == 0 ? "FINISHED" :
                    (room.Status == NetworkRoomStatus.Waiting ? "WAITING" : "PLAYING") },
                { "disconnectedUids", disconnected },
                { "updatedAt", CommonspolyFirestoreServerTimestamp.Value }
            };

            if (wasHost && nextUids.Count > 0)
                fields["hostHeartbeatAt"] = CommonspolyFirestoreServerTimestamp.Value;
            return true;
        }

        public static bool TryBuildDisconnectedMembersUpdate(
            NetworkRoomDescriptor room,
            string authenticatedUid,
            IList<string> disconnectedUids,
            out Dictionary<string, object> fields,
            out string rejection)
        {
            fields = null;
            rejection = null;
            if (!ValidateRoomAndHost(room, authenticatedUid, out rejection))
                return false;
            if (room.Status == NetworkRoomStatus.Finished)
                return Reject("ROOM_FINISHED", out rejection);
            if (disconnectedUids == null)
                return Reject("DISCONNECTED_LIST_MISSING", out rejection);
            if (disconnectedUids.Count > CommonspolyRoomLifecycleRules.MaximumMembers)
                return Reject("DISCONNECTED_LIST_TOO_LARGE", out rejection);

            var unique = new HashSet<string>();
            for (int i = 0; i < disconnectedUids.Count; i++)
            {
                string uid = disconnectedUids[i];
                if (!IsValidUid(uid) || uid == authenticatedUid ||
                    !room.MemberUids.Contains(uid) || !unique.Add(uid))
                    return Reject("INVALID_DISCONNECTED_MEMBER", out rejection);
            }

            fields = new Dictionary<string, object>
            {
                { "disconnectedUids", new List<string>(disconnectedUids) },
                { "hostHeartbeatAt", CommonspolyFirestoreServerTimestamp.Value },
                { "updatedAt", CommonspolyFirestoreServerTimestamp.Value }
            };
            return true;
        }

        private static bool IsOfficialCharacter(string characterId)
        {
            if (string.IsNullOrWhiteSpace(characterId))
                return false;
            var characters = OfficialCharacterCatalog.CreateCharacters();
            return characters.Exists(character => character.Id == characterId);
        }

        private static bool ValidateRoomAndHost(
            NetworkRoomDescriptor room,
            string authenticatedUid,
            out string rejection)
        {
            rejection = null;
            if (room == null)
                return Reject("ROOM_DESCRIPTOR_MISSING", out rejection);
            if (!IsValidUid(authenticatedUid) || room.HostUid != authenticatedUid)
                return Reject("HOST_UID_MISMATCH", out rejection);
            if (!ValidateMembership(room, out rejection))
                return false;
            return true;
        }

        private static bool ValidateMembership(NetworkRoomDescriptor room, out string rejection)
        {
            rejection = null;
            if (room.MemberUids == null || room.Members == null ||
                room.MemberUids.Count < 1 ||
                room.MemberUids.Count > CommonspolyRoomLifecycleRules.MaximumMembers ||
                room.MemberUids.Count != room.Members.Count ||
                !room.MemberUids.Contains(room.HostUid))
                return Reject("INVALID_ROOM_MEMBERSHIP", out rejection);

            var seen = new HashSet<string>();
            for (int i = 0; i < room.MemberUids.Count; i++)
            {
                var uid = room.MemberUids[i];
                var member = room.Members[i];
                if (!IsValidUid(uid) || !seen.Add(uid) || member == null ||
                    member.Uid != uid)
                    return Reject("ROOM_MEMBER_ORDER_MISMATCH", out rejection);
            }
            return true;
        }

        private static NetworkMemberInfo CopyMember(NetworkMemberInfo member)
        {
            return new NetworkMemberInfo
            {
                Uid = member.Uid,
                DisplayAlias = member.DisplayAlias,
                CharacterId = member.CharacterId,
                Ready = member.Ready,
                IsHost = member.IsHost,
                Connected = member.Connected,
                LastSeenAtUnixMilliseconds = member.LastSeenAtUnixMilliseconds
            };
        }

        private static NetworkGameSnapshot CopySnapshot(NetworkGameSnapshot snapshot)
        {
            var copy = new NetworkGameSnapshot
            {
                RoomId = snapshot.RoomId,
                HostUid = snapshot.HostUid,
                StateVersion = snapshot.StateVersion,
                Status = snapshot.Status,
                Round = snapshot.Round,
                ActivePlayerIndex = snapshot.ActivePlayerIndex,
                Phase = snapshot.Phase,
                CurrentDiceRoll = snapshot.CurrentDiceRoll,
                ActiveModal = snapshot.ActiveModal,
                CurrentGlobalCardId = snapshot.CurrentGlobalCardId,
                CurrentSituationCardId = snapshot.CurrentSituationCardId,
                WeatherMode = snapshot.WeatherMode,
                WeatherIntensityPercent = snapshot.WeatherIntensityPercent,
                ActiveCrisisId = snapshot.ActiveCrisisId,
                ActiveCrisisTurns = snapshot.ActiveCrisisTurns,
                ActiveDecisionId = snapshot.ActiveDecisionId,
                ActiveDecisionVotesCount = snapshot.ActiveDecisionVotesCount,
                HasActiveDecisionVoteDetails = snapshot.HasActiveDecisionVoteDetails,
                ActiveDecisionVoterIds = snapshot.ActiveDecisionVoterIds == null
                    ? new List<string>() : new List<string>(snapshot.ActiveDecisionVoterIds),
                ActiveDecisionTrustAccumulated = snapshot.ActiveDecisionTrustAccumulated,
                ActiveDecisionRequiredTrust = snapshot.ActiveDecisionRequiredTrust,
                HasActiveWeatherEventDetails = snapshot.HasActiveWeatherEventDetails,
                ActiveWeatherEvent = snapshot.ActiveWeatherEvent,
                TurnsSinceLastWeatherEvent = snapshot.TurnsSinceLastWeatherEvent,
                LastWeatherKind = snapshot.LastWeatherKind,
                TurnsSinceLastCrisis = snapshot.TurnsSinceLastCrisis,
                LastCrisisId = snapshot.LastCrisisId,
                WeatherEventFrequencyMultiplier = snapshot.WeatherEventFrequencyMultiplier,
                WeatherMinCooldownTurns = snapshot.WeatherMinCooldownTurns,
                RecentChats = snapshot.RecentChats == null
                    ? new List<string>() : new List<string>(snapshot.RecentChats),
                GameResult = snapshot.GameResult,
                GameResultDetails = snapshot.GameResultDetails,
                TileStates = snapshot.TileStates == null
                    ? new List<string>() : new List<string>(snapshot.TileStates),
                Players = new List<NetworkPlayerSummary>(),
                Speculators = snapshot.Speculators == null
                    ? new List<NetworkSpeculatorSummary>() : new List<NetworkSpeculatorSummary>(snapshot.Speculators)
            };

            if (snapshot.Players != null)
            {
                for (int i = 0; i < snapshot.Players.Count; i++)
                {
                    var player = snapshot.Players[i];
                    if (player == null) continue;
                    copy.Players.Add(new NetworkPlayerSummary
                    {
                        Id = player.Id,
                        Name = player.Name,
                        Color = player.Color,
                        Controller = player.Controller,
                        Care = player.Care,
                        Occupy = player.Occupy,
                        Share = player.Share,
                        Regenerate = player.Regenerate,
                        NeighborhoodReputation = player.NeighborhoodReputation,
                        Wellness = player.Wellness,
                        Legitimacy = player.Legitimacy,
                        Position = player.Position,
                        IsDetained = player.IsDetained,
                        InAgora = player.InAgora,
                        DetentionRoundsLeft = player.DetentionRoundsLeft,
                        RoundsInAgora = player.RoundsInAgora
                    });
                }
            }
            return copy;
        }

        private static bool IsValidUid(string uid)
        {
            return CommonspolyRoomLifecycleRules.IsValidMemberUid(uid);
        }

        private static bool Reject(string reason, out string rejection)
        {
            rejection = reason;
            return false;
        }
    }
}
