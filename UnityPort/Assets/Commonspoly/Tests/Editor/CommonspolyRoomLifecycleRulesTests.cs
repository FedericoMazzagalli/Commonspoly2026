using System.Collections.Generic;
using Commonspoly.Core.Networking;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyRoomLifecycleRulesTests
    {
        private static NetworkRoomDescriptor Room()
        {
            return new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23",
                RoomCode = "ABCD23",
                HostUid = "host",
                Status = NetworkRoomStatus.Waiting,
                StateVersion = 8,
                Round = 2,
                MaxPlayers = 4,
                MemberUids = new List<string> { "host", "guest-a", "guest-b" }
            };
        }

        [Test]
        public void RoomCode_NormalizesAndRejectsAmbiguousCharacters()
        {
            Assert.AreEqual("ABCD23", CommonspolyRoomLifecycleRules.NormalizeRoomCode(" ab-cd 23 "));
            Assert.IsTrue(CommonspolyRoomLifecycleRules.IsValidRoomCode("ABCD23"));
            Assert.IsFalse(CommonspolyRoomLifecycleRules.IsValidRoomCode("ABO123"));
            Assert.IsFalse(CommonspolyRoomLifecycleRules.IsValidRoomId("room_ABC"));
        }

        [Test]
        public void Join_RequiresWaitingRoomAndAvailableCapacity()
        {
            string rejection;
            var room = Room();
            Assert.IsTrue(CommonspolyRoomLifecycleRules.CanJoin(room, "guest-c", out rejection), rejection);
            room.MemberUids.Add("guest-c");
            Assert.IsFalse(CommonspolyRoomLifecycleRules.CanJoin(room, "guest-d", out rejection));
            Assert.AreEqual("ROOM_FULL", rejection);
            room.Status = NetworkRoomStatus.Playing;
            Assert.IsFalse(CommonspolyRoomLifecycleRules.CanJoin(room, "late-joiner", out rejection));
            Assert.AreEqual("ROOM_NOT_WAITING", rejection);
        }

        [Test]
        public void Heartbeat_UsesTenSecondIntervalAndTwentyFiveSecondTimeout()
        {
            Assert.IsTrue(CommonspolyRoomLifecycleRules.IsHeartbeatDue(1000, 11000));
            Assert.IsFalse(CommonspolyRoomLifecycleRules.IsHeartbeatDue(1000, 10999));
            var room = Room();
            Assert.IsFalse(CommonspolyRoomLifecycleRules.IsHeartbeatStale(room, 1000, 26000));
            Assert.IsTrue(CommonspolyRoomLifecycleRules.IsHeartbeatStale(room, 1000, 26001));
        }

        [Test]
        public void HostElection_PrefersFirstConnectedMemberInRoomOrder()
        {
            var room = Room();
            Assert.AreEqual("guest-b", CommonspolyRoomLifecycleRules.ElectNextHost(room, new[] { "guest-a" }));
            Assert.AreEqual("guest-a", CommonspolyRoomLifecycleRules.ElectNextHost(room, new[] { "guest-a", "guest-b" }));
            Assert.IsNull(CommonspolyRoomLifecycleRules.ElectNextHost(new NetworkRoomDescriptor
            {
                HostUid = "host", MemberUids = new List<string> { "host" }
            }, null));
        }

        [Test]
        public void HostTakeover_OnlyAllowedAfterHostLeavesOrHeartbeatExpires()
        {
            string rejection;
            var room = Room();
            Assert.IsFalse(CommonspolyRoomLifecycleRules.CanClaimHost(room, "guest-a", 1000, 26000, out rejection));
            Assert.AreEqual("HOST_STILL_ACTIVE", rejection);
            Assert.IsTrue(CommonspolyRoomLifecycleRules.CanClaimHost(room, "guest-a", 1000, 26001, out rejection));
            room.MemberUids.Remove("host");
            Assert.IsTrue(CommonspolyRoomLifecycleRules.CanClaimHost(room, "guest-b", 1000, 2000, out rejection));
        }

        [Test]
        public void ActionQueue_ValidatesMembershipHostEpochAndRound()
        {
            string rejection;
            var room = Room();
            room.Status = NetworkRoomStatus.Playing;
            var action = new NetworkActionEnvelope
            {
                ActionId = "act_01", RoomId = room.RoomId, Uid = "guest-a",
                HostUid = room.HostUid, TargetRound = room.Round,
                ExpectedStateVersion = room.StateVersion, PayloadJson = "ROLL_DICE"
            };
            Assert.IsTrue(CommonspolyRoomLifecycleRules.CanSubmitAction(room, action, "guest-a", out rejection), rejection);
            action.PayloadJson = string.Empty; // Algunas acciones del protocolo original no requieren payload.
            Assert.IsTrue(CommonspolyRoomLifecycleRules.CanSubmitAction(room, action, "guest-a", out rejection), rejection);
            Assert.IsTrue(CommonspolyRoomLifecycleRules.CanHostProcessAction(room, "host", action, out rejection), rejection);
            Assert.IsFalse(CommonspolyRoomLifecycleRules.CanHostProcessAction(room, "guest-a", action, out rejection));
            Assert.AreEqual("HOST_ONLY", rejection);
            action.HostUid = "old-host";
            Assert.IsFalse(CommonspolyRoomLifecycleRules.CanSubmitAction(room, action, "guest-a", out rejection));
            Assert.AreEqual("HOST_EPOCH_MISMATCH", rejection);
        }
    }
}
