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
        private sealed class FakeTransport : ICommonspolyRoomTransport
        {
            public event Action<NetworkGameSnapshot> SnapshotReceived;
            public event Action<NetworkConnectionState> ConnectionStateChanged;
            public event Action<NetworkRoomDescriptor> RoomDescriptorReceived;
            public NetworkActionEnvelope LastAction;
            public NetworkGameSnapshot PublishedSnapshot;
            public int PendingActionSubscriptionCount;
            public Action<IList<NetworkRoomAction>> PendingActionsCallback;
            public readonly List<string> ProcessedActionIds = new List<string>();

            public void Connect() { ConnectionStateChanged?.Invoke(NetworkConnectionState.Connected); }
            public void JoinRoom(string roomId) { }
            public void CreateRoom(NetworkRoomDescriptor room) { }
            public void PublishSnapshot(NetworkGameSnapshot snapshot) { PublishedSnapshot = snapshot; }
            public void JoinRoomByCode(string roomCode) { }
            public void UpdateMemberSelection(string characterId, bool ready) { }
            public void SendHostHeartbeat() { }
            public void ClaimHost(string newHostUid) { }
            public void FetchPublicWaitingRooms(int maxRows, Action<IList<NetworkRoomDescriptor>> completed)
            {
                completed?.Invoke(new List<NetworkRoomDescriptor>());
            }
            public void SubscribeToPendingActions(Action<IList<NetworkRoomAction>> onActions)
            {
                PendingActionsCallback = onActions;
            }
            public void MarkActionProcessed(string actionId) { ProcessedActionIds.Add(actionId); }
            public void UpdateDisconnectedMembers(IList<string> disconnectedUids) { }
            public void SendAction(NetworkActionEnvelope action) { LastAction = action; }
            public void LeaveRoom() { }
            public void Disconnect() { }
            public void PushConnectionState(NetworkConnectionState state)
            {
                ConnectionStateChanged?.Invoke(state);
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
