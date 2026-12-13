using System;
using System.Collections.Generic;
using Commonspoly.Core.Networking;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyAuthenticatedRoomTransportTests
    {
        private sealed class FakeAuth : ICommonspolyAuthProvider
        {
            public Action<NetworkAuthIdentity, string> Pending;
            public bool SignedOut;
            public void SignIn(Action<NetworkAuthIdentity, string> completed) { Pending = completed; }
            public void Complete(NetworkAuthIdentity identity, string error = null) { Pending?.Invoke(identity, error); }
            public void SignOut() { SignedOut = true; }
        }

        private sealed class FakeGateway :
            ICommonspolyRoomGateway, ICommonspolyActionResultGateway,
            ICommonspolyActionCompletionGateway, ICommonspolyActionCommitGateway
        {
            public event Action<NetworkGameSnapshot> SnapshotReceived;
            public event Action<NetworkRoomDescriptor> RoomJoined;
            public event Action<NetworkConnectionState> ConnectionStateChanged;
            public event Action<NetworkActionResult> ActionResultReceived;
            public string JoinedRoom;
            public NetworkActionEnvelope LastAction;
            public NetworkAuthIdentity ConnectedIdentity;
            public NetworkGameSnapshot PublishedSnapshot;
            public string WatchedActionId;
            public string WatchedUid;
            public NetworkActionResultStatus LastCompletedStatus;
            public string LastCompletedCode;
            public NetworkGameSnapshot LastCommittedSnapshot;
            public IList<string> LastCommittedDisconnectedUids;
            public string LastCommittedActionId;
            public void Connect(NetworkAuthIdentity identity) { ConnectedIdentity = identity; ConnectionStateChanged?.Invoke(NetworkConnectionState.Connected); }
            public void CreateRoom(NetworkRoomDescriptor room) { JoinedRoom = room.RoomId; }
            public void PublishSnapshot(NetworkGameSnapshot snapshot) { PublishedSnapshot = snapshot; }
            public void JoinRoom(string roomId) { JoinedRoom = roomId; }
            public void JoinRoomByCode(string roomCode) { }
            public void UpdateMemberSelection(string uid, string characterId, bool ready) { }
            public void SendAction(NetworkActionEnvelope action)
            {
                LastAction = action;
                // The real Firebase gateway begins the document listener only after
                // its transactional create callback succeeds.
                WatchOwnActionResult(action.RoomId, action.ActionId, action.Uid);
            }
            public void SendHostHeartbeat(string roomId, string hostUid) { }
            public void ClaimHost(string roomId, string candidateUid) { }
            public void FetchPublicWaitingRooms(int maxRows, Action<IList<NetworkRoomDescriptor>> completed) { completed?.Invoke(new List<NetworkRoomDescriptor>()); }
            public void SubscribeToPendingActions(string roomId, Action<IList<NetworkRoomAction>> onActions) { }
            public void MarkActionProcessed(string roomId, string actionId) { }
            public void MarkActionProcessed(
                string roomId, string actionId,
                NetworkActionResultStatus resultStatus, string resultCode,
                Action<bool, string> completed)
            {
                LastCompletedStatus = resultStatus;
                LastCompletedCode = resultCode;
                completed?.Invoke(true, null);
            }
            public void CommitAction(
                string roomId,
                string actionId,
                NetworkActionResultStatus resultStatus,
                string resultCode,
                NetworkGameSnapshot snapshot,
                IList<string> disconnectedUids,
                Action<bool, string> completed)
            {
                LastCommittedActionId = actionId;
                LastCompletedStatus = resultStatus;
                LastCompletedCode = resultCode;
                LastCommittedSnapshot = snapshot;
                LastCommittedDisconnectedUids = disconnectedUids == null
                    ? null : new List<string>(disconnectedUids);
                completed?.Invoke(true, null);
            }
            public void WatchOwnActionResult(string roomId, string actionId, string authenticatedUid)
            {
                WatchedActionId = actionId;
                WatchedUid = authenticatedUid;
            }
            public void UpdateDisconnectedMembers(string roomId, IList<string> disconnectedUids) { }
            public void LeaveRoom() { JoinedRoom = null; }
            public void Disconnect() { ConnectionStateChanged?.Invoke(NetworkConnectionState.Disconnected); }
            public void PushJoinedRoom(NetworkRoomDescriptor room) { RoomJoined?.Invoke(room); }
            public void PushSnapshot(NetworkGameSnapshot snapshot) { SnapshotReceived?.Invoke(snapshot); }
            public void PushActionResult(NetworkActionResult result) { ActionResultReceived?.Invoke(result); }
        }

        private static NetworkAuthIdentity VerifiedIdentity()
        {
            return new NetworkAuthIdentity { Uid = "user-1", Email = "user@example.test", EmailVerified = true, IdToken = "token" };
        }

        [Test]
        public void Connect_RejectsUnverifiedEmail()
        {
            var auth = new FakeAuth();
            var gateway = new FakeGateway();
            using (var transport = new CommonspolyAuthenticatedRoomTransport(auth, gateway))
            {
                NetworkConnectionState state = NetworkConnectionState.Disconnected;
                transport.ConnectionStateChanged += value => state = value;
                transport.Connect();
                auth.Complete(new NetworkAuthIdentity { Uid = "user-1", EmailVerified = false, IdToken = "token" });
                Assert.IsTrue(auth.SignedOut);
                Assert.IsFalse(transport.IsAuthenticated);
                Assert.AreEqual("EMAIL_NOT_VERIFIED", transport.LastError);
                Assert.AreEqual(NetworkConnectionState.Failed, state);
            }
        }

        [Test]
        public void Connect_RejectsIdentityDifferentFromRequestedLocalUid()
        {
            var auth = new FakeAuth();
            var gateway = new FakeGateway();
            using (var transport = new CommonspolyAuthenticatedRoomTransport(auth, gateway))
            {
                transport.ExpectedUid = "expected-user";
                transport.Connect();
                auth.Complete(VerifiedIdentity());
                Assert.IsFalse(transport.IsAuthenticated);
                Assert.AreEqual("AUTH_UID_MISMATCH", transport.LastError);
                Assert.IsNull(gateway.ConnectedIdentity);
            }
        }

        [Test]
        public void Connect_QueuesRoomJoinUntilAuthenticationCompletes()
        {
            var auth = new FakeAuth();
            var gateway = new FakeGateway();
            using (var transport = new CommonspolyAuthenticatedRoomTransport(auth, gateway))
            {
                transport.Connect();
                transport.JoinRoom("room_ABCD23");
                Assert.IsNull(gateway.JoinedRoom);
                auth.Complete(VerifiedIdentity());
                Assert.AreEqual("user-1", gateway.ConnectedIdentity.Uid);
                Assert.AreEqual("room_ABCD23", gateway.JoinedRoom);
                Assert.IsTrue(transport.IsAuthenticated);
            }
        }

        [Test]
        public void SendAction_RejectsUidDifferentFromAuthenticatedIdentity()
        {
            var auth = new FakeAuth();
            var gateway = new FakeGateway();
            using (var transport = new CommonspolyAuthenticatedRoomTransport(auth, gateway))
            {
                transport.Connect();
                auth.Complete(VerifiedIdentity());
                transport.JoinRoom("room_ABCD23");
                var action = new NetworkActionEnvelope
                {
                    ActionId = "act_1", RoomId = "room_ABCD23",
                    Uid = "attacker", HostUid = "host", TargetRound = 1
                };
                Assert.Throws<InvalidOperationException>(() => transport.SendAction(action));
                Assert.IsNull(gateway.LastAction);
            }
        }

        [Test]
        public void RoomJoinEvent_EmitsDescriptorOnlyAfterFullMembershipValidation()
        {
            var auth = new FakeAuth();
            var gateway = new FakeGateway();
            using (var transport = new CommonspolyAuthenticatedRoomTransport(auth, gateway))
            {
                NetworkRoomDescriptor received = null;
                transport.RoomDescriptorReceived += room => received = room;
                transport.Connect();
                auth.Complete(VerifiedIdentity());
                transport.JoinRoomByCode("ABCD23");
                var room = new NetworkRoomDescriptor
                {
                    RoomId = "room_ABCD23", RoomCode = "ABCD23",
                    HostUid = "user-1", MaxPlayers = 4, StateVersion = 1,
                    Round = 1, ActivePlayerIndex = 0,
                    MemberUids = new List<string> { "user-1" },
                    Members = new List<NetworkMemberInfo>
                    {
                        new NetworkMemberInfo { Uid = "user-1", DisplayAlias = "Host", CharacterId = "carolina", IsHost = true }
                    }
                };

                gateway.PushJoinedRoom(room);

                Assert.AreSame(room, received);
                Assert.IsNull(transport.LastError);
            }
        }

        [Test]
        public void PublishSnapshot_RequiresAuthenticatedHostAndActiveRoom()
        {
            var auth = new FakeAuth();
            var gateway = new FakeGateway();
            using (var transport = new CommonspolyAuthenticatedRoomTransport(auth, gateway))
            {
                transport.Connect();
                auth.Complete(VerifiedIdentity());
                transport.JoinRoomByCode("ABCD23");
                gateway.PushJoinedRoom(new NetworkRoomDescriptor
                {
                    RoomId = "room_ABCD23", RoomCode = "ABCD23",
                    HostUid = "user-1", MaxPlayers = 4, StateVersion = 1,
                    Round = 1, ActivePlayerIndex = 0,
                    MemberUids = new List<string> { "user-1" },
                    Members = new List<NetworkMemberInfo>
                    {
                        new NetworkMemberInfo { Uid = "user-1", DisplayAlias = "Host", CharacterId = "carolina", IsHost = true }
                    }
                });

                var snapshot = new NetworkGameSnapshot
                {
                    RoomId = "room_ABCD23",
                    HostUid = "user-1",
                    StateVersion = 2,
                    TileStates = new List<string>()
                };
                for (int i = 0; i < CommonspolySnapshotMapper.TileStateCount; i++)
                    snapshot.TileStates.Add("NONE");

                transport.PublishSnapshot(snapshot);
                Assert.AreSame(snapshot, gateway.PublishedSnapshot);

                snapshot.HostUid = "someone-else";
                Assert.Throws<InvalidOperationException>(() => transport.PublishSnapshot(snapshot));
                snapshot.HostUid = "user-1";
                snapshot.RoomId = "room_OTHER";
                Assert.Throws<InvalidOperationException>(() => transport.PublishSnapshot(snapshot));
            }
        }

        [Test]
        public void SendAction_WatchesOwnedReceiptAndForwardsOnlyAuthenticatedResult()
        {
            var auth = new FakeAuth();
            var gateway = new FakeGateway();
            using (var transport = new CommonspolyAuthenticatedRoomTransport(auth, gateway))
            {
                NetworkActionResult received = null;
                transport.ActionResultReceived += result => received = result;
                transport.Connect();
                auth.Complete(VerifiedIdentity());
                transport.JoinRoomByCode("ABCD23");
                gateway.PushJoinedRoom(new NetworkRoomDescriptor
                {
                    RoomId = "room_ABCD23", RoomCode = "ABCD23",
                    HostUid = "host", MaxPlayers = 4, StateVersion = 1,
                    Round = 1, ActivePlayerIndex = 0,
                    MemberUids = new List<string> { "user-1", "host" },
                    Members = new List<NetworkMemberInfo>
                    {
                        new NetworkMemberInfo { Uid = "user-1", DisplayAlias = "Invitada", CharacterId = "chelsea" },
                        new NetworkMemberInfo { Uid = "host", DisplayAlias = "Host", CharacterId = "carolina", IsHost = true }
                    }
                });

                var action = new NetworkActionEnvelope
                {
                    ActionId = "act_receipt_01",
                    RoomId = "room_ABCD23",
                    Uid = "user-1",
                    HostUid = "host",
                    DisplayAlias = "Invitada",
                    TargetRound = 1,
                    Kind = NetworkActionKind.RollDice,
                    PayloadJson = string.Empty
                };
                transport.SendAction(action);

                Assert.AreSame(action, gateway.LastAction);
                Assert.AreEqual(action.ActionId, gateway.WatchedActionId);
                Assert.AreEqual("user-1", gateway.WatchedUid);

                gateway.PushActionResult(new NetworkActionResult
                {
                    RoomId = "room_ABCD23",
                    ActionId = action.ActionId,
                    Uid = "someone-else",
                    Status = NetworkActionResultStatus.Rejected,
                    Code = "SPOOFED"
                });
                Assert.IsNull(received, "Receipts for another UID must not reach this client.");

                var accepted = new NetworkActionResult
                {
                    RoomId = "room_ABCD23",
                    ActionId = action.ActionId,
                    Uid = "user-1",
                    Status = NetworkActionResultStatus.Accepted,
                    Code = "OK"
                };
                gateway.PushActionResult(accepted);
                Assert.AreSame(accepted, received);
            }
        }

        [Test]
        public void MarkActionProcessed_ForwardsTypedHostDecisionToReceiptGateway()
        {
            var auth = new FakeAuth();
            var gateway = new FakeGateway();
            using (var transport = new CommonspolyAuthenticatedRoomTransport(auth, gateway))
            {
                transport.Connect();
                auth.Complete(VerifiedIdentity());
                transport.JoinRoom("room_ABCD23");

                bool completed = false;
                string completionError = null;
                transport.MarkActionProcessed(
                    "act_receipt_02", NetworkActionResultStatus.Rejected,
                    "NOT_LOCAL_PLAYER_TURN",
                    (success, error) => { completed = success; completionError = error; });

                Assert.IsTrue(completed, completionError);
                Assert.IsNull(completionError);
                Assert.AreEqual(NetworkActionResultStatus.Rejected, gateway.LastCompletedStatus);
                Assert.AreEqual("NOT_LOCAL_PLAYER_TURN", gateway.LastCompletedCode);
            }
        }

        [Test]
        public void CommitAction_ForwardsSnapshotAndDisconnectMetadataToGateway()
        {
            var auth = new FakeAuth();
            var gateway = new FakeGateway();
            using (var transport = new CommonspolyAuthenticatedRoomTransport(auth, gateway))
            {
                transport.Connect();
                auth.Complete(VerifiedIdentity());
                transport.JoinRoom("room_ABCD23");
                var snapshot = new NetworkGameSnapshot
                {
                    RoomId = "room_ABCD23", HostUid = "user-1", StateVersion = 2
                };
                var disconnected = new List<string> { "user-2" };
                bool completed = false;

                transport.CommitAction(
                    "act_atomic_01", NetworkActionResultStatus.Accepted, "OK",
                    snapshot, disconnected,
                    (success, error) => completed = success);

                Assert.IsTrue(completed);
                Assert.AreEqual("act_atomic_01", gateway.LastCommittedActionId);
                Assert.AreSame(snapshot, gateway.LastCommittedSnapshot);
                CollectionAssert.AreEqual(disconnected, gateway.LastCommittedDisconnectedUids);
            }
        }

        [Test]
        public void RoomCodeJoin_AcceptsOnlyRoomDescriptorContainingAuthenticatedMember()
        {
            var auth = new FakeAuth();
            var gateway = new FakeGateway();
            using (var transport = new CommonspolyAuthenticatedRoomTransport(auth, gateway))
            {
                transport.Connect();
                auth.Complete(VerifiedIdentity());
                transport.JoinRoomByCode("abcd23");
                gateway.PushJoinedRoom(new NetworkRoomDescriptor
                {
                    RoomId = "room_ABCD23",
                    MemberUids = new List<string> { "someone-else" }
                });
                Assert.AreEqual("ROOM_JOIN_REJECTED", transport.LastError);
            }
        }
    }
}
