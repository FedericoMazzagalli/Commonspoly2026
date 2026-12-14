using System;
using System.Collections.Generic;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Networking;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyFirestoreRoomMutationsTests
    {
        private static NetworkRoomDescriptor Room()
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

        private static NetworkGameSnapshot Snapshot(NetworkRoomDescriptor room)
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 77u,
                Mode = GameMode.OnlineMultiplayer,
                PlayerCount = 2,
                SpeculatorCount = 0,
                Ruleset = RulesetMode.Expanded,
                SelectedCharacterIds = new List<string> { "carolina", "chelsea" }
            });
            return CommonspolySnapshotMapper.Create(state, room, room.StateVersion);
        }

        private static NetworkGameSnapshot LaunchSnapshot(NetworkRoomDescriptor room)
        {
            GameState state;
            string rejection;
            if (!CommonspolyFirestoreRoomProvisioning.TryCreateLaunchGameState(
                room, 77u, out state, out rejection))
                throw new InvalidOperationException(rejection);
            return CommonspolySnapshotMapper.Create(state, room, room.StateVersion + 1);
        }

        [Test]
        public void LaunchRoomUpdate_AtomicallyStartsMatchWithServerTimestamps()
        {
            var room = Room();
            room.Status = NetworkRoomStatus.Waiting;
            room.Round = 1;
            room.StateVersion = 5;
            var snapshot = LaunchSnapshot(room);

            Dictionary<string, object> fields;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreRoomMutations.TryBuildLaunchRoomUpdate(
                room, snapshot, "host", out fields, out rejection), rejection);

            Assert.AreEqual("PLAYING", fields["status"]);
            Assert.AreEqual("host", fields["hostUid"]);
            Assert.AreEqual(6, fields["stateVersion"]);
            Assert.AreEqual(1, fields["round"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["hostHeartbeatAt"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["updatedAt"]);
            Assert.AreEqual(4, ((List<Dictionary<string, object>>)fields["playersSummary"]).Count);
            Assert.AreEqual(40, ((List<string>)fields["tileStates"]).Count);
        }

        [Test]
        public void LaunchRoomUpdate_RejectsWrongHostWrongStateAndStaleOrMismatchedRoster()
        {
            var room = Room();
            room.Status = NetworkRoomStatus.Waiting;
            room.Round = 1;
            room.StateVersion = 5;
            var snapshot = LaunchSnapshot(room);

            Dictionary<string, object> fields;
            string rejection;
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildLaunchRoomUpdate(
                room, snapshot, "guest", out fields, out rejection));
            Assert.AreEqual("HOST_UID_MISMATCH", rejection);

            room.Status = NetworkRoomStatus.Playing;
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildLaunchRoomUpdate(
                room, snapshot, "host", out fields, out rejection));
            Assert.AreEqual("ROOM_NOT_WAITING", rejection);

            room.Status = NetworkRoomStatus.Waiting;
            snapshot.StateVersion--;
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildLaunchRoomUpdate(
                room, snapshot, "host", out fields, out rejection));
            Assert.AreEqual("INVALID_INITIAL_LAUNCH_SNAPSHOT", rejection);

            snapshot = LaunchSnapshot(room);
            snapshot.Players[0].Controller = "BOT";
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildLaunchRoomUpdate(
                room, snapshot, "host", out fields, out rejection));
            Assert.AreEqual("LAUNCH_ROOM_MEMBER_NOT_HUMAN", rejection);

            snapshot = LaunchSnapshot(room);
            snapshot.Phase = "SETUP";
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildLaunchRoomUpdate(
                room, snapshot, "host", out fields, out rejection));
            Assert.AreEqual("INVALID_INITIAL_LAUNCH_SNAPSHOT", rejection);

            snapshot = LaunchSnapshot(room);
            snapshot.Players[2].Id = "invented_character";
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildLaunchRoomUpdate(
                room, snapshot, "host", out fields, out rejection));
            Assert.AreEqual("INVALID_LAUNCH_PLAYER_ROSTER", rejection);

            snapshot = LaunchSnapshot(room);
            snapshot.Players[2].Controller = "HUMAN";
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildLaunchRoomUpdate(
                room, snapshot, "host", out fields, out rejection));
            Assert.AreEqual("LAUNCH_HUMAN_COUNT_MISMATCH", rejection);
        }

        [Test]
        public void SnapshotUpdate_UsesOnlyHostAllowedFieldsAndServerTimestamps()
        {
            var room = Room();
            var snapshot = Snapshot(room);
            snapshot.StateVersion = room.StateVersion + 1;

            Dictionary<string, object> fields;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreRoomMutations.TryBuildSnapshotUpdate(
                room, snapshot, "host", out fields, out rejection), rejection);

            Assert.AreEqual("host", fields["hostUid"]);
            Assert.AreEqual(6, fields["stateVersion"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["hostHeartbeatAt"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["updatedAt"]);
            Assert.IsTrue(fields.ContainsKey("playersSummary"));
            Assert.IsTrue(fields.ContainsKey("tileStates"));
        }

        [Test]
        public void PresenceSnapshotUpdate_AtomicallyCarriesDisconnectedRosterAndBotControllers()
        {
            var room = Room();
            var snapshot = Snapshot(room);
            snapshot.StateVersion = room.StateVersion + 1;
            for (int i = 0; i < snapshot.Players.Count; i++)
                if (snapshot.Players[i].Id == "chelsea")
                    snapshot.Players[i].Controller = "BOT";

            var disconnected = new List<string> { "guest" };
            Dictionary<string, object> fields;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreRoomMutations.TryBuildSnapshotUpdate(
                room, snapshot, "host", disconnected, out fields, out rejection), rejection);

            CollectionAssert.AreEqual(disconnected, (List<string>)fields["disconnectedUids"]);
            Assert.AreEqual(6, fields["stateVersion"]);
            var players = (List<Dictionary<string, object>>)fields["playersSummary"];
            var guest = players.Find(player => (string)player["id"] == "chelsea");
            Assert.IsNotNull(guest);
            Assert.AreEqual("BOT", guest["controller"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["hostHeartbeatAt"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["updatedAt"]);
        }

        [Test]
        public void PresenceSnapshotUpdate_RejectsHostDuplicateAndNonMemberDisconnectedUids()
        {
            var room = Room();
            var snapshot = Snapshot(room);
            snapshot.StateVersion = room.StateVersion + 1;
            Dictionary<string, object> fields;
            string rejection;

            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildSnapshotUpdate(
                room, snapshot, "host", new List<string> { "host" },
                out fields, out rejection));
            Assert.AreEqual("INVALID_DISCONNECTED_MEMBER", rejection);

            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildSnapshotUpdate(
                room, snapshot, "host", new List<string> { "guest", "guest" },
                out fields, out rejection));
            Assert.AreEqual("INVALID_DISCONNECTED_MEMBER", rejection);

            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildSnapshotUpdate(
                room, snapshot, "host", new List<string> { "stranger" },
                out fields, out rejection));
            Assert.AreEqual("INVALID_DISCONNECTED_MEMBER", rejection);
        }

        [Test]
        public void SnapshotUpdate_RejectsWrongHostAndNonConsecutiveVersion()
        {
            var room = Room();
            var snapshot = Snapshot(room);
            snapshot.StateVersion = room.StateVersion + 1;

            Dictionary<string, object> fields;
            string rejection;
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildSnapshotUpdate(
                room, snapshot, "guest", out fields, out rejection));
            Assert.AreEqual("HOST_UID_MISMATCH", rejection);

            snapshot.HostUid = "host";
            snapshot.StateVersion++;
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildSnapshotUpdate(
                room, snapshot, "host", out fields, out rejection));
            Assert.AreEqual("SNAPSHOT_VERSION_NOT_NEXT", rejection);
        }

        [Test]
        public void HeartbeatUpdate_ContainsOnlyServerTimestampFields()
        {
            var room = Room();
            Dictionary<string, object> fields;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreRoomMutations.TryBuildHeartbeatUpdate(
                room, "host", out fields, out rejection), rejection);
            CollectionAssert.AreEquivalent(
                new[] { "hostHeartbeatAt", "updatedAt" }, fields.Keys);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["hostHeartbeatAt"]);
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildHeartbeatUpdate(
                room, "guest", out fields, out rejection));
        }

        [Test]
        public void HostTakeover_MapsOriginalWebProtocolAndPreservesSnapshotState()
        {
            var room = Room();
            var snapshot = Snapshot(room);
            snapshot.Players[0].Wellness = 17;
            snapshot.Players[0].Controller = "HUMAN";
            room.DisconnectedUids.Add("other-disconnected");

            Dictionary<string, object> fields;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreRoomMutations.TryBuildHostTakeoverUpdate(
                room, snapshot, "guest", out fields, out rejection), rejection);

            CollectionAssert.AreEquivalent(
                new[] { "hostUid", "hostHeartbeatAt", "members", "disconnectedUids",
                    "playersSummary", "stateVersion", "updatedAt" },
                fields.Keys);
            Assert.AreEqual("guest", fields["hostUid"]);
            Assert.AreEqual(6, fields["stateVersion"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["hostHeartbeatAt"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["updatedAt"]);

            var members = (List<Dictionary<string, object>>)fields["members"];
            Assert.AreEqual(false, members[0]["isHost"]);
            Assert.AreEqual(true, members[1]["isHost"]);

            var disconnected = (List<string>)fields["disconnectedUids"];
            CollectionAssert.Contains(disconnected, "host");
            CollectionAssert.Contains(disconnected, "other-disconnected");
            CollectionAssert.DoesNotContain(disconnected, "guest");

            var players = (List<Dictionary<string, object>>)fields["playersSummary"];
            Assert.AreEqual("BOT", players[0]["controller"]);
            Assert.AreEqual(17, players[0]["wellness"]);
            Assert.AreEqual("HUMAN", players[1]["controller"]);
        }

        [Test]
        public void HostTakeover_RejectsNonMemberFinishedRoomAndOutdatedSnapshot()
        {
            var room = Room();
            var snapshot = Snapshot(room);
            Dictionary<string, object> fields;
            string rejection;

            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildHostTakeoverUpdate(
                room, snapshot, "stranger", out fields, out rejection));
            Assert.AreEqual("HOST_CLAIM_REQUIRES_ROOM_MEMBER", rejection);

            room.Status = NetworkRoomStatus.Finished;
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildHostTakeoverUpdate(
                room, snapshot, "guest", out fields, out rejection));
            Assert.AreEqual("ROOM_FINISHED", rejection);

            room.Status = NetworkRoomStatus.Playing;
            snapshot.StateVersion--;
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildHostTakeoverUpdate(
                room, snapshot, "guest", out fields, out rejection));
            Assert.AreEqual("HOST_CLAIM_SNAPSHOT_NOT_CURRENT", rejection);
        }
    }
}
