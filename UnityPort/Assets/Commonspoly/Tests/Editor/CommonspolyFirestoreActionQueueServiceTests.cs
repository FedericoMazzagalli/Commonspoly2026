using System;
using System.Collections.Generic;
using Commonspoly.Core.Networking;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyFirestoreActionQueueServiceTests
    {
        private sealed class FakeRunner : ICommonspolyFirestoreActionTransactionRunner
        {
            public IDictionary<string, object> RoomFields;
            public IDictionary<string, object> ActionFields;
            public IDictionary<string, object> LastCreate;
            public IDictionary<string, object> LastUpdate;
            public IDictionary<string, object> LastRoomUpdate;
            public int CreateCalls;
            public int CompleteCalls;
            public bool ThrowOnCreate;
            public bool ThrowOnComplete;

            public void CreateAction(
                string roomId,
                string actionId,
                TryBuildFirestoreActionCreate buildCreate,
                Action<bool, string> completed)
            {
                CreateCalls++;
                if (ThrowOnCreate) throw new InvalidOperationException("create offline");
                IDictionary<string, object> fields;
                string rejection;
                bool exists = ActionFields != null;
                if (!buildCreate(RoomFields, exists, out fields, out rejection))
                {
                    completed?.Invoke(false, rejection);
                    return;
                }
                LastCreate = fields;
                ActionFields = new Dictionary<string, object>(fields);
                completed?.Invoke(true, null);
            }

            public void MarkActionProcessed(
                string roomId,
                string actionId,
                NetworkActionResultStatus resultStatus,
                string resultCode,
                TryBuildFirestoreActionCompletion buildCompletion,
                Action<bool, string> completed)
            {
                CompleteCalls++;
                if (ThrowOnComplete) throw new InvalidOperationException("ack offline");
                IDictionary<string, object> fields;
                string rejection;
                if (!buildCompletion(RoomFields, ActionFields, resultStatus, resultCode,
                    out fields, out rejection))
                {
                    completed?.Invoke(false, rejection);
                    return;
                }
                LastUpdate = fields;
                foreach (var pair in fields)
                    ActionFields[pair.Key] = pair.Value;
                completed?.Invoke(true, null);
            }

            public void CommitAction(
                string roomId,
                string actionId,
                NetworkActionResultStatus resultStatus,
                string resultCode,
                NetworkGameSnapshot snapshot,
                IList<string> disconnectedUids,
                TryBuildFirestoreActionCommit buildCommit,
                Action<bool, string> completed)
            {
                CompleteCalls++;
                if (ThrowOnComplete) throw new InvalidOperationException("commit offline");

                IDictionary<string, object> roomPatch;
                IDictionary<string, object> actionPatch;
                string rejection;
                if (!buildCommit(RoomFields, ActionFields, resultStatus, resultCode,
                    snapshot, disconnectedUids, out roomPatch, out actionPatch, out rejection))
                {
                    completed?.Invoke(false, rejection);
                    return;
                }

                LastRoomUpdate = roomPatch;
                LastUpdate = actionPatch;
                if (roomPatch != null)
                    foreach (var pair in roomPatch)
                        RoomFields[pair.Key] = ReferenceEquals(
                            pair.Value, CommonspolyFirestoreServerTimestamp.Value)
                            ? (object)DateTimeOffset.FromUnixTimeMilliseconds(2000)
                            : pair.Value;
                if (actionPatch != null)
                    foreach (var pair in actionPatch)
                        ActionFields[pair.Key] = pair.Value;
                completed?.Invoke(true, null);
            }
        }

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
                Difficulty = "EN_TRANSICION",
                RulesetMode = "EXPANDED",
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

        private static IDictionary<string, object> RoomFields()
        {
            var room = CreateRoom();
            var state = new Commonspoly.Core.Rules.BasicGameRules().CreateNewGame(
                new Commonspoly.Core.Domain.NewGameConfig
                {
                    Seed = 77u,
                    Mode = Commonspoly.Core.Domain.GameMode.OnlineMultiplayer,
                    PlayerCount = 2,
                    SpeculatorCount = 1,
                    Ruleset = Commonspoly.Core.Domain.RulesetMode.Expanded,
                    SelectedCharacterIds = new List<string> { "carolina", "chelsea" }
                });
            var snapshot = CommonspolySnapshotMapper.Create(state, room, room.StateVersion);
            var fields = CommonspolyFirestoreWireMapper.ToCompleteRoomDocumentFields(room, snapshot);
            fields["hostHeartbeatAt"] = DateTimeOffset.FromUnixTimeMilliseconds(1000);
            fields["createdAt"] = DateTimeOffset.FromUnixTimeMilliseconds(1);
            fields["updatedAt"] = DateTimeOffset.FromUnixTimeMilliseconds(1);
            return fields;
        }

        [Test]
        public void Submit_CreatesActionWithServerTimestampAndFreshRoomAuthority()
        {
            var runner = new FakeRunner { RoomFields = RoomFields() };
            var service = new CommonspolyFirestoreActionQueueService(runner);
            bool success = false;
            string error = null;

            service.Submit("room_ABCD23", "guest", CreateAction(),
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsTrue(success, error);
            Assert.AreEqual(1, runner.CreateCalls);
            Assert.AreEqual("guest", runner.LastCreate["uid"]);
            Assert.AreEqual("host", runner.LastCreate["hostUid"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, runner.LastCreate["createdAt"]);
        }

        [Test]
        public void Submit_AbortsWhenActionDocumentAlreadyExists()
        {
            var runner = new FakeRunner
            {
                RoomFields = RoomFields(),
                ActionFields = new Dictionary<string, object>()
            };
            var service = new CommonspolyFirestoreActionQueueService(runner);
            bool success = true;
            string error = null;

            service.Submit("room_ABCD23", "guest", CreateAction(),
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsFalse(success);
            Assert.AreEqual("ACTION_ALREADY_EXISTS", error);
            Assert.IsNull(runner.LastCreate);
        }

        [Test]
        public void MarkProcessed_UpdatesOnlyProcessedField()
        {
            var create = new Dictionary<string, object>(CommonspolyFirestoreWireMapper.ToActionFields(CreateAction()));
            create["createdAt"] = DateTimeOffset.FromUnixTimeMilliseconds(1000);
            var runner = new FakeRunner { RoomFields = RoomFields(), ActionFields = create };
            var service = new CommonspolyFirestoreActionQueueService(runner);
            bool success = false;
            string error = null;

            service.MarkProcessed("room_ABCD23", "act_0123456789abcdef", "host",
                NetworkActionResultStatus.Accepted, "OK",
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsTrue(success, error);
            CollectionAssert.AreEquivalent(
                new[] { "processed", "resultStatus", "resultCode" }, runner.LastUpdate.Keys);
            Assert.AreEqual(true, runner.ActionFields["processed"]);
            Assert.AreEqual("ACCEPTED", runner.ActionFields["resultStatus"]);
            Assert.AreEqual("OK", runner.ActionFields["resultCode"]);
            CollectionAssert.AreEqual(
                new[] { "guest" }, (IList<string>)runner.RoomFields["disconnectedUids"]);
        }

        [Test]
        public void MarkProcessed_PersistsRejectedHostDecision()
        {
            var create = new Dictionary<string, object>(
                CommonspolyFirestoreWireMapper.ToActionFields(CreateAction()));
            create["createdAt"] = DateTimeOffset.FromUnixTimeMilliseconds(1000);
            var runner = new FakeRunner { RoomFields = RoomFields(), ActionFields = create };
            var service = new CommonspolyFirestoreActionQueueService(runner);
            bool success = false;
            string error = null;

            service.MarkProcessed("room_ABCD23", "act_0123456789abcdef", "host",
                NetworkActionResultStatus.Rejected, "NOT_LOCAL_PLAYER_TURN",
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsTrue(success, error);
            Assert.AreEqual(true, runner.ActionFields["processed"]);
            Assert.AreEqual("REJECTED", runner.ActionFields["resultStatus"]);
            Assert.AreEqual("NOT_LOCAL_PLAYER_TURN", runner.ActionFields["resultCode"]);
        }

        [Test]
        public void CommitProcessed_WritesSnapshotAndReceiptInOneTransactionAndRetriesIdempotently()
        {
            var room = CreateRoom();
            var state = new Commonspoly.Core.Rules.BasicGameRules().CreateNewGame(
                new Commonspoly.Core.Domain.NewGameConfig
                {
                    Seed = 91u,
                    Mode = Commonspoly.Core.Domain.GameMode.OnlineMultiplayer,
                    PlayerCount = 2,
                    SpeculatorCount = 1,
                    Ruleset = Commonspoly.Core.Domain.RulesetMode.Expanded,
                    SelectedCharacterIds = new List<string> { "carolina", "chelsea" }
                });
            var nextSnapshot = CommonspolySnapshotMapper.Create(state, room, room.StateVersion + 1);
            var action = new Dictionary<string, object>(
                CommonspolyFirestoreWireMapper.ToActionFields(CreateAction()));
            action["createdAt"] = DateTimeOffset.FromUnixTimeMilliseconds(1000);
            var runner = new FakeRunner
            {
                RoomFields = RoomFields(),
                ActionFields = action
            };
            var service = new CommonspolyFirestoreActionQueueService(runner);

            bool success = false;
            string error = null;
            service.CommitProcessed(
                "room_ABCD23", "act_0123456789abcdef", "host",
                NetworkActionResultStatus.Accepted, "OK", nextSnapshot, new List<string> { "guest" },
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsTrue(success, error);
            Assert.AreEqual(6, Convert.ToInt32(runner.RoomFields["stateVersion"]));
            Assert.AreEqual(true, runner.ActionFields["processed"]);
            Assert.AreEqual("ACCEPTED", runner.ActionFields["resultStatus"]);
            Assert.AreEqual("OK", runner.ActionFields["resultCode"]);
            Assert.IsNotNull(runner.LastRoomUpdate);
            Assert.IsNotNull(runner.LastUpdate);

            // Simulates a lost transaction response: the same receipt and target
            // version must be accepted as a no-op rather than applying either write twice.
            runner.LastRoomUpdate = null;
            runner.LastUpdate = null;
            success = false;
            error = null;
            service.CommitProcessed(
                "room_ABCD23", "act_0123456789abcdef", "host",
                NetworkActionResultStatus.Accepted, "OK", nextSnapshot, new List<string> { "guest" },
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsTrue(success, error);
            Assert.IsNotNull(runner.LastRoomUpdate);
            Assert.IsFalse(runner.LastRoomUpdate.ContainsKey("stateVersion"),
                "The already-committed room snapshot must not be advanced twice.");
            CollectionAssert.AreEqual(
                new[] { "guest" }, (IList<string>)runner.RoomFields["disconnectedUids"]);
            Assert.IsEmpty(runner.LastUpdate,
                "The identical receipt must be accepted without rewriting the action document.");
        }

        [Test]
        public void CommitProcessed_RejectsSnapshotThatDoesNotAdvanceExactlyOneVersion()
        {
            var room = CreateRoom();
            var state = new Commonspoly.Core.Rules.BasicGameRules().CreateNewGame(
                new Commonspoly.Core.Domain.NewGameConfig
                {
                    Seed = 92u,
                    Mode = Commonspoly.Core.Domain.GameMode.OnlineMultiplayer,
                    PlayerCount = 2,
                    SpeculatorCount = 1,
                    Ruleset = Commonspoly.Core.Domain.RulesetMode.Expanded,
                    SelectedCharacterIds = new List<string> { "carolina", "chelsea" }
                });
            var staleSnapshot = CommonspolySnapshotMapper.Create(
                state, room, room.StateVersion);
            var action = new Dictionary<string, object>(
                CommonspolyFirestoreWireMapper.ToActionFields(CreateAction()));
            action["createdAt"] = DateTimeOffset.FromUnixTimeMilliseconds(1000);
            var runner = new FakeRunner
            {
                RoomFields = RoomFields(),
                ActionFields = action
            };
            var service = new CommonspolyFirestoreActionQueueService(runner);
            bool success = true;
            string error = null;

            service.CommitProcessed(
                "room_ABCD23", "act_0123456789abcdef", "host",
                NetworkActionResultStatus.Accepted, "OK", staleSnapshot, null,
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsFalse(success);
            Assert.AreEqual("SNAPSHOT_VERSION_NOT_NEXT", error);
            Assert.IsFalse(Convert.ToBoolean(runner.ActionFields["processed"]),
                "A rejected snapshot must not leave an acknowledged action receipt.");
            Assert.IsNull(runner.LastRoomUpdate);
            Assert.IsNull(runner.LastUpdate);
        }

        [Test]
        public void QueueService_ReportsSynchronousTransactionRunnerFailures()
        {
            var runner = new FakeRunner
            {
                RoomFields = RoomFields(),
                ThrowOnCreate = true,
                ThrowOnComplete = true
            };
            var service = new CommonspolyFirestoreActionQueueService(runner);
            bool success = true;
            string error = null;

            service.Submit("room_ABCD23", "guest", CreateAction(),
                (ok, reason) => { success = ok; error = reason; });
            Assert.IsFalse(success);
            StringAssert.Contains("FIRESTORE_ACTION_CREATE_FAILED", error);

            success = true;
            error = null;
            service.MarkProcessed("room_ABCD23", "act_0123456789abcdef", "host",
                NetworkActionResultStatus.Accepted, "OK",
                (ok, reason) => { success = ok; error = reason; });
            Assert.IsFalse(success);
            StringAssert.Contains("FIRESTORE_ACTION_ACKNOWLEDGEMENT_FAILED", error);
        }

        [Test]
        public void MarkProcessed_RejectsGuestAndDoubleAcknowledgement()
        {
            var create = new Dictionary<string, object>(CommonspolyFirestoreWireMapper.ToActionFields(CreateAction()));
            create["createdAt"] = DateTimeOffset.FromUnixTimeMilliseconds(1000);
            var runner = new FakeRunner { RoomFields = RoomFields(), ActionFields = create };
            var service = new CommonspolyFirestoreActionQueueService(runner);
            bool success = true;
            string error = null;

            service.MarkProcessed("room_ABCD23", "act_0123456789abcdef", "guest",
                NetworkActionResultStatus.Accepted, "OK",
                (ok, reason) => { success = ok; error = reason; });
            Assert.IsFalse(success);
            Assert.AreEqual("HOST_ONLY", error);

            success = true;
            service.MarkProcessed("room_ABCD23", "act_0123456789abcdef", "host",
                NetworkActionResultStatus.Accepted, "OK",
                (ok, reason) => { success = ok; error = reason; });
            Assert.IsTrue(success, error);

            success = true;
            service.MarkProcessed("room_ABCD23", "act_0123456789abcdef", "host",
                NetworkActionResultStatus.Accepted, "OK",
                (ok, reason) => { success = ok; error = reason; });
            Assert.IsFalse(success);
            Assert.AreEqual("ACTION_ALREADY_PROCESSED", error);
        }
    }
}
