using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Networking;
using Commonspoly.Core.Rules;
using Commonspoly.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyGameSessionSnapshotTests
    {
        [Test]
        public void GuestSession_CreatesHostRosterAndRestoresPendingSituationCard()
        {
            var hostState = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 1234u,
                Mode = GameMode.OnlineMultiplayer,
                PlayerCount = 3,
                SpeculatorCount = 1,
                Ruleset = RulesetMode.Expanded,
                SelectedCharacterIds = new List<string> { "chelsea", "carolina", "yayo" }
            });

            var room = new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23",
                RoomCode = "ABCD23",
                HostUid = "host",
                Status = NetworkRoomStatus.Playing,
                StateVersion = 7,
                Round = hostState.Round,
                ActivePlayerIndex = hostState.ActivePlayerIndex,
                MaxPlayers = 4,
                Difficulty = "EN_TRANSICION",
                RulesetMode = "EXPANDED",
                MemberUids = new List<string> { "host", "guest" },
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo { Uid = "host", CharacterId = "chelsea", DisplayAlias = "Host", IsHost = true },
                    new NetworkMemberInfo { Uid = "guest", CharacterId = "carolina", DisplayAlias = "Guest" }
                }
            };

            var snapshot = CommonspolySnapshotMapper.Create(hostState, room, 7);
            snapshot.Phase = "TILE_ACTION_DECISION";
            snapshot.ActiveModal = "SITUATION_CARD";
            snapshot.CurrentSituationCardId = "sit_taller_reparacion";

            var root = new GameObject("CommonspolyGameSessionSnapshotTests");
            try
            {
                var guestGame = root.AddComponent<CommonspolyGameSession>();
                guestGame.UiSetNetworkReplica(true);

                string rejection;
                System.Collections.Generic.IList<string> warnings;
                Assert.IsTrue(guestGame.UiApplyNetworkSnapshot(room, snapshot,
                    out rejection, out warnings), rejection);

                Assert.AreEqual(3, guestGame.State.Players.Count);
                CollectionAssert.AreEqual(
                    new[] { "chelsea", "carolina", "yayo" },
                    guestGame.State.Players.Select(p => p.Id).ToArray());
                Assert.AreEqual(GameMode.OnlineMultiplayer, guestGame.State.Mode);
                Assert.AreEqual(RulesetMode.Expanded, guestGame.State.Ruleset);
                Assert.AreEqual("sit_taller_reparacion", guestGame.State.CurrentSituationCardId);
                Assert.AreEqual("Situation", guestGame.PendingChoiceName);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
