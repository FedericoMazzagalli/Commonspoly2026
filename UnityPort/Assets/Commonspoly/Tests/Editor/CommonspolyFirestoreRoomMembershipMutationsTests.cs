using System.Collections.Generic;
using Commonspoly.Core.Networking;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyFirestoreRoomMembershipMutationsTests
    {
        private static NetworkRoomDescriptor Room()
        {
            return new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23",
                RoomCode = "ABCD23",
                HostUid = "host",
                Status = NetworkRoomStatus.Waiting,
                StateVersion = 1,
                Round = 1,
                ActivePlayerIndex = 0,
                MaxPlayers = 4,
                Difficulty = "EN_TRANSICION",
                RulesetMode = "EXPANDED",
                MemberUids = new List<string> { "host", "guest" },
                DisconnectedUids = new List<string>(),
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
                        Ready = false, IsHost = false
                    }
                }
            };
        }

        [Test]
        public void Join_AddsOnlyMemberFieldsAndServerTimestamp()
        {
            var room = Room();
            Dictionary<string, object> patch;
            string rejection;

            Assert.IsTrue(CommonspolyFirestoreRoomMutations.TryBuildJoinUpdate(
                room, "third", "Third Player", "matsuko", out patch, out rejection), rejection);
            CollectionAssert.AreEquivalent(
                new[] { "memberUids", "members", "updatedAt" }, patch.Keys);
            CollectionAssert.AreEqual(new[] { "host", "guest", "third" },
                (List<string>)patch["memberUids"]);

            var members = (List<Dictionary<string, object>>)patch["members"];
            Assert.AreEqual(3, members.Count);
            Assert.AreEqual("third", members[2]["uid"]);
            Assert.AreEqual("matsuko", members[2]["characterId"]);
            Assert.AreEqual(false, members[2]["ready"]);
            Assert.AreEqual(false, members[2]["isHost"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, patch["updatedAt"]);
        }

        [Test]
        public void Join_RejectsWrongRoomStateFullRoomAndDuplicateCharacter()
        {
            var room = Room();
            Dictionary<string, object> patch;
            string rejection;

            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildJoinUpdate(
                room, "third", "Third", "carolina", out patch, out rejection));
            Assert.AreEqual("CHARACTER_ALREADY_SELECTED", rejection);

            room.Status = NetworkRoomStatus.Playing;
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildJoinUpdate(
                room, "third", "Third", "matsuko", out patch, out rejection));
            Assert.AreEqual("ROOM_NOT_WAITING", rejection);

            room = Room();
            room.MaxPlayers = 2;
            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildJoinUpdate(
                room, "third", "Third", "matsuko", out patch, out rejection));
            Assert.AreEqual("ROOM_FULL", rejection);
        }

        [Test]
        public void MemberSelection_ChangesOnlyMembersAndUpdatedAt()
        {
            var room = Room();
            Dictionary<string, object> patch;
            string rejection;

            Assert.IsTrue(CommonspolyFirestoreRoomMutations.TryBuildMemberSelectionUpdate(
                room, "guest", "matsuko", true, out patch, out rejection), rejection);
            CollectionAssert.AreEquivalent(new[] { "members", "updatedAt" }, patch.Keys);

            var members = (List<Dictionary<string, object>>)patch["members"];
            Assert.AreEqual("carolina", members[0]["characterId"]);
            Assert.AreEqual("matsuko", members[1]["characterId"]);
            Assert.AreEqual(true, members[1]["ready"]);
            Assert.AreEqual(false, members[1]["isHost"]);
        }

        [Test]
        public void MemberSelection_RejectsTakenCharacterAndNonMember()
        {
            var room = Room();
            Dictionary<string, object> patch;
            string rejection;

            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildMemberSelectionUpdate(
                room, "guest", "carolina", true, out patch, out rejection));
            Assert.AreEqual("CHARACTER_ALREADY_SELECTED", rejection);

            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildMemberSelectionUpdate(
                room, "stranger", "matsuko", true, out patch, out rejection));
            Assert.AreEqual("NOT_ROOM_MEMBER", rejection);
        }

        [Test]
        public void NonHostLeave_PreservesHostAndDoesNotTouchHeartbeat()
        {
            var room = Room();
            Dictionary<string, object> patch;
            string rejection;

            Assert.IsTrue(CommonspolyFirestoreRoomMutations.TryBuildLeaveUpdate(
                room, "guest", out patch, out rejection), rejection);
            Assert.AreEqual("host", patch["hostUid"]);
            Assert.AreEqual("WAITING", patch["status"]);
            CollectionAssert.AreEqual(new[] { "host" }, (List<string>)patch["memberUids"]);
            CollectionAssert.DoesNotContain(patch.Keys, "hostHeartbeatAt");
        }

        [Test]
        public void HostLeave_ElectsFirstRemainingMemberAndRefreshesHeartbeat()
        {
            var room = Room();
            Dictionary<string, object> patch;
            string rejection;

            Assert.IsTrue(CommonspolyFirestoreRoomMutations.TryBuildLeaveUpdate(
                room, "host", out patch, out rejection), rejection);
            Assert.AreEqual("guest", patch["hostUid"]);
            Assert.AreEqual("WAITING", patch["status"]);
            CollectionAssert.AreEqual(new[] { "guest" }, (List<string>)patch["memberUids"]);
            var members = (List<Dictionary<string, object>>)patch["members"];
            Assert.AreEqual(true, members[0]["isHost"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, patch["hostHeartbeatAt"]);
        }

        [Test]
        public void LastHostLeave_FinishesRoomWithoutChangingHostHeartbeat()
        {
            var room = Room();
            room.MemberUids.RemoveAt(1);
            room.Members.RemoveAt(1);
            Dictionary<string, object> patch;
            string rejection;

            Assert.IsTrue(CommonspolyFirestoreRoomMutations.TryBuildLeaveUpdate(
                room, "host", out patch, out rejection), rejection);
            Assert.AreEqual("FINISHED", patch["status"]);
            Assert.AreEqual("host", patch["hostUid"]);
            Assert.AreEqual(0, ((List<string>)patch["memberUids"]).Count);
            Assert.AreEqual(0, ((List<Dictionary<string, object>>)patch["members"]).Count);
            CollectionAssert.DoesNotContain(patch.Keys, "hostHeartbeatAt");
        }

        [Test]
        public void DisconnectedMembers_CanOnlyBeUpdatedByHostWithMemberUids()
        {
            var room = Room();
            Dictionary<string, object> patch;
            string rejection;

            Assert.IsTrue(CommonspolyFirestoreRoomMutations.TryBuildDisconnectedMembersUpdate(
                room, "host", new List<string> { "guest" }, out patch, out rejection), rejection);
            CollectionAssert.AreEquivalent(
                new[] { "disconnectedUids", "hostHeartbeatAt", "updatedAt" }, patch.Keys);

            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildDisconnectedMembersUpdate(
                room, "guest", new List<string> { "host" }, out patch, out rejection));
            Assert.AreEqual("HOST_UID_MISMATCH", rejection);

            Assert.IsFalse(CommonspolyFirestoreRoomMutations.TryBuildDisconnectedMembersUpdate(
                room, "host", new List<string> { "stranger" }, out patch, out rejection));
            Assert.AreEqual("INVALID_DISCONNECTED_MEMBER", rejection);
        }
    }
}
