using System;
using System.Collections.Generic;
using Commonspoly.Core.Networking;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyNetworkSessionTests
    {
        private sealed class FakeTransport : ICommonspolyRoomTransport, ICommonspolyRoomLaunchTransport, ICommonspolyActionCompletionTransport, ICommonspolyActionCommitTransport
        {
            public event Action<NetworkGameSnapshot> SnapshotReceived;
            public event Action<NetworkConnectionState> ConnectionStateChanged;
            public event Action<NetworkRoomDescriptor> RoomDescriptorReceived;
            public NetworkActionEnvelope LastAction;
            public NetworkGameSnapshot PublishedSnapshot;
            public NetworkGameSnapshot LaunchedSnapshot;
            public bool LaunchShouldSucceed = true;
            public string JoinedRoom;
            public string JoinedRoomCode;
            public bool Connected;
            public Action<IList<NetworkRoomAction>> PendingActionsCallback;
            public readonly List<string> ProcessedActionIds = new List<string>();
            public IList<string> LastDisconnectedUids;
            public string LastClaimedHostUid;
            public int HostHeartbeatCount;
            public int CompletionAttempts;
            public bool DeferCompletion;
            public Action<bool, string> PendingCompletion;
            public string PendingCompletionActionId;
            public NetworkGameSnapshot LastCommitSnapshot;
            public IList<string> LastCommitDisconnectedUids;
            public void Connect() { Connected = true; ConnectionStateChanged?.Invoke(NetworkConnectionState.Connected); }
            public void JoinRoom(string roomId) { JoinedRoom = roomId; }
            public void CreateRoom(NetworkRoomDescriptor room) { JoinedRoom = room.RoomId; }
            public void PublishSnapshot(NetworkGameSnapshot snapshot) { PublishedSnapshot = snapshot; }
            public void LaunchRoom(NetworkGameSnapshot snapshot, Action<bool, string> completed)
            {
                LaunchedSnapshot = snapshot;
                completed?.Invoke(LaunchShouldSucceed, LaunchShouldSucceed ? null : "launch rejected");
            }
            public void JoinRoomByCode(string roomCode) { JoinedRoomCode = roomCode; }
            public void UpdateMemberSelection(string characterId, bool ready) { }
            public void SendHostHeartbeat() { HostHeartbeatCount++; }
            public void ClaimHost(string newHostUid) { LastClaimedHostUid = newHostUid; }
            public void FetchPublicWaitingRooms(int maxRows, Action<IList<NetworkRoomDescriptor>> completed) { completed?.Invoke(new List<NetworkRoomDescriptor>()); }
            public void SubscribeToPendingActions(Action<IList<NetworkRoomAction>> onActions) { PendingActionsCallback = onActions; }
            public void MarkActionProcessed(string actionId) { ProcessedActionIds.Add(actionId); }
            public void MarkActionProcessed(
                string actionId, NetworkActionResultStatus status, string code,
                Action<bool, string> completed)
            {
                CompletionAttempts++;
                if (DeferCompletion)
                {
                    PendingCompletion = completed;
                    PendingCompletionActionId = actionId;
                    return;
                }
                ProcessedActionIds.Add(actionId);
                completed?.Invoke(true, null);
            }
            public void CompleteDeferred(bool success, string error = null)
            {
                var callback = PendingCompletion;
                PendingCompletion = null;
                if (success && callback != null)
                    ProcessedActionIds.Add(PendingCompletionActionId);
                PendingCompletionActionId = null;
                callback?.Invoke(success, error);
            }
            public void CommitAction(
                string actionId,
                NetworkActionResultStatus status,
                string code,
                NetworkGameSnapshot snapshot,
                IList<string> disconnectedUids,
                Action<bool, string> completed)
            {
                CompletionAttempts++;
                LastCommitSnapshot = snapshot;
                LastCommitDisconnectedUids = disconnectedUids == null
                    ? null : new List<string>(disconnectedUids);
                if (DeferCompletion)
                {
                    PendingCompletion = completed;
                    PendingCompletionActionId = actionId;
                    return;
                }
                ProcessedActionIds.Add(actionId);
                completed?.Invoke(true, null);
            }
            public void UpdateDisconnectedMembers(IList<string> disconnectedUids) { LastDisconnectedUids = new List<string>(disconnectedUids); }
            public void SendAction(NetworkActionEnvelope action) { LastAction = action; }
            public void LeaveRoom() { JoinedRoom = null; }
            public void Disconnect() { Connected = false; ConnectionStateChanged?.Invoke(NetworkConnectionState.Disconnected); }
            public void Push(NetworkGameSnapshot snapshot) { SnapshotReceived?.Invoke(snapshot); }
            public void PushRoom(NetworkRoomDescriptor room) { RoomDescriptorReceived?.Invoke(room); }
            public void PushActions(IList<NetworkRoomAction> actions) { PendingActionsCallback?.Invoke(actions); }
        }

        private static NetworkRoomDescriptor CreateRoom()
        {
            return new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23",
                RoomCode = "ABCD23",
                HostUid = "host",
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
                ActiveModal = "NONE",
                WeatherMode = "AUTO",
                WeatherIntensityPercent = 85,
                GameResult = "NONE",
                GameResultDetails = string.Empty,
                TileStates = new List<string>()
            };
            for (int i = 0; i < 40; i++) snapshot.TileStates.Add("COMMON");
            return snapshot;
        }

        private static NetworkGameSnapshot CreateLaunchSnapshot(NetworkRoomDescriptor room)
        {
            var snapshot = new NetworkGameSnapshot
            {
                RoomId = room.RoomId,
                HostUid = room.HostUid,
                StateVersion = room.StateVersion + 1,
                Status = NetworkRoomStatus.Playing,
                Round = 1,
                ActivePlayerIndex = 0,
                Phase = "PLAYER_TURN_READY",
                ActiveModal = "NONE",
                WeatherMode = "AUTO",
                WeatherIntensityPercent = 85,
                GameResult = "NONE",
                GameResultDetails = string.Empty,
                TileStates = new List<string>(),
                Players = new List<NetworkPlayerSummary>
                {
                    new NetworkPlayerSummary { Id = "carolina", Name = "Carolina", Controller = "HUMAN" },
                    new NetworkPlayerSummary { Id = "soraya", Name = "Soraya", Controller = "HUMAN" },
                    new NetworkPlayerSummary { Id = "matsuko", Name = "Matsuko", Controller = "BOT" },
                    new NetworkPlayerSummary { Id = "moha", Name = "Moha", Controller = "BOT" }
                },
                Speculators = new List<NetworkSpeculatorSummary>
                {
                    new NetworkSpeculatorSummary { Id = 1, Name = "Fondo", Position = 0 }
                }
            };
            for (int i = 0; i < 40; i++) snapshot.TileStates.Add("COMMON");
            return snapshot;
        }

        [Test]
        public void TryLaunchRoom_IsHostOnlyAndWaitsForAuthoritativeRoomDescriptor()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("host", "room_ABCD23");
                var room = CreateRoom();
                room.Status = NetworkRoomStatus.Waiting;
                room.StateVersion = 5;
                room.Round = 1;
                session.SetRoomDescriptor(room);

                bool callbackSuccess = false;
                string callbackError = null;
                string rejection;
                var snapshot = CreateLaunchSnapshot(room);

                Assert.IsTrue(session.TryLaunchRoom(snapshot,
                    (success, error) => { callbackSuccess = success; callbackError = error; },
                    out rejection), rejection);
                Assert.IsTrue(callbackSuccess, callbackError);
                Assert.AreSame(snapshot, transport.LaunchedSnapshot);
                Assert.AreEqual(NetworkRoomStatus.Waiting, session.Room.Status);
                Assert.AreEqual(5, session.Room.StateVersion);

                var nextRoom = CreateRoom();
                nextRoom.Status = NetworkRoomStatus.Playing;
                nextRoom.StateVersion = 6;
                nextRoom.Round = 1;
                session.SetRoomDescriptor(nextRoom);
                Assert.AreEqual(NetworkRoomStatus.Playing, session.Room.Status);
                Assert.AreEqual(6, session.Room.StateVersion);
            }
        }

        [Test]
        public void TryLaunchRoom_RejectsGuestStaleVersionAndBackendFailure()
        {
            var guestTransport = new FakeTransport();
            using (var guest = new CommonspolyNetworkSession(guestTransport))
            {
                guest.Connect("guest", "room_ABCD23");
                var room = CreateRoom();
                room.Status = NetworkRoomStatus.Waiting;
                room.StateVersion = 5;
                room.Round = 1;
                guest.SetRoomDescriptor(room);
                string rejection;

                Assert.IsFalse(guest.TryLaunchRoom(CreateLaunchSnapshot(room), null, out rejection));
                Assert.AreEqual("HOST_ONLY_ROOM_LAUNCH", rejection);
            }

            var hostTransport = new FakeTransport { LaunchShouldSucceed = false };
            using (var host = new CommonspolyNetworkSession(hostTransport))
            {
                host.Connect("host", "room_ABCD23");
                var room = CreateRoom();
                room.Status = NetworkRoomStatus.Waiting;
                room.StateVersion = 5;
                room.Round = 1;
                host.SetRoomDescriptor(room);
                var stale = CreateLaunchSnapshot(room);
                stale.StateVersion++;
                string rejection;

                Assert.IsFalse(host.TryLaunchRoom(stale, null, out rejection));
                Assert.AreEqual("INVALID_INITIAL_LAUNCH_SNAPSHOT", rejection);

                bool callbackSuccess = true;
                string callbackError = null;
                Assert.IsTrue(host.TryLaunchRoom(CreateLaunchSnapshot(room),
                    (success, error) => { callbackSuccess = success; callbackError = error; },
                    out rejection), rejection);
                Assert.IsFalse(callbackSuccess);
                StringAssert.Contains("ROOM_LAUNCH_FAILED", callbackError);
                Assert.AreEqual(NetworkRoomStatus.Waiting, host.Room.Status);
            }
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
        public void ConnectAuthenticated_OpensTransportWithoutJoiningRoom()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.ConnectAuthenticated("host");
                Assert.IsTrue(transport.Connected);
                Assert.IsNull(transport.JoinedRoom);
                Assert.AreEqual("host", session.LocalUid);
                Assert.IsNull(session.Room);
                Assert.AreEqual(NetworkConnectionState.Connected, session.ConnectionState);
            }
        }

        [Test]
        public void TryCreateRoom_CreatesWaitingRoomAndWaitsForAuthoritativeDescriptor()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.ConnectAuthenticated("host");
                var room = new NetworkRoomDescriptor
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

                string rejection;
                Assert.IsTrue(session.TryCreateRoom(room, out rejection), rejection);
                Assert.AreEqual("room_ABCD23", transport.JoinedRoom);
                Assert.IsNull(session.Room);
                Assert.IsFalse(session.IsHost);

                transport.PushRoom(room);
                Assert.IsNotNull(session.Room);
                Assert.IsTrue(session.IsHost);
                Assert.AreEqual("host", session.LocalUid);
            }
        }

        [Test]
        public void TryCreateRoom_RejectsGuestHostAndUnverifiedRoomState()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.ConnectAuthenticated("host");
                var room = new NetworkRoomDescriptor
                {
                    RoomId = "room_ABCD23",
                    RoomCode = "ABCD23",
                    HostUid = "guest",
                    Status = NetworkRoomStatus.Waiting,
                    StateVersion = 1,
                    Round = 1,
                    ActivePlayerIndex = 0,
                    MaxPlayers = 4,
                    MemberUids = new List<string> { "guest" },
                    Members = new List<NetworkMemberInfo>
                    {
                        new NetworkMemberInfo
                        {
                            Uid = "guest",
                            DisplayAlias = "Guest",
                            CharacterId = "carolina",
                            Ready = true,
                            IsHost = true
                        }
                    }
                };

                string rejection;
                Assert.IsFalse(session.TryCreateRoom(room, out rejection));
                Assert.AreEqual("ROOM_HOST_MUST_MATCH_LOCAL_UID", rejection);
                Assert.IsNull(transport.JoinedRoom);

                room.HostUid = "host";
                room.MemberUids[0] = "host";
                room.Members[0].Uid = "host";
                room.Members[0].IsHost = true;
                room.Status = NetworkRoomStatus.Playing;
                Assert.IsFalse(session.TryCreateRoom(room, out rejection));
                Assert.AreEqual("NEW_ROOM_MUST_START_WITH_READY_CREATOR", rejection);
                Assert.IsNull(transport.JoinedRoom);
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
        public void HostCannotPublishSnapshotWhileRoomIsStillWaiting()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("host", "room_ABCD23");
                var room = CreateRoom();
                room.Status = NetworkRoomStatus.Waiting;
                session.SetRoomDescriptor(room);

                var snapshot = CreateSnapshot(5);
                snapshot.Players = new List<NetworkPlayerSummary>
                {
                    new NetworkPlayerSummary { Id = "carolina", Name = "Carolina", Color = "#D946EF", Controller = "HUMAN" },
                    new NetworkPlayerSummary { Id = "soraya", Name = "Soraya", Color = "#3B82F6", Controller = "HUMAN" }
                };

                string rejection;
                Assert.IsFalse(session.TryPublishSnapshot(snapshot, out rejection));
                Assert.AreEqual("ROOM_NOT_PLAYING", rejection);
                Assert.IsNull(transport.PublishedSnapshot);
            }
        }

        [Test]
        public void Snapshot_AcceptsInitialSnapshotAtSameVersionAsRoomDescriptor()
        {
            using (var session = new CommonspolyNetworkSession(new FakeTransport()))
            {
                session.Connect("guest", "room_ABCD23");
                var room = CreateRoom();
                room.StateVersion = 5;
                room.Round = 2;
                room.ActivePlayerIndex = 1;
                session.SetRoomDescriptor(room);

                string rejection;
                Assert.IsTrue(session.TryAcceptSnapshot(CreateSnapshot(5), out rejection), rejection);
                Assert.AreEqual(5, session.LatestSnapshot.StateVersion);
                Assert.IsFalse(session.TryAcceptSnapshot(CreateSnapshot(5), out rejection));
                Assert.AreEqual("STALE_OR_DUPLICATE_VERSION", rejection);
            }
        }

        [Test]
        public void Snapshot_AcceptsFinalGameOverStateAndClosesRoom()
        {
            using (var session = new CommonspolyNetworkSession(new FakeTransport()))
            {
                session.Connect("guest", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());
                var snapshot = CreateSnapshot(5);
                snapshot.Status = NetworkRoomStatus.Finished;
                snapshot.Phase = "GAME_OVER";
                snapshot.GameResult = "VICTORY";

                string rejection;
                Assert.IsTrue(session.TryAcceptSnapshot(snapshot, out rejection), rejection);
                Assert.AreEqual(NetworkRoomStatus.Finished, session.Room.Status);
                Assert.AreEqual(GameResult.Victory, session.LatestSnapshot.GameResult);
            }
        }

        [Test]
        public void Snapshot_RejectsPlayingStateAfterRoomHasFinished()
        {
            using (var session = new CommonspolyNetworkSession(new FakeTransport()))
            {
                session.Connect("guest", "room_ABCD23");
                var room = CreateRoom();
                room.Status = NetworkRoomStatus.Finished;
                session.SetRoomDescriptor(room);
                var snapshot = CreateSnapshot(5);
                snapshot.Status = NetworkRoomStatus.Playing;

                string rejection;
                Assert.IsFalse(session.TryAcceptSnapshot(snapshot, out rejection));
                Assert.AreEqual("ROOM_ALREADY_FINISHED", rejection);
            }
        }

        [Test]
        public void HostPublishesOnlyTheNextAuthoritativeSnapshotVersion()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("host", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());

                var snapshot = CreateSnapshot(5);
                snapshot.Players = new List<NetworkPlayerSummary>
                {
                    new NetworkPlayerSummary { Id = "carolina", Controller = "HUMAN" },
                    new NetworkPlayerSummary { Id = "soraya", Controller = "HUMAN" }
                };

                string rejection;
                Assert.IsTrue(session.TryPublishSnapshot(snapshot, out rejection), rejection);
                Assert.AreSame(snapshot, transport.PublishedSnapshot);
                Assert.AreEqual(5, session.Room.StateVersion);

                Assert.IsFalse(session.TryPublishSnapshot(snapshot, out rejection));
                Assert.AreEqual("SNAPSHOT_VERSION_NOT_NEXT", rejection);
            }

            var guestTransport = new FakeTransport();
            using (var guestSession = new CommonspolyNetworkSession(guestTransport))
            {
                guestSession.Connect("guest", "room_ABCD23");
                guestSession.SetRoomDescriptor(CreateRoom());
                var snapshot = CreateSnapshot(5);
                snapshot.Players = new List<NetworkPlayerSummary>
                {
                    new NetworkPlayerSummary { Id = "carolina", Controller = "HUMAN" },
                    new NetworkPlayerSummary { Id = "soraya", Controller = "HUMAN" }
                };

                string rejection;
                Assert.IsFalse(guestSession.TryPublishSnapshot(snapshot, out rejection));
                Assert.AreEqual("HOST_ONLY_SNAPSHOT_PUBLICATION", rejection);
                Assert.IsNull(guestTransport.PublishedSnapshot);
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
                    DisplayAlias = "Guest",
                    TargetRound = 2,
                    Kind = NetworkActionKind.RollDice,
                    PayloadJson = string.Empty
                };
                string rejection;
                Assert.IsTrue(session.TrySubmitAction(action, out rejection), rejection);

                action.DisplayAlias = "Fake";
                Assert.IsFalse(session.TrySubmitAction(action, out rejection));
                Assert.AreEqual("DISPLAY_ALIAS_MISMATCH", rejection);
                action.DisplayAlias = "Guest";

                action.TargetRound = 1;
                Assert.IsFalse(session.TrySubmitAction(action, out rejection));
                Assert.AreEqual("ROUND_MISMATCH", rejection);
            }

            using (var hostSession = new CommonspolyNetworkSession(new FakeTransport()))
            {
                hostSession.Connect("host", "room_ABCD23");
                hostSession.SetRoomDescriptor(CreateRoom());
                var hostAction = new NetworkActionEnvelope
                {
                    ActionId = "act_host",
                    RoomId = "room_ABCD23",
                    Uid = "host",
                    HostUid = "host",
                    DisplayAlias = "Host",
                    TargetRound = 2,
                    Kind = NetworkActionKind.RollDice,
                    PayloadJson = string.Empty
                };
                string rejection;
                Assert.IsFalse(hostSession.TrySubmitAction(hostAction, out rejection));
                Assert.AreEqual("HOST_ACTIONS_ARE_LOCAL", rejection);
            }
        }

        [Test]
        public void TrySendHostHeartbeat_RequiresConnectedCurrentHost()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("host", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());

                string rejection;
                Assert.IsTrue(session.TrySendHostHeartbeat(out rejection), rejection);
                Assert.AreEqual(1, transport.HostHeartbeatCount);

                var guestRoom = CreateRoom();
                guestRoom.HostUid = "guest";
                guestRoom.Members[0].IsHost = false;
                guestRoom.Members[1].IsHost = true;
                session.SetRoomDescriptor(guestRoom);

                Assert.IsFalse(session.TrySendHostHeartbeat(out rejection));
                Assert.AreEqual("HOST_ONLY_HEARTBEAT", rejection);
                Assert.AreEqual(1, transport.HostHeartbeatCount);
            }
        }

        [Test]
        public void TryClaimHost_RequiresExpiredHeartbeatAndWaitsForAuthoritativeRoomUpdate()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("guest", "room_ABCD23");
                var room = CreateRoom();
                room.HostHeartbeatAtUnixMilliseconds = 1000;
                session.SetRoomDescriptor(room);

                string rejection;
                Assert.IsFalse(session.TryClaimHost(26000, out rejection));
                Assert.AreEqual("HOST_STILL_ACTIVE", rejection);
                Assert.IsNull(transport.LastClaimedHostUid);

                Assert.IsTrue(session.TryClaimHost(26001, out rejection), rejection);
                Assert.AreEqual("guest", transport.LastClaimedHostUid);
                Assert.IsFalse(session.IsHost,
                    "The client must not grant itself authority before Firestore confirms the takeover.");
                Assert.AreEqual("host", session.Room.HostUid);

                var migratedRoom = CreateRoom();
                migratedRoom.HostUid = "guest";
                migratedRoom.HostHeartbeatAtUnixMilliseconds = 26001;
                migratedRoom.StateVersion = 5;
                migratedRoom.Members[0].IsHost = false;
                migratedRoom.Members[1].IsHost = true;
                transport.PushRoom(migratedRoom);

                Assert.IsTrue(session.IsHost,
                    "Authority changes only after the authenticated room descriptor is received.");
                Assert.AreEqual("guest", session.Room.HostUid);
            }
        }

        [Test]
        public void RoomDescriptor_RejectsOlderHeartbeatAfterHostTakeover()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("guest", "room_ABCD23");
                var room = CreateRoom();
                room.HostHeartbeatAtUnixMilliseconds = 1000;
                session.SetRoomDescriptor(room);

                string rejection;
                Assert.IsTrue(session.TryClaimHost(26001, out rejection), rejection);

                var migratedRoom = CreateRoom();
                migratedRoom.HostUid = "guest";
                migratedRoom.StateVersion = 5;
                migratedRoom.HostHeartbeatAtUnixMilliseconds = 26001;
                transport.PushRoom(migratedRoom);
                Assert.IsTrue(session.IsHost);

                var staleRoom = CreateRoom();
                staleRoom.StateVersion = 5;
                staleRoom.HostHeartbeatAtUnixMilliseconds = 1000;
                transport.PushRoom(staleRoom);

                Assert.AreEqual("guest", session.Room.HostUid,
                    "A delayed descriptor from the previous host cannot reverse a confirmed takeover.");
                Assert.AreEqual("STALE_HOST_HEARTBEAT", session.LastError);
            }
        }

        [Test]
        public void TryClaimHost_RejectsFinishedRoom()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("guest", "room_ABCD23");
                var room = CreateRoom();
                room.Status = NetworkRoomStatus.Finished;
                room.HostHeartbeatAtUnixMilliseconds = 1000;
                session.SetRoomDescriptor(room);

                string rejection;
                Assert.IsFalse(session.TryClaimHost(26001, out rejection));
                Assert.AreEqual("ROOM_FINISHED", rejection);
                Assert.IsNull(transport.LastClaimedHostUid);
            }
        }

        [Test]
        public void PendingActions_AreHostOnlyAndFilterInvalidOrDuplicateGuestIntents()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("host", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());
                IList<NetworkRoomAction> received = null;
                session.PendingActionsReceived += actions => received = actions;
                session.SubscribeToPendingActions();

                transport.PushActions(new List<NetworkRoomAction>
                {
                    new NetworkRoomAction
                    {
                        ActionId = "act_valid", Uid = "guest", HostUid = "host",
                        DisplayAlias = "Guest", Kind = NetworkActionKind.RollDice,
                        PayloadText = "", TargetRound = 2, Processed = false,
                        CreatedAtUnixMilliseconds = 200
                    },
                    new NetworkRoomAction
                    {
                        ActionId = "act_earlier", Uid = "guest", HostUid = "host",
                        DisplayAlias = "Guest", Kind = NetworkActionKind.StayAgora,
                        PayloadText = "", TargetRound = 2, Processed = false,
                        CreatedAtUnixMilliseconds = 100
                    },
                    new NetworkRoomAction
                    {
                        ActionId = "act_intruder", Uid = "intruder", HostUid = "host",
                        DisplayAlias = "Intruso", Kind = NetworkActionKind.RollDice,
                        PayloadText = "", TargetRound = 2, Processed = false
                    },
                    new NetworkRoomAction
                    {
                        ActionId = "act_old_round", Uid = "guest", HostUid = "host",
                        DisplayAlias = "Guest", Kind = NetworkActionKind.RollDice,
                        PayloadText = "", TargetRound = 1, Processed = false,
                        CreatedAtUnixMilliseconds = 125
                    },
                    new NetworkRoomAction
                    {
                        ActionId = "act_old_epoch", Uid = "guest", HostUid = "previous_host",
                        DisplayAlias = "Guest", Kind = NetworkActionKind.Chat,
                        PayloadText = "Mensaje pendiente de la época anterior",
                        TargetRound = 2, Processed = false,
                        CreatedAtUnixMilliseconds = 150
                    },
                    new NetworkRoomAction
                    {
                        ActionId = "act_departed_member", Uid = "departed", HostUid = "host",
                        DisplayAlias = "Departed", Kind = NetworkActionKind.Chat,
                        PayloadText = "Mensaje en cola al salir",
                        TargetRound = 2, Processed = false,
                        CreatedAtUnixMilliseconds = 175
                    },
                    new NetworkRoomAction
                    {
                        ActionId = "act_alias_spoof", Uid = "guest", HostUid = "host",
                        DisplayAlias = "Impostora", Kind = NetworkActionKind.RollDice,
                        PayloadText = "", TargetRound = 2, Processed = false
                    },
                    new NetworkRoomAction
                    {
                        ActionId = "act_processed", Uid = "guest", HostUid = "host",
                        DisplayAlias = "Invitada", Kind = NetworkActionKind.RollDice,
                        PayloadText = "", TargetRound = 2, Processed = true
                    }
                });

                Assert.IsNotNull(received);
                Assert.AreEqual(5, received.Count);
                Assert.AreEqual("act_earlier", received[0].ActionId);
                Assert.AreEqual("act_old_round", received[1].ActionId);
                Assert.AreEqual("act_old_epoch", received[2].ActionId);
                Assert.AreEqual("act_departed_member", received[3].ActionId);
                Assert.AreEqual("act_valid", received[4].ActionId);
                transport.PushActions(new List<NetworkRoomAction>(received));
                Assert.AreEqual(5, received.Count);
            }

            using (var guestSession = new CommonspolyNetworkSession(new FakeTransport()))
            {
                guestSession.Connect("guest", "room_ABCD23");
                guestSession.SetRoomDescriptor(CreateRoom());
                Assert.Throws<InvalidOperationException>(() => guestSession.SubscribeToPendingActions());
            }
        }

        [Test]
        public void CompletePendingAction_RetriesReceiptWithoutReapplyingAction()
        {
            var transport = new FakeTransport { DeferCompletion = true };
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("host", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());
                session.SubscribeToPendingActions();
                var action = new NetworkRoomAction
                {
                    ActionId = "act_retry_ack", Uid = "guest", HostUid = "host",
                    DisplayAlias = "Guest", Kind = NetworkActionKind.Chat,
                    PayloadText = "Hola", TargetRound = 2, Processed = false
                };
                transport.PushActions(new List<NetworkRoomAction> { action });

                Assert.IsTrue(session.TryCompletePendingAction(
                    "act_retry_ack", NetworkActionResultStatus.Accepted, "OK"));
                Assert.AreEqual(1, transport.CompletionAttempts);
                Assert.IsEmpty(transport.ProcessedActionIds);

                transport.CompleteDeferred(false, "temporarily unavailable");
                Assert.IsEmpty(transport.ProcessedActionIds);
                Assert.AreEqual(1, session.RetryPendingActionCompletions(
                    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 3000));
                Assert.AreEqual(2, transport.CompletionAttempts);

                transport.CompleteDeferred(true);
                CollectionAssert.Contains(transport.ProcessedActionIds, "act_retry_ack");
                Assert.IsFalse(session.TryCompletePendingAction(
                    "act_retry_ack", NetworkActionResultStatus.Accepted, "OK"));
            }
        }

        [Test]
        public void RoomDescriptorHostEpochChangeClearsInFlightActionCommitCache()
        {
            var transport = new FakeTransport { DeferCompletion = true };
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("host", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());
                session.SubscribeToPendingActions();
                transport.PushActions(new List<NetworkRoomAction>
                {
                    new NetworkRoomAction
                    {
                        ActionId = "act_old_epoch_commit", Uid = "guest", HostUid = "host",
                        DisplayAlias = "Guest", Kind = NetworkActionKind.Chat,
                        PayloadText = "Hola", TargetRound = 2, Processed = false
                    }
                });

                Assert.IsTrue(session.TryCommitPendingAction(
                    "act_old_epoch_commit", NetworkActionResultStatus.Accepted, "OK",
                    null, null, null));
                Assert.AreEqual(1, transport.CompletionAttempts);

                var successorRoom = CreateRoom();
                successorRoom.HostUid = "guest";
                successorRoom.StateVersion = 5;
                successorRoom.HostHeartbeatAtUnixMilliseconds = 26001;
                transport.PushRoom(successorRoom);
                Assert.IsFalse(session.IsHost);

                // Simulate a later takeover back to this client. Its old callback
                // must not be retried or reused under the new host epoch.
                var regainedRoom = CreateRoom();
                regainedRoom.StateVersion = 5;
                regainedRoom.HostHeartbeatAtUnixMilliseconds = 26002;
                transport.PushRoom(regainedRoom);
                Assert.IsTrue(session.IsHost);
                session.SubscribeToPendingActions();

                Assert.IsFalse(session.TryCommitPendingAction(
                    "act_old_epoch_commit", NetworkActionResultStatus.Accepted, "OK",
                    null, null, null));
                Assert.AreEqual(1, transport.CompletionAttempts,
                    "A receipt from the previous host epoch must not be retried.");
            }
        }

        [Test]
        public void CommitPendingAction_RetriesSameSnapshotAndUpdatesAuthoritativeVersion()
        {
            var transport = new FakeTransport { DeferCompletion = true };
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("host", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());
                session.SubscribeToPendingActions();
                transport.PushActions(new List<NetworkRoomAction>
                {
                    new NetworkRoomAction
                    {
                        ActionId = "act_atomic_snapshot", Uid = "guest", HostUid = "host",
                        DisplayAlias = "Guest", Kind = NetworkActionKind.RollDice,
                        PayloadText = "", TargetRound = 2, Processed = false
                    }
                });

                var snapshot = new NetworkGameSnapshot
                {
                    RoomId = "room_ABCD23", HostUid = "host",
                    StateVersion = 5, Round = 2, ActivePlayerIndex = 0,
                    Status = NetworkRoomStatus.Playing
                };
                int callbackFailures = 0;
                bool callbackSucceeded = false;
                Assert.IsTrue(session.TryCommitPendingAction(
                    "act_atomic_snapshot", NetworkActionResultStatus.Accepted, "OK",
                    snapshot, null,
                    (success, error) =>
                    {
                        if (success) callbackSucceeded = true;
                        else callbackFailures++;
                    }));

                Assert.AreSame(snapshot, transport.LastCommitSnapshot);
                transport.CompleteDeferred(false, "temporary network failure");
                Assert.AreEqual(1, callbackFailures);
                Assert.IsNull(session.LatestSnapshot);

                Assert.AreEqual(1, session.RetryPendingActionCompletions(
                    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 3000));
                Assert.AreSame(snapshot, transport.LastCommitSnapshot,
                    "The host must retry the exact snapshot without rerunning gameplay.");
                transport.CompleteDeferred(true);

                Assert.IsTrue(callbackSucceeded);
                Assert.AreEqual(5, session.Room.StateVersion);
                Assert.AreSame(snapshot, session.LatestSnapshot);
                CollectionAssert.Contains(transport.ProcessedActionIds, "act_atomic_snapshot");
            }
        }

        [Test]
        public void FinalActionCommit_CanRetryAfterRoomDescriptorBecomesFinished()
        {
            var transport = new FakeTransport { DeferCompletion = true };
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("host", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());
                session.SubscribeToPendingActions();
                transport.PushActions(new List<NetworkRoomAction>
                {
                    new NetworkRoomAction
                    {
                        ActionId = "act_final_commit", Uid = "guest", HostUid = "host",
                        DisplayAlias = "Guest", Kind = NetworkActionKind.RollDice,
                        PayloadText = "", TargetRound = 2, Processed = false
                    }
                });

                var finalSnapshot = new NetworkGameSnapshot
                {
                    RoomId = "room_ABCD23", HostUid = "host",
                    StateVersion = 5, Round = 20, ActivePlayerIndex = 0,
                    Status = NetworkRoomStatus.Finished
                };
                Assert.IsTrue(session.TryCommitPendingAction(
                    "act_final_commit", NetworkActionResultStatus.Accepted, "OK",
                    finalSnapshot, null, null));

                // Simulate an unknown transaction response followed by the room
                // listener delivering the atomically committed final state.
                transport.CompleteDeferred(false, "response lost after commit");
                session.Room.StateVersion = finalSnapshot.StateVersion;
                session.Room.Status = NetworkRoomStatus.Finished;

                Assert.AreEqual(1, session.RetryPendingActionCompletions(
                    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 3000));
                Assert.AreEqual(2, transport.CompletionAttempts);
                transport.CompleteDeferred(true);

                CollectionAssert.Contains(transport.ProcessedActionIds, "act_final_commit");
                Assert.AreEqual(NetworkRoomStatus.Finished, session.Room.Status);
                Assert.AreSame(finalSnapshot, session.LatestSnapshot);
            }
        }

        [Test]
        public void CompletePendingAction_MarksOnlyDeliveredActionAndPreventsDuplicateAck()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("host", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());
                session.SubscribeToPendingActions();
                var action = new NetworkRoomAction
                {
                    ActionId = "act_ack", Uid = "guest", HostUid = "host",
                    DisplayAlias = "Invitada", Kind = NetworkActionKind.StayAgora,
                    PayloadText = "", TargetRound = 2, Processed = false
                };
                transport.PushActions(new List<NetworkRoomAction> { action });

                Assert.IsTrue(session.TryCompletePendingAction("act_ack"));
                Assert.AreEqual(1, transport.ProcessedActionIds.Count);
                Assert.AreEqual("act_ack", transport.ProcessedActionIds[0]);
                Assert.IsFalse(session.TryCompletePendingAction("act_ack"));
                Assert.AreEqual(1, transport.ProcessedActionIds.Count);
            }
        }

        [Test]
        public void HostCanUpdateDisconnectedMembersOnlyForRoomMembers()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("host", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());
                string rejection;

                Assert.IsTrue(session.TryUpdateDisconnectedMembers(new List<string> { "guest" }, out rejection), rejection);
                CollectionAssert.AreEqual(new[] { "guest" }, transport.LastDisconnectedUids);
                CollectionAssert.AreEqual(new[] { "guest" }, session.Room.DisconnectedUids);

                Assert.IsFalse(session.TryUpdateDisconnectedMembers(new List<string> { "stranger" }, out rejection));
                Assert.AreEqual("INVALID_DISCONNECTED_MEMBER", rejection);
                Assert.IsFalse(session.TryUpdateDisconnectedMembers(new List<string> { "guest", "guest" }, out rejection));
            }
        }

        [Test]
        public void GuestCannotUpdateDisconnectedMemberList()
        {
            var transport = new FakeTransport();
            using (var session = new CommonspolyNetworkSession(transport))
            {
                session.Connect("guest", "room_ABCD23");
                session.SetRoomDescriptor(CreateRoom());
                string rejection;

                Assert.IsFalse(session.TryUpdateDisconnectedMembers(new List<string> { "host" }, out rejection));
                Assert.AreEqual("HOST_ONLY", rejection);
                Assert.IsNull(transport.LastDisconnectedUids);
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
