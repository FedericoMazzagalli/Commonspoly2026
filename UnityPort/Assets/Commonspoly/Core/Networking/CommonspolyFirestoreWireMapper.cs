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
        public const string PresenceSubcollection = "presence";
        public const int MaximumActionPayloadLength = 180;

        public static NetworkGameSnapshot FromRoomSnapshotFields(
            string roomId, IDictionary<string, object> fields)
        {
            if (fields == null) throw new ArgumentNullException(nameof(fields));
            if (string.IsNullOrWhiteSpace(roomId)) throw new ArgumentException("Room ID is required.", nameof(roomId));

            bool hasDecisionDetails = ReadBool(fields, "hasActiveDecisionVoteDetails", false);
            bool hasWeatherDetails = ReadBool(fields, "hasActiveWeatherEventDetails", false);
            object rawWeatherEvent = null;
            if (hasDecisionDetails && !fields.ContainsKey("activeDecisionVoterIds"))
                throw new FormatException("Decision voter details are flagged as present but the voter list is missing.");
            if (hasWeatherDetails && !fields.TryGetValue("activeWeatherEvent", out rawWeatherEvent))
                throw new FormatException("Weather event details are flagged as present but the event field is missing.");
            if (hasWeatherDetails && rawWeatherEvent != null &&
                !(rawWeatherEvent is IDictionary<string, object>))
                throw new FormatException("Active weather event must be a Firestore map or null.");

            var snapshot = new NetworkGameSnapshot
            {
                RoomId = roomId,
                HostUid = ReadString(fields, "hostUid", string.Empty),
                StateVersion = ReadInt(fields, "stateVersion", 0),
                Status = ParseStatus(ReadString(fields, "status", "WAITING")),
                Round = Clamp(ReadInt(fields, "round", 1), 1, 20),
                ActivePlayerIndex = Clamp(ReadInt(fields, "activePlayerIndex", 0), 0, 7),
                Phase = Limit(ReadString(fields, "phase", "PLAYER_TURN_READY"), 32, "PLAYER_TURN_READY"),
                CurrentDiceRoll = Clamp(ReadInt(fields, "currentDiceRoll", 0), 0, 6),
                ActiveModal = ReadString(fields, "activeModal", "NONE"),
                CurrentGlobalCardId = ReadString(fields, "currentGlobalCardId", string.Empty),
                CurrentSituationCardId = ReadString(fields, "currentSituationCardId", string.Empty),
                WeatherMode = NormalizeWeatherMode(ReadString(fields, "weatherMode", "AUTO")),
                WeatherIntensityPercent = Clamp(ReadInt(fields, "weatherIntensityPct", 100), 20, 100),
                ActiveCrisisId = ReadString(fields, "activeCrisisId", string.Empty),
                ActiveCrisisTurns = Clamp(ReadInt(fields, "activeCrisisTurns", 0), 0, 20),
                ActiveDecisionId = ReadString(fields, "activeDecisionId", string.Empty),
                ActiveDecisionVotesCount = Clamp(ReadInt(fields, "activeDecisionVotesCount", 0), 0, 8),
                HasActiveDecisionVoteDetails = ReadBool(fields, "hasActiveDecisionVoteDetails", false),
                ActiveDecisionVoterIds = ReadStringList(fields, "activeDecisionVoterIds", 8, 32),
                ActiveDecisionTrustAccumulated = Clamp(ReadDouble(fields, "activeDecisionTrustAccumulated", 0.0), 0.0, 32.0),
                ActiveDecisionRequiredTrust = Clamp(ReadDouble(fields, "activeDecisionRequiredTrust", 2.0), 0.1, 32.0),
                HasActiveWeatherEventDetails = ReadBool(fields, "hasActiveWeatherEventDetails", false),
                ActiveWeatherEvent = ReadWeatherEvent(fields),
                TurnsSinceLastWeatherEvent = Clamp(ReadInt(fields, "turnsSinceLastWeatherEvent", 0), 0, 20),
                LastWeatherKind = ReadString(fields, "lastWeatherKind", string.Empty),
                TurnsSinceLastCrisis = Clamp(ReadInt(fields, "turnsSinceLastCrisis", 0), 0, 20),
                LastCrisisId = ReadString(fields, "lastCrisisId", string.Empty),
                WeatherEventFrequencyMultiplier = Clamp(ReadDouble(fields, "weatherEventFrequencyMultiplier", 1.0), 0.0, 2.0),
                WeatherMinCooldownTurns = Clamp(ReadInt(fields, "weatherMinCooldownTurns", 2), 1, 6),
                RecentChats = ReadStringList(fields, "recentChats", 12, 180),
                GameResult = NormalizeGameResult(ReadString(fields, "gameResult", "NONE")),
                GameResultDetails = ReadString(fields, "gameResultDetails", string.Empty),
                TileStates = ReadTileStates(fields)
            };

            ReadPlayers(fields, snapshot.Players);
            ReadSpeculators(fields, snapshot.Speculators);
            return snapshot;
        }

        public static NetworkRoomDescriptor FromRoomDescriptorFields(
            string roomId, IDictionary<string, object> fields)
        {
            if (fields == null) throw new ArgumentNullException(nameof(fields));
            if (string.IsNullOrWhiteSpace(roomId)) throw new ArgumentException("Room ID is required.", nameof(roomId));

            var room = new NetworkRoomDescriptor
            {
                RoomId = roomId,
                RoomCode = ReadString(fields, "roomCode", string.Empty),
                HostUid = ReadString(fields, "hostUid", string.Empty),
                Status = ParseStatus(ReadString(fields, "status", "WAITING")),
                IsPublic = ReadBool(fields, "isPublic", false),
                Difficulty = NormalizeDifficulty(ReadString(fields, "difficulty", "EN_TRANSICION")),
                RulesetMode = NormalizeRulesetMode(ReadString(fields, "rulesetMode", "EXPANDED")),
                MaxPlayers = Clamp(ReadInt(fields, "maxPlayers", 4), 2, 4),
                StateVersion = Clamp(ReadInt(fields, "stateVersion", 0), 0, 999999),
                Round = Clamp(ReadInt(fields, "round", 1), 1, 20),
                ActivePlayerIndex = Clamp(ReadInt(fields, "activePlayerIndex", 0), 0, 7),
                HostHeartbeatAtUnixMilliseconds = ReadUnixMilliseconds(fields, "hostHeartbeatAt"),
                UpdatedAtUnixMilliseconds = ReadUnixMilliseconds(fields, "updatedAt"),
                MemberUids = ReadStringList(fields, "memberUids", 4, 128),
                DisconnectedUids = ReadStringList(fields, "disconnectedUids", 4, 128),
                RecentChats = ReadStringList(fields, "recentChats", 12, 180)
            };
            ReadMembers(fields, room.Members);
            return room;
        }

        public static NetworkRoomAction FromActionFields(
            string actionId, IDictionary<string, object> fields)
        {
            if (fields == null) throw new ArgumentNullException(nameof(fields));
            if (string.IsNullOrWhiteSpace(actionId)) throw new ArgumentException("Action ID is required.", nameof(actionId));
            return new NetworkRoomAction
            {
                ActionId = actionId,
                Uid = ReadString(fields, "uid", string.Empty),
                HostUid = ReadString(fields, "hostUid", string.Empty),
                DisplayAlias = ReadString(fields, "displayAlias", "Activista"),
                Kind = ParseActionKind(ReadString(fields, "actionType", "CHAT")),
                PayloadText = Limit(ReadString(fields, "payloadText", string.Empty), MaximumActionPayloadLength, string.Empty),
                TargetRound = Clamp(ReadInt(fields, "targetRound", 1), 1, 20),
                Processed = ReadBool(fields, "processed", false),
                ResultStatus = ParseActionResultStatus(ReadString(fields, "resultStatus", "PENDING")),
                ResultCode = Limit(ReadString(fields, "resultCode", string.Empty), 80, string.Empty),
                CreatedAtUnixMilliseconds = ReadUnixMilliseconds(fields, "createdAt")
            };
        }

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
                { "hasActiveDecisionVoteDetails", snapshot.HasActiveDecisionVoteDetails },
                { "activeDecisionVoterIds", SafeStrings(snapshot.ActiveDecisionVoterIds, 8, 32) },
                { "activeDecisionTrustAccumulated", Clamp(snapshot.ActiveDecisionTrustAccumulated, 0.0, 32.0) },
                { "activeDecisionRequiredTrust", Clamp(snapshot.ActiveDecisionRequiredTrust, 0.1, 32.0) },
                { "hasActiveWeatherEventDetails", snapshot.HasActiveWeatherEventDetails },
                { "activeWeatherEvent", MapWeatherEvent(snapshot.ActiveWeatherEvent) },
                { "turnsSinceLastWeatherEvent", Clamp(snapshot.TurnsSinceLastWeatherEvent, 0, 20) },
                { "lastWeatherKind", Limit(snapshot.LastWeatherKind, 24, string.Empty) },
                { "turnsSinceLastCrisis", Clamp(snapshot.TurnsSinceLastCrisis, 0, 20) },
                { "lastCrisisId", Limit(snapshot.LastCrisisId, 64, string.Empty) },
                { "weatherEventFrequencyMultiplier", Clamp(snapshot.WeatherEventFrequencyMultiplier, 0.0, 2.0) },
                { "weatherMinCooldownTurns", Clamp(snapshot.WeatherMinCooldownTurns, 1, 6) },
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
                { "processed", false },
                { "resultStatus", "PENDING" },
                { "resultCode", string.Empty }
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
                case NetworkActionKind.SkipDetentionRescue: return "SKIP_DETENTION_RESCUE";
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

        private static Dictionary<string, object> MapWeatherEvent(NetworkWeatherEventSummary weather)
        {
            if (weather == null) return null;
            return new Dictionary<string, object>
            {
                { "id", Limit(weather.Id, 64, "weather_event") },
                { "kind", Limit(weather.Kind, 24, "DROUGHT") },
                { "weatherType", Limit(weather.WeatherType, 16, "TEMPERATE") },
                { "title", Limit(weather.Title, 64, "Evento meteorológico") },
                { "description", Limit(weather.Description, 240, string.Empty) },
                { "alertMessage", Limit(weather.AlertMessage, 180, string.Empty) },
                { "affectedTileIds", SafeInts(weather.AffectedTileIds, 5, 0, 39) },
                { "affectedTileNames", SafeStrings(weather.AffectedTileNames, 5, 40) },
                { "affectedGoodTypes", SafeStrings(weather.AffectedGoodTypes, 4, 16) },
                { "unlockCostDelta", Clamp(weather.UnlockCostDelta, -6, 6) },
                { "resourceYieldDelta", Clamp(weather.ResourceYieldDelta, -3, 3) },
                { "turnsRemaining", Clamp(weather.TurnsRemaining, 0, 20) },
                { "totalTurns", Clamp(weather.TotalTurns, 1, 20) },
                { "severity", Limit(weather.Severity, 16, "WARNING") },
                { "triggeredAtRound", Clamp(weather.TriggeredAtRound, 1, 20) }
            };
        }

        private static NetworkWeatherEventSummary ReadWeatherEvent(IDictionary<string, object> fields)
        {
            object raw;
            if (!fields.TryGetValue("activeWeatherEvent", out raw) || raw == null) return null;
            var row = raw as IDictionary<string, object>;
            if (row == null) return null;
            return new NetworkWeatherEventSummary
            {
                Id = ReadString(row, "id", string.Empty),
                Kind = ReadString(row, "kind", string.Empty),
                WeatherType = ReadString(row, "weatherType", string.Empty),
                Title = ReadString(row, "title", string.Empty),
                Description = ReadString(row, "description", string.Empty),
                AlertMessage = ReadString(row, "alertMessage", string.Empty),
                AffectedTileIds = ReadIntList(row, "affectedTileIds", 5, 0, 39),
                AffectedTileNames = ReadStringList(row, "affectedTileNames", 5, 40),
                AffectedGoodTypes = ReadStringList(row, "affectedGoodTypes", 4, 16),
                UnlockCostDelta = Clamp(ReadInt(row, "unlockCostDelta", 0), -6, 6),
                ResourceYieldDelta = Clamp(ReadInt(row, "resourceYieldDelta", 0), -3, 3),
                TurnsRemaining = Clamp(ReadInt(row, "turnsRemaining", 0), 0, 20),
                TotalTurns = Clamp(ReadInt(row, "totalTurns", 1), 1, 20),
                Severity = ReadString(row, "severity", "WARNING"),
                TriggeredAtRound = Clamp(ReadInt(row, "triggeredAtRound", 1), 1, 20)
            };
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

        private static void ReadPlayers(IDictionary<string, object> fields, List<NetworkPlayerSummary> target)
        {
            object raw;
            if (!fields.TryGetValue("playersSummary", out raw)) return;
            var rows = raw as System.Collections.IList;
            if (rows == null) return;
            for (int i = 0; i < rows.Count && target.Count < MaximumPlayers; i++)
            {
                var row = rows[i] as IDictionary<string, object>;
                if (row == null) continue;
                var player = new NetworkPlayerSummary
                {
                    Id = ReadString(row, "id", "unknown"),
                    Name = ReadString(row, "name", "Activista"),
                    Color = ReadString(row, "color", "#14b8a6"),
                    Controller = ReadString(row, "controller", "HUMAN") == "BOT" ? "BOT" : "HUMAN",
                    Wellness = Clamp(ReadInt(row, "wellness", 0), 0, 99),
                    Legitimacy = Clamp(ReadInt(row, "legitimacy", 0), 0, 99),
                    Position = Clamp(ReadInt(row, "position", 0), 0, 100),
                    IsDetained = ReadBool(row, "isDetained", false),
                    DetentionRoundsLeft = Clamp(ReadInt(row, "detentionRoundsLeft", 0), 0, 10),
                    InAgora = ReadBool(row, "inAgora", false),
                    RoundsInAgora = Clamp(ReadInt(row, "roundsInAgora", 0), 0, 10),
                    NeighborhoodReputation = Clamp(ReadInt(row, "neighborhoodReputation", 0), -20, 20)
                };
                object skillsRaw;
                var skills = row.TryGetValue("skills", out skillsRaw) ? skillsRaw as IDictionary<string, object> : null;
                if (skills != null)
                {
                    player.Care = Clamp(ReadInt(skills, "care", 0), 0, 6);
                    player.Occupy = Clamp(ReadInt(skills, "occupy", 0), 0, 6);
                    player.Share = Clamp(ReadInt(skills, "share", 0), 0, 6);
                    player.Regenerate = Clamp(ReadInt(skills, "regenerate", 0), 0, 6);
                }
                target.Add(player);
            }
        }

        private static void ReadSpeculators(IDictionary<string, object> fields, List<NetworkSpeculatorSummary> target)
        {
            object raw;
            if (!fields.TryGetValue("speculatorsSummary", out raw)) return;
            var rows = raw as System.Collections.IList;
            if (rows == null) return;
            for (int i = 0; i < rows.Count && target.Count < MaximumSpeculators; i++)
            {
                var row = rows[i] as IDictionary<string, object>;
                if (row == null) continue;
                target.Add(new NetworkSpeculatorSummary
                {
                    Id = Clamp(ReadInt(row, "id", target.Count + 1), 1, 3),
                    Name = ReadString(row, "name", "Especulador"),
                    Position = Clamp(ReadInt(row, "position", 0), 0, 39),
                    Color = ReadString(row, "color", "#FFFFFF")
                });
            }
        }

        private static void ReadMembers(IDictionary<string, object> fields, List<NetworkMemberInfo> target)
        {
            object raw;
            if (!fields.TryGetValue("members", out raw)) return;
            var rows = raw as System.Collections.IList;
            if (rows == null) return;
            for (int i = 0; i < rows.Count && target.Count < 4; i++)
            {
                var row = rows[i] as IDictionary<string, object>;
                if (row == null) continue;
                target.Add(new NetworkMemberInfo
                {
                    Uid = ReadString(row, "uid", string.Empty),
                    DisplayAlias = ReadString(row, "displayAlias", "Activista"),
                    CharacterId = ReadString(row, "characterId", "carolina"),
                    Ready = ReadBool(row, "ready", false),
                    IsHost = ReadBool(row, "isHost", false)
                });
            }
        }

        private static List<string> ReadTileStates(IDictionary<string, object> fields)
        {
            var result = new List<string>(TileStateCount);
            object raw;
            var rows = fields.TryGetValue("tileStates", out raw) ? raw as System.Collections.IList : null;
            for (int i = 0; i < TileStateCount; i++)
            {
                string value = rows != null && i < rows.Count ? rows[i] as string : null;
                result.Add(value == "PRIVATE" || value == "PUBLIC" || value == "COMMON" ? value : "NONE");
            }
            return result;
        }

        private static List<string> ReadStringList(IDictionary<string, object> fields, string key, int maxCount, int maxLength)
        {
            var result = new List<string>();
            object raw;
            if (!fields.TryGetValue(key, out raw)) return result;
            var rows = raw as System.Collections.IList;
            if (rows == null) return result;
            int start = Math.Max(0, rows.Count - maxCount);
            for (int i = start; i < rows.Count; i++)
            {
                string value = rows[i] as string;
                if (!string.IsNullOrWhiteSpace(value)) result.Add(Limit(value, maxLength, string.Empty));
            }
            return result;
        }

        private static string ReadString(IDictionary<string, object> fields, string key, string fallback)
        {
            object value;
            return fields.TryGetValue(key, out value) && value is string ? (string)value : fallback;
        }

        private static double ReadDouble(IDictionary<string, object> fields, string key, double fallback)
        {
            object value;
            if (!fields.TryGetValue(key, out value) || value == null) return fallback;
            try
            {
                var parsed = Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
                return double.IsNaN(parsed) || double.IsInfinity(parsed) ? fallback : parsed;
            }
            catch { return fallback; }
        }

        private static List<int> ReadIntList(IDictionary<string, object> fields, string key, int maxCount, int min, int max)
        {
            var result = new List<int>();
            object raw;
            if (!fields.TryGetValue(key, out raw)) return result;
            var rows = raw as System.Collections.IList;
            if (rows == null) return result;
            for (int i = 0; i < rows.Count && result.Count < maxCount; i++)
            {
                int value;
                try { value = Convert.ToInt32(rows[i]); }
                catch { continue; }
                if (value >= min && value <= max && !result.Contains(value)) result.Add(value);
            }
            return result;
        }

        private static List<int> SafeInts(IList<int> values, int maxCount, int min, int max)
        {
            var result = new List<int>();
            if (values == null) return result;
            foreach (var value in values)
            {
                if (value < min || value > max || result.Contains(value)) continue;
                result.Add(value);
                if (result.Count >= maxCount) break;
            }
            return result;
        }

        private static int ReadInt(IDictionary<string, object> fields, string key, int fallback)
        {
            object value;
            if (!fields.TryGetValue(key, out value) || value == null) return fallback;
            try { return Convert.ToInt32(value); }
            catch { return fallback; }
        }

        private static bool ReadBool(IDictionary<string, object> fields, string key, bool fallback)
        {
            object value;
            return fields.TryGetValue(key, out value) && value is bool ? (bool)value : fallback;
        }

        private static long ReadUnixMilliseconds(IDictionary<string, object> fields, string key)
        {
            object value;
            if (!fields.TryGetValue(key, out value) || value == null) return 0L;
            if (value is DateTimeOffset) return ((DateTimeOffset)value).ToUnixTimeMilliseconds();
            if (value is DateTime)
            {
                var dateTime = (DateTime)value;
                // Firestore timestamps represent UTC instants. Treat an unspecified
                // DateTime supplied by a provider adapter as UTC, not local wall time.
                if (dateTime.Kind == DateTimeKind.Unspecified)
                    dateTime = DateTime.SpecifyKind(dateTime, DateTimeKind.Utc);
                return new DateTimeOffset(dateTime).ToUnixTimeMilliseconds();
            }
            long milliseconds;
            return long.TryParse(value.ToString(), out milliseconds) ? milliseconds : 0L;
        }

        private static NetworkRoomStatus ParseStatus(string value)
        {
            switch (value)
            {
                case "PLAYING": return NetworkRoomStatus.Playing;
                case "FINISHED": return NetworkRoomStatus.Finished;
                default: return NetworkRoomStatus.Waiting;
            }
        }

        public static string ActionResultStatusToWire(NetworkActionResultStatus status)
        {
            switch (status)
            {
                case NetworkActionResultStatus.Pending: return "PENDING";
                case NetworkActionResultStatus.Accepted: return "ACCEPTED";
                case NetworkActionResultStatus.Rejected: return "REJECTED";
                default: throw new ArgumentOutOfRangeException(nameof(status));
            }
        }

        public static NetworkActionResultStatus ParseActionResultStatus(string value)
        {
            switch (value)
            {
                case "PENDING": return NetworkActionResultStatus.Pending;
                case "ACCEPTED": return NetworkActionResultStatus.Accepted;
                case "REJECTED": return NetworkActionResultStatus.Rejected;
                default: throw new FormatException("UNKNOWN_ACTION_RESULT_STATUS");
            }
        }

        /// <summary>
        /// Reads a completed action receipt. The original web host only flips
        /// processed=true, so both an eight-field legacy document and a
        /// ten-field document left at PENDING/empty by that host map to a
        /// generic accepted acknowledgement.
        /// </summary>
        public static bool TryReadCompletedActionResult(
            IDictionary<string, object> fields,
            out NetworkActionResultStatus status,
            out string code)
        {
            status = NetworkActionResultStatus.Pending;
            code = null;
            if (fields == null ||
                !fields.TryGetValue("processed", out object rawProcessed) ||
                !(rawProcessed is bool) || !(bool)rawProcessed)
                return false;

            bool hasStatus = fields.ContainsKey("resultStatus");
            bool hasCode = fields.ContainsKey("resultCode");
            if (!hasStatus && !hasCode)
            {
                status = NetworkActionResultStatus.Accepted;
                code = "LEGACY_ACK";
                return true;
            }
            if (hasStatus != hasCode ||
                !(fields["resultStatus"] is string) ||
                !(fields["resultCode"] is string))
                return false;

            string rawStatus = (string)fields["resultStatus"];
            string rawCode = (string)fields["resultCode"];
            if (rawCode.Length > 80) return false;

            try
            {
                status = ParseActionResultStatus(rawStatus);
            }
            catch (FormatException)
            {
                return false;
            }

            if (status == NetworkActionResultStatus.Pending &&
                rawCode == string.Empty)
            {
                status = NetworkActionResultStatus.Accepted;
                code = "LEGACY_ACK";
                return true;
            }

            if (status != NetworkActionResultStatus.Accepted &&
                status != NetworkActionResultStatus.Rejected)
                return false;

            code = rawCode;
            return true;
        }

        private static NetworkActionKind ParseActionKind(string value)
        {
            foreach (NetworkActionKind kind in Enum.GetValues(typeof(NetworkActionKind)))
                if (ActionKindToWire(kind) == value) return kind;
            return NetworkActionKind.Chat;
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

        private static double Clamp(double value, double min, double max)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return min;
            return value < min ? min : value > max ? max : value;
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
