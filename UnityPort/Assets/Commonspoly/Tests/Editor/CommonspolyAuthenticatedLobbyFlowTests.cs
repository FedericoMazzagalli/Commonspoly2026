using System;
using System.Collections.Generic;
using Commonspoly.Core.Networking;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyAuthenticatedLobbyFlowTests
    {
        private sealed class FakeCredentialAuth : ICommonspolyCredentialAuthProvider
        {
            public NetworkAuthIdentity Identity = new NetworkAuthIdentity
            {
                Uid = "host",
                Email = "host@example.test",
                EmailVerified = true,
                IdToken = "test-token"
            };

            public void SignIn(Action<NetworkAuthIdentity, string> completed)
            {
                completed?.Invoke(Identity, null);
            }

            public void SignInWithCredentials(
                string email, string password,
                Action<NetworkAuthIdentity, string> completed)
            {
                completed?.Invoke(Identity, null);
            }

            public void SignOut() { }
        }

        private sealed class FakeRoomGateway : ICommonspolyRoomGateway
        {
            public event Action<NetworkGameSnapshot> SnapshotReceived;
            public event Action<NetworkRoomDescriptor> RoomJoined;
            public event Action<NetworkConnectionState> ConnectionStateChanged;

            public string JoinedRoomId;
            public string JoinedRoomCode;
            public string SelectedCharacter;
            public bool SelectedReady;
            public NetworkRoomDescriptor CreatedRoom;
            public int PublicRoomFetchLimit;
            public int ConnectCount;
            public IList<NetworkRoomDescriptor> PublicRooms =
                new List<NetworkRoomDescriptor>();

            public void Connect(NetworkAuthIdentity identity)
            {
                ConnectCount++;
                ConnectionStateChanged?.Invoke(NetworkConnectionState.Connected);
            }

            public void CreateRoom(NetworkRoomDescriptor room)
            {
                CreatedRoom = room;
                JoinedRoomId = room.RoomId;
                RoomJoined?.Invoke(room);
            }

            public void PublishSnapshot(NetworkGameSnapshot snapshot) { }
            public void JoinRoom(string roomId) { JoinedRoomId = roomId; }
            public void JoinRoomByCode(string roomCode) { JoinedRoomCode = roomCode; }
            public void UpdateMemberSelection(string uid, string characterId, bool ready)
            {
                SelectedCharacter = characterId;
                SelectedReady = ready;
            }
            public void SendAction(NetworkActionEnvelope action) { }
            public void SendHostHeartbeat(string roomId, string hostUid) { }
            public void ClaimHost(string roomId, string candidateUid) { }
            public void FetchPublicWaitingRooms(
                int maxRows, Action<IList<NetworkRoomDescriptor>> completed)
            {
                PublicRoomFetchLimit = maxRows;
                completed?.Invoke(PublicRooms);
            }
            public void SubscribeToPendingActions(
                string roomId, Action<IList<NetworkRoomAction>> onActions) { }
            public void MarkActionProcessed(string roomId, string actionId) { }
            public void UpdateDisconnectedMembers(
                string roomId, IList<string> disconnectedUids) { }
            public void LeaveRoom() { }
            public void Disconnect()
            {
                ConnectionStateChanged?.Invoke(NetworkConnectionState.Disconnected);
            }

            public void PushRoom(NetworkRoomDescriptor room)
            {
                RoomJoined?.Invoke(room);
            }
        }

        private static NetworkRoomDescriptor WaitingRoom(string hostUid)
        {
            return new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23",
                RoomCode = "ABCD23",
                HostUid = hostUid,
                Status = NetworkRoomStatus.Waiting,
                StateVersion = 1,
                Round = 1,
                ActivePlayerIndex = 0,
                MaxPlayers = 4,
                IsPublic = true,
                Difficulty = "EN_TRANSICION",
                RulesetMode = "EXPANDED",
                MemberUids = new List<string> { hostUid },
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo
                    {
                        Uid = hostUid,
                        DisplayAlias = "Host",
                        CharacterId = "carolina",
                        Ready = true,
                        IsHost = true,
                        Connected = true
                    }
                }
            };
        }

        private static CommonspolyAuthenticatedRoomTransport CreateAuthenticatedTransport(
            FakeCredentialAuth auth, FakeRoomGateway gateway)
        {
            var transport = new CommonspolyAuthenticatedRoomTransport(auth, gateway);
            transport.ConnectWithCredentials("host@example.test", "not-retained");
            return transport;
        }

        [Test]
        public void AdoptAuthenticatedConnection_UsesExistingVerifiedIdentityWithoutSecondConnect()
        {
            var auth = new FakeCredentialAuth();
            var gateway = new FakeRoomGateway();
            using (var transport = CreateAuthenticatedTransport(auth, gateway))
            using (var session = new CommonspolyNetworkSession(transport))
            {
                string rejection;
                Assert.IsTrue(session.AdoptAuthenticatedConnection("host", out rejection), rejection);
                Assert.AreEqual("host", session.LocalUid);
                Assert.AreEqual(1, gateway.ConnectCount,
                    "Adopting the already authenticated connection must not reconnect the gateway.");
                Assert.AreEqual(NetworkConnectionState.Connected, session.ConnectionState);
                Assert.IsNull(session.Room);
            }
        }

        [Test]
        public void AdoptAuthenticatedConnection_RejectsDifferentOrUnverifiedIdentity()
        {
            var auth = new FakeCredentialAuth();
            var gateway = new FakeRoomGateway();
            using (var transport = CreateAuthenticatedTransport(auth, gateway))
            using (var session = new CommonspolyNetworkSession(transport))
            {
                string rejection;
                Assert.IsFalse(session.AdoptAuthenticatedConnection("guest", out rejection));
                Assert.AreEqual("AUTHENTICATED_TRANSPORT_IDENTITY_MISMATCH", rejection);

                auth.Identity.EmailVerified = false;
                Assert.IsFalse(session.AdoptAuthenticatedConnection("host", out rejection));
                Assert.AreEqual("AUTHENTICATED_TRANSPORT_IDENTITY_MISMATCH", rejection);
            }
        }

        [Test]
        public void AuthenticatedJoinByCode_UsesRoomSessionAndWaitsForAuthoritativeDescriptor()
        {
            var auth = new FakeCredentialAuth();
            var gateway = new FakeRoomGateway();
            using (var transport = CreateAuthenticatedTransport(auth, gateway))
            using (var session = new CommonspolyNetworkSession(transport))
            {
                string rejection;
                Assert.IsTrue(session.AdoptAuthenticatedConnection("host", out rejection), rejection);
                Assert.IsTrue(session.JoinRoomByCodeAuthenticated("host", "abcd23", out rejection), rejection);
                Assert.AreEqual("ABCD23", gateway.JoinedRoomCode);
                Assert.IsNull(session.Room, "The room is not accepted until the backend sends its descriptor.");

                gateway.PushRoom(WaitingRoom("host"));
                Assert.IsNotNull(session.Room);
                Assert.AreEqual("room_ABCD23", session.Room.RoomId);
                Assert.AreEqual("host", session.Room.HostUid);
            }
        }

        [Test]
        public void CreateSelectAndListRooms_AreRoutedThroughAuthenticatedNetworkSession()
        {
            var auth = new FakeCredentialAuth();
            var gateway = new FakeRoomGateway();
            using (var transport = CreateAuthenticatedTransport(auth, gateway))
            using (var session = new CommonspolyNetworkSession(transport))
            {
                string rejection;
                Assert.IsTrue(session.AdoptAuthenticatedConnection("host", out rejection), rejection);
                Assert.IsTrue(session.TryCreateRoom(WaitingRoom("host"), out rejection), rejection);
                Assert.AreSame(gateway.CreatedRoom, session.Room);

                Assert.IsTrue(session.TryUpdateMemberSelection("chelsea", true, out rejection), rejection);
                Assert.AreEqual("chelsea", gateway.SelectedCharacter);
                Assert.IsTrue(gateway.SelectedReady);

                IList<NetworkRoomDescriptor> fetched = null;
                Assert.IsTrue(session.TryFetchPublicWaitingRooms(
                    12, rooms => fetched = rooms, out rejection), rejection);
                Assert.AreEqual(12, gateway.PublicRoomFetchLimit);
                Assert.IsNotNull(fetched);

                session.LeaveRoom();
                Assert.IsNull(session.Room);
                Assert.AreEqual(NetworkConnectionState.Connected, session.ConnectionState,
                    "Leaving a room must preserve the verified sign-in for another lobby operation.");
                Assert.IsTrue(session.TryCreateRoom(WaitingRoom("host"), out rejection), rejection);
                Assert.IsNotNull(session.Room,
                    "The same authenticated client can create or join another room after leaving.");
            }
        }
    }
}
