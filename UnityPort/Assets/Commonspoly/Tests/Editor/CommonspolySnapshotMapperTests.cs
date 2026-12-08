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

        [Test]
        public void Create_MapsFullReferendumAndDynamicWeatherState()
        {
            var state = new GameState
            {
                TurnsSinceLastWeatherEvent = 3,
                LastWeatherKind = DynamicWeatherEventKind.SolarBloom,
                TurnsSinceLastCrisis = 2,
                LastCrisisId = "crisis_water_stress",
                ActiveWeatherEvent = new DynamicWeatherEvent
                {
                    Id = "weather_heatwave_3_41",
                    Kind = DynamicWeatherEventKind.Heatwave,
                    WeatherType = WeatherType.Drought,
                    Title = "Ola de Calor Urbano",
                    Description = "Impacto térmico",
                    AlertMessage = "Alerta de calor",
                    AffectedTileIds = new List<int> { 2, 3, 4 },
                    AffectedTileNames = new List<string> { "Hospital", "Centro", "Cooperativa" },
                    AffectedGoodTypes = new List<GoodType> { GoodType.Urban, GoodType.Health },
                    UnlockCostDelta = 2,
                    ResourceYieldDelta = -1,
                    TurnsRemaining = 2,
                    TotalTurns = 3,
                    Severity = DynamicWeatherSeverity.Hazard,
                    TriggeredAtRound = 2
                },
                NeighborhoodDecision = new NeighborhoodDecisionState
                {
                    Id = "nd_round_2",
                    VotesCast = new List<string> { "carolina", "soraya" },
                    TrustAccumulated = 1.75,
                    RequiredTrust = 2.5
                },
                WeatherAdvancedConfig = new WeatherAdvancedConfig
                {
                    EventFrequencyMultiplier = 1.4,
                    MinCooldownTurns = 4,
                    ParticleDensityScale = 1.2,
                    AtmosphereImpactScale = 1.1,
                    HudOverlayOpacity = 0.7
                }
            };

            var snapshot = CommonspolySnapshotMapper.Create(state, Room(), 7);

            Assert.IsTrue(snapshot.HasActiveDecisionVoteDetails);
            CollectionAssert.AreEqual(new[] { "carolina", "soraya" }, snapshot.ActiveDecisionVoterIds);
            Assert.AreEqual(1.75, snapshot.ActiveDecisionTrustAccumulated, 0.0001);
            Assert.AreEqual(2.5, snapshot.ActiveDecisionRequiredTrust, 0.0001);
            Assert.IsTrue(snapshot.HasActiveWeatherEventDetails);
            Assert.AreEqual("weather_heatwave_3_41", snapshot.ActiveWeatherEvent.Id);
            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, snapshot.ActiveWeatherEvent.AffectedTileIds);
            CollectionAssert.AreEqual(new[] { "URBAN", "HEALTH" }, snapshot.ActiveWeatherEvent.AffectedGoodTypes);
            Assert.AreEqual(3, snapshot.TurnsSinceLastWeatherEvent);
            Assert.AreEqual("SOLAR_BLOOM", snapshot.LastWeatherKind);
            Assert.AreEqual("crisis_water_stress", snapshot.LastCrisisId);
            Assert.AreEqual(1.4, snapshot.WeatherEventFrequencyMultiplier, 0.0001);
            Assert.AreEqual(4, snapshot.WeatherMinCooldownTurns);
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
