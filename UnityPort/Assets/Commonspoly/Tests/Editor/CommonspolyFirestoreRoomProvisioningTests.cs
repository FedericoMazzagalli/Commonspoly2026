using System.Collections.Generic;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Networking;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyFirestoreRoomProvisioningTests
    {
        private static NetworkRoomDescriptor WaitingRoom(
            string difficulty = "EN_TRANSICION",
            string ruleset = "EXPANDED")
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
                IsPublic = true,
                Difficulty = difficulty,
                RulesetMode = ruleset,
                MemberUids = new List<string> { "host" },
                DisconnectedUids = new List<string>(),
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
        public void RoomCode_GeneratorUsesSixValidCharacters()
        {
            string code = CommonspolyFirestoreRoomProvisioning.GenerateRoomCode();
            Assert.AreEqual(6, code.Length);
            Assert.IsTrue(CommonspolyRoomLifecycleRules.IsValidRoomCode(code));
            Assert.IsTrue(CommonspolyRoomLifecycleRules.IsValidRoomId("room_" + code));
        }

        [Test]
        public void WaitingRoomDescriptor_InitializesCreatorAndValidatedOptions()
        {
            NetworkRoomDescriptor room =
                CommonspolyFirestoreRoomProvisioning.CreateWaitingRoomDescriptor(
                    "host", "  Community Host  ", "carolina",
                    "MAD_MAX", "OFFICIAL", 3, false);

            Assert.AreEqual("room_" + room.RoomCode, room.RoomId);
            Assert.AreEqual("host", room.HostUid);
            Assert.AreEqual(NetworkRoomStatus.Waiting, room.Status);
            Assert.AreEqual(1, room.StateVersion);
            Assert.AreEqual(3, room.MaxPlayers);
            Assert.AreEqual(false, room.IsPublic);
            Assert.AreEqual("MAD_MAX", room.Difficulty);
            Assert.AreEqual("OFFICIAL", room.RulesetMode);
            CollectionAssert.AreEqual(new[] { "host" }, room.MemberUids);
            Assert.AreEqual("Community Host", room.Members[0].DisplayAlias);
            Assert.AreEqual("carolina", room.Members[0].CharacterId);
            Assert.IsTrue(room.Members[0].Ready);
            Assert.IsTrue(room.Members[0].IsHost);
        }

        [Test]
        public void WaitingRoomDescriptor_RejectsInvalidCreatorData()
        {
            Assert.Throws<System.ArgumentException>(() =>
                CommonspolyFirestoreRoomProvisioning.CreateWaitingRoomDescriptor(
                    "bad uid!", "Host", "carolina"));
            Assert.Throws<System.ArgumentException>(() =>
                CommonspolyFirestoreRoomProvisioning.CreateWaitingRoomDescriptor(
                    "host", "Host", "not_a_character"));
            Assert.Throws<System.ArgumentException>(() =>
                CommonspolyFirestoreRoomProvisioning.CreateWaitingRoomDescriptor(
                    "host", "Host", "carolina", "UNKNOWN"));
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                CommonspolyFirestoreRoomProvisioning.CreateWaitingRoomDescriptor(
                    "host", "Host", "carolina", "EN_TRANSICION", "EXPANDED", 1));
        }

        [Test]
        public void WaitingRoom_ContainsEveryRequiredFirestoreFieldAndServerTimestamp()
        {
            Dictionary<string, object> fields;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreRoomProvisioning.TryBuildWaitingRoomDocument(
                WaitingRoom(), 77u, out fields, out rejection), rejection);

            string[] required =
            {
                "roomCode", "hostUid", "hostHeartbeatAt", "status", "isPublic",
                "difficulty", "rulesetMode", "maxPlayers", "memberUids", "members",
                "disconnectedUids", "stateVersion", "phase", "round", "activePlayerIndex",
                "currentDiceRoll", "activeModal", "currentGlobalCardId",
                "currentSituationCardId", "weatherMode", "weatherIntensityPct",
                "activeCrisisId", "activeCrisisTurns", "activeDecisionId",
                "activeDecisionVotesCount", "recentChats", "playersSummary",
                "speculatorsSummary", "tileStates", "gameResult", "gameResultDetails",
                "createdAt", "updatedAt"
            };
            foreach (string key in required)
                Assert.IsTrue(fields.ContainsKey(key), "Missing Firestore field: " + key);

            Assert.AreEqual("WAITING", fields["status"]);
            Assert.AreEqual(1, fields["stateVersion"]);
            Assert.AreEqual(1, ((List<string>)fields["memberUids"]).Count);
            Assert.AreEqual(1, ((List<Dictionary<string, object>>)fields["playersSummary"]).Count);
            Assert.AreEqual(2, ((List<Dictionary<string, object>>)fields["speculatorsSummary"]).Count);
            Assert.AreEqual(40, ((List<string>)fields["tileStates"]).Count);
            Assert.AreEqual("PLAYER_TURN_READY", fields["phase"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["createdAt"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["updatedAt"]);
            Assert.AreSame(CommonspolyFirestoreServerTimestamp.Value, fields["hostHeartbeatAt"]);
        }

        [Test]
        public void WaitingRoom_UsesOfficialDifficultySetupAndSpeculatorCounts()
        {
            Dictionary<string, object> madMax;
            Dictionary<string, object> comunlandia;
            string rejection;

            Assert.IsTrue(CommonspolyFirestoreRoomProvisioning.TryBuildWaitingRoomDocument(
                WaitingRoom("MAD_MAX"), 77u, out madMax, out rejection), rejection);
            Assert.IsTrue(CommonspolyFirestoreRoomProvisioning.TryBuildWaitingRoomDocument(
                WaitingRoom("COMUNLANDIA"), 77u, out comunlandia, out rejection), rejection);

            Assert.AreEqual("MAD_MAX", madMax["difficulty"]);
            Assert.AreEqual(1, ((List<Dictionary<string, object>>)madMax["speculatorsSummary"]).Count);
            Assert.AreEqual("COMUNLANDIA", comunlandia["difficulty"]);
            Assert.AreEqual(3, ((List<Dictionary<string, object>>)comunlandia["speculatorsSummary"]).Count);
        }

        [Test]
        public void WaitingRoom_RejectsInvalidCreatorCharacterAndInvalidInitialStatus()
        {
            var room = WaitingRoom();
            room.Members[0].CharacterId = "imaginary_character";
            Dictionary<string, object> fields;
            string rejection;

            Assert.IsFalse(CommonspolyFirestoreRoomProvisioning.TryBuildWaitingRoomDocument(
                room, 77u, out fields, out rejection));
            Assert.AreEqual("INVALID_CREATOR_CHARACTER", rejection);

            room = WaitingRoom();
            room.Status = NetworkRoomStatus.Playing;
            Assert.IsFalse(CommonspolyFirestoreRoomProvisioning.TryBuildWaitingRoomDocument(
                room, 77u, out fields, out rejection));
            Assert.AreEqual("NEW_ROOM_MUST_START_WAITING", rejection);
        }

        [Test]
        public void WaitingRoom_RejectsMalformedCreatorMembershipAndNonCanonicalDifficulty()
        {
            var room = WaitingRoom();
            room.MemberUids.Add("guest");
            Dictionary<string, object> fields;
            string rejection;

            Assert.IsFalse(CommonspolyFirestoreRoomProvisioning.TryBuildWaitingRoomDocument(
                room, 77u, out fields, out rejection));
            Assert.AreEqual("NEW_ROOM_MUST_START_WITH_READY_CREATOR", rejection);

            room = WaitingRoom("UNKNOWN");
            Assert.IsFalse(CommonspolyFirestoreRoomProvisioning.TryBuildWaitingRoomDocument(
                room, 77u, out fields, out rejection));
            Assert.AreEqual("INVALID_ROOM_DIFFICULTY", rejection);
        }
        [Test]
        public void OnlineLaunchState_FillsFourOfficialSeatsWithMembersThenBots()
        {
            var room = WaitingRoom();
            room.MemberUids.Add("guest");
            room.Members.Add(new NetworkMemberInfo
            {
                Uid = "guest",
                DisplayAlias = "Guest",
                CharacterId = "chelsea",
                Ready = false,
                IsHost = false
            });

            GameState state;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreRoomProvisioning.TryCreateLaunchGameState(
                room, 123u, out state, out rejection), rejection);

            Assert.AreEqual(GameMode.OnlineMultiplayer, state.Mode);
            Assert.AreEqual(4, state.Players.Count);
            Assert.AreEqual(2, state.Speculators.Count);
            Assert.AreEqual(ControllerType.Human, state.Players[0].Controller);
            Assert.AreEqual("carolina", state.Players[0].Id);
            Assert.AreEqual(ControllerType.Human, state.Players[1].Controller);
            Assert.AreEqual("chelsea", state.Players[1].Id);
            Assert.AreEqual(ControllerType.Bot, state.Players[2].Controller);
            Assert.AreEqual(ControllerType.Bot, state.Players[3].Controller);
            Assert.AreEqual(1, state.Round);
            Assert.AreEqual(GamePhase.PlayerTurnReady, state.Phase);
        }

        [Test]
        public void OnlineLaunchState_RejectsDuplicateRoomCharactersAndInvalidRoomStatus()
        {
            var room = WaitingRoom();
            room.MemberUids.Add("guest");
            room.Members.Add(new NetworkMemberInfo
            {
                Uid = "guest",
                DisplayAlias = "Guest",
                CharacterId = "carolina"
            });

            GameState state;
            string rejection;
            Assert.IsFalse(CommonspolyFirestoreRoomProvisioning.TryCreateLaunchGameState(
                room, 123u, out state, out rejection));
            Assert.AreEqual("INVALID_ROOM_MEMBER_ROSTER", rejection);

            room = WaitingRoom();
            room.Status = NetworkRoomStatus.Playing;
            Assert.IsFalse(CommonspolyFirestoreRoomProvisioning.TryCreateLaunchGameState(
                room, 123u, out state, out rejection));
            Assert.AreEqual("ROOM_NOT_WAITING", rejection);

            room = WaitingRoom();
            room.Difficulty = "UNKNOWN";
            Assert.IsFalse(CommonspolyFirestoreRoomProvisioning.TryCreateLaunchGameState(
                room, 123u, out state, out rejection));
            Assert.AreEqual("INVALID_ROOM_DIFFICULTY", rejection);

            room = WaitingRoom();
            room.StateVersion = 0;
            Assert.IsFalse(CommonspolyFirestoreRoomProvisioning.TryCreateLaunchGameState(
                room, 123u, out state, out rejection));
            Assert.AreEqual("INVALID_INITIAL_ROOM_STATE", rejection);

            room = WaitingRoom();
            room.RoomCode = "ZZZZZZ";
            Assert.IsFalse(CommonspolyFirestoreRoomProvisioning.TryCreateLaunchGameState(
                room, 123u, out state, out rejection));
            Assert.AreEqual("INVALID_ROOM_ID_OR_CODE", rejection);
        }

    }
}
