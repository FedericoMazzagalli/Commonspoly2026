using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Networking;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolySnapshotApplierTests
    {
        private static GameState CreateState()
        {
            return new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 4242u,
                Mode = GameMode.OnlineMultiplayer,
                PlayerCount = 4,
                SpeculatorCount = 2,
                Ruleset = RulesetMode.Expanded
            });
        }

        private static NetworkRoomDescriptor CreateRoom(GameState state)
        {
            return new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23",
                RoomCode = "ABCD23",
                HostUid = "host",
                Status = NetworkRoomStatus.Playing,
                StateVersion = 10,
                Round = state.Round,
                ActivePlayerIndex = state.ActivePlayerIndex,
                MaxPlayers = 4,
                Difficulty = "EN_TRANSICION",
                RulesetMode = "EXPANDED",
                MemberUids = new List<string> { "host", "guest" },
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo { Uid = "host", CharacterId = state.Players[0].Id, DisplayAlias = "Host", IsHost = true },
                    new NetworkMemberInfo { Uid = "guest", CharacterId = state.Players[1].Id, DisplayAlias = "Guest" }
                }
            };
        }

        private static NetworkGameSnapshot CreateSnapshot(GameState state, NetworkRoomDescriptor room)
        {
            var snapshot = CommonspolySnapshotMapper.Create(state, room, 11);
            room.StateVersion = snapshot.StateVersion;
            room.Status = snapshot.Status;
            return snapshot;
        }

        [Test]
        public void Apply_ReplicatesPlayersBoardSpeculatorsAndTurnWithoutMutatingSource()
        {
            var source = CreateState();
            var room = CreateRoom(source);
            var originalRound = source.Round;
            var originalTileState = source.Tiles.Single(t => t.Id == 2).State;
            var snapshot = CreateSnapshot(source, room);
            var player = snapshot.Players[0];
            player.Wellness = 17;
            player.Legitimacy = 21;
            player.Position = 100;
            player.InAgora = true;
            player.RoundsInAgora = 2;
            player.NeighborhoodReputation = 7;
            player.Controller = "BOT";
            snapshot.Round = 3;
            snapshot.CurrentDiceRoll = 5;
            snapshot.ActivePlayerIndex = 1;
            snapshot.WeatherMode = "SNOW";
            snapshot.WeatherIntensityPercent = 62;
            room.Round = 3;
            room.ActivePlayerIndex = 1;
            snapshot.TileStates[2] = "COMMON";
            snapshot.Speculators[0].Position = 27;

            GameState updated;
            string rejection;
            IList<string> warnings;
            Assert.IsTrue(CommonspolySnapshotApplier.TryApply(source, room, snapshot,
                out updated, out rejection, out warnings), rejection);

            Assert.AreEqual(3, updated.Round);
            Assert.AreEqual(1, updated.ActivePlayerIndex);
            Assert.AreEqual(5, updated.CurrentDiceRoll);
            Assert.AreEqual(WeatherMode.Snow, updated.WeatherMode);
            Assert.AreEqual(0.62, updated.WeatherIntensity, 0.0001);
            Assert.AreEqual(17, updated.Players[0].Wellness);
            Assert.AreEqual(21, updated.Players[0].Legitimacy);
            Assert.AreEqual(100, updated.Players[0].Position);
            Assert.IsTrue(updated.Players[0].InAgora);
            Assert.AreEqual(ControllerType.Bot, updated.Players[0].Controller);
            Assert.AreEqual(GoodState.Common, updated.Tiles.Single(t => t.Id == 2).State);
            Assert.AreEqual(GoodState.Common, updated.Tiles.Single(t => t.Id == 4).State,
                "Inalienable common goods must survive compact snapshot hydration.");
            Assert.AreEqual(27, updated.Speculators[0].Position);
            Assert.AreEqual(originalRound, source.Round);
            Assert.AreEqual(originalTileState, source.Tiles.Single(t => t.Id == 2).State);
            Assert.AreEqual(GameMode.OnlineMultiplayer, updated.Mode);
            Assert.AreEqual(RulesetMode.Expanded, updated.Ruleset);
        }

        [Test]
        public void Apply_ReordersLocalPlayersToMatchAuthoritativeActivePlayerIndex()
        {
            var source = CreateState();
            var room = CreateRoom(source);
            var snapshot = CreateSnapshot(source, room);
            snapshot.Players.Reverse();
            snapshot.ActivePlayerIndex = 0;
            room.ActivePlayerIndex = 0;
            var expectedActiveId = snapshot.Players[0].Id;

            GameState updated;
            string rejection;
            IList<string> warnings;
            Assert.IsTrue(CommonspolySnapshotApplier.TryApply(source, room, snapshot,
                out updated, out rejection, out warnings), rejection);

            Assert.AreEqual(expectedActiveId, updated.ActivePlayer.Id);
            Assert.AreEqual(expectedActiveId, updated.Players[0].Id);
        }

        [Test]
        public void Apply_RehydratesKnownCrisisFromIdAndRemainingTurns()
        {
            var source = CreateState();
            var room = CreateRoom(source);
            var snapshot = CreateSnapshot(source, room);
            snapshot.ActiveCrisisId = "crisis_urban_bubble";
            snapshot.ActiveCrisisTurns = 3;

            GameState updated;
            string rejection;
            IList<string> warnings;
            Assert.IsTrue(CommonspolySnapshotApplier.TryApply(source, room, snapshot,
                out updated, out rejection, out warnings), rejection);

            Assert.AreEqual("crisis_urban_bubble", updated.ActiveCrisis.Id);
            Assert.AreEqual(3, updated.ActiveCrisis.TurnsRemaining);
            Assert.AreEqual(3, updated.ActiveCrisis.UnlockCostDelta);
            Assert.AreEqual(CrisisSeverity.Critical, updated.ActiveCrisis.Severity);
        }

        [Test]
        public void Apply_ReconstructsReferendumWithOpaqueVoteCountWarning()
        {
            var source = CreateState();
            var room = CreateRoom(source);
            var snapshot = CreateSnapshot(source, room);
            snapshot.ActiveDecisionId = "nd_round_1";
            snapshot.ActiveDecisionVotesCount = 2;
            snapshot.ActiveModal = "NEIGHBORHOOD_DECISION";

            GameState updated;
            string rejection;
            IList<string> warnings;
            Assert.IsTrue(CommonspolySnapshotApplier.TryApply(source, room, snapshot,
                out updated, out rejection, out warnings), rejection);

            Assert.AreEqual("nd_round_1", updated.NeighborhoodDecision.Id);
            Assert.AreEqual(2, updated.NeighborhoodDecision.VotesCast.Count);
            Assert.IsTrue(warnings.Any(w => w == "NEIGHBORHOOD_VOTE_IDENTITIES_NOT_INCLUDED_IN_SNAPSHOT"));
        }

        [Test]
        public void Apply_RejectsDifferentCharacterRoster()
        {
            var source = CreateState();
            var room = CreateRoom(source);
            var snapshot = CreateSnapshot(source, room);
            snapshot.Players[0].Id = "unknown_character";

            GameState updated;
            string rejection;
            IList<string> warnings;
            Assert.IsFalse(CommonspolySnapshotApplier.TryApply(source, room, snapshot,
                out updated, out rejection, out warnings));
            Assert.AreEqual("PLAYER_CHARACTER_SET_MISMATCH", rejection);
            Assert.IsNull(updated);
        }

        [Test]
        public void Apply_RejectsTileStateAssignedToSpecialTile()
        {
            var source = CreateState();
            var room = CreateRoom(source);
            var snapshot = CreateSnapshot(source, room);
            snapshot.TileStates[10] = "COMMON";

            GameState updated;
            string rejection;
            IList<string> warnings;
            Assert.IsFalse(CommonspolySnapshotApplier.TryApply(source, room, snapshot,
                out updated, out rejection, out warnings));
            Assert.AreEqual("STATE_ASSIGNED_TO_STATELESS_TILE", rejection);
        }

        [Test]
        public void Apply_RejectsUnsupportedWeatherAndUnknownCrisisTemplates()
        {
            var source = CreateState();
            var room = CreateRoom(source);
            var snapshot = CreateSnapshot(source, room);
            snapshot.WeatherMode = "DROUGHT";

            GameState updated;
            string rejection;
            IList<string> warnings;
            Assert.IsFalse(CommonspolySnapshotApplier.TryApply(source, room, snapshot,
                out updated, out rejection, out warnings));
            Assert.AreEqual("UNKNOWN_WEATHER_MODE", rejection);

            snapshot = CreateSnapshot(source, room);
            snapshot.ActiveCrisisId = "unmapped_crisis";
            snapshot.ActiveCrisisTurns = 2;
            Assert.IsFalse(CommonspolySnapshotApplier.TryApply(source, room, snapshot,
                out updated, out rejection, out warnings));
            Assert.AreEqual("UNKNOWN_ACTIVE_CRISIS_TEMPLATE", rejection);
        }
    }
}
