using System;
using System.Collections.Generic;
using Commonspoly.Core.Networking;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyFirestoreActionMutationsTests
    {
        private static NetworkRoomDescriptor CreateRoom()
        {
            return new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23",
                RoomCode = "ABCD23",
                HostUid = "host",
                Status = NetworkRoomStatus.Playing,
                StateVersion = 5,
                Round = 2,
                ActivePlayerIndex = 0,
                MaxPlayers = 4,
                MemberUids = new List<string> { "host", "guest" },
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo { Uid = "host", DisplayAlias = "Host", CharacterId = "carolina", IsHost = true },
                    new NetworkMemberInfo { Uid = "guest", DisplayAlias = "Guest", CharacterId = "chelsea" }
                }
            };
        }

        private static NetworkActionEnvelope CreateAction()
        {
            return new NetworkActionEnvelope
            {
                ActionId = "act_0123456789abcdef",
                RoomId = "room_ABCD23",
                Uid = "guest",
                HostUid = "host",
                DisplayAlias = "Guest",
                TargetRound = 2,
                Kind = NetworkActionKind.RollDice,
                PayloadJson = string.Empty
            };
        }

        private static IDictionary<string, object> ActionFields(bool processed = false)
        {
            var fields = CommonspolyFirestoreWireMapper.ToActionFields(CreateAction());
            fields["createdAt"] = DateTimeOffset.FromUnixTimeMilliseconds(1234);
            fields["processed"] = processed;
            return fields;
        }

        [Test]
        public void Create_UsesExactWebSchemaAndServerTimestamp()
        {
            Dictionary<string, object> fields;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreActionMutations.TryBuildCreate(
                CreateRoom(), CreateAction(), "guest", false, out fields, out rejection), rejection);

            CollectionAssert.AreEquivalent(new[]
            {
                "uid", "hostUid", "displayAlias", "actionType",
                "payloadText", "targetRound", "processed", "createdAt",
                "resultStatus", "resultCode"
            }, fields.Keys);
            Assert.AreEqual("guest", fields["uid"]);
            Assert.AreEqual("host", fields["hostUid"]);
            Assert.AreEqual("ROLL_DICE", fields["actionType"]);
            Assert.AreEqual(false, fields["processed"]);
            Assert.AreEqual("PENDING", fields["resultStatus"]);
            Assert.AreEqual(string.Empty, fields["resultCode"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["createdAt"]);
        }

        [Test]
        public void Create_RejectsDuplicateIdsWrongMemberHostAliasAndRound()
        {
            var room = CreateRoom();
            var action = CreateAction();
            Dictionary<string, object> fields;
            string rejection;

            Assert.IsFalse(CommonspolyFirestoreActionMutations.TryBuildCreate(
                room, action, "guest", true, out fields, out rejection));
            Assert.AreEqual("ACTION_ALREADY_EXISTS", rejection);

            action.Uid = "stranger";
            Assert.IsFalse(CommonspolyFirestoreActionMutations.TryBuildCreate(
                room, action, "guest", false, out fields, out rejection));
            Assert.AreEqual("ACTION_UID_MUST_BE_ROOM_MEMBER", rejection);

            action = CreateAction();
            action.HostUid = "former-host";
            Assert.IsFalse(CommonspolyFirestoreActionMutations.TryBuildCreate(
                room, action, "guest", false, out fields, out rejection));
            Assert.AreEqual("ACTION_HOST_EPOCH_MISMATCH", rejection);

            action = CreateAction();
            action.DisplayAlias = "Spoof";
            Assert.IsFalse(CommonspolyFirestoreActionMutations.TryBuildCreate(
                room, action, "guest", false, out fields, out rejection));
            Assert.AreEqual("DISPLAY_ALIAS_MISMATCH", rejection);

            action = CreateAction();
            action.TargetRound = 1;
            Assert.IsFalse(CommonspolyFirestoreActionMutations.TryBuildCreate(
                room, action, "guest", false, out fields, out rejection));
            Assert.AreEqual("ACTION_ROUND_MISMATCH", rejection);
        }

        [Test]
        public void Create_RejectsLobbyOversizedPayloadAndInvalidActionId()
        {
            var room = CreateRoom();
            var action = CreateAction();
            Dictionary<string, object> fields;
            string rejection;

            room.Status = NetworkRoomStatus.Waiting;
            Assert.IsFalse(CommonspolyFirestoreActionMutations.TryBuildCreate(
                room, action, "guest", false, out fields, out rejection));
            Assert.AreEqual("ROOM_NOT_PLAYING", rejection);

            room.Status = NetworkRoomStatus.Playing;
            action.PayloadJson = new string('x', 181);
            Assert.IsFalse(CommonspolyFirestoreActionMutations.TryBuildCreate(
                room, action, "guest", false, out fields, out rejection));
            Assert.AreEqual("INVALID_ACTION_PAYLOAD", rejection);

            action = CreateAction();
            action.ActionId = "not valid";
            Assert.IsFalse(CommonspolyFirestoreActionMutations.TryBuildCreate(
                room, action, "guest", false, out fields, out rejection));
            Assert.AreEqual("INVALID_ACTION_ID", rejection);
        }

        [Test]
        public void MarkProcessed_OnlyChangesProcessedFlagForCurrentHost()
        {
            var room = CreateRoom();
            var source = ActionFields();
            Dictionary<string, object> fields;
            string rejection;

            Assert.IsTrue(CommonspolyFirestoreActionMutations.TryBuildMarkProcessed(
                room, "act_0123456789abcdef", source, "host",
                NetworkActionResultStatus.Accepted, "OK", out fields, out rejection), rejection);
            CollectionAssert.AreEquivalent(new[] { "processed", "resultStatus", "resultCode" }, fields.Keys);
            Assert.AreEqual(true, fields["processed"]);
            Assert.AreEqual("ACCEPTED", fields["resultStatus"]);
            Assert.AreEqual("OK", fields["resultCode"]);
        }

        [Test]
        public void MarkProcessed_CanPersistRejectedResultWithSafeCode()
        {
            var room = CreateRoom();
            var source = ActionFields();
            Dictionary<string, object> fields;
            string rejection;

            Assert.IsTrue(CommonspolyFirestoreActionMutations.TryBuildMarkProcessed(
                room, "act_0123456789abcdef", source, "host",
                NetworkActionResultStatus.Rejected, "NOT_LOCAL_PLAYER_TURN: details are not exposed",
                out fields, out rejection), rejection);

            CollectionAssert.AreEquivalent(
                new[] { "processed", "resultStatus", "resultCode" }, fields.Keys);
            Assert.AreEqual(true, fields["processed"]);
            Assert.AreEqual("REJECTED", fields["resultStatus"]);
            Assert.AreEqual("NOT_LOCAL_PLAYER_TURN", fields["resultCode"]);
        }

        [Test]
        public void MarkProcessed_UpgradesLegacyEightFieldWebActionWithReceipt()
        {
            var room = CreateRoom();
            var legacyFields = ActionFields();
            legacyFields.Remove("resultStatus");
            legacyFields.Remove("resultCode");

            Dictionary<string, object> fields;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreActionMutations.TryBuildMarkProcessed(
                room, "act_0123456789abcdef", legacyFields, "host",
                NetworkActionResultStatus.Accepted, "OK", out fields, out rejection), rejection);

            CollectionAssert.AreEquivalent(
                new[] { "processed", "resultStatus", "resultCode" }, fields.Keys);
            Assert.AreEqual(true, fields["processed"]);
            Assert.AreEqual("ACCEPTED", fields["resultStatus"]);
            Assert.AreEqual("OK", fields["resultCode"]);
        }

        [Test]
        public void MarkProcessed_IsIdempotentWhenTheSameReceiptWasAlreadyCommitted()
        {
            var room = CreateRoom();
            var source = ActionFields(true);
            source["resultStatus"] = "ACCEPTED";
            source["resultCode"] = "OK";

            Dictionary<string, object> fields;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreActionMutations.TryBuildMarkProcessed(
                room, "act_0123456789abcdef", source, "host",
                NetworkActionResultStatus.Accepted, "OK", out fields, out rejection), rejection);
            Assert.IsNotNull(fields);
            Assert.IsEmpty(fields,
                "A duplicate callback after a successful transaction must be a no-op success.");

            Assert.IsFalse(CommonspolyFirestoreActionMutations.TryBuildMarkProcessed(
                room, "act_0123456789abcdef", source, "host",
                NetworkActionResultStatus.Rejected, "ACTION_REJECTED",
                out fields, out rejection));
            Assert.AreEqual("ACTION_ALREADY_PROCESSED", rejection);
        }

        [Test]
        public void MarkProcessed_RejectsGuestMissingMalformedAndAlreadyProcessedAction()
        {
            var room = CreateRoom();
            var source = ActionFields();
            Dictionary<string, object> fields;
            string rejection;

            Assert.IsFalse(CommonspolyFirestoreActionMutations.TryBuildMarkProcessed(
                room, "act_0123456789abcdef", source, "guest",
                NetworkActionResultStatus.Accepted, "OK", out fields, out rejection));
            Assert.AreEqual("HOST_ONLY", rejection);

            Assert.IsFalse(CommonspolyFirestoreActionMutations.TryBuildMarkProcessed(
                room, "act_0123456789abcdef", null, "host",
                NetworkActionResultStatus.Accepted, "OK", out fields, out rejection));
            Assert.AreEqual("ACTION_DOCUMENT_MISSING", rejection);

            Assert.IsFalse(CommonspolyFirestoreActionMutations.TryBuildMarkProcessed(
                room, "act_0123456789abcdef", ActionFields(true), "host",
                NetworkActionResultStatus.Accepted, "OK", out fields, out rejection));
            Assert.AreEqual("ACTION_ALREADY_PROCESSED", rejection);

            source.Remove("createdAt");
            Assert.IsFalse(CommonspolyFirestoreActionMutations.TryBuildMarkProcessed(
                room, "act_0123456789abcdef", source, "host",
                NetworkActionResultStatus.Accepted, "OK", out fields, out rejection));
            Assert.AreEqual("INVALID_ACTION_DOCUMENT_SCHEMA", rejection);
        }

        [Test]
        public void MarkProcessed_CanDrainOldEpochActionWithoutChangingItsPayload()
        {
            var room = CreateRoom();
            var source = ActionFields();
            source["hostUid"] = "old-host";
            source["targetRound"] = 1;
            Dictionary<string, object> fields;
            string rejection;

            Assert.IsTrue(CommonspolyFirestoreActionMutations.TryBuildMarkProcessed(
                room, "act_0123456789abcdef", source, "host",
                NetworkActionResultStatus.Accepted, "OK", out fields, out rejection), rejection);
            CollectionAssert.AreEquivalent(new[] { "processed", "resultStatus", "resultCode" }, fields.Keys);
        }
    }
}
