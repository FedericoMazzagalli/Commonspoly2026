using System;
using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Networking
{
    /// <summary>
    /// Maps the Unity domain model to the compact room document schema used by
    /// the original Firestore multiplayer implementation. This class has no
    /// Firebase or UnityEngine dependency and is safe to use in edit-mode tests.
    /// </summary>
    public static class CommonspolySnapshotMapper
    {
        public const int TileStateCount = 40;
        public const int MaximumPlayers = 8;
        public const int MaximumSpeculators = 3;

        public static NetworkGameSnapshot Create(
            GameState state,
            NetworkRoomDescriptor room,
            int nextStateVersion,
            string activeModal = "NONE")
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (room == null) throw new ArgumentNullException(nameof(room));
            if (string.IsNullOrWhiteSpace(room.RoomId))
                throw new ArgumentException("Room ID is required.", nameof(room));
            if (string.IsNullOrWhiteSpace(room.HostUid))
                throw new ArgumentException("Host UID is required.", nameof(room));
            if (nextStateVersion < 1 || nextStateVersion > 999999)
                throw new ArgumentOutOfRangeException(nameof(nextStateVersion));

            var snapshot = new NetworkGameSnapshot
            {
                RoomId = room.RoomId,
                HostUid = room.HostUid,
                StateVersion = nextStateVersion,
                Status = state.Phase == GamePhase.GameOver
                    ? NetworkRoomStatus.Finished
                    : NetworkRoomStatus.Playing,
                Round = Clamp(state.Round, 1, 20),
                ActivePlayerIndex = Clamp(state.ActivePlayerIndex, 0, 7),
                Phase = ToWirePhase(state.Phase),
                CurrentDiceRoll = Clamp(state.CurrentDiceRoll ?? 0, 0, 6),
                ActiveModal = Limit(activeModal, 32, "NONE"),
                CurrentGlobalCardId = Limit(state.CurrentGlobalCardId, 64, string.Empty),
                CurrentSituationCardId = Limit(state.CurrentSituationCardId, 64, string.Empty),
                WeatherMode = ToWireWeatherMode(state.WeatherMode),
                WeatherIntensityPercent = Clamp((int)Math.Round(state.WeatherIntensity * 100.0), 20, 100),
                ActiveCrisisId = Limit(state.ActiveCrisis == null ? null : state.ActiveCrisis.Id, 64, string.Empty),
                ActiveCrisisTurns = Clamp(state.ActiveCrisis == null ? 0 : state.ActiveCrisis.TurnsRemaining, 0, 20),
                ActiveDecisionId = Limit(state.NeighborhoodDecision == null ? null : state.NeighborhoodDecision.Id, 64, string.Empty),
                ActiveDecisionVotesCount = Clamp(state.NeighborhoodDecision == null || state.NeighborhoodDecision.VotesCast == null
                    ? 0 : state.NeighborhoodDecision.VotesCast.Count, 0, 8),
                HasActiveDecisionVoteDetails = true,
                ActiveDecisionVoterIds = state.NeighborhoodDecision == null || state.NeighborhoodDecision.VotesCast == null
                    ? new List<string>()
                    : LimitStrings(state.NeighborhoodDecision.VotesCast, MaximumPlayers, 32),
                ActiveDecisionTrustAccumulated = Clamp(state.NeighborhoodDecision == null ? 0.0 : state.NeighborhoodDecision.TrustAccumulated, 0.0, 32.0),
                ActiveDecisionRequiredTrust = Clamp(state.NeighborhoodDecision == null ? 2.0 : state.NeighborhoodDecision.RequiredTrust, 0.1, 32.0),
                HasActiveWeatherEventDetails = true,
                ActiveWeatherEvent = MapWeatherEvent(state.ActiveWeatherEvent),
                TurnsSinceLastWeatherEvent = Clamp(state.TurnsSinceLastWeatherEvent, 0, 20),
                LastWeatherKind = state.LastWeatherKind.HasValue ? ToWireWeatherKind(state.LastWeatherKind.Value) : string.Empty,
                TurnsSinceLastCrisis = Clamp(state.TurnsSinceLastCrisis, 0, 20),
                LastCrisisId = Limit(state.LastCrisisId, 64, string.Empty),
                WeatherEventFrequencyMultiplier = Clamp(state.WeatherAdvancedConfig == null ? 1.0 : state.WeatherAdvancedConfig.EventFrequencyMultiplier, 0.0, 2.0),
                WeatherMinCooldownTurns = Clamp(state.WeatherAdvancedConfig == null ? 2 : state.WeatherAdvancedConfig.MinCooldownTurns, 1, 6),
                GameResult = ToWireGameResult(state.Result),
                GameResultDetails = Limit(state.ResultDetails, 240, string.Empty)
            };

            MapPlayers(state.Players, snapshot.Players);
            MapSpeculators(state.Speculators, snapshot.Speculators);
            MapTiles(state.Tiles, snapshot.TileStates);
            return snapshot;
        }

        private static NetworkWeatherEventSummary MapWeatherEvent(DynamicWeatherEvent source)
        {
            if (source == null) return null;
            return new NetworkWeatherEventSummary
            {
                Id = Limit(source.Id, 64, "weather_event"),
                Kind = ToWireWeatherKind(source.Kind),
                WeatherType = ToWireWeatherType(source.WeatherType),
                Title = Limit(source.Title, 64, "Evento meteorológico"),
                Description = Limit(source.Description, 240, string.Empty),
                AlertMessage = Limit(source.AlertMessage, 180, string.Empty),
                AffectedTileIds = LimitInts(source.AffectedTileIds, 5, 0, 39),
                AffectedTileNames = LimitStrings(source.AffectedTileNames, 5, 40),
                AffectedGoodTypes = source.AffectedGoodTypes == null
                    ? new List<string>()
                    : source.AffectedGoodTypes.Select(ToWireGoodType).Distinct().Take(4).ToList(),
                UnlockCostDelta = Clamp(source.UnlockCostDelta, -6, 6),
                ResourceYieldDelta = Clamp(source.ResourceYieldDelta, -3, 3),
                TurnsRemaining = Clamp(source.TurnsRemaining, 0, 20),
                TotalTurns = Clamp(source.TotalTurns, 1, 20),
                Severity = ToWireWeatherSeverity(source.Severity),
                TriggeredAtRound = Clamp(source.TriggeredAtRound, 1, 20)
            };
        }

        private static string ToWireWeatherKind(DynamicWeatherEventKind kind)
        {
            switch (kind)
            {
                case DynamicWeatherEventKind.Drought: return "DROUGHT";
                case DynamicWeatherEventKind.TorrentialRain: return "TORRENTIAL_RAIN";
                case DynamicWeatherEventKind.Heatwave: return "HEATWAVE";
                case DynamicWeatherEventKind.FrostWave: return "FROST_WAVE";
                case DynamicWeatherEventKind.SolarBloom: return "SOLAR_BLOOM";
                default: return "DROUGHT";
            }
        }

        private static string ToWireWeatherType(WeatherType type)
        {
            switch (type)
            {
                case WeatherType.Rain: return "RAIN";
                case WeatherType.Snow: return "SNOW";
                case WeatherType.Sunny: return "SUNNY";
                case WeatherType.Drought: return "DROUGHT";
                case WeatherType.Temperate: return "TEMPERATE";
                default: return "TEMPERATE";
            }
        }

        private static string ToWireGoodType(GoodType type)
        {
            switch (type)
            {
                case GoodType.Health: return "HEALTH";
                case GoodType.Urban: return "URBAN";
                case GoodType.Knowledge: return "KNOWLEDGE";
                case GoodType.Environment: return "ENVIRONMENT";
                default: return "HEALTH";
            }
        }

        private static string ToWireWeatherSeverity(DynamicWeatherSeverity severity)
        {
            switch (severity)
            {
                case DynamicWeatherSeverity.Hazard: return "HAZARD";
                case DynamicWeatherSeverity.Warning: return "WARNING";
                case DynamicWeatherSeverity.Beneficial: return "BENEFICIAL";
                default: return "WARNING";
            }
        }

        private static List<string> LimitStrings(IList<string> values, int maxCount, int maxLength)
        {
            var result = new List<string>();
            if (values == null) return result;
            foreach (var value in values)
            {
                if (string.IsNullOrWhiteSpace(value)) continue;
                result.Add(Limit(value, maxLength, string.Empty));
                if (result.Count >= maxCount) break;
            }
            return result;
        }

        private static List<int> LimitInts(IList<int> values, int maxCount, int min, int max)
        {
            var result = new List<int>();
            if (values == null) return result;
            foreach (var value in values)
            {
                if (value < min || value > max || result.Contains(value)) continue;
                result.Add(value);
                if (result.Count >= maxCount) break;
            }
            return result;
        }

        private static double Clamp(double value, double min, double max)
        {
            return value < min ? min : value > max ? max : value;
        }

        private static void MapPlayers(IList<PlayerState> source, List<NetworkPlayerSummary> target)
        {
            if (source == null) return;
            for (int i = 0; i < source.Count && i < MaximumPlayers; i++)
            {
                PlayerState player = source[i];
                if (player == null) continue;
                target.Add(new NetworkPlayerSummary
                {
                    Id = Limit(player.Id, 32, "unknown"),
                    Name = Limit(player.Name, 40, "Player"),
                    Color = Limit(player.Color, 16, "#FFFFFF"),
                    Controller = player.Controller == ControllerType.Bot ? "BOT" : "HUMAN",
                    Care = Clamp(player.Care, 0, 6),
                    Occupy = Clamp(player.Occupy, 0, 6),
                    Share = Clamp(player.Share, 0, 6),
                    Regenerate = Clamp(player.Regenerate, 0, 6),
                    NeighborhoodReputation = Clamp(player.NeighborhoodReputation, -20, 20),
                    Wellness = Clamp(player.Wellness, 0, 99),
                    Legitimacy = Clamp(player.Legitimacy, 0, 99),
                    Position = Clamp(player.Position, 0, 100),
                    IsDetained = player.IsDetained,
                    DetentionRoundsLeft = Clamp(player.DetentionRoundsLeft, 0, 10),
                    InAgora = player.InAgora,
                    RoundsInAgora = Clamp(player.RoundsInAgora, 0, 10)
                });
            }
        }

        private static void MapSpeculators(IList<SpeculatorState> source, List<NetworkSpeculatorSummary> target)
        {
            if (source == null) return;
            for (int i = 0; i < source.Count && i < MaximumSpeculators; i++)
            {
                SpeculatorState speculator = source[i];
                if (speculator == null) continue;
                target.Add(new NetworkSpeculatorSummary
                {
                    Id = speculator.Id,
                    Name = Limit(speculator.Name, 40, "Speculator"),
                    Position = Clamp(speculator.Position, 0, 100),
                    Color = Limit(speculator.Color, 16, "#FFFFFF")
                });
            }
        }

        private static void MapTiles(IList<BoardTile> source, List<string> target)
        {
            for (int tileId = 0; tileId < TileStateCount; tileId++)
            {
                BoardTile tile = FindTile(source, tileId);
                // Match the web serializer: every tile with an explicit state is
                // represented, including inalienable common goods; undefined/special
                // tiles remain NONE.
                if (tile == null || !tile.HasExplicitState)
                {
                    target.Add("NONE");
                    continue;
                }

                switch (tile.State)
                {
                    case GoodState.Private: target.Add("PRIVATE"); break;
                    case GoodState.Public: target.Add("PUBLIC"); break;
                    case GoodState.Common: target.Add("COMMON"); break;
                    default: target.Add("NONE"); break;
                }
            }
        }

        private static BoardTile FindTile(IList<BoardTile> tiles, int id)
        {
            if (tiles == null) return null;
            for (int i = 0; i < tiles.Count; i++)
                if (tiles[i] != null && tiles[i].Id == id) return tiles[i];
            return null;
        }

        private static string ToWirePhase(GamePhase phase)
        {
            switch (phase)
            {
                case GamePhase.Title: return "TITLE";
                case GamePhase.Setup: return "SETUP";
                case GamePhase.GlobalCard: return "GLOBAL_CARD";
                case GamePhase.PlayerTurnReady: return "PLAYER_TURN_READY";
                case GamePhase.DiceRolling: return "DICE_ROLLING";
                case GamePhase.MoveAnimating: return "MOVE_ANIMATING";
                case GamePhase.TileActionDecision: return "TILE_ACTION_DECISION";
                case GamePhase.AgoraCouncil: return "AGORA_COUNCIL";
                case GamePhase.SpeculatorTurn: return "SPECULATOR_TURN";
                case GamePhase.RoundTransition: return "ROUND_TRANSITION";
                case GamePhase.GameOver: return "GAME_OVER";
                default: return "TITLE";
            }
        }

        private static string ToWireWeatherMode(WeatherMode mode)
        {
            switch (mode)
            {
                case WeatherMode.Rain: return "RAIN";
                case WeatherMode.Snow: return "SNOW";
                case WeatherMode.Sunny: return "SUNNY";
                // Firestore security rules intentionally allow only the four
                // canonical wire values. Local-only weather variants collapse
                // to AUTO so they cannot invalidate an otherwise valid room write.
                case WeatherMode.Drought:
                case WeatherMode.Temperate:
                default: return "AUTO";
            }
        }

        private static string ToWireGameResult(GameResult result)
        {
            switch (result)
            {
                case GameResult.Victory: return "VICTORY";
                case GameResult.Draw: return "DRAW";
                case GameResult.Defeat: return "DEFEAT";
                default: return "NONE";
            }
        }

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : value > max ? max : value;
        }

        private static string Limit(string value, int maxLength, string fallback)
        {
            if (string.IsNullOrEmpty(value)) return fallback;
            return value.Length <= maxLength ? value : value.Substring(0, maxLength);
        }
    }
}
