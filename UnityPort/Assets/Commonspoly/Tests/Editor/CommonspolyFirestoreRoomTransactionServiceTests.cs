using System;
using System.Collections.Generic;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Networking;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyFirestoreRoomTransactionServiceTests
    {
        private sealed class FakeTransactionRunner : ICommonspolyFirestoreRoomTransactionRunner
        {
            public IDictionary<string, object> RoomFields;
            public IDictionary<string, object> LastUpdate;
            public string LastRoomId;
            public int Calls;
            public bool ThrowOnRun;

            public void RunRoomTransaction(
                string roomId,
                TryBuildFirestoreRoomUpdate buildUpdate,
                Action<bool, string> completed)
            {
                Calls++;
                LastRoomId = roomId;
                if (ThrowOnRun) throw new InvalidOperationException("offline");

                IDictionary<string, object> update;
                string rejection;
                bool built = buildUpdate(RoomFields, out update, out rejection);
                if (built)
                {
                    LastUpdate = update;
                    foreach (var pair in update)
                        RoomFields[pair.Key] = pair.Value == CommonspolyFirestoreServerTimestamp.Value
                            ? (object)DateTimeOffset.UtcNow
                            : pair.Value;
                }
                completed?.Invoke(built, rejection);
            }
        }

        private static NetworkRoomDescriptor CreateRoom(int version = 5)
        {
            return new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23",
                RoomCode = "ABCD23",
                HostUid = "host",
                Status = NetworkRoomStatus.Playing,
                StateVersion = version,
                Round = 1,
                ActivePlayerIndex = 0,
                MaxPlayers = 4,
                Difficulty = "EN_TRANSICION",
                RulesetMode = "EXPANDED",
                HostHeartbeatAtUnixMilliseconds = 1000,
                MemberUids = new List<string> { "host", "guest" },
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo
                    {
                        Uid = "host", DisplayAlias = "Host", CharacterId = "carolina",
                        Ready = true, IsHost = true
                    },
                    new NetworkMemberInfo
                    {
                        Uid = "guest", DisplayAlias = "Guest", CharacterId = "chelsea",
                        Ready = true, IsHost = false
                    }
                }
            };
        }

        private static NetworkGameSnapshot CreateSnapshot(NetworkRoomDescriptor room)
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 77u,
                Mode = GameMode.OnlineMultiplayer,
                PlayerCount = 2,
                SpeculatorCount = 1,
                Ruleset = RulesetMode.Expanded,
                SelectedCharacterIds = new List<string> { "carolina", "chelsea" }
            });
            return CommonspolySnapshotMapper.Create(state, room, room.StateVersion);
        }

        private static NetworkGameSnapshot CreateLaunchSnapshot(NetworkRoomDescriptor room)
        {
            GameState state;
            string rejection;
            if (!CommonspolyFirestoreRoomProvisioning.TryCreateLaunchGameState(
                room, 77u, out state, out rejection))
                throw new InvalidOperationException(rejection);
            return CommonspolySnapshotMapper.Create(state, room, room.StateVersion + 1);
        }

        private static IDictionary<string, object> CreateRoomDocument(
            NetworkRoomDescriptor room,
            NetworkGameSnapshot snapshot)
        {
            var fields = CommonspolyFirestoreWireMapper.ToCompleteRoomDocumentFields(room, snapshot);
            fields["hostHeartbeatAt"] = DateTimeOffset.FromUnixTimeMilliseconds(
                room.HostHeartbeatAtUnixMilliseconds);
            fields["createdAt"] = DateTimeOffset.FromUnixTimeMilliseconds(1);
            fields["updatedAt"] = DateTimeOffset.FromUnixTimeMilliseconds(1);
            return fields;
        }

        [Test]
        public void LaunchRoom_BuildsInitialPlayingSnapshotFromFreshWaitingDocument()
        {
            var room = CreateRoom();
            room.Status = NetworkRoomStatus.Waiting;
            room.Round = 1;
            room.StateVersion = 1;
            var snapshot = CreateLaunchSnapshot(room);
            var currentLobbySnapshot = CreateSnapshot(room);
            var runner = new FakeTransactionRunner
            {
                RoomFields = CreateRoomDocument(room, currentLobbySnapshot)
            };
            var service = new CommonspolyFirestoreRoomTransactionService(runner);
            bool success = false;
            string error = null;

            service.LaunchRoom(room.RoomId, "host", snapshot,
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsTrue(success, error);
            Assert.AreEqual("PLAYING", runner.LastUpdate["status"]);
            Assert.AreEqual(2, runner.LastUpdate["stateVersion"]);
            Assert.AreEqual(4, ((List<Dictionary<string, object>>)runner.LastUpdate["playersSummary"]).Count);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, runner.LastUpdate["hostHeartbeatAt"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, runner.LastUpdate["updatedAt"]);
        }

        [Test]
        public void LaunchRoom_AbortsWhenFreshRoomIsAlreadyPlayingOrSnapshotIsStale()
        {
            var room = CreateRoom();
            room.Status = NetworkRoomStatus.Waiting;
            room.Round = 1;
            room.StateVersion = 1;
            var snapshot = CreateLaunchSnapshot(room);
            var currentLobbySnapshot = CreateSnapshot(room);
            var runner = new FakeTransactionRunner
            {
                RoomFields = CreateRoomDocument(room, currentLobbySnapshot)
            };
            var service = new CommonspolyFirestoreRoomTransactionService(runner);
            bool success = true;
            string error = null;

            // A racing host start or server-side launch wins; this transaction cannot
            // perform a second transition against a fresh PLAYING room.
            runner.RoomFields["status"] = "PLAYING";
            service.LaunchRoom(room.RoomId, "host", snapshot,
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsFalse(success);
            Assert.AreEqual("ROOM_NOT_WAITING", error);
            Assert.IsNull(runner.LastUpdate);

            runner.RoomFields["status"] = "WAITING";
            snapshot.StateVersion++;
            success = true;
            service.LaunchRoom(room.RoomId, "host", snapshot,
                (ok, reason) => { success = ok; error = reason; });
            Assert.IsFalse(success);
            Assert.AreEqual("INVALID_INITIAL_LAUNCH_SNAPSHOT", error);
            Assert.IsNull(runner.LastUpdate);
        }

        [Test]
        public void PublishSnapshot_UsesFreshTransactionalRoomAndServerTimestampMarkers()
        {
            var room = CreateRoom();
            var snapshot = CreateSnapshot(room);
            snapshot.StateVersion = room.StateVersion + 1;
            var runner = new FakeTransactionRunner
            {
                RoomFields = CreateRoomDocument(room, CreateSnapshot(room))
            };
            var service = new CommonspolyFirestoreRoomTransactionService(runner);
            bool completed = false;
            bool success = false;
            string error = null;

            service.PublishSnapshot(room.RoomId, "host", snapshot,
                (ok, reason) => { completed = true; success = ok; error = reason; });

            Assert.IsTrue(completed);
            Assert.IsTrue(success, error);
            Assert.AreEqual(1, runner.Calls);
            Assert.AreEqual(room.RoomId, runner.LastRoomId);
            Assert.AreEqual(6, runner.LastUpdate["stateVersion"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, runner.LastUpdate["hostHeartbeatAt"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, runner.LastUpdate["updatedAt"]);
        }

        [Test]
        public void ReconcileMemberPresence_AtomicallyUpdatesSnapshotAndDisconnectedUidList()
        {
            var room = CreateRoom();
            var currentSnapshot = CreateSnapshot(room);
            var nextSnapshot = CreateSnapshot(room);
            nextSnapshot.StateVersion = room.StateVersion + 1;
            for (int i = 0; i < nextSnapshot.Players.Count; i++)
                if (nextSnapshot.Players[i].Id == "chelsea")
                    nextSnapshot.Players[i].Controller = "BOT";

            var runner = new FakeTransactionRunner
            {
                RoomFields = CreateRoomDocument(room, currentSnapshot)
            };
            var service = new CommonspolyFirestoreRoomTransactionService(runner);
            bool success = false;
            string error = null;

            service.ReconcileMemberPresence(
                room.RoomId, "host", nextSnapshot, new List<string> { "guest" },
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsTrue(success, error);
            Assert.AreEqual(6, runner.LastUpdate["stateVersion"]);
            CollectionAssert.AreEqual(
                new[] { "guest" }, (List<string>)runner.LastUpdate["disconnectedUids"]);
            var players = (List<Dictionary<string, object>>)runner.LastUpdate["playersSummary"];
            var guest = players.Find(item => (string)item["id"] == "chelsea");
            Assert.AreEqual("BOT", guest["controller"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value,
                runner.LastUpdate["hostHeartbeatAt"]);
        }

        [Test]
        public void PublishSnapshot_AbortsWhenFreshDocumentHasAdvancedVersion()
        {
            var room = CreateRoom();
            var stored = CreateSnapshot(room);
            stored.StateVersion = room.StateVersion + 1;
            var runner = new FakeTransactionRunner
            {
                RoomFields = CreateRoomDocument(room, stored)
            };
            var service = new CommonspolyFirestoreRoomTransactionService(runner);
            bool success = true;
            string error = null;

            service.PublishSnapshot(room.RoomId, "host", stored,
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsFalse(success);
            Assert.AreEqual("SNAPSHOT_VERSION_NOT_NEXT", error);
            Assert.IsNull(runner.LastUpdate);
        }

        [Test]
        public void SendHeartbeat_UsesCurrentAuthenticatedHostAndServerTimestamps()
        {
            var room = CreateRoom();
            var runner = new FakeTransactionRunner
            {
                RoomFields = CreateRoomDocument(room, CreateSnapshot(room))
            };
            var service = new CommonspolyFirestoreRoomTransactionService(runner);
            bool success = false;
            string error = null;

            service.SendHeartbeat(room.RoomId, "host",
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsTrue(success, error);
            CollectionAssert.AreEquivalent(
                new[] { "hostHeartbeatAt", "updatedAt" }, runner.LastUpdate.Keys);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, runner.LastUpdate["hostHeartbeatAt"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, runner.LastUpdate["updatedAt"]);
        }

        [Test]
        public void ClaimHost_BuildsWebCompatibleTakeoverFromCurrentDocument()
        {
            var room = CreateRoom();
            var snapshot = CreateSnapshot(room);
            snapshot.Players[0].Wellness = 16;
            var runner = new FakeTransactionRunner
            {
                RoomFields = CreateRoomDocument(room, snapshot)
            };
            var service = new CommonspolyFirestoreRoomTransactionService(runner);
            bool success = false;
            string error = null;

            service.ClaimHost(room.RoomId, "guest",
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsTrue(success, error);
            Assert.AreEqual(6, runner.LastUpdate["stateVersion"]);
            Assert.AreEqual("guest", runner.LastUpdate["hostUid"]);
            var players = (List<Dictionary<string, object>>)runner.LastUpdate["playersSummary"];
            Assert.AreEqual("BOT", players[0]["controller"]);
            Assert.AreEqual(16, players[0]["wellness"]);
        }

        [Test]
        public void ClaimHost_SupportsWaitingRoomWithOnlyTheCreatorPlayer()
        {
            var room = CreateRoom();
            room.Status = NetworkRoomStatus.Waiting;
            room.StateVersion = 1;
            room.Round = 1;
            var snapshot = CreateSnapshot(room);
            snapshot.Players.RemoveAt(1);
            var runner = new FakeTransactionRunner
            {
                RoomFields = CreateRoomDocument(room, snapshot)
            };
            var service = new CommonspolyFirestoreRoomTransactionService(runner);
            bool success = false;
            string error = null;

            service.ClaimHost(room.RoomId, "guest",
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsTrue(success, error);
            Assert.AreEqual("guest", runner.LastUpdate["hostUid"]);
            var players = (List<Dictionary<string, object>>)runner.LastUpdate["playersSummary"];
            Assert.AreEqual(1, players.Count);
            Assert.AreEqual("BOT", players[0]["controller"]);
        }

        [Test]
        public void ClaimHost_AbortsWhenTheLatestSnapshotIsMissingOrStale()
        {
            var room = CreateRoom();
            var snapshot = CreateSnapshot(room);
            var fields = CreateRoomDocument(room, snapshot);
            fields["stateVersion"] = room.StateVersion + 1;
            var runner = new FakeTransactionRunner { RoomFields = fields };
            var service = new CommonspolyFirestoreRoomTransactionService(runner);
            bool success = true;
            string error = null;

            service.ClaimHost(room.RoomId, "guest",
                (ok, reason) => { success = ok; error = reason; });

            Assert.IsFalse(success);
            Assert.AreEqual("HOST_CLAIM_SNAPSHOT_NOT_CURRENT", error);
            Assert.IsNull(runner.LastUpdate);
        }

        [Test]
        public void TransactionService_RejectsInvalidRoomAndReportsRunnerFailures()
        {
            var runner = new FakeTransactionRunner { RoomFields = new Dictionary<string, object>() };
            var service = new CommonspolyFirestoreRoomTransactionService(runner);
            bool success = true;
            string error = null;

            service.SendHeartbeat("bad-room", "host", (ok, reason) =>
            {
                success = ok;
                error = reason;
            });
            Assert.IsFalse(success);
            Assert.AreEqual("INVALID_ROOM_ID", error);
            Assert.AreEqual(0, runner.Calls);

            runner.ThrowOnRun = true;
            service.SendHeartbeat("room_ABCD23", "host", (ok, reason) =>
            {
                success = ok;
                error = reason;
            });
            Assert.IsFalse(success);
            StringAssert.Contains("FIRESTORE_TRANSACTION_FAILED", error);
        }
    }
}
