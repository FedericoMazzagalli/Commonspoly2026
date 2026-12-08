using System;
using System.Collections.Generic;
using Commonspoly.Core.Networking;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyNetworkSessionTests
    {
        private sealed class FakeTransport : ICommonspolyRoomTransport
        {
            public event Action<NetworkGameSnapshot> SnapshotReceived;
            public event Action<NetworkConnectionState> ConnectionStateChanged;
            public event Action<NetworkRoomDescriptor> RoomDescriptorReceived;
            public NetworkActionEnvelope LastAction;
            public string JoinedRoom;
            public string JoinedRoomCode;
            public bool Connected;
            public void Connect() { Connected = true; ConnectionStateChanged?.Invoke(NetworkConnectionState.Connected); }
            public void JoinRoom(string roomId) { JoinedRoom = roomId; }
            public void CreateRoom(NetworkRoomDescriptor room) { JoinedRoom = room.RoomId; }
            public void JoinRoomByCode(string roomCode) { JoinedRoomCode = roomCode; }
            public void UpdateMemberSelection(string characterId, bool ready) { }
            public void SendHostHeartbeat() { }
            public void ClaimHost(string newHostUid) { }
            public void FetchPublicWaitingRooms(int maxRows, Action<IList<NetworkRoomDescriptor>> completed) { completed?.Invoke(new List<NetworkRoomDescriptor>()); }
            public void SubscribeToPendingActions(Action<IList<NetworkRoomAction>> onActions) { }
            public void MarkActionProcessed(string actionId) { }
            public void UpdateDisconnectedMembers(IList<string> disconnectedUids) { }
            public void SendAction(NetworkActionEnvelope action) { LastAction = action; }
            public void LeaveRoom() { JoinedRoom = null; }
            public void Disconnect() { Connected = false; ConnectionStateChanged?.Invoke(NetworkConnectionState.Disconnected); }
            public void Push(NetworkGameSnapshot snapshot) { SnapshotReceived?.Invoke(snapshot); }
            public void PushRoom(NetworkRoomDescriptor room) { RoomDescriptorReceived?.Invoke(room); }
        }

        private static NetworkRoomDescriptor CreateRoom()
        {
            return new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23",
                RoomCode = "ABCD23",
                HostUid = "host",
                RoomCode = "ABCD23",
                Status = NetworkRoomStatus.Playing,
                StateVersion = 4,
                Round = 2,
                ActivePlayerIndex = 0,
                MaxPlayers = 4,
                MemberUids = new List<string> { "host", "guest" },
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo { Uid = "host", DisplayAlias = "Host", CharacterId = "carolina", Ready = true, IsHost = true },
                    new NetworkMemberInfo { Uid = "guest", DisplayAlias = "Guest", CharacterId = "soraya", Ready = true, IsHost = false }
                }
            };
        }

        private static NetworkGameSnapshot CreateSnapshot(int version)
        {
            var snapshot = new NetworkGameSnapshot
            {
                RoomId = "room_ABCD23",
                HostUid = "host",
                StateVersion = version,
                Status = NetworkRoomStatus.Playing,
                Round = 2,
                ActivePlayerIndex = 1,
                Phase = "PLAYER_TURN_READY",
                TileStates = new List<string>()
            };
            for (int i = 0; i < 40; i++) snapshot.TileStates.Add("COMMON");
            return snapshot;
        }

        [Test]
        public void Connect_ValidatesRoomAndJoinsTransport()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("guest", "room_ABCD23");
                Assert.IsTrue(transport.Connected);
                Assert.AreEqual("room_ABCD23", transport.JoinedRoom);
                Assert.AreEqual(NetworkConnectionState.Connected, session.ConnectionState);
            }
        }

        [Test]
        public void RoomJoinEvent_AutomaticallySetsValidatedDescriptorOnSession()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                NetworkRoomDescriptor observed = null;
                session.RoomChanged += room => observed = room;
                session.Connect("guest", "room_ABCD23");
                transport.PushRoom(CreateRoom());

                Assert.IsNotNull(session.Room);
                Assert.AreSame(session.Room, observed);
                Assert.AreEqual("room_ABCD23", session.Room.RoomId);
                Assert.AreEqual("host", session.Room.HostUid);
            }
        }

        [Test]
        public void ConnectByRoomCode_NormalizesCodeAndWaitsForMatchingRoomDescriptor()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.ConnectByRoomCode("guest", " ab-cd 23 ");
                Assert.AreEqual("ABCD23", transport.JoinedRoomCode);
                Assert.IsNull(session.Room);

                var room = CreateRoom();
                transport.PushRoom(room);
                Assert.AreEqual(room.RoomId, session.Room.RoomId);
            }
        }

        [Test]
        public void RoomDescriptor_RejectsRoomCodeThatDoesNotMatchDocumentId()
        {
            using (var session = new CommonspolyNetworkSession(new FakeTransport()))
            {
                session.Connect("guest", "room_ABCD23");
                var room = CreateRoom();
                room.RoomCode = "WXYZ89";

                var error = Assert.Throws<InvalidOperationException>(() => session.SetRoomDescriptor(room));

                Assert.AreEqual("ROOM_CODE_ID_MISMATCH", error.Message);
                Assert.IsNull(session.Room);
            }
        }

        [Test]
        public void Connect_RejectsMalformedRoomId()
        {
            using (var session = new CommonspolyNetworkSession(new FakeTransport()))
                Assert.Throws<ArgumentException>(() => session.Connect("guest", "room_bad-code"));
        }

        [Test]
        public void Snapshot_AcceptsOnlyNewerSnapshotFromCurrentHost()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("guest", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());
                string rejection;
                Assert.IsTrue(session.TryAcceptSnapshot(CreateSnapshot(5), out rejection), rejection);
                Assert.AreEqual(5, session.Room.StateVersion);
                Assert.AreEqual(1, session.LatestSnapshot.ActivePlayerIndex);
                Assert.IsFalse(session.TryAcceptSnapshot(CreateSnapshot(5), out rejection));
                Assert.AreEqual("STALE_OR_DUPLICATE_VERSION", rejection);
            }
        }

        [Test]
        public void Snapshot_RejectsSnapshotFromNonHost()
        {
            using (var session = new CommonspolyNetworkSession(new FakeTransport()))
            {
                session.Connect("guest", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());
                var snapshot = CreateSnapshot(5);
                snapshot.HostUid = "guest";
                string rejection;
                Assert.IsFalse(session.TryAcceptSnapshot(snapshot, out rejection));
                Assert.AreEqual("UNAUTHORIZED_HOST", rejection);
            }
        }

        [Test]
        public void Action_RequiresCurrentMemberRoomHostAndRound()
        {
            using (var session = new CommonspolyNetworkSession(new FakeTransport()))
            {
                session.Connect("guest", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());
                var action = new NetworkActionEnvelope
                {
                    ActionId = "act_001",
                    RoomId = "room_ABCD23",
                    Uid = "guest",
                    HostUid = "host",
                    TargetRound = 2,
                    Kind = NetworkActionKind.RollDice
                };
                string rejection;
                Assert.IsTrue(session.TrySubmitAction(action, out rejection), rejection);
                action.TargetRound = 1;
                Assert.IsFalse(session.TrySubmitAction(action, out rejection));
                Assert.AreEqual("ROUND_MISMATCH", rejection);
            }
        }

        [Test]
        public void ProcessedActions_AreDeduplicated()
        {
            using (var session = new CommonspolyNetworkSession(new FakeTransport()))
            {
                Assert.IsTrue(session.TryMarkActionProcessed("act_1"));
                Assert.IsFalse(session.TryMarkActionProcessed("act_1"));
                Assert.IsTrue(session.TryMarkActionProcessed("act_2"));
            }
        }

        [Test]
        public void FinishedRoom_RejectsFurtherActionsAndSnapshots()
        {
            using (var session = new CommonspolyNetworkSession(new FakeTransport()))
            {
                session.Connect("guest", "room_ABCD23");
                var room = CreateRoom();
                room.Status = NetworkRoomStatus.Finished;
                session.SetRoomDescriptor(room);
                var action = new NetworkActionEnvelope
                {
                    ActionId = "act_001", RoomId = room.RoomId, Uid = "guest",
                    HostUid = room.HostUid, TargetRound = room.Round,
                    Kind = NetworkActionKind.Chat
                };
                string rejection;
                Assert.IsFalse(session.TrySubmitAction(action, out rejection));
                Assert.AreEqual("ROOM_FINISHED", rejection);
                Assert.IsFalse(session.TryAcceptSnapshot(CreateSnapshot(5), out rejection));
            }
        }
    }
}
