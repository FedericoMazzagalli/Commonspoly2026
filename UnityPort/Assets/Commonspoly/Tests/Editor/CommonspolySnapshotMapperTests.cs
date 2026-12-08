using System.Collections.Generic;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Networking;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolySnapshotMapperTests
    {
        private static NetworkRoomDescriptor Room()
        {
            return new NetworkRoomDescriptor
            {
                RoomId = "room_ABCD23",
                HostUid = "host"
            };
        }

        [Test]
        public void Create_MapsRoomVersionPhaseAndResult()
        {
            var state = new GameState
            {
                Phase = GamePhase.GameOver,
                Round = 22,
                ActivePlayerIndex = 9,
                Result = GameResult.Victory,
                ResultDetails = "La comunidad ganó"
            };

            var snapshot = CommonspolySnapshotMapper.Create(state, Room(), 12);

            Assert.AreEqual("room_ABCD23", snapshot.RoomId);
            Assert.AreEqual("host", snapshot.HostUid);
            Assert.AreEqual(12, snapshot.StateVersion);
            Assert.AreEqual(NetworkRoomStatus.Finished, snapshot.Status);
            Assert.AreEqual(20, snapshot.Round);
            Assert.AreEqual(7, snapshot.ActivePlayerIndex);
            Assert.AreEqual("GAME_OVER", snapshot.Phase);
            Assert.AreEqual("VICTORY", snapshot.GameResult);
            Assert.AreEqual("La comunidad ganó", snapshot.GameResultDetails);
        }

        [Test]
        public void Create_MapsPlayerSkillsAndDetentionFields()
        {
            var state = new GameState();
            state.Players.Add(new PlayerState
            {
                Id = "soraya",
                Name = "Soraya",
                Color = "#12ABEF",
                Controller = ControllerType.Bot,
                Care = 2,
                Occupy = 3,
                Share = 4,
                Regenerate = 5,
                NeighborhoodReputation = 30,
                Wellness = 8,
                Legitimacy = 7,
                Position = 11,
                IsDetained = true,
                DetentionRoundsLeft = 2,
                InAgora = true,
                RoundsInAgora = 3
            });

            var snapshot = CommonspolySnapshotMapper.Create(state, Room(), 2);
            var player = snapshot.Players[0];

            Assert.AreEqual("soraya", player.Id);
            Assert.AreEqual("BOT", player.Controller);
            Assert.AreEqual(2, player.Care);
            Assert.AreEqual(5, player.Regenerate);
            Assert.AreEqual(20, player.NeighborhoodReputation);
            Assert.AreEqual(8, player.Wellness);
            Assert.IsTrue(player.IsDetained);
            Assert.AreEqual(2, player.DetentionRoundsLeft);
            Assert.IsTrue(player.InAgora);
            Assert.AreEqual(3, player.RoundsInAgora);
        }

        [Test]
        public void Create_AlwaysBuildsFortyTileStatesInTileIdOrder()
        {
            var state = new GameState();
            state.Tiles = new List<BoardTile>
            {
                new BoardTile { Id = 6, Category = TileCategory.Resource, GoodType = GoodType.Health, State = GoodState.Common, HasExplicitState = true },
                new BoardTile { Id = 1, Category = TileCategory.Resource, GoodType = GoodType.Urban, State = GoodState.Public },
                new BoardTile { Id = 2, Category = TileCategory.Special, State = GoodState.Private },
                new BoardTile { Id = 4, Category = TileCategory.InalienableCommon, State = GoodState.Common, HasExplicitState = true }
            };

            var snapshot = CommonspolySnapshotMapper.Create(state, Room(), 3);

            Assert.AreEqual(40, snapshot.TileStates.Count);
            Assert.AreEqual("PUBLIC", snapshot.TileStates[1]);
            Assert.AreEqual("NONE", snapshot.TileStates[2]);
            Assert.AreEqual("COMMON", snapshot.TileStates[4]);
            Assert.AreEqual("NONE", snapshot.TileStates[39]);
        }

        [Test]
        public void Create_PreservesExplicitInalienableCommonTileState()
        {
            var state = new GameState
            {
                Tiles = new List<BoardTile>
                {
                    new BoardTile
                    {
                        Id = 4,
                        Category = TileCategory.InalienableCommon,
                        State = GoodState.Common,
                        HasExplicitState = true
                    },
                    new BoardTile
                    {
                        Id = 10,
                        Category = TileCategory.Special,
                        State = GoodState.Private,
                        HasExplicitState = false
                    }
                }
            };

            var snapshot = CommonspolySnapshotMapper.Create(state, Room(), 6);

            Assert.AreEqual("COMMON", snapshot.TileStates[4]);
            Assert.AreEqual("NONE", snapshot.TileStates[10]);
        }

        [Test]
        public void Create_MapsWeatherAndSpeculators()
        {
            var state = new GameState
            {
                WeatherMode = WeatherMode.Snow,
                WeatherIntensity = 0.73
            };
            state.Speculators.Add(new SpeculatorState
            {
                Id = 2,
                Name = "Especulador",
                Position = 14,
                Color = "#AA2233"
            });

            var snapshot = CommonspolySnapshotMapper.Create(state, Room(), 4);

            Assert.AreEqual("SNOW", snapshot.WeatherMode);
            Assert.AreEqual(73, snapshot.WeatherIntensityPercent);
            Assert.AreEqual(1, snapshot.Speculators.Count);
            Assert.AreEqual(14, snapshot.Speculators[0].Position);
            Assert.AreEqual("Especulador", snapshot.Speculators[0].Name);
        }

        [TestCase(WeatherMode.Drought)]
        [TestCase(WeatherMode.Temperate)]
        public void Create_MapsLocalOnlyWeatherModesToFirestoreAuto(WeatherMode mode)
        {
            var state = new GameState { WeatherMode = mode };

            var snapshot = CommonspolySnapshotMapper.Create(state, Room(), 5);

            Assert.AreEqual("AUTO", snapshot.WeatherMode);
            Assert.Contains(snapshot.WeatherMode, new[] { "AUTO", "RAIN", "SNOW", "SUNNY" });
        }

        [Test]
        public void Create_RejectsMissingRoomOrInvalidVersion()
        {
            Assert.Throws<System.ArgumentNullException>(() =>
                CommonspolySnapshotMapper.Create(new GameState(), null, 1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                CommonspolySnapshotMapper.Create(new GameState(), Room(), 0));
        }
    }
}
