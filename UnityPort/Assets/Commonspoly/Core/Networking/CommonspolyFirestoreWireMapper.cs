using System;
using System.Collections.Generic;

namespace Commonspoly.Core.Networking
{
    /// <summary>
    /// Provider-neutral mapping to the exact field names used by the original
    /// Commonspoly Firestore room and actions documents. Timestamp sentinel
    /// values (createdAt/updatedAt/hostHeartbeatAt) are intentionally owned by
    /// the concrete gateway so it can use serverTimestamp().
    /// </summary>
    public static class CommonspolyFirestoreWireMapper
    {
        public const string RoomsCollection = "rooms";
        public const string ActionsSubcollection = "actions";
        public const int MaximumActionPayloadLength = 180;

        public static Dictionary<string, object> ToRoomSnapshotFields(NetworkGameSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (string.IsNullOrWhiteSpace(snapshot.RoomId)) throw new ArgumentException("Room ID is required.", nameof(snapshot));
            if (string.IsNullOrWhiteSpace(snapshot.HostUid)) throw new ArgumentException("Host UID is required.", nameof(snapshot));
            if (snapshot.StateVersion < 1 || snapshot.StateVersion > 999999)
                throw new ArgumentOutOfRangeException(nameof(snapshot.StateVersion));

            var fields = new Dictionary<string, object>
            {
                { "hostUid", snapshot.HostUid },
                { "status", StatusToWire(snapshot.Status) },
                { "stateVersion", snapshot.StateVersion },
                { "phase", Limit(snapshot.Phase, 32, "PLAYER_TURN_READY") },
                { "round", Clamp(snapshot.Round, 1, 20) },
                { "activePlayerIndex", Clamp(snapshot.ActivePlayerIndex, 0, 7) },
                { "currentDiceRoll", Clamp(snapshot.CurrentDiceRoll, 0, 6) },
                { "activeModal", Limit(snapshot.ActiveModal, 32, "NONE") },
                { "currentGlobalCardId", Limit(snapshot.CurrentGlobalCardId, 64, string.Empty) },
                { "currentSituationCardId", Limit(snapshot.CurrentSituationCardId, 64, string.Empty) },
                { "weatherMode", NormalizeWeatherMode(snapshot.WeatherMode) },
                { "weatherIntensityPct", Clamp(snapshot.WeatherIntensityPercent, 20, 100) },
                { "activeCrisisId", Limit(snapshot.ActiveCrisisId, 64, string.Empty) },
                { "activeCrisisTurns", Clamp(snapshot.ActiveCrisisTurns, 0, 20) },
                { "activeDecisionId", Limit(snapshot.ActiveDecisionId, 64, string.Empty) },
                { "activeDecisionVotesCount", Clamp(snapshot.ActiveDecisionVotesCount, 0, 8) },
                { "recentChats", SafeStrings(snapshot.RecentChats, 12, 180) },
                { "playersSummary", MapPlayers(snapshot.Players) },
                { "speculatorsSummary", MapSpeculators(snapshot.Speculators) },
                { "tileStates", MapTileStates(snapshot.TileStates) },
                { "gameResult", NormalizeGameResult(snapshot.GameResult) },
                { "gameResultDetails", Limit(snapshot.GameResultDetails, 240, string.Empty) }
            };
            return fields;
        }

        /// <summary>
        /// Builds the complete room document body. The caller must add Firestore
        /// serverTimestamp() values for hostHeartbeatAt, createdAt and updatedAt.
        /// When updating an existing room, the gateway should write only the
        /// fields allowed by the matching transition in firestore.rules.
        /// </summary>
        public static Dictionary<string, object> ToCompleteRoomDocumentFields(
            NetworkRoomDescriptor room,
            NetworkGameSnapshot snapshot)
        {
            if (room == null) throw new ArgumentNullException(nameof(room));
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (snapshot.RoomId != room.RoomId)
                throw new ArgumentException("Snapshot and room IDs must match.", nameof(snapshot));
            if (snapshot.HostUid != room.HostUid)
                throw new ArgumentException("Snapshot and room host UIDs must match.", nameof(snapshot));
            if (snapshot.Players == null || snapshot.Players.Count < 1 || snapshot.Players.Count > MaximumPlayers)
                throw new ArgumentException("Firestore room snapshots require between one and eight players.", nameof(snapshot));
            if (snapshot.Speculators == null || snapshot.Speculators.Count < 1 || snapshot.Speculators.Count > MaximumSpeculators)
                throw new ArgumentException("Firestore room snapshots require between one and three speculators.", nameof(snapshot));
            if (snapshot.TileStates == null || snapshot.TileStates.Count != TileStateCount)
                throw new ArgumentException("Firestore room snapshots require exactly forty tile states.", nameof(snapshot));
            if (room.MemberUids == null || room.MemberUids.Count < 1 || room.MemberUids.Count > 4 ||
                room.Members == null || room.Members.Count != room.MemberUids.Count)
                throw new ArgumentException("Firestore room membership requires one to four matching member UIDs and member records.", nameof(room));
            if (room.MaxPlayers < 2 || room.MaxPlayers > 4 || room.MemberUids.Count > room.MaxPlayers)
                throw new ArgumentException("Firestore room capacity must be between two and four and cannot be exceeded.", nameof(room));
            if (string.IsNullOrWhiteSpace(room.RoomCode) || room.RoomCode.Length < 4 ||
                room.RoomCode.Length > 8 || !IsUpperAlphaNumeric(room.RoomCode))
                throw new ArgumentException("Firestore room code must contain four to eight uppercase letters or digits.", nameof(room));
            if (!IsValidWireId(room.HostUid) || !room.MemberUids.Contains(room.HostUid))
                throw new ArgumentException("Firestore room host must be a valid ID included in room membership.", nameof(room));
            for (int i = 0; i < room.MemberUids.Count; i++)
            {
                if (!IsValidWireId(room.MemberUids[i]) || room.Members[i] == null ||
                    room.Members[i].Uid != room.MemberUids[i])
                    throw new ArgumentException("Firestore member records must match the ordered member UID list.", nameof(room));
            }
            for (int i = 0; i < snapshot.Players.Count; i++)
                if (snapshot.Players[i] == null)
                    throw new ArgumentException("Firestore player summaries cannot contain null entries.", nameof(snapshot));
            for (int i = 0; i < snapshot.Speculators.Count; i++)
                if (snapshot.Speculators[i] == null)
                    throw new ArgumentException("Firestore speculator summaries cannot contain null entries.", nameof(snapshot));

            var fields = ToRoomDescriptorFields(room);
            var stateFields = ToRoomSnapshotFields(snapshot);
            foreach (var pair in stateFields) fields[pair.Key] = pair.Value;

            // The lobby descriptor is authoritative for room lifecycle status.
            fields["status"] = StatusToWire(room.Status);
            fields["stateVersion"] = Clamp(snapshot.StateVersion, 1, 999999);
            fields["round"] = Clamp(snapshot.Round, 1, 20);
            fields["activePlayerIndex"] = Clamp(snapshot.ActivePlayerIndex, 0, 7);
            return fields;
        }

        public static Dictionary<string, object> ToRoomDescriptorFields(NetworkRoomDescriptor room)
        {
            if (room == null) throw new ArgumentNullException(nameof(room));
            if (string.IsNullOrWhiteSpace(room.RoomId)) throw new ArgumentException("Room ID is required.", nameof(room));
            if (string.IsNullOrWhiteSpace(room.HostUid)) throw new ArgumentException("Host UID is required.", nameof(room));

            var memberUids = new List<string>();
            if (room.MemberUids != null)
                for (int i = 0; i < room.MemberUids.Count && i < 4; i++)
                    if (!string.IsNullOrWhiteSpace(room.MemberUids[i])) memberUids.Add(room.MemberUids[i]);

            var members = new List<Dictionary<string, object>>();
            if (room.Members != null)
                for (int i = 0; i < room.Members.Count && i < 4; i++)
                    if (room.Members[i] != null) members.Add(ToMemberFields(room.Members[i]));

            return new Dictionary<string, object>
            {
                { "roomCode", Limit(room.RoomCode, 6, room.RoomId.Replace("room_", string.Empty)) },
                { "hostUid", room.HostUid },
                { "status", StatusToWire(room.Status) },
                { "isPublic", room.IsPublic },
                { "difficulty", NormalizeDifficulty(room.Difficulty) },
                { "rulesetMode", NormalizeRulesetMode(room.RulesetMode) },
                { "maxPlayers", Clamp(room.MaxPlayers, 2, 4) },
                { "memberUids", memberUids },
                { "members", members },
                { "disconnectedUids", SafeStrings(room.DisconnectedUids, 4, 128) },
                { "stateVersion", Clamp(room.StateVersion, 0, 999999) },
                { "round", Clamp(room.Round, 1, 20) },
                { "activePlayerIndex", Clamp(room.ActivePlayerIndex, 0, 7) },
                { "recentChats", SafeStrings(room.RecentChats, 12, 180) }
            };
        }

        public static Dictionary<string, object> ToMemberFields(NetworkMemberInfo member)
        {
            if (member == null) throw new ArgumentNullException(nameof(member));
            return new Dictionary<string, object>
            {
                { "uid", Limit(member.Uid, 128, string.Empty) },
                { "displayAlias", Limit(member.DisplayAlias, 32, "Activista") },
                { "characterId", Limit(member.CharacterId, 32, "carolina") },
                { "ready", member.Ready },
                { "isHost", member.IsHost }
            };
        }

        public static Dictionary<string, object> ToActionFields(NetworkActionEnvelope action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (string.IsNullOrWhiteSpace(action.Uid)) throw new ArgumentException("Action UID is required.", nameof(action));
            if (string.IsNullOrWhiteSpace(action.HostUid)) throw new ArgumentException("Host UID is required.", nameof(action));
            if (string.IsNullOrWhiteSpace(action.ActionId)) throw new ArgumentException("Action ID is required.", nameof(action));
            string payload = action.PayloadJson ?? string.Empty;
            if (payload.Length > MaximumActionPayloadLength)
                throw new ArgumentException("Action payload exceeds the original 180-character limit.", nameof(action));

            return new Dictionary<string, object>
            {
                { "uid", action.Uid },
                { "hostUid", action.HostUid },
                { "displayAlias", Limit(action.DisplayAlias, 32, "Activista") },
                { "actionType", ActionKindToWire(action.Kind) },
                { "payloadText", payload.Trim() },
                { "targetRound", Clamp(action.TargetRound, 1, 20) },
                { "processed", false }
            };
        }

        public static string ActionKindToWire(NetworkActionKind kind)
        {
            switch (kind)
            {
                case NetworkActionKind.RollDice: return "ROLL_DICE";
                case NetworkActionKind.UnlockTile: return "UNLOCK_TILE";
                case NetworkActionKind.PassTile: return "PASS_TILE";
                case NetworkActionKind.TryAgora: return "TRY_AGORA";
                case NetworkActionKind.StayAgora: return "STAY_AGORA";
                case NetworkActionKind.ResolveCard: return "RESOLVE_CARD";
                case NetworkActionKind.AckGlobalCard: return "ACK_GLOBAL_CARD";
                case NetworkActionKind.AgoraInsurrection: return "AGORA_INSURRECTION";
                case NetworkActionKind.OpenDetentionRescue: return "OPEN_DETENTION_RESCUE";
                case NetworkActionKind.DetentionRescue: return "DETENTION_RESCUE";
                case NetworkActionKind.TragedySelect: return "TRAGEDY_SELECT";
                case NetworkActionKind.BureaucracyTransform: return "BUREAUCRACY_TRANSFORM";
                case NetworkActionKind.CrowdfundDonate: return "CROWDFUND_DONATE";
                case NetworkActionKind.OpenNeighborhoodDecision: return "OPEN_NEIGHBORHOOD_DECISION";
                case NetworkActionKind.NeighborhoodVote: return "NEIGHBORHOOD_VOTE";
                case NetworkActionKind.CloseModal: return "CLOSE_MODAL";
                case NetworkActionKind.RescuePlayer: return "RESCUE_PLAYER";
                case NetworkActionKind.ReclaimSeat: return "RECLAIM_SEAT";
                default: return "CHAT";
            }
        }

        private static List<Dictionary<string, object>> MapPlayers(IList<NetworkPlayerSummary> players)
        {
            var result = new List<Dictionary<string, object>>();
            if (players == null) return result;
            for (int i = 0; i < players.Count && i < 8; i++)
            {
                NetworkPlayerSummary p = players[i];
                if (p == null) continue;
                result.Add(new Dictionary<string, object>
                {
                    { "id", Limit(p.Id, 32, "unknown") },
                    { "name", Limit(p.Name, 40, "Activista") },
                    { "color", Limit(p.Color, 16, "#14b8a6") },
                    { "controller", p.Controller == "BOT" ? "BOT" : "HUMAN" },
                    { "wellness", Clamp(p.Wellness, 0, 99) },
                    { "legitimacy", Clamp(p.Legitimacy, 0, 99) },
                    { "position", Clamp(p.Position, 0, 100) },
                    { "isDetained", p.IsDetained },
                    { "detentionRoundsLeft", Clamp(p.DetentionRoundsLeft, 0, 10) },
                    { "inAgora", p.InAgora },
                    { "roundsInAgora", Clamp(p.RoundsInAgora, 0, 10) },
                    { "skills", new Dictionary<string, object>
                        {
                            { "care", Clamp(p.Care, 0, 6) },
                            { "occupy", Clamp(p.Occupy, 0, 6) },
                            { "share", Clamp(p.Share, 0, 6) },
                            { "regenerate", Clamp(p.Regenerate, 0, 6) }
                        }
                    },
                    { "neighborhoodReputation", Clamp(p.NeighborhoodReputation, -20, 20) }
                });
            }
            return result;
        }

        private static List<Dictionary<string, object>> MapSpeculators(IList<NetworkSpeculatorSummary> speculators)
        {
            var result = new List<Dictionary<string, object>>();
            if (speculators == null) return result;
            for (int i = 0; i < speculators.Count && i < 3; i++)
            {
                NetworkSpeculatorSummary s = speculators[i];
                if (s == null) continue;
                result.Add(new Dictionary<string, object>
                {
                    { "id", Clamp(s.Id, 1, 3) },
                    { "name", Limit(s.Name, 40, "Especulador") },
                    { "position", Clamp(s.Position, 0, 39) },
                    { "color", Limit(s.Color, 16, "#FFFFFF") }
                });
            }
            return result;
        }

        private static List<string> MapTileStates(IList<string> states)
        {
            var result = new List<string>(40);
            for (int i = 0; i < 40; i++)
            {
                string value = states != null && i < states.Count ? states[i] : "NONE";
                result.Add(value == "PRIVATE" || value == "PUBLIC" || value == "COMMON" ? value : "NONE");
            }
            return result;
        }

        private static List<string> SafeStrings(IList<string> values, int maxCount, int maxLength)
        {
            var result = new List<string>();
            if (values == null) return result;
            int start = Math.Max(0, values.Count - maxCount);
            for (int i = start; i < values.Count; i++)
                if (!string.IsNullOrWhiteSpace(values[i]))
                    result.Add(Limit(values[i], maxLength, string.Empty));
            return result;
        }

        private static string NormalizeWeatherMode(string value)
        {
            switch (value)
            {
                case "RAIN":
                case "SNOW":
                case "SUNNY":
                    return value;
                default:
                    return "AUTO";
            }
        }

        private static string NormalizeGameResult(string value)
        {
            switch (value)
            {
                case "VICTORY":
                case "DRAW":
                case "DEFEAT":
                    return value;
                default:
                    return "NONE";
            }
        }

        private static string NormalizeDifficulty(string value)
        {
            switch (value)
            {
                case "COMUNLANDIA":
                case "EN_TRANSICION":
                case "MAD_MAX":
                    return value;
                default:
                    return "EN_TRANSICION";
            }
        }

        private static string NormalizeRulesetMode(string value)
        {
            return value == "OFFICIAL" ? "OFFICIAL" : "EXPANDED";
        }

        private static string StatusToWire(NetworkRoomStatus status)
        {
            switch (status)
            {
                case NetworkRoomStatus.Playing: return "PLAYING";
                case NetworkRoomStatus.Finished: return "FINISHED";
                default: return "WAITING";
            }
        }

        private static bool IsValidWireId(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 128) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                if (!(ch >= 'a' && ch <= 'z') && !(ch >= 'A' && ch <= 'Z') &&
                    !(ch >= '0' && ch <= '9') && ch != '_' && ch != '-')
                    return false;
            }
            return true;
        }

        private static bool IsUpperAlphaNumeric(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                if (!(ch >= 'A' && ch <= 'Z') && !(ch >= '0' && ch <= '9'))
                    return false;
            }
            return true;
        }

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : value > max ? max : value;
        }

        private static string Limit(string value, int maxLength, string fallback)
        {
            if (string.IsNullOrEmpty(value)) return fallback;
            return value.Length <= maxLength ? value : value.Substring(0, maxLength);
        }
    }
}
