using System.Collections.Generic;
using Commonspoly.Core.Networking;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyFirestoreRoomDocumentFactoryTests
    {
        private static NetworkRoomDescriptor Room()
        {
            return new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23",
                RoomCode = "ABCD23",
                HostUid = "host",
                Status = NetworkRoomStatus.Waiting,
                IsPublic = true,
                MaxPlayers = 4,
                Difficulty = "EN_TRANSICION",
                RulesetMode = "EXPANDED",
                StateVersion = 1,
                Round = 1,
                ActivePlayerIndex = 0,
                MemberUids = new List<string> { "host" },
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo
                    {
                        Uid = "host",
                        DisplayAlias = "Host",
                        CharacterId = "carolina",
                        Ready = true,
                        IsHost = true
                    }
                }
            };
        }

        [Test]
        public void InitialDocument_ContainsWebSchemaAndServerTimestampMarkers()
        {
            Dictionary<string, object> fields;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreRoomDocumentFactory.TryBuildInitialDocument(
                Room(), out fields, out rejection), rejection);

            Assert.AreEqual("ABCD23", fields["roomCode"]);
            Assert.AreEqual("host", fields["hostUid"]);
            Assert.AreEqual("WAITING", fields["status"]);
            Assert.AreEqual(1, fields["stateVersion"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["hostHeartbeatAt"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["createdAt"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["updatedAt"]);

            Assert.AreEqual(1, ((List<string>)fields["memberUids"]).Count);
            Assert.AreEqual(40, ((List<string>)fields["tileStates"]).Count);
            Assert.AreEqual(1, ((List<Dictionary<string, object>>)fields["playersSummary"]).Count);
            Assert.AreEqual(1, ((List<Dictionary<string, object>>)fields["speculatorsSummary"]).Count);
        }

        [Test]
        public void InitialDocument_RejectsInvalidHostOrMultipleInitialMembers()
        {
            var room = Room();
            room.Members[0].Uid = "other";
            Dictionary<string, object> fields;
            string rejection;

            Assert.IsFalse(CommonspolyFirestoreRoomDocumentFactory.TryBuildInitialDocument(
                room, out fields, out rejection));
            Assert.AreEqual("NEW_ROOM_MUST_START_WITH_CREATOR_ONLY", rejection);

            room = Room();
            room.MemberUids.Add("guest");
            room.Members.Add(new NetworkMemberInfo { Uid = "guest", CharacterId = "chelsea" });
            Assert.IsFalse(CommonspolyFirestoreRoomDocumentFactory.TryBuildInitialDocument(
                room, out fields, out rejection));
            Assert.AreEqual("NEW_ROOM_MUST_START_WITH_CREATOR_ONLY", rejection);
        }

        [Test]
        public void InitialDocument_RejectsUnknownCharacterAndNonWaitingRoom()
        {
            var room = Room();
            room.Members[0].CharacterId = "invented";
            Dictionary<string, object> fields;
            string rejection;

            Assert.IsFalse(CommonspolyFirestoreRoomDocumentFactory.TryBuildInitialDocument(
                room, out fields, out rejection));
            Assert.AreEqual("INVALID_CHARACTER_ID", rejection);

            room = Room();
            room.Status = NetworkRoomStatus.Playing;
            Assert.IsFalse(CommonspolyFirestoreRoomDocumentFactory.TryBuildInitialDocument(
                room, out fields, out rejection));
            Assert.AreEqual("NEW_ROOM_MUST_BE_WAITING", rejection);
        }
    }
}
