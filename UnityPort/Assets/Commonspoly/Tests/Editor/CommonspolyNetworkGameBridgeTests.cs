using System;
using System.Collections.Generic;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Networking;
using Commonspoly.Core.Rules;
using Commonspoly.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyNetworkGameBridgeTests
    {
        private sealed class FakeTransport :
            ICommonspolyRoomTransport, ICommonspolyActionResultTransport,
            ICommonspolyActionCompletionTransport, ICommonspolyActionCommitTransport,
            ICommonspolyMemberPresenceTransport, ICommonspolyPresenceReconciliationTransport
        {
            public event Action<NetworkGameSnapshot> SnapshotReceived;
            public event Action<NetworkConnectionState> ConnectionStateChanged;
            public event Action<NetworkRoomDescriptor> RoomDescriptorReceived;
            public event Action<NetworkActionResult> ActionResultReceived;
            public event Action<IList<NetworkMemberPresence>> MemberPresenceReceived;
            public NetworkActionEnvelope LastAction;
            public int SendActionCount;
            public NetworkGameSnapshot PublishedSnapshot;
            public int PendingActionSubscriptionCount;
            public int MemberPresenceSubscriptionCount;
            public int MemberPresencePublishCount;
            public bool LastMemberPresenceConnected;
            public int PresenceReconciliationCount;
            public NetworkGameSnapshot ReconciledPresenceSnapshot;
            public IList<string> ReconciledDisconnectedUids;
            public int HostHeartbeatCount;
            public string LastClaimedHostUid;
            public Action<IList<NetworkRoomAction>> PendingActionsCallback;
            public readonly List<string> ProcessedActionIds = new List<string>();
            public NetworkActionResultStatus LastCompletionStatus;
            public string LastCompletionCode;
            public int ActionCommitAttempts;
            public bool DeferActionCommit;
            public Action<bool, string> PendingActionCommit;
            public string PendingActionCommitId;
            public NetworkGameSnapshot LastCommittedActionSnapshot;
            public IList<string> LastCommittedDisconnectedUids;

            public void Connect() { ConnectionStateChanged?.Invoke(NetworkConnectionState.Connected); }
            public void JoinRoom(string roomId) { }
            public void CreateRoom(NetworkRoomDescriptor room) { }
            public void PublishSnapshot(NetworkGameSnapshot snapshot) { PublishedSnapshot = snapshot; }
            public void JoinRoomByCode(string roomCode) { }
            public void UpdateMemberSelection(string characterId, bool ready) { }
            public void SendHostHeartbeat() { HostHeartbeatCount++; }
            public void ClaimHost(string newHostUid) { LastClaimedHostUid = newHostUid; }
            public void FetchPublicWaitingRooms(int maxRows, Action<IList<NetworkRoomDescriptor>> completed)
            {
                completed?.Invoke(new List<NetworkRoomDescriptor>());
            }
            public void SubscribeToPendingActions(Action<IList<NetworkRoomAction>> onActions)
            {
                PendingActionsCallback = onActions;
            }
            public void MarkActionProcessed(string actionId) { ProcessedActionIds.Add(actionId); }
            public void MarkActionProcessed(
                string actionId, NetworkActionResultStatus status, string code,
                Action<bool, string> completed)
            {
                LastCompletionStatus = status;
                LastCompletionCode = code;
                ProcessedActionIds.Add(actionId);
                completed?.Invoke(true, null);
            }
            public void CommitAction(
                string actionId,
                NetworkActionResultStatus status,
                string code,
                NetworkGameSnapshot snapshot,
                IList<string> disconnectedUids,
                Action<bool, string> completed)
            {
                ActionCommitAttempts++;
                LastCompletionStatus = status;
                LastCompletionCode = code;
                LastCommittedActionSnapshot = snapshot;
                LastCommittedDisconnectedUids = disconnectedUids == null
                    ? null : new List<string>(disconnectedUids);
                if (DeferActionCommit)
                {
                    PendingActionCommit = completed;
                    PendingActionCommitId = actionId;
                    return;
                }

                ProcessedActionIds.Add(actionId);
                if (snapshot != null) PublishedSnapshot = snapshot;
                completed?.Invoke(true, null);
            }
            public void CompletePendingActionCommit(bool success, string error = null)
            {
                var callback = PendingActionCommit;
                string actionId = PendingActionCommitId;
                PendingActionCommit = null;
                PendingActionCommitId = null;
                if (success && actionId != null)
                {
                    ProcessedActionIds.Add(actionId);
                    if (LastCommittedActionSnapshot != null)
                        PublishedSnapshot = LastCommittedActionSnapshot;
                }
                callback?.Invoke(success, error);
            }
            public void PublishMemberPresence(bool connected, Action<bool, string> completed)
            {
                MemberPresencePublishCount++;
                LastMemberPresenceConnected = connected;
                completed?.Invoke(true, null);
            }
            public void SubscribeToMemberPresence() { MemberPresenceSubscriptionCount++; }
            public void ReconcileMemberPresence(
                NetworkGameSnapshot snapshot, IList<string> disconnectedUids,
                Action<bool, string> completed)
            {
                PresenceReconciliationCount++;
                ReconciledPresenceSnapshot = snapshot;
                ReconciledDisconnectedUids = disconnectedUids == null
                    ? null : new List<string>(disconnectedUids);
                PublishedSnapshot = snapshot;
                completed?.Invoke(true, null);
            }
            public void PushMemberPresence(IList<NetworkMemberPresence> presences)
            {
                MemberPresenceReceived?.Invoke(presences);
            }
            public void UpdateDisconnectedMembers(IList<string> disconnectedUids) { }
            public void SendAction(NetworkActionEnvelope action) { LastAction = action; SendActionCount++; }
            public void LeaveRoom() { }
            public void Disconnect() { }
            public void PushConnectionState(NetworkConnectionState state)
            {
                ConnectionStateChanged?.Invoke(state);
            }
            public void PushSnapshot(NetworkGameSnapshot snapshot)
            {
                SnapshotReceived?.Invoke(snapshot);
            }
            public void PushActionResult(NetworkActionResult result)
            {
                ActionResultReceived?.Invoke(result);
            }
        }

        private static NetworkRoomDescriptor CreateRoom(bool guestDisconnected = false)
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
                Difficulty = "EN_TRANSICION",
                RulesetMode = "EXPANDED",
                MemberUids = new List<string> { "host", "guest" },
                DisconnectedUids = guestDisconnected
                    ? new List<string> { "guest" }
                    : new List<string>(),
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo { Uid = "host", DisplayAlias = "Host", CharacterId = "carolina", IsHost = true },
                    new NetworkMemberInfo { Uid = "guest", DisplayAlias = "Guest", CharacterId = "chelsea", IsHost = false }
                }
            };
        }

        private static NetworkGameSnapshot CreateSnapshot(string activeCharacterId)
        {
            var otherCharacterId = activeCharacterId == "carolina" ? "chelsea" : "carolina";
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 77u,
                Mode = GameMode.OnlineMultiplayer,
                PlayerCount = 2,
                SpeculatorCount = 0,
                Ruleset = RulesetMode.Expanded,
                SelectedCharacterIds = new List<string> { activeCharacterId, otherCharacterId }
            });
            var room = new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23",
                HostUid = "host"
            };
            return CommonspolySnapshotMapper.Create(state, room, 5);
        }

        private static NetworkRoomDescriptor CreateFourPlayerRoom()
        {
            var room = CreateRoom();
            room.MaxPlayers = 4;
            room.StateVersion = 4;
            room.MemberUids = new List<string> { "host", "guest", "guest2", "guest3" };
            room.Members = new List<NetworkMemberInfo>
            {
                new NetworkMemberInfo { Uid = "host", DisplayAlias = "Host", CharacterId = "carolina", IsHost = true },
                new NetworkMemberInfo { Uid = "guest", DisplayAlias = "Guest", CharacterId = "chelsea", IsHost = false },
                new NetworkMemberInfo { Uid = "guest2", DisplayAlias = "Guest Two", CharacterId = "matsuko", IsHost = false },
                new NetworkMemberInfo { Uid = "guest3", DisplayAlias = "Guest Three", CharacterId = "moha", IsHost = false }
            };
            return room;
        }

        private static NetworkGameSnapshot CreateFourPlayerSnapshot(NetworkRoomDescriptor room)
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 179u,
                Mode = GameMode.OnlineMultiplayer,
                PlayerCount = 4,
                SpeculatorCount = 1,
                Ruleset = RulesetMode.Expanded,
                SelectedCharacterIds = new List<string>
                    { "carolina", "chelsea", "matsuko", "moha" }
            });
            return CommonspolySnapshotMapper.Create(state, room, room.StateVersion + 1);
        }

        private static CommonspolyNetworkGameBridge CreateBridge(
            CommonspolyNetworkSession network,
            out GameObject root)
        {
            root = new GameObject("CommonspolyNetworkGameBridgeTests");
            var game = root.AddComponent<CommonspolyGameSession>();
            var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
            bridge.Initialize(network, game);
            bridge.SendMessage("Update");
            return bridge;
        }

        [Test]
        public void HostBridgeSendsHeartbeatOnAttachAndDoesNotSpamWithinInterval()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("host", "room_ABCD23");
                var waitingRoom = CreateRoom();
                waitingRoom.Status = NetworkRoomStatus.Waiting;
                network.SetRoomDescriptor(waitingRoom);

                GameObject root;
                var bridge = CreateBridge(network, out root);
                try
                {
                    Assert.AreEqual(1, transport.HostHeartbeatCount);
                    bridge.SendMessage("Update");
                    Assert.AreEqual(1, transport.HostHeartbeatCount,
                        "A second frame inside the ten-second lease interval must not send another heartbeat.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void ConnectedGuestDoesNotAttemptTakeoverForWaitingLobby()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                var room = CreateRoom();
                room.Status = NetworkRoomStatus.Waiting;
                room.HostHeartbeatAtUnixMilliseconds =
                    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() -
                    CommonspolyRoomLifecycleRules.HostStaleAfterMilliseconds - 1000L;
                network.SetRoomDescriptor(room);

                GameObject root;
                var bridge = CreateBridge(network, out root);
                try
                {
                    Assert.IsNull(transport.LastClaimedHostUid,
                        "The current migration transaction requires a playing-game snapshot.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void ConnectedGuestAttemptsAtomicTakeoverAfterHostHeartbeatExpires()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                var room = CreateRoom();
                room.HostHeartbeatAtUnixMilliseconds =
                    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() -
                    CommonspolyRoomLifecycleRules.HostStaleAfterMilliseconds - 1000L;
                network.SetRoomDescriptor(room);

                GameObject root;
                var bridge = CreateBridge(network, out root);
                try
                {
                    Assert.AreEqual("guest", transport.LastClaimedHostUid);
                    Assert.IsFalse(network.IsHost,
                        "The guest must wait for the backend room descriptor before assuming authority.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void HostBridgePublishesNextVersionWheneverItAttachesToPlayingRoom()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("host", "room_ABCD23");
                var room = CreateRoom();
                room.StateVersion = 5;
                room.Round = 1;
                room.ActivePlayerIndex = 0;
                network.SetRoomDescriptor(room);

                var state = new BasicGameRules().CreateNewGame(new NewGameConfig
                {
                    Seed = 321u,
                    Mode = GameMode.OnlineMultiplayer,
                    PlayerCount = 2,
                    SpeculatorCount = 0,
                    Ruleset = RulesetMode.Expanded,
                    SelectedCharacterIds = new List<string> { "carolina", "chelsea" }
                });
                var snapshot = CommonspolySnapshotMapper.Create(state, room, 5);

                var root = new GameObject("CommonspolyHostSnapshotPublishTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    string rejection;
                    System.Collections.Generic.IList<string> warnings;
                    Assert.IsTrue(game.UiApplyNetworkSnapshot(room, snapshot,
                        out rejection, out warnings), rejection);

                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);
                    bridge.SendMessage("Update");

                    Assert.IsNotNull(transport.PublishedSnapshot);
                    Assert.AreEqual(0, transport.HostHeartbeatCount,
                        "The successful snapshot transaction already refreshes the host lease.");
                    Assert.AreEqual(6, transport.PublishedSnapshot.StateVersion);
                    Assert.AreEqual("host", transport.PublishedSnapshot.HostUid);
                    Assert.AreEqual("room_ABCD23", transport.PublishedSnapshot.RoomId);
                    Assert.AreEqual(6, network.Room.StateVersion);

                    var nextSnapshot = CommonspolySnapshotMapper.Create(game.State, network.Room, 6);
                    nextSnapshot.Players[0].Wellness = 9;
                    Assert.IsTrue(game.UiApplyNetworkSnapshot(network.Room, nextSnapshot,
                        out rejection, out warnings), rejection);
                    bridge.SendMessage("Update");

                    Assert.AreEqual(7, transport.PublishedSnapshot.StateVersion);
                    Assert.AreEqual(9, transport.PublishedSnapshot.Players[0].Wellness);
                    Assert.AreEqual(7, network.Room.StateVersion);

                    bridge.SendMessage("Update");
                    Assert.AreEqual(7, transport.PublishedSnapshot.StateVersion,
                        "A room notification caused by publication must not trigger another publish.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void NewHostRecoversLastAuthoritativeSnapshotBeforePublishingAfterTakeover()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                var room = CreateRoom();
                room.StateVersion = 4;
                room.Round = 1;
                room.HostHeartbeatAtUnixMilliseconds = 1000;
                network.SetRoomDescriptor(room);

                var root = new GameObject("CommonspolyHostTakeoverRecoveryTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);

                    var snapshot = CreateSnapshot("carolina");
                    snapshot.Players[0].Wellness = 13;
                    string rejection;
                    Assert.IsTrue(network.TryAcceptSnapshot(snapshot, out rejection), rejection);

                    var migratedRoom = CreateRoom();
                    migratedRoom.HostUid = "guest";
                    migratedRoom.StateVersion = snapshot.StateVersion;
                    migratedRoom.Round = snapshot.Round;
                    migratedRoom.ActivePlayerIndex = snapshot.ActivePlayerIndex;
                    migratedRoom.HostHeartbeatAtUnixMilliseconds = 26001;
                    migratedRoom.Members[0].IsHost = false;
                    migratedRoom.Members[1].IsHost = true;
                    transport.PushRoom(migratedRoom);

                    // The room switches authority before the queued guest snapshot has
                    // been applied on Unity's main thread. The successor must hydrate it
                    // instead of publishing an empty or stale local state.
                    bridge.SendMessage("Update");

                    Assert.IsTrue(network.IsHost);
                    Assert.IsNotNull(transport.PublishedSnapshot);
                    Assert.AreEqual(snapshot.StateVersion + 1, transport.PublishedSnapshot.StateVersion);
                    Assert.AreEqual("guest", transport.PublishedSnapshot.HostUid);
                    Assert.AreEqual(13, game.State.Players[0].Wellness);
                    Assert.AreEqual(13, transport.PublishedSnapshot.Players[0].Wellness);
                    Assert.AreEqual(snapshot.StateVersion + 1, network.Room.StateVersion);
                    Assert.IsNull(network.PreviousHostUid,
                        "After the successor publishes, recovery no longer depends on the former host.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void NewHostWaitsForSnapshotMatchingTakeoverDescriptorBeforePublishing()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                var room = CreateRoom();
                room.StateVersion = 4;
                room.Round = 1;
                room.HostHeartbeatAtUnixMilliseconds = 1000;
                network.SetRoomDescriptor(room);

                var root = new GameObject("CommonspolyHostTakeoverVersionGapTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    string failure = null;
                    bridge.ActionRejected += (id, reason) => failure = reason;
                    bridge.Initialize(network, game);

                    var previousSnapshot = CreateSnapshot("carolina");
                    string snapshotRejection;
                    Assert.IsTrue(network.TryAcceptSnapshot(previousSnapshot, out snapshotRejection),
                        snapshotRejection);

                    var migratedRoom = CreateRoom();
                    migratedRoom.HostUid = "guest";
                    migratedRoom.StateVersion = previousSnapshot.StateVersion + 1;
                    migratedRoom.Round = previousSnapshot.Round;
                    migratedRoom.ActivePlayerIndex = previousSnapshot.ActivePlayerIndex;
                    migratedRoom.HostHeartbeatAtUnixMilliseconds = 26001;
                    migratedRoom.Members[0].IsHost = false;
                    migratedRoom.Members[1].IsHost = true;
                    transport.PushRoom(migratedRoom);

                    // The room descriptor is delivered before the full snapshot.
                    // The successor must wait, not publish a duplicate/stale state.
                    bridge.SendMessage("Update");

                    Assert.IsTrue(network.IsHost);
                    Assert.IsNull(transport.PublishedSnapshot);
                    Assert.IsNull(failure,
                        "A snapshot that is one listener callback behind is not yet a recovery failure.");

                    Assert.IsNotNull(transport.PendingActionsCallback);
                    transport.PushActions(new List<NetworkRoomAction>
                    {
                        new NetworkRoomAction
                        {
                            ActionId = "act_queued_during_recovery",
                            Uid = "host",
                            HostUid = "guest",
                            DisplayAlias = "Host",
                            Kind = NetworkActionKind.Chat,
                            PayloadText = "Mensaje pendiente",
                            TargetRound = previousSnapshot.Round,
                            Processed = false,
                            CreatedAtUnixMilliseconds = 10
                        }
                    });
                    bridge.SendMessage("Update");
                    CollectionAssert.IsEmpty(transport.ProcessedActionIds,
                        "The successor must keep queued actions paused until it has the matching snapshot.");

                    var migratedSnapshot = CreateSnapshot("carolina");
                    migratedSnapshot.HostUid = "guest";
                    migratedSnapshot.StateVersion = migratedRoom.StateVersion;
                    migratedSnapshot.Players[0].Controller = "BOT";
                    Assert.IsTrue(network.TryAcceptSnapshot(migratedSnapshot, out snapshotRejection),
                        snapshotRejection);

                    bridge.SendMessage("Update");

                    Assert.IsNotNull(transport.PublishedSnapshot);
                    Assert.AreEqual("guest", transport.PublishedSnapshot.HostUid);
                    Assert.AreEqual(migratedRoom.StateVersion + 2,
                        transport.PublishedSnapshot.StateVersion,
                        "The successor first publishes the recovered state, then commits the queued chat action.");
                    CollectionAssert.Contains(transport.ProcessedActionIds,
                        "act_queued_during_recovery");
                    Assert.IsNull(failure);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void SuccessorRejectsOldEpochPendingActionAndPersistsTerminalReceipt()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                var room = CreateRoom();
                room.StateVersion = 5;
                network.SetRoomDescriptor(room);

                GameObject root = new GameObject("CommonspolyOldEpochDrainTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);

                    var snapshot = CreateSnapshot("carolina");
                    string snapshotRejection;
                    Assert.IsTrue(network.TryAcceptSnapshot(snapshot, out snapshotRejection), snapshotRejection);

                    var migrated = CreateRoom();
                    migrated.HostUid = "guest";
                    migrated.StateVersion = snapshot.StateVersion;
                    migrated.Round = snapshot.Round;
                    migrated.Members[0].IsHost = false;
                    migrated.Members[1].IsHost = true;
                    network.SetRoomDescriptor(migrated);
                    bridge.SendMessage("Update");

                    Assert.IsNotNull(transport.PendingActionsCallback);
                    transport.PendingActionsCallback(new List<NetworkRoomAction>
                    {
                        new NetworkRoomAction
                        {
                            ActionId = "act_old_epoch",
                            Uid = "host",
                            HostUid = "host",
                            DisplayAlias = "Host",
                            Kind = NetworkActionKind.Chat,
                            PayloadText = "No duplicar",
                            TargetRound = 2,
                            Processed = false,
                            ResultStatus = NetworkActionResultStatus.Pending,
                            CreatedAtUnixMilliseconds = 100
                        }
                    });
                    bridge.SendMessage("Update");

                    CollectionAssert.Contains(transport.ProcessedActionIds, "act_old_epoch");
                    Assert.AreEqual(NetworkActionResultStatus.Rejected, transport.LastCompletionStatus);
                    Assert.AreEqual("HOST_EPOCH_EXPIRED", transport.LastCompletionCode);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void HostRejectsQueuedGameplayIntentFromDisconnectedBotSeat()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("host", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom(true));

                var snapshot = CreateSnapshot("carolina");
                for (int i = 0; i < snapshot.Players.Count; i++)
                    if (snapshot.Players[i].Id == "chelsea")
                        snapshot.Players[i].Controller = "BOT";
                string snapshotRejection;
                Assert.IsTrue(network.TryAcceptSnapshot(snapshot, out snapshotRejection),
                    snapshotRejection);

                var root = new GameObject("CommonspolyDisconnectedGuestIntentTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    IList<string> warnings;
                    string rejection;
                    Assert.IsTrue(game.UiApplyNetworkSnapshot(
                        network.Room, snapshot, out rejection, out warnings), rejection);

                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);
                    bridge.SendMessage("Update");

                    Assert.IsNotNull(transport.PendingActionsCallback);
                    const string actionId = "act_disconnected_member_intent";
                    transport.PendingActionsCallback(new List<NetworkRoomAction>
                    {
                        new NetworkRoomAction
                        {
                            ActionId = actionId,
                            Uid = "guest",
                            HostUid = "host",
                            DisplayAlias = "Guest",
                            Kind = NetworkActionKind.Chat,
                            PayloadText = "Mensaje anterior a la desconexión",
                            TargetRound = network.Room.Round,
                            Processed = false,
                            ResultStatus = NetworkActionResultStatus.Pending,
                            CreatedAtUnixMilliseconds = 100
                        }
                    });

                    bridge.SendMessage("Update");

                    CollectionAssert.Contains(transport.ProcessedActionIds, actionId);
                    Assert.AreEqual(NetworkActionResultStatus.Rejected, transport.LastCompletionStatus);
                    Assert.AreEqual("ACTION_MEMBER_DISCONNECTED", transport.LastCompletionCode);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void HostReconcilesTwoExpiredPresenceLeasesInOneAtomicSnapshot()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                var room = CreateFourPlayerRoom();
                network.Connect("host", room.RoomId);
                network.SetRoomDescriptor(room);

                var initialSnapshot = CreateFourPlayerSnapshot(room);
                string rejection;
                Assert.IsTrue(network.TryAcceptSnapshot(initialSnapshot, out rejection), rejection);

                var root = new GameObject("CommonspolySimultaneousPresenceExpiryTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    IList<string> warnings;
                    Assert.IsTrue(game.UiApplyNetworkSnapshot(
                        network.Room, initialSnapshot, out rejection, out warnings), rejection);

                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);
                    bridge.SendMessage("Update");

                    Assert.AreEqual(1, transport.MemberPresenceSubscriptionCount,
                        "The playing host subscribes to the room-wide presence leases.");
                    Assert.Greater(transport.MemberPresencePublishCount, 0,
                        "The host also publishes its own presence heartbeat.");

                    long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    transport.PushMemberPresence(new List<NetworkMemberPresence>
                    {
                        new NetworkMemberPresence
                        {
                            Uid = "host", Connected = true,
                            LastSeenAtUnixMilliseconds = now
                        },
                        new NetworkMemberPresence
                        {
                            Uid = "guest", Connected = false,
                            LastSeenAtUnixMilliseconds = now
                        },
                        new NetworkMemberPresence
                        {
                            Uid = "guest2", Connected = true,
                            LastSeenAtUnixMilliseconds = now -
                                CommonspolyRoomLifecycleRules.HostStaleAfterMilliseconds - 1000L
                        },
                        new NetworkMemberPresence
                        {
                            Uid = "guest3", Connected = true,
                            LastSeenAtUnixMilliseconds = now
                        }
                    });

                    bridge.SendMessage("Update");

                    Assert.AreEqual(1, transport.PresenceReconciliationCount,
                        "Both expired leases are reconciled in a single room transaction.");
                    CollectionAssert.AreEqual(
                        new[] { "guest", "guest2" }, transport.ReconciledDisconnectedUids);
                    CollectionAssert.AreEqual(
                        new[] { "guest", "guest2" }, network.Room.DisconnectedUids);
                    Assert.AreEqual(network.Room.StateVersion, transport.ReconciledPresenceSnapshot.StateVersion);

                    var players = transport.ReconciledPresenceSnapshot.Players;
                    Assert.AreEqual("BOT", players.Find(player => player.Id == "chelsea").Controller);
                    Assert.AreEqual("BOT", players.Find(player => player.Id == "matsuko").Controller);
                    Assert.AreEqual("HUMAN", players.Find(player => player.Id == "moha").Controller);
                    Assert.AreEqual(ControllerType.Bot,
                        game.State.Players.Find(player => player.Id == "chelsea").Controller);
                    Assert.AreEqual(ControllerType.Bot,
                        game.State.Players.Find(player => player.Id == "matsuko").Controller);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void HostWaitsForFreshPresenceSnapshotAfterReconnectBeforeReconciling()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                var room = CreateFourPlayerRoom();
                network.Connect("host", room.RoomId);
                network.SetRoomDescriptor(room);
                var initialSnapshot = CreateFourPlayerSnapshot(room);
                string rejection;
                Assert.IsTrue(network.TryAcceptSnapshot(initialSnapshot, out rejection), rejection);

                var root = new GameObject("CommonspolyPresenceReconnectFreshSnapshotTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    IList<string> warnings;
                    Assert.IsTrue(game.UiApplyNetworkSnapshot(
                        network.Room, initialSnapshot, out rejection, out warnings), rejection);

                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);
                    bridge.SendMessage("Update");

                    long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    transport.PushMemberPresence(new List<NetworkMemberPresence>
                    {
                        new NetworkMemberPresence
                        {
                            Uid = "host", Connected = true,
                            LastSeenAtUnixMilliseconds = now
                        },
                        new NetworkMemberPresence
                        {
                            Uid = "guest", Connected = true,
                            LastSeenAtUnixMilliseconds = now -
                                CommonspolyRoomLifecycleRules.HostStaleAfterMilliseconds - 1000L
                        },
                        new NetworkMemberPresence
                        {
                            Uid = "guest2", Connected = true,
                            LastSeenAtUnixMilliseconds = now
                        },
                        new NetworkMemberPresence
                        {
                            Uid = "guest3", Connected = true,
                            LastSeenAtUnixMilliseconds = now
                        }
                    });

                    transport.PushConnectionState(NetworkConnectionState.Reconnecting);
                    transport.PushConnectionState(NetworkConnectionState.Connected);
                    bridge.SendMessage("Update");

                    Assert.AreEqual(0, transport.PresenceReconciliationCount,
                        "The host must discard the stale pre-outage presence snapshot.");
                    Assert.AreEqual("HUMAN",
                        game.State.Players.Find(player => player.Id == "chelsea").Controller.ToString().ToUpperInvariant());

                    long freshNow = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    transport.PushMemberPresence(new List<NetworkMemberPresence>
                    {
                        new NetworkMemberPresence
                        {
                            Uid = "host", Connected = true, LastSeenAtUnixMilliseconds = freshNow
                        },
                        new NetworkMemberPresence
                        {
                            Uid = "guest", Connected = true, LastSeenAtUnixMilliseconds = freshNow
                        },
                        new NetworkMemberPresence
                        {
                            Uid = "guest2", Connected = true, LastSeenAtUnixMilliseconds = freshNow
                        },
                        new NetworkMemberPresence
                        {
                            Uid = "guest3", Connected = true, LastSeenAtUnixMilliseconds = freshNow
                        }
                    });
                    bridge.SendMessage("Update");

                    Assert.AreEqual(0, transport.PresenceReconciliationCount,
                        "Fresh connected leases must not be reconciled as disconnects.");
                    Assert.IsFalse(network.Room.DisconnectedUids.Contains("guest"));
                    Assert.AreEqual(0, transport.SendActionCount);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void GuestPublishesOfflineAndOnlinePresenceAroundApplicationPause()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());

                var root = new GameObject("CommonspolyPresencePauseResumeTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);
                    bridge.SendMessage("Update");

                    Assert.IsTrue(transport.LastMemberPresenceConnected);
                    int initialWrites = transport.MemberPresencePublishCount;

                    bridge.SendMessage("OnApplicationPause", true);
                    Assert.IsFalse(transport.LastMemberPresenceConnected);
                    Assert.AreEqual(initialWrites + 1, transport.MemberPresencePublishCount);

                    bridge.SendMessage("OnApplicationPause", false);
                    bridge.SendMessage("Update");
                    Assert.IsTrue(transport.LastMemberPresenceConnected);
                    Assert.AreEqual(initialWrites + 2, transport.MemberPresencePublishCount);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void HostRejectsPendingActionWhenAuthorHasLeftRoom()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("host", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());

                var root = new GameObject("CommonspolyDepartedActionTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);
                    bridge.SendMessage("Update");

                    Assert.IsNotNull(transport.PendingActionsCallback);
                    transport.PendingActionsCallback(new List<NetworkRoomAction>
                    {
                        new NetworkRoomAction
                        {
                            ActionId = "act_departed_member",
                            Uid = "departed",
                            HostUid = "host",
                            DisplayAlias = "Departed",
                            Kind = NetworkActionKind.Chat,
                            PayloadText = "Mensaje en cola",
                            TargetRound = 2,
                            Processed = false,
                            ResultStatus = NetworkActionResultStatus.Pending,
                            CreatedAtUnixMilliseconds = 100
                        }
                    });
                    bridge.SendMessage("Update");

                    CollectionAssert.Contains(transport.ProcessedActionIds, "act_departed_member");
                    Assert.AreEqual(NetworkActionResultStatus.Rejected, transport.LastCompletionStatus);
                    Assert.AreEqual("ACTION_MEMBER_NOT_FOUND", transport.LastCompletionCode);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void HostAcknowledgesActionWhenAHandlerThrowsSoQueueCanContinue()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("host", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());

                GameObject root = new GameObject("CommonspolyActionExceptionTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);
                    bridge.SendMessage("Update");
                    Assert.IsNotNull(transport.PendingActionsCallback,
                        "The host should subscribe to pending room actions.");

                    bridge.ChatReceived += (alias, message) =>
                    {
                        throw new InvalidOperationException("simulated chat listener failure");
                    };

                    const string actionId = "act_chat_exception_1";
                    transport.PendingActionsCallback(new List<NetworkRoomAction>
                    {
                        new NetworkRoomAction
                        {
                            ActionId = actionId,
                            Uid = "guest",
                            HostUid = "host",
                            DisplayAlias = "Guest",
                            Kind = NetworkActionKind.Chat,
                            PayloadText = "Hola",
                            TargetRound = 2,
                            Processed = false,
                            CreatedAtUnixMilliseconds = 10
                        }
                    });

                    bridge.SendMessage("Update");

                    CollectionAssert.Contains(transport.ProcessedActionIds, actionId);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void HostResubscribesToPendingActionsAfterTransportReconnect()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("host", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());

                var root = new GameObject("CommonspolyReconnectSubscriptionTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);
                    bridge.SendMessage("Update");

                    Assert.AreEqual(1, transport.PendingActionSubscriptionCount,
                        "The host subscribes once after entering a playing room.");

                    transport.PushConnectionState(NetworkConnectionState.Reconnecting);
                    transport.PushConnectionState(NetworkConnectionState.Connected);
                    bridge.SendMessage("Update");

                    Assert.AreEqual(2, transport.PendingActionSubscriptionCount,
                        "A restored transport connection must recreate the pending-action listener.");

                    bridge.SendMessage("Update");
                    Assert.AreEqual(2, transport.PendingActionSubscriptionCount,
                        "A stable connection must not create duplicate listeners every frame.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void HostPausesQueuedActionsAndSnapshotWritesWhileDisconnectedThenResumes()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("host", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());
                var initialSnapshot = CreateSnapshot("carolina");
                string rejection;
                Assert.IsTrue(network.TryAcceptSnapshot(initialSnapshot, out rejection), rejection);

                var root = new GameObject("CommonspolyDisconnectedHostQueueTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    IList<string> warnings;
                    Assert.IsTrue(game.UiApplyNetworkSnapshot(
                        network.Room, initialSnapshot, out rejection, out warnings), rejection);

                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);
                    bridge.SendMessage("Update");
                    Assert.IsNotNull(transport.PublishedSnapshot);
                    int lastPublishedVersion = transport.PublishedSnapshot.StateVersion;

                    Assert.IsNotNull(transport.PendingActionsCallback);
                    const string actionId = "act_waiting_for_host_reconnect";
                    transport.PendingActionsCallback(new List<NetworkRoomAction>
                    {
                        new NetworkRoomAction
                        {
                            ActionId = actionId,
                            Uid = "guest",
                            HostUid = "host",
                            DisplayAlias = "Guest",
                            Kind = NetworkActionKind.Chat,
                            PayloadText = "Esperar al anfitrión",
                            TargetRound = network.Room.Round,
                            Processed = false,
                            ResultStatus = NetworkActionResultStatus.Pending,
                            CreatedAtUnixMilliseconds = 25
                        }
                    });

                    transport.PushConnectionState(NetworkConnectionState.Reconnecting);
                    bridge.SendMessage("Update");

                    Assert.AreEqual(0, transport.ActionCommitAttempts,
                        "The host must not mutate and commit queued actions while disconnected.");
                    CollectionAssert.DoesNotContain(transport.ProcessedActionIds, actionId);
                    Assert.AreEqual(lastPublishedVersion, transport.PublishedSnapshot.StateVersion,
                        "The host must not publish a newer snapshot while Firestore is unavailable.");

                    transport.PushConnectionState(NetworkConnectionState.Connected);
                    bridge.SendMessage("Update");

                    Assert.AreEqual(1, transport.ActionCommitAttempts,
                        "The queued intent resumes after the connection and listener are restored.");
                    CollectionAssert.Contains(transport.ProcessedActionIds, actionId);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void HostPublishesSnapshotAfterRejectingGuestIntentSoGuestCanResume()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("host", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());
                var initialSnapshot = CreateSnapshot("chelsea");
                string rejection;
                Assert.IsTrue(network.TryAcceptSnapshot(initialSnapshot, out rejection), rejection);

                var root = new GameObject("CommonspolyRejectedGuestIntentTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    System.Collections.Generic.IList<string> warnings;
                    Assert.IsTrue(game.UiApplyNetworkSnapshot(
                        network.Room, initialSnapshot, out rejection, out warnings), rejection);

                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    string actionFailure = null;
                    bridge.ActionRejected += (actionId, reason) => actionFailure = reason;
                    bridge.Initialize(network, game);
                    bridge.SendMessage("Update");
                    Assert.AreEqual(6, transport.PublishedSnapshot.StateVersion);

                    Assert.IsNotNull(transport.PendingActionsCallback);
                    transport.PendingActionsCallback(new List<NetworkRoomAction>
                    {
                        new NetworkRoomAction
                        {
                            ActionId = "act_rejected_empty_chat",
                            Uid = "guest",
                            HostUid = "host",
                            DisplayAlias = "Guest",
                            Kind = NetworkActionKind.Chat,
                            PayloadText = string.Empty,
                            TargetRound = network.Room.Round,
                            Processed = false,
                            CreatedAtUnixMilliseconds = 20
                        }
                    });

                    bridge.SendMessage("Update");
                    Assert.AreEqual("EMPTY_CHAT_MESSAGE", actionFailure);
                    CollectionAssert.Contains(transport.ProcessedActionIds, "act_rejected_empty_chat");

                    bridge.SendMessage("Update");
                    Assert.AreEqual(7, transport.PublishedSnapshot.StateVersion,
                        "Even a rejected guest intent produces a fresh authoritative snapshot for clients.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void HostProcessesOnlyOneQueuedActionUntilAtomicCommitCompletes()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("host", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());
                var initialSnapshot = CreateSnapshot("carolina");
                string rejection;
                Assert.IsTrue(network.TryAcceptSnapshot(initialSnapshot, out rejection), rejection);

                var root = new GameObject("CommonspolyAtomicQueueTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    IList<string> warnings;
                    Assert.IsTrue(game.UiApplyNetworkSnapshot(
                        network.Room, initialSnapshot, out rejection, out warnings), rejection);
                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);
                    bridge.SendMessage("Update");
                    transport.DeferActionCommit = true;

                    transport.PendingActionsCallback(new List<NetworkRoomAction>
                    {
                        new NetworkRoomAction
                        {
                            ActionId = "act_atomic_first", Uid = "guest", HostUid = "host",
                            DisplayAlias = "Guest", Kind = NetworkActionKind.Chat,
                            PayloadText = "Primera", TargetRound = 2, Processed = false,
                            ResultStatus = NetworkActionResultStatus.Pending,
                            CreatedAtUnixMilliseconds = 1
                        },
                        new NetworkRoomAction
                        {
                            ActionId = "act_atomic_second", Uid = "guest", HostUid = "host",
                            DisplayAlias = "Guest", Kind = NetworkActionKind.Chat,
                            PayloadText = "Segunda", TargetRound = 2, Processed = false,
                            ResultStatus = NetworkActionResultStatus.Pending,
                            CreatedAtUnixMilliseconds = 2
                        }
                    });

                    bridge.SendMessage("Update");
                    Assert.AreEqual(1, transport.ActionCommitAttempts);
                    CollectionAssert.IsEmpty(transport.ProcessedActionIds);
                    Assert.AreEqual("act_atomic_first", transport.PendingActionCommitId);

                    transport.CompletePendingActionCommit(true);
                    bridge.SendMessage("Update");

                    Assert.AreEqual(2, transport.ActionCommitAttempts);
                    CollectionAssert.AreEqual(
                        new[] { "act_atomic_first", "act_atomic_second" },
                        transport.ProcessedActionIds);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void ReconnectedGuestReclaimsBotSeatAfterFreshSnapshotAndOnlyOnce()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom(true));

                var root = new GameObject("CommonspolyGuestSeatReclaimReconnectTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);

                    transport.PushConnectionState(NetworkConnectionState.Reconnecting);
                    transport.PushConnectionState(NetworkConnectionState.Connected);
                    bridge.SendMessage("Update");
                    Assert.AreEqual(0, transport.SendActionCount,
                        "A reconnect callback must wait until the current host snapshot is available and applied.");

                    var snapshot = CreateSnapshot("carolina");
                    bool foundGuestCharacter = false;
                    for (int i = 0; i < snapshot.Players.Count; i++)
                    {
                        if (snapshot.Players[i].Id != "chelsea") continue;
                        snapshot.Players[i].Controller = "BOT";
                        foundGuestCharacter = true;
                    }
                    Assert.IsTrue(foundGuestCharacter);
                    transport.PushSnapshot(snapshot);
                    bridge.SendMessage("Update");

                    Assert.AreEqual(1, transport.SendActionCount);
                    Assert.IsNotNull(transport.LastAction);
                    Assert.AreEqual(NetworkActionKind.ReclaimSeat, transport.LastAction.Kind);
                    Assert.AreEqual("guest", transport.LastAction.Uid);
                    Assert.AreEqual("host", transport.LastAction.HostUid);
                    Assert.AreEqual(snapshot.StateVersion, bridge.LastAppliedSnapshotVersion);

                    string chatActionId;
                    string chatRejection;
                    Assert.IsFalse(bridge.TrySendGuestAction(
                        NetworkActionKind.Chat, "No enviar hasta recuperar el asiento",
                        out chatActionId, out chatRejection));
                    Assert.AreEqual("LOCAL_SEAT_DISCONNECTED", chatRejection,
                        "The disconnected player cannot send normal actions while their seat is controlled by a BOT.");

                    bridge.SendMessage("Update");
                    bridge.SendMessage("Update");
                    Assert.AreEqual(1, transport.SendActionCount,
                        "A pending seat-reclaim action must not be duplicated on later frames.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void FormerHostReclaimsSeatWhenReconnectArrivesBeforeSuccessorDescriptor()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("host", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());

                var root = new GameObject("CommonspolyFormerHostReclaimOrderingTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);
                    bridge.SendMessage("Update");

                    // The transport reports connectivity before the room listener
                    // delivers the takeover descriptor. The client still appears host.
                    transport.PushConnectionState(NetworkConnectionState.Reconnecting);
                    transport.PushConnectionState(NetworkConnectionState.Connected);
                    bridge.SendMessage("Update");
                    Assert.IsTrue(network.IsHost);
                    Assert.AreEqual(0, transport.SendActionCount);

                    var migratedRoom = CreateRoom();
                    migratedRoom.HostUid = "guest";
                    migratedRoom.DisconnectedUids = new List<string> { "host" };
                    migratedRoom.StateVersion = 6;
                    migratedRoom.HostHeartbeatAtUnixMilliseconds = 26001;
                    migratedRoom.Members[0].IsHost = false;
                    migratedRoom.Members[1].IsHost = true;
                    network.SetRoomDescriptor(migratedRoom);

                    var migratedSnapshot = CreateSnapshot("carolina");
                    migratedSnapshot.HostUid = "guest";
                    migratedSnapshot.StateVersion = migratedRoom.StateVersion;
                    for (int i = 0; i < migratedSnapshot.Players.Count; i++)
                        if (migratedSnapshot.Players[i].Id == "carolina")
                            migratedSnapshot.Players[i].Controller = "BOT";

                    transport.PushSnapshot(migratedSnapshot);
                    bridge.SendMessage("Update");

                    Assert.IsFalse(network.IsHost);
                    Assert.AreEqual(1, transport.SendActionCount);
                    Assert.AreEqual(NetworkActionKind.ReclaimSeat, transport.LastAction.Kind);
                    Assert.AreEqual("host", transport.LastAction.Uid);
                    Assert.AreEqual("guest", transport.LastAction.HostUid);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void GuestReclaimsBotSeatAfterApplicationResumeWithoutSocketReconnect()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());

                var root = new GameObject("CommonspolyPresenceResumeReclaimTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);

                    var initialSnapshot = CreateSnapshot("carolina");
                    string rejection;
                    Assert.IsTrue(network.TryAcceptSnapshot(initialSnapshot, out rejection), rejection);
                    bridge.SendMessage("Update");
                    Assert.AreEqual(0, transport.SendActionCount);

                    bridge.SendMessage("OnApplicationPause", true);
                    Assert.IsFalse(transport.LastMemberPresenceConnected);

                    var disconnectedRoom = CreateRoom(true);
                    disconnectedRoom.StateVersion = initialSnapshot.StateVersion + 1;
                    disconnectedRoom.Round = initialSnapshot.Round;
                    transport.PushRoom(disconnectedRoom);

                    var botSnapshot = CreateSnapshot("carolina");
                    botSnapshot.StateVersion = disconnectedRoom.StateVersion;
                    for (int i = 0; i < botSnapshot.Players.Count; i++)
                        if (botSnapshot.Players[i].Id == "chelsea")
                            botSnapshot.Players[i].Controller = "BOT";
                    transport.PushSnapshot(botSnapshot);
                    bridge.SendMessage("Update");
                    Assert.AreEqual(0, transport.SendActionCount,
                        "The paused client has not yet attempted reclaim.");

                    bridge.SendMessage("OnApplicationPause", false);
                    bridge.SendMessage("Update");

                    Assert.IsTrue(transport.LastMemberPresenceConnected,
                        "Resuming the app refreshes its own presence lease.");
                    Assert.AreEqual(1, transport.SendActionCount);
                    Assert.AreEqual(NetworkActionKind.ReclaimSeat, transport.LastAction.Kind);
                    Assert.AreEqual("guest", transport.LastAction.Uid);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void ReconnectedGuestDoesNotReclaimSeatWhenItsCharacterIsStillHuman()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());

                var root = new GameObject("CommonspolyGuestSeatNoReclaimTests");
                try
                {
                    var game = root.AddComponent<CommonspolyGameSession>();
                    var bridge = root.AddComponent<CommonspolyNetworkGameBridge>();
                    bridge.Initialize(network, game);

                    var snapshot = CreateSnapshot("carolina");
                    transport.PushSnapshot(snapshot);
                    bridge.SendMessage("Update");

                    transport.PushConnectionState(NetworkConnectionState.Reconnecting);
                    transport.PushConnectionState(NetworkConnectionState.Connected);
                    bridge.SendMessage("Update");

                    Assert.AreEqual(0, transport.SendActionCount);
                    Assert.IsNull(transport.LastAction);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void GuestCanSubmitTurnActionOnlyWhenTheirCharacterIsActive()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());
                string snapshotRejection;
                Assert.IsTrue(network.TryAcceptSnapshot(CreateSnapshot("chelsea"), out snapshotRejection), snapshotRejection);

                GameObject root;
                var bridge = CreateBridge(network, out root);
                try
                {
                    string rejection;
                    Assert.IsTrue(bridge.TrySendGuestAction(NetworkActionKind.RollDice, string.Empty, out rejection), rejection);
                    Assert.AreEqual("guest", transport.LastAction.Uid);
                    Assert.AreEqual("host", transport.LastAction.HostUid);
                    Assert.AreEqual(2, transport.LastAction.TargetRound);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void GuestRollRequestIsAppliedByHostAndReturnedAsAuthoritativeSnapshot()
        {
            var initialSnapshot = CreateSnapshot("chelsea");
            var hostRoomTransport = new FakeTransport();
            var guestRoomTransport = new FakeTransport();

            using (var hostNetwork = new CommonspolyNetworkSession(hostRoomTransport))
            using (var guestNetwork = new CommonspolyNetworkSession(guestRoomTransport))
            {
                hostNetwork.Connect("host", "room_ABCD23");
                guestNetwork.Connect("guest", "room_ABCD23");
                hostNetwork.SetRoomDescriptor(CreateRoom());
                guestNetwork.SetRoomDescriptor(CreateRoom());

                string rejection;
                Assert.IsTrue(hostNetwork.TryAcceptSnapshot(initialSnapshot, out rejection), rejection);
                Assert.IsTrue(guestNetwork.TryAcceptSnapshot(initialSnapshot, out rejection), rejection);

                var hostRoot = new GameObject("CommonspolyOnlineTurnHostTests");
                var guestRoot = new GameObject("CommonspolyOnlineTurnGuestTests");
                try
                {
                    var hostGame = hostRoot.AddComponent<CommonspolyGameSession>();
                    System.Collections.Generic.IList<string> hostWarnings;
                    Assert.IsTrue(hostGame.UiApplyNetworkSnapshot(
                        hostNetwork.Room, initialSnapshot, out rejection, out hostWarnings), rejection);
                    var hostBridge = hostRoot.AddComponent<CommonspolyNetworkGameBridge>();
                    hostBridge.Initialize(hostNetwork, hostGame);
                    hostBridge.SendMessage("Update");

                    Assert.IsNotNull(hostRoomTransport.PendingActionsCallback,
                        "The host must subscribe to guest actions once the playing room is active.");
                    Assert.IsNotNull(hostRoomTransport.PublishedSnapshot);
                    Assert.AreEqual(6, hostRoomTransport.PublishedSnapshot.StateVersion);

                    var guestGame = guestRoot.AddComponent<CommonspolyGameSession>();
                    System.Collections.Generic.IList<string> guestWarnings;
                    Assert.IsTrue(guestGame.UiApplyNetworkSnapshot(
                        guestNetwork.Room, initialSnapshot, out rejection, out guestWarnings), rejection);
                    var guestBridge = guestRoot.AddComponent<CommonspolyNetworkGameBridge>();
                    guestBridge.Initialize(guestNetwork, guestGame);
                    guestBridge.SendMessage("Update");

                    // The guest catches up with the host's current version before acting.
                    guestRoomTransport.PushSnapshot(hostRoomTransport.PublishedSnapshot);
                    guestBridge.SendMessage("Update");
                    Assert.AreEqual(6, guestBridge.LastAppliedSnapshotVersion);
                    Assert.AreEqual(hostGame.State.ActivePlayer.Position, guestGame.State.ActivePlayer.Position);

                    int guestPositionBeforeRoll = guestGame.State.ActivePlayer.Position;
                    int hostPositionBeforeRoll = hostGame.State.ActivePlayer.Position;
                    int hostGuestCharacterPositionBeforeRoll =
                        hostGame.State.Players.Find(player => player.Id == "chelsea").Position;
                    Assert.AreEqual(guestPositionBeforeRoll, hostPositionBeforeRoll);
                    Assert.IsTrue(guestGame.IsHumanTurnReady,
                        "The active guest should see the roll action enabled.");

                    // Exercise the same public method wired to the actual HUD button and Space key.
                    guestGame.UiRollActivePlayer();

                    Assert.IsNotNull(guestRoomTransport.LastAction);
                    Assert.AreEqual(NetworkActionKind.RollDice, guestRoomTransport.LastAction.Kind);
                    Assert.AreEqual(guestPositionBeforeRoll, guestGame.State.ActivePlayer.Position,
                        "The guest replica must not mutate locally while the host decides the turn.");
                    Assert.IsTrue(guestGame.StatusMessage.Contains("Acción enviada"));
                    Assert.IsTrue(guestGame.IsNetworkActionPending);

                    var submitted = guestRoomTransport.LastAction;
                    guestRoomTransport.PushActionResult(new NetworkActionResult
                    {
                        RoomId = "room_ABCD23",
                        ActionId = submitted.ActionId,
                        Uid = "guest",
                        Status = NetworkActionResultStatus.Accepted,
                        Code = "OK"
                    });
                    guestBridge.SendMessage("Update");
                    Assert.IsTrue(guestGame.IsNetworkActionPending,
                        "An accepted result keeps the input locked until the authoritative snapshot arrives.");
                    Assert.IsTrue(guestGame.StatusMessage.Contains("aceptó"));
                    guestGame.UiRollActivePlayer();
                    Assert.AreSame(submitted, guestRoomTransport.LastAction,
                        "A guest cannot enqueue duplicate rolls while the first request is pending.");
                    hostRoomTransport.PendingActionsCallback(new List<NetworkRoomAction>
                    {
                        new NetworkRoomAction
                        {
                            ActionId = submitted.ActionId,
                            Uid = submitted.Uid,
                            HostUid = submitted.HostUid,
                            DisplayAlias = submitted.DisplayAlias,
                            Kind = submitted.Kind,
                            PayloadText = submitted.PayloadJson,
                            TargetRound = submitted.TargetRound,
                            Processed = false,
                            CreatedAtUnixMilliseconds = 10
                        }
                    });

                    hostBridge.SendMessage("Update");
                    Assert.AreNotEqual(hostGuestCharacterPositionBeforeRoll,
                        hostGame.State.Players.Find(player => player.Id == "chelsea").Position,
                        "The host processes the guest's roll through the shared game rules.");

                    hostBridge.SendMessage("Update");
                    Assert.IsNotNull(hostRoomTransport.PublishedSnapshot);
                    Assert.AreEqual(7, hostRoomTransport.PublishedSnapshot.StateVersion);
                    Assert.Contains(submitted.ActionId, hostRoomTransport.ProcessedActionIds);
                    Assert.AreNotEqual(hostGuestCharacterPositionBeforeRoll,
                        hostGame.State.Players.Find(player => player.Id == "chelsea").Position,
                        "The published host state must contain the moved guest character.");

                    guestRoomTransport.PushSnapshot(hostRoomTransport.PublishedSnapshot);
                    guestBridge.SendMessage("Update");

                    Assert.AreEqual(hostGame.State.ActivePlayer.Position, guestGame.State.ActivePlayer.Position,
                        "The guest board must be reconstructed from the host's published snapshot.");
                    Assert.AreEqual(hostGame.State.Phase, guestGame.State.Phase);
                    Assert.AreEqual(hostGame.State.Round, guestGame.State.Round);
                    Assert.AreEqual(hostRoomTransport.PublishedSnapshot.CurrentDiceRoll,
                        CommonspolySnapshotMapper.Create(
                            guestGame.State, guestNetwork.Room, guestNetwork.Room.StateVersion).CurrentDiceRoll);
                    Assert.IsFalse(guestGame.IsNetworkActionPending,
                        "The guest input lock is released only after applying the new authoritative snapshot.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(hostRoot);
                    UnityEngine.Object.DestroyImmediate(guestRoot);
                }
            }
        }

        [Test]
        public void GuestRejectionReceiptUnlocksInputAndDisplaysHostReason()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());
                string snapshotRejection;
                Assert.IsTrue(network.TryAcceptSnapshot(CreateSnapshot("chelsea"), out snapshotRejection), snapshotRejection);

                GameObject root;
                CreateBridge(network, out root);
                try
                {
                    var game = root.GetComponent<CommonspolyGameSession>();
                    game.UiRollActivePlayer();
                    Assert.IsNotNull(transport.LastAction);
                    Assert.IsTrue(game.IsNetworkActionPending);

                    transport.PushActionResult(new NetworkActionResult
                    {
                        RoomId = "room_ABCD23",
                        ActionId = transport.LastAction.ActionId,
                        Uid = "guest",
                        Status = NetworkActionResultStatus.Rejected,
                        Code = "ACTION_NOT_FROM_ACTIVE_PLAYER"
                    });
                    bridge.SendMessage("Update");

                    Assert.IsFalse(game.IsNetworkActionPending);
                    StringAssert.Contains("ACTION_NOT_FROM_ACTIVE_PLAYER", game.StatusMessage);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void GuestReceiptChannelFailureKeepsInputLockedUntilSnapshotSync()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());
                string snapshotRejection;
                Assert.IsTrue(network.TryAcceptSnapshot(
                    CreateSnapshot("chelsea"), out snapshotRejection), snapshotRejection);

                GameObject root;
                var bridge = CreateBridge(network, out root);
                try
                {
                    var game = root.GetComponent<CommonspolyGameSession>();
                    game.UiRollActivePlayer();
                    Assert.IsNotNull(transport.LastAction);
                    Assert.IsTrue(game.IsNetworkActionPending);

                    transport.PushActionResult(new NetworkActionResult
                    {
                        RoomId = "room_ABCD23",
                        ActionId = transport.LastAction.ActionId,
                        Uid = "guest",
                        Status = NetworkActionResultStatus.Failed,
                        Code = "ACTION_RECEIPT_LISTENER_FAILED"
                    });
                    bridge.SendMessage("Update");

                    Assert.IsTrue(game.IsNetworkActionPending,
                        "A listener failure is not proof that the host rejected or skipped the action.");
                    StringAssert.Contains("ACTION_RECEIPT_LISTENER_FAILED", game.StatusMessage);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void GuestCannotSubmitTurnActionForAnotherCharacter()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom());
                string snapshotRejection;
                Assert.IsTrue(network.TryAcceptSnapshot(CreateSnapshot("carolina"), out snapshotRejection), snapshotRejection);

                GameObject root;
                var bridge = CreateBridge(network, out root);
                try
                {
                    string rejection;
                    Assert.IsFalse(bridge.TrySendGuestAction(NetworkActionKind.RollDice, string.Empty, out rejection));
                    Assert.AreEqual("NOT_LOCAL_PLAYER_TURN", rejection);
                    Assert.IsNull(transport.LastAction);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        [Test]
        public void GuestChatAndSeatReclaimDoNotRequireActiveTurn()
        {
            var transport = new FakeTransport();
            using (var network = new CommonspolyNetworkSession(transport))
            {
                network.Connect("guest", "room_ABCD23");
                network.SetRoomDescriptor(CreateRoom(guestDisconnected: true));
                string snapshotRejection;
                Assert.IsTrue(network.TryAcceptSnapshot(CreateSnapshot("carolina"), out snapshotRejection), snapshotRejection);

                GameObject root;
                var bridge = CreateBridge(network, out root);
                try
                {
                    string rejection;
                    Assert.IsTrue(bridge.TrySendGuestAction(NetworkActionKind.Chat, "Hola", out rejection), rejection);
                    Assert.AreEqual(NetworkActionKind.Chat, transport.LastAction.Kind);
                    Assert.IsTrue(bridge.TrySendGuestAction(NetworkActionKind.ReclaimSeat, "chelsea", out rejection), rejection);
                    Assert.AreEqual(NetworkActionKind.ReclaimSeat, transport.LastAction.Kind);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }
    }
}
