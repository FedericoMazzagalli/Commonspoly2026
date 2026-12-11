using System;
using System.Collections.Generic;
using Commonspoly.Core.Networking;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyFirestoreWireMapperTests
    {
        private static NetworkGameSnapshot Snapshot()
        {
            return new NetworkGameSnapshot
            {
                RoomId = "room_ABCD23",
                HostUid = "host-1",
                StateVersion = 9,
                Status = NetworkRoomStatus.Playing,
                Round = 3,
                ActivePlayerIndex = 1,
                Phase = "PLAYER_TURN_READY",
                CurrentDiceRoll = 4,
                ActiveModal = "NONE",
                WeatherMode = "RAIN",
                WeatherIntensityPercent = 75,
                Players = new List<NetworkPlayerSummary>
                {
                    new NetworkPlayerSummary
                    {
                        Id = "soraya", Name = "Soraya", Color = "#12ABEF",
                        Controller = "BOT", Care = 2, Occupy = 3, Share = 4, Regenerate = 5,
                        NeighborhoodReputation = 30, Wellness = 8, Legitimacy = 7,
                        Position = 11, IsDetained = true, DetentionRoundsLeft = 2,
                        InAgora = true, RoundsInAgora = 3
                    }
                },
                Speculators = new List<NetworkSpeculatorSummary>
                {
                    new NetworkSpeculatorSummary { Id = 2, Name = "Fondo", Position = 14, Color = "#AA2233" }
                },
                TileStates = new List<string> { "PRIVATE", "PUBLIC", "COMMON" }
            };
        }

        [Test]
        public void Snapshot_UsesOriginalFirestoreRoomFieldNamesAndValues()
        {
            var fields = CommonspolyFirestoreWireMapper.ToRoomSnapshotFields(Snapshot());

            Assert.AreEqual("host-1", fields["hostUid"]);
            Assert.AreEqual("PLAYING", fields["status"]);
            Assert.AreEqual(9, fields["stateVersion"]);
            Assert.AreEqual(3, fields["round"]);
            Assert.AreEqual(4, fields["currentDiceRoll"]);
            Assert.AreEqual(75, fields["weatherIntensityPct"]);
            Assert.IsTrue(fields.ContainsKey("playersSummary"));
            Assert.IsTrue(fields.ContainsKey("speculatorsSummary"));
            Assert.IsTrue(fields.ContainsKey("tileStates"));
            Assert.IsFalse(fields.ContainsKey("weatherIntensityPercent"));
            Assert.IsFalse(fields.ContainsKey("createdAt"));
            Assert.IsFalse(fields.ContainsKey("updatedAt"));
        }

        [Test]
        public void CompleteRoomDocument_ContainsAllFirestoreRequiredFieldsExceptServerTimestamps()
        {
            var room = new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23", RoomCode = "ABCD23", HostUid = "host-1",
                Status = NetworkRoomStatus.Waiting, IsPublic = true,
                Difficulty = "COMUNLANDIA", RulesetMode = "OFFICIAL",
                MaxPlayers = 4, StateVersion = 1, Round = 1, ActivePlayerIndex = 0,
                MemberUids = new List<string> { "host-1" },
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo { Uid = "host-1", DisplayAlias = "Host", CharacterId = "carolina", Ready = true, IsHost = true }
                }
            };
            var snapshot = Snapshot();
            snapshot.RoomId = room.RoomId;
            snapshot.HostUid = room.HostUid;
            snapshot.StateVersion = 1;
            snapshot.Status = NetworkRoomStatus.Playing;

            var fields = CommonspolyFirestoreWireMapper.ToCompleteRoomDocumentFields(room, snapshot);
            string[] required =
            {
                "roomCode", "hostUid", "status", "isPublic", "difficulty", "rulesetMode",
                "maxPlayers", "memberUids", "members", "disconnectedUids", "stateVersion",
                "phase", "round", "activePlayerIndex", "currentDiceRoll", "activeModal",
                "currentGlobalCardId", "currentSituationCardId", "weatherMode",
                "weatherIntensityPct", "activeCrisisId", "activeCrisisTurns", "activeDecisionId",
                "activeDecisionVotesCount", "recentChats", "playersSummary", "speculatorsSummary",
                "tileStates", "gameResult", "gameResultDetails"
            };

            foreach (string field in required) Assert.IsTrue(fields.ContainsKey(field), "Missing: " + field);
            Assert.AreEqual("WAITING", fields["status"]);
            Assert.IsFalse(fields.ContainsKey("hostHeartbeatAt"));
            Assert.IsFalse(fields.ContainsKey("createdAt"));
            Assert.IsFalse(fields.ContainsKey("updatedAt"));
            Assert.Throws<ArgumentException>(() =>
                CommonspolyFirestoreWireMapper.ToCompleteRoomDocumentFields(room,
                    new NetworkGameSnapshot { RoomId = "room_OTHER", HostUid = "host-1", StateVersion = 1 }));
            var missingRoster = Snapshot();
            missingRoster.RoomId = room.RoomId;
            missingRoster.HostUid = room.HostUid;
            missingRoster.Players.Clear();
            Assert.Throws<ArgumentException>(() =>
                CommonspolyFirestoreWireMapper.ToCompleteRoomDocumentFields(room, missingRoster));
        }

        [Test]
        public void Snapshot_MapsNestedPlayerSkillsAndTileStates()
        {
            var fields = CommonspolyFirestoreWireMapper.ToRoomSnapshotFields(Snapshot());
            var players = (List<Dictionary<string, object>>)fields["playersSummary"];
            var player = players[0];
            var skills = (Dictionary<string, object>)player["skills"];
            var tiles = (List<string>)fields["tileStates"];

            Assert.AreEqual("BOT", player["controller"]);
            Assert.AreEqual(5, skills["regenerate"]);
            Assert.AreEqual(20, player["neighborhoodReputation"]);
            Assert.AreEqual(true, player["isDetained"]);
            Assert.AreEqual(40, tiles.Count);
            Assert.AreEqual("PRIVATE", tiles[0]);
            Assert.AreEqual("PUBLIC", tiles[1]);
            Assert.AreEqual("COMMON", tiles[2]);
            Assert.AreEqual("NONE", tiles[39]);
        }

        [Test]
        public void Snapshot_RoundTripsReferendumTrustAndDynamicWeatherDetails()
        {
            var snapshot = Snapshot();
            snapshot.ActiveDecisionId = "nd_round_3";
            snapshot.ActiveDecisionVotesCount = 2;
            snapshot.HasActiveDecisionVoteDetails = true;
            snapshot.ActiveDecisionVoterIds = new List<string> { "soraya", "carolina" };
            snapshot.ActiveDecisionTrustAccumulated = 1.75;
            snapshot.ActiveDecisionRequiredTrust = 2.5;
            snapshot.HasActiveWeatherEventDetails = true;
            snapshot.ActiveWeatherEvent = new NetworkWeatherEventSummary
            {
                Id = "weather_heatwave_3_41",
                Kind = "HEATWAVE",
                WeatherType = "DROUGHT",
                Title = "Ola de Calor Urbano",
                Description = "Impacto térmico",
                AlertMessage = "Alerta de calor",
                AffectedTileIds = new List<int> { 2, 3, 4 },
                AffectedTileNames = new List<string> { "Hospital", "Centro", "Cooperativa" },
                AffectedGoodTypes = new List<string> { "URBAN", "HEALTH" },
                UnlockCostDelta = 2,
                ResourceYieldDelta = -1,
                TurnsRemaining = 2,
                TotalTurns = 3,
                Severity = "HAZARD",
                TriggeredAtRound = 2
            };
            snapshot.TurnsSinceLastWeatherEvent = 3;
            snapshot.LastWeatherKind = "SOLAR_BLOOM";
            snapshot.TurnsSinceLastCrisis = 2;
            snapshot.LastCrisisId = "crisis_water_stress";
            snapshot.WeatherEventFrequencyMultiplier = 1.4;
            snapshot.WeatherMinCooldownTurns = 4;

            var fields = CommonspolyFirestoreWireMapper.ToRoomSnapshotFields(snapshot);
            var restored = CommonspolyFirestoreWireMapper.FromRoomSnapshotFields(snapshot.RoomId, fields);

            Assert.IsTrue(restored.HasActiveDecisionVoteDetails);
            CollectionAssert.AreEqual(snapshot.ActiveDecisionVoterIds, restored.ActiveDecisionVoterIds);
            Assert.AreEqual(1.75, restored.ActiveDecisionTrustAccumulated, 0.0001);
            Assert.AreEqual(2.5, restored.ActiveDecisionRequiredTrust, 0.0001);
            Assert.IsTrue(restored.HasActiveWeatherEventDetails);
            Assert.AreEqual("weather_heatwave_3_41", restored.ActiveWeatherEvent.Id);
            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, restored.ActiveWeatherEvent.AffectedTileIds);
            CollectionAssert.AreEqual(new[] { "URBAN", "HEALTH" }, restored.ActiveWeatherEvent.AffectedGoodTypes);
            Assert.AreEqual(3, restored.TurnsSinceLastWeatherEvent);
            Assert.AreEqual("SOLAR_BLOOM", restored.LastWeatherKind);
            Assert.AreEqual("crisis_water_stress", restored.LastCrisisId);
            Assert.AreEqual(1.4, restored.WeatherEventFrequencyMultiplier, 0.0001);
            Assert.AreEqual(4, restored.WeatherMinCooldownTurns);
        }

        [Test]
        public void SnapshotReader_DefaultsExtendedDetailsForLegacyRoomDocuments()
        {
            var restored = CommonspolyFirestoreWireMapper.FromRoomSnapshotFields(
                "room_ABCD23",
                new Dictionary<string, object>
                {
                    { "activeDecisionId", "nd_legacy" },
                    { "activeDecisionVotesCount", 1 }
                });

            Assert.IsFalse(restored.HasActiveDecisionVoteDetails);
            Assert.AreEqual(0, restored.ActiveDecisionVoterIds.Count);
            Assert.IsFalse(restored.HasActiveWeatherEventDetails);
            Assert.IsNull(restored.ActiveWeatherEvent);
            Assert.AreEqual(2.0, restored.ActiveDecisionRequiredTrust, 0.0001);
            Assert.AreEqual(1.0, restored.WeatherEventFrequencyMultiplier, 0.0001);
        }

        [Test]
        public void Action_UsesOriginalActionDocumentSchema()
        {
            var action = new NetworkActionEnvelope
            {
                ActionId = "act_1", RoomId = "room_ABCD23", Uid = "guest-1",
                HostUid = "host-1", DisplayAlias = "Activista Uno",
                TargetRound = 2, Kind = NetworkActionKind.StayAgora, PayloadJson = ""
            };

            var fields = CommonspolyFirestoreWireMapper.ToActionFields(action);

            Assert.AreEqual("guest-1", fields["uid"]);
            Assert.AreEqual("host-1", fields["hostUid"]);
            Assert.AreEqual("Activista Uno", fields["displayAlias"]);
            Assert.AreEqual("STAY_AGORA", fields["actionType"]);
            Assert.AreEqual("", fields["payloadText"]);
            Assert.AreEqual(2, fields["targetRound"]);
            Assert.AreEqual(false, fields["processed"]);
            Assert.IsFalse(fields.ContainsKey("actionId"));
            Assert.IsFalse(fields.ContainsKey("createdAt"));
        }

        [Test]
        public void RoomDescriptor_MapsMembershipAndLobbyMetadata()
        {
            var fields = CommonspolyFirestoreWireMapper.ToRoomDescriptorFields(new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23", RoomCode = "ABCD23", HostUid = "host-1",
                Status = NetworkRoomStatus.Waiting, IsPublic = true,
                Difficulty = "COMUNLANDIA", RulesetMode = "OFFICIAL",
                MaxPlayers = 4, StateVersion = 1, Round = 1, ActivePlayerIndex = 0,
                MemberUids = new List<string> { "host-1", "guest-1" },
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo { Uid = "host-1", DisplayAlias = "Host", CharacterId = "carolina", Ready = true, IsHost = true },
                    new NetworkMemberInfo { Uid = "guest-1", DisplayAlias = "Guest", CharacterId = "soraya", Ready = false, IsHost = false }
                }
            });

            Assert.AreEqual("ABCD23", fields["roomCode"]);
            Assert.AreEqual("WAITING", fields["status"]);
            Assert.AreEqual("COMUNLANDIA", fields["difficulty"]);
            Assert.AreEqual("OFFICIAL", fields["rulesetMode"]);
            Assert.AreEqual(2, ((List<string>)fields["memberUids"]).Count);
            Assert.AreEqual(2, ((List<Dictionary<string, object>>)fields["members"]).Count);
            Assert.IsTrue((bool)fields["isPublic"]);
        }

        [Test]
        public void Member_MapsOnlyTheFiveOriginalMemberFields()
        {
            var fields = CommonspolyFirestoreWireMapper.ToMemberFields(new NetworkMemberInfo
            {
                Uid = "user-1", DisplayAlias = "Federico", CharacterId = "marcos",
                Ready = true, IsHost = true, Connected = false, LastSeenAtUnixMilliseconds = 123
            });

            Assert.AreEqual(5, fields.Count);
            Assert.AreEqual("user-1", fields["uid"]);
            Assert.AreEqual(true, fields["ready"]);
            Assert.IsFalse(fields.ContainsKey("connected"));
        }

        [Test]
        public void WireMapper_NormalizesEnumValuesToFirestoreSecurityAllowlists()
        {
            var snapshot = Snapshot();
            snapshot.WeatherMode = "DROUGHT";
            snapshot.GameResult = "UNKNOWN";

            var snapshotFields = CommonspolyFirestoreWireMapper.ToRoomSnapshotFields(snapshot);
            Assert.AreEqual("AUTO", snapshotFields["weatherMode"]);
            Assert.AreEqual("NONE", snapshotFields["gameResult"]);

            var roomFields = CommonspolyFirestoreWireMapper.ToRoomDescriptorFields(
                new NetworkRoomDescriptor
                {
                    RoomId = "room_ABCD23",
                    HostUid = "host-1",
                    Difficulty = "UNSUPPORTED",
                    RulesetMode = "CUSTOM"
                });
            Assert.AreEqual("EN_TRANSICION", roomFields["difficulty"]);
            Assert.AreEqual("EXPANDED", roomFields["rulesetMode"]);
        }

        [Test]
        public void CompleteRoomDocument_RejectsMemberRecordsThatDoNotMatchUidOrder()
        {
            var room = new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23", RoomCode = "ABCD23", HostUid = "host-1",
                Status = NetworkRoomStatus.Waiting, MaxPlayers = 4,
                MemberUids = new List<string> { "host-1", "guest-1" },
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo { Uid = "guest-1" },
                    new NetworkMemberInfo { Uid = "host-1" }
                }
            };
            var snapshot = Snapshot();
            snapshot.RoomId = room.RoomId;
            snapshot.HostUid = room.HostUid;

            Assert.Throws<ArgumentException>(() =>
                CommonspolyFirestoreWireMapper.ToCompleteRoomDocumentFields(room, snapshot));
        }

        [Test]
        public void CompleteRoomDocument_RejectsHostOutsideMembershipAndInvalidCapacity()
        {
            var room = new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23", RoomCode = "ABCD23", HostUid = "host-1",
                Status = NetworkRoomStatus.Waiting, MaxPlayers = 2,
                MemberUids = new List<string> { "guest-1" },
                Members = new List<NetworkMemberInfo> { new NetworkMemberInfo { Uid = "guest-1" } }
            };
            var snapshot = Snapshot();
            snapshot.RoomId = room.RoomId;
            snapshot.HostUid = room.HostUid;

            Assert.Throws<ArgumentException>(() =>
                CommonspolyFirestoreWireMapper.ToCompleteRoomDocumentFields(room, snapshot));

            room.MemberUids[0] = "host-1";
            room.Members[0].Uid = "host-1";
            room.MaxPlayers = 1;
            Assert.Throws<ArgumentException>(() =>
                CommonspolyFirestoreWireMapper.ToCompleteRoomDocumentFields(room, snapshot));
        }

        [Test]
        public void FirestoreReaders_RoundTripSnapshotAndRoomDescriptor()
        {
            var room = new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23", RoomCode = "ABCD23", HostUid = "host-1",
                Status = NetworkRoomStatus.Playing, IsPublic = true,
                Difficulty = "COMUNLANDIA", RulesetMode = "OFFICIAL", MaxPlayers = 4,
                StateVersion = 7, Round = 3, ActivePlayerIndex = 1,
                MemberUids = new List<string> { "host-1" },
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo { Uid = "host-1", DisplayAlias = "Host", CharacterId = "carolina", Ready = true, IsHost = true }
                }
            };
            var snapshot = Snapshot();
            snapshot.RoomId = room.RoomId;
            snapshot.HostUid = room.HostUid;

            var roomRead = CommonspolyFirestoreWireMapper.FromRoomDescriptorFields(
                room.RoomId, CommonspolyFirestoreWireMapper.ToRoomDescriptorFields(room));
            var snapshotRead = CommonspolyFirestoreWireMapper.FromRoomSnapshotFields(
                snapshot.RoomId, CommonspolyFirestoreWireMapper.ToRoomSnapshotFields(snapshot));

            Assert.AreEqual(room.RoomCode, roomRead.RoomCode);
            Assert.AreEqual(room.HostUid, roomRead.HostUid);
            Assert.AreEqual(room.MemberUids[0], roomRead.Members[0].Uid);
            Assert.AreEqual(snapshot.StateVersion, snapshotRead.StateVersion);
            Assert.AreEqual(snapshot.Players[0].Name, snapshotRead.Players[0].Name);
            Assert.AreEqual(snapshot.Players[0].Regenerate, snapshotRead.Players[0].Regenerate);
            Assert.AreEqual("COMMON", snapshotRead.TileStates[2]);
            Assert.AreEqual(40, snapshotRead.TileStates.Count);
        }

        [Test]
        public void RoomDescriptorReader_RestoresUtcHostHeartbeatForMigration()
        {
            const long expectedMilliseconds = 1760000000123L;
            var fields = new Dictionary<string, object>
            {
                { "hostHeartbeatAt", DateTimeOffset.FromUnixTimeMilliseconds(expectedMilliseconds) }
            };

            var room = CommonspolyFirestoreWireMapper.FromRoomDescriptorFields("room_ABCD23", fields);
            Assert.AreEqual(expectedMilliseconds, room.HostHeartbeatAtUnixMilliseconds);

            fields["hostHeartbeatAt"] = DateTime.SpecifyKind(
                DateTimeOffset.FromUnixTimeMilliseconds(expectedMilliseconds).UtcDateTime,
                DateTimeKind.Unspecified);
            room = CommonspolyFirestoreWireMapper.FromRoomDescriptorFields("room_ABCD23", fields);
            Assert.AreEqual(expectedMilliseconds, room.HostHeartbeatAtUnixMilliseconds);

            fields["hostHeartbeatAt"] = expectedMilliseconds;
            room = CommonspolyFirestoreWireMapper.FromRoomDescriptorFields("room_ABCD23", fields);
            Assert.AreEqual(expectedMilliseconds, room.HostHeartbeatAtUnixMilliseconds);
        }

        [Test]
        public void FirestoreActionReader_UsesDocumentIdAndParsesKnownActionKind()
        {
            var fields = new Dictionary<string, object>
            {
                { "uid", "guest-1" }, { "hostUid", "host-1" },
                { "displayAlias", "Invitada" }, { "actionType", "STAY_AGORA" },
                { "payloadText", "" }, { "targetRound", 4 }, { "processed", true },
                { "createdAt", 123456789L }
            };

            var action = CommonspolyFirestoreWireMapper.FromActionFields("action-42", fields);

            Assert.AreEqual("action-42", action.ActionId);
            Assert.AreEqual("guest-1", action.Uid);
            Assert.AreEqual(NetworkActionKind.StayAgora, action.Kind);
            Assert.AreEqual(4, action.TargetRound);
            Assert.IsTrue(action.Processed);
            Assert.AreEqual(123456789L, action.CreatedAtUnixMilliseconds);
        }

        [Test]
        public void FirestoreReaders_UseSafeDefaultsForUnknownEnumsAndMissingFields()
        {
            var snapshot = CommonspolyFirestoreWireMapper.FromRoomSnapshotFields(
                "room_ABCD23", new Dictionary<string, object>
                {
                    { "status", "UNKNOWN" }, { "weatherMode", "DROUGHT" },
                    { "gameResult", "NOT_A_RESULT" }
                });
            var action = CommonspolyFirestoreWireMapper.FromActionFields(
                "action-1", new Dictionary<string, object> { { "actionType", "NOT_ALLOWED" } });

            Assert.AreEqual(NetworkRoomStatus.Waiting, snapshot.Status);
            Assert.AreEqual("AUTO", snapshot.WeatherMode);
            Assert.AreEqual("NONE", snapshot.GameResult);
            Assert.AreEqual(NetworkActionKind.Chat, action.Kind);
            Assert.AreEqual(1, snapshot.Round);
            Assert.AreEqual("PLAYER_TURN_READY", snapshot.Phase);
        }

        [Test]
        public void FirestoreSnapshotReader_AlwaysRestoresFortyValidatedTileStates()
        {
            var snapshot = CommonspolyFirestoreWireMapper.FromRoomSnapshotFields(
                "room_ABCD23", new Dictionary<string, object>
                {
                    { "tileStates", new List<object> { "PRIVATE", "BROKEN", "COMMON" } }
                });

            Assert.AreEqual(40, snapshot.TileStates.Count);
            Assert.AreEqual("PRIVATE", snapshot.TileStates[0]);
            Assert.AreEqual("NONE", snapshot.TileStates[1]);
            Assert.AreEqual("COMMON", snapshot.TileStates[2]);
            Assert.AreEqual("NONE", snapshot.TileStates[39]);
        }

        [Test]
        public void SkipDetentionRescueAction_RoundTripsThroughFirestoreWireName()
        {
            Assert.AreEqual("SKIP_DETENTION_RESCUE",
                CommonspolyFirestoreWireMapper.ActionKindToWire(
                    NetworkActionKind.SkipDetentionRescue));

            var fields = new Dictionary<string, object>
            {
                { "actionType", "SKIP_DETENTION_RESCUE" },
                { "uid", "guest-1" },
                { "hostUid", "host-1" },
                { "displayAlias", "Invitada" },
                { "payloadText", "" },
                { "targetRound", 2 },
                { "processed", false }
            };
            var action = CommonspolyFirestoreWireMapper.FromActionFields("action-43", fields);

            Assert.AreEqual(NetworkActionKind.SkipDetentionRescue, action.Kind);
            Assert.AreEqual("action-43", action.ActionId);
        }

        [Test]
        public void ActionReceiptFields_RoundTripWithInitialPendingAndFinalRejectedStates()
        {
            var pending = CommonspolyFirestoreWireMapper.ToActionFields(new NetworkActionEnvelope
            {
                ActionId = "act_receipt_1",
                Uid = "guest",
                HostUid = "host",
                DisplayAlias = "Invitada",
                Kind = NetworkActionKind.RollDice,
                PayloadJson = string.Empty,
                TargetRound = 2
            });

            Assert.AreEqual("PENDING", pending["resultStatus"]);
            Assert.AreEqual(string.Empty, pending["resultCode"]);
            Assert.AreEqual(10, pending.Count);

            pending["processed"] = true;
            pending["resultStatus"] = "REJECTED";
            pending["resultCode"] = "NOT_LOCAL_PLAYER_TURN";
            var parsed = CommonspolyFirestoreWireMapper.FromActionFields(
                "act_receipt_1", pending);

            Assert.IsTrue(parsed.Processed);
            Assert.AreEqual(NetworkActionResultStatus.Rejected, parsed.ResultStatus);
            Assert.AreEqual("NOT_LOCAL_PLAYER_TURN", parsed.ResultCode);
        }

        [Test]
        public void CompletedActionResultReader_MapsLegacyAndExplicitReceipts()
        {
            NetworkActionResultStatus status;
            string code;

            var legacyWebAck = new Dictionary<string, object>
            {
                { "processed", true }
            };
            Assert.IsTrue(CommonspolyFirestoreWireMapper.TryReadCompletedActionResult(
                legacyWebAck, out status, out code));
            Assert.AreEqual(NetworkActionResultStatus.Accepted, status);
            Assert.AreEqual("LEGACY_ACK", code);

            var legacyHostAckOnNewDocument = new Dictionary<string, object>
            {
                { "processed", true },
                { "resultStatus", "PENDING" },
                { "resultCode", string.Empty }
            };
            Assert.IsTrue(CommonspolyFirestoreWireMapper.TryReadCompletedActionResult(
                legacyHostAckOnNewDocument, out status, out code));
            Assert.AreEqual(NetworkActionResultStatus.Accepted, status);
            Assert.AreEqual("LEGACY_ACK", code);

            var explicitRejection = new Dictionary<string, object>
            {
                { "processed", true },
                { "resultStatus", "REJECTED" },
                { "resultCode", "TURN_NOT_READY" }
            };
            Assert.IsTrue(CommonspolyFirestoreWireMapper.TryReadCompletedActionResult(
                explicitRejection, out status, out code));
            Assert.AreEqual(NetworkActionResultStatus.Rejected, status);
            Assert.AreEqual("TURN_NOT_READY", code);

            explicitRejection["resultCode"] = new string('x', 81);
            Assert.IsFalse(CommonspolyFirestoreWireMapper.TryReadCompletedActionResult(
                explicitRejection, out status, out code));
        }

        [Test]
        public void Action_RejectsPayloadOverOriginalLimitAndMissingIdentity()
        {
            var action = new NetworkActionEnvelope
            {
                ActionId = "act_1", Uid = "guest", HostUid = "host",
                PayloadJson = new string('x', 181)
            };
            Assert.Throws<ArgumentException>(() => CommonspolyFirestoreWireMapper.ToActionFields(action));
            action.PayloadJson = "";
            action.Uid = "";
            Assert.Throws<ArgumentException>(() => CommonspolyFirestoreWireMapper.ToActionFields(action));
        }
    }
}
