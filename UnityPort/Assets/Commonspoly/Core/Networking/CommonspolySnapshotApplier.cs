using System;
using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;

namespace Commonspoly.Core.Networking
{
    /// <summary>
    /// Applies only the fields present in the established Firestore room snapshot.
    /// Static character/board/card definitions remain local and are matched by stable IDs.
    /// </summary>
    public static class CommonspolySnapshotApplier
    {
        private const string RemoteVoteMarkerPrefix = "__remote_vote_";

        public static bool TryApply(
            GameState source,
            NetworkRoomDescriptor room,
            NetworkGameSnapshot snapshot,
            out GameState updated,
            out string rejection,
            out IList<string> warnings)
        {
            updated = null;
            rejection = null;
            warnings = new List<string>();

            if (source == null) return Reject("GAME_STATE_MISSING", out rejection);
            if (source.Players == null || source.Tiles == null)
                return Reject("LOCAL_GAME_COLLECTIONS_MISSING", out rejection);
            if (room == null || snapshot == null) return Reject("SNAPSHOT_OR_ROOM_MISSING", out rejection);
            if (string.IsNullOrWhiteSpace(room.RoomId) || snapshot.RoomId != room.RoomId)
                return Reject("ROOM_ID_MISMATCH", out rejection);
            if (string.IsNullOrWhiteSpace(room.HostUid) || snapshot.HostUid != room.HostUid)
                return Reject("HOST_UID_MISMATCH", out rejection);
            if (snapshot.Round < 1 || snapshot.Round > 20 ||
                snapshot.ActivePlayerIndex < 0 || snapshot.ActivePlayerIndex >= source.Players.Count)
                return Reject("INVALID_TURN_COORDINATES", out rejection);
            if (snapshot.Players == null || snapshot.Players.Count != source.Players.Count ||
                snapshot.Players.Count < 2 || snapshot.Players.Count > CommonspolySnapshotMapper.MaximumPlayers)
                return Reject("PLAYER_ROSTER_MISMATCH", out rejection);
            if (snapshot.Speculators == null || snapshot.Speculators.Count > CommonspolySnapshotMapper.MaximumSpeculators)
                return Reject("INVALID_SPECULATOR_SUMMARY", out rejection);
            if (snapshot.TileStates == null || snapshot.TileStates.Count != CommonspolySnapshotMapper.TileStateCount)
                return Reject("INVALID_TILE_STATE_COUNT", out rejection);
            if (!TryParsePhase(snapshot.Phase, out var phase))
                return Reject("UNKNOWN_GAME_PHASE", out rejection);
            if (!TryParseResult(snapshot.GameResult, out var gameResult))
                return Reject("UNKNOWN_GAME_RESULT", out rejection);
            if (!TryParseWeather(snapshot.WeatherMode, out var weatherMode))
                return Reject("UNKNOWN_WEATHER_MODE", out rejection);
            if (!IsKnownModal(snapshot.ActiveModal))
                return Reject("UNKNOWN_ACTIVE_MODAL", out rejection);
            if (snapshot.CurrentDiceRoll < 0 || snapshot.CurrentDiceRoll > 6 ||
                snapshot.WeatherIntensityPercent < 20 || snapshot.WeatherIntensityPercent > 100 ||
                snapshot.ActiveCrisisTurns < 0 || snapshot.ActiveCrisisTurns > 20 ||
                snapshot.ActiveDecisionVotesCount < 0 || snapshot.ActiveDecisionVotesCount > 8 ||
                (string.IsNullOrEmpty(snapshot.ActiveCrisisId) && snapshot.ActiveCrisisTurns != 0) ||
                (string.IsNullOrEmpty(snapshot.ActiveDecisionId) && snapshot.ActiveDecisionVotesCount != 0) ||
                (snapshot.ActiveCrisisId != null && snapshot.ActiveCrisisId.Length > 64) ||
                (snapshot.ActiveDecisionId != null && snapshot.ActiveDecisionId.Length > 64) ||
                snapshot.ActiveDecisionTrustAccumulated < 0 || snapshot.ActiveDecisionTrustAccumulated > 32 ||
                double.IsNaN(snapshot.ActiveDecisionTrustAccumulated) || double.IsInfinity(snapshot.ActiveDecisionTrustAccumulated) ||
                snapshot.ActiveDecisionRequiredTrust < 0.1 || snapshot.ActiveDecisionRequiredTrust > 32 ||
                double.IsNaN(snapshot.ActiveDecisionRequiredTrust) || double.IsInfinity(snapshot.ActiveDecisionRequiredTrust) ||
                snapshot.TurnsSinceLastWeatherEvent < 0 || snapshot.TurnsSinceLastWeatherEvent > 20 ||
                snapshot.TurnsSinceLastCrisis < 0 || snapshot.TurnsSinceLastCrisis > 20 ||
                snapshot.WeatherEventFrequencyMultiplier < 0 || snapshot.WeatherEventFrequencyMultiplier > 2 ||
                double.IsNaN(snapshot.WeatherEventFrequencyMultiplier) || double.IsInfinity(snapshot.WeatherEventFrequencyMultiplier) ||
                snapshot.WeatherMinCooldownTurns < 1 || snapshot.WeatherMinCooldownTurns > 6 ||
                (snapshot.LastCrisisId != null && snapshot.LastCrisisId.Length > 64) ||
                !IsKnownLastWeatherKind(snapshot.LastWeatherKind) ||
                (snapshot.CurrentGlobalCardId != null && snapshot.CurrentGlobalCardId.Length > 64) ||
                (snapshot.CurrentSituationCardId != null && snapshot.CurrentSituationCardId.Length > 64) ||
                (snapshot.GameResultDetails != null && snapshot.GameResultDetails.Length > 240))
                return Reject("SNAPSHOT_FIELD_OUT_OF_RANGE", out rejection);
            if (!Enum.IsDefined(typeof(NetworkRoomStatus), snapshot.Status))
                return Reject("UNKNOWN_ROOM_STATUS", out rejection);
            if ((snapshot.Status == NetworkRoomStatus.Finished) != (phase == GamePhase.GameOver) ||
                (phase == GamePhase.GameOver && gameResult == GameResult.None) ||
                (snapshot.Status == NetworkRoomStatus.Playing && gameResult != GameResult.None))
                return Reject("GAME_RESULT_STATUS_MISMATCH", out rejection);
            if (room.Round != snapshot.Round || room.ActivePlayerIndex != snapshot.ActivePlayerIndex ||
                room.StateVersion != snapshot.StateVersion || room.Status != snapshot.Status)
                return Reject("ROOM_SNAPSHOT_VERSION_OR_TURN_MISMATCH", out rejection);

            var playerById = new Dictionary<string, NetworkPlayerSummary>();
            for (int i = 0; i < snapshot.Players.Count; i++)
            {
                var row = snapshot.Players[i];
                if (row == null || string.IsNullOrWhiteSpace(row.Id) || playerById.ContainsKey(row.Id))
                    return Reject("INVALID_PLAYER_IDENTITY", out rejection);
                if (string.IsNullOrWhiteSpace(row.Name) || row.Name.Length > 40 ||
                    string.IsNullOrWhiteSpace(row.Color) || row.Color.Length > 16 ||
                    (row.Controller != "HUMAN" && row.Controller != "BOT") ||
                    row.Care < 0 || row.Care > 6 || row.Occupy < 0 || row.Occupy > 6 ||
                    row.Share < 0 || row.Share > 6 || row.Regenerate < 0 || row.Regenerate > 6 ||
                    row.NeighborhoodReputation < -20 || row.NeighborhoodReputation > 20 ||
                    row.Wellness < 0 || row.Wellness > 99 || row.Legitimacy < 0 || row.Legitimacy > 99 ||
                    row.Position < 0 || row.Position > 100 ||
                    row.DetentionRoundsLeft < 0 || row.DetentionRoundsLeft > 10 ||
                    row.RoundsInAgora < 0 || row.RoundsInAgora > 10)
                    return Reject("INVALID_PLAYER_SUMMARY", out rejection);
                playerById.Add(row.Id, row);
            }

            var sourcePlayerIds = new HashSet<string>();
            if (source.Players.Any(p => p == null || string.IsNullOrWhiteSpace(p.Id) || !sourcePlayerIds.Add(p.Id)))
                return Reject("LOCAL_PLAYER_ROSTER_INVALID", out rejection);
            if (sourcePlayerIds.Count != playerById.Count || sourcePlayerIds.Any(id => !playerById.ContainsKey(id)))
                return Reject("PLAYER_CHARACTER_SET_MISMATCH", out rejection);

            if (snapshot.ActiveDecisionVoterIds == null || snapshot.ActiveDecisionVoterIds.Count > 8)
                return Reject("INVALID_DECISION_VOTERS", out rejection);
            if (snapshot.HasActiveDecisionVoteDetails)
            {
                if (snapshot.ActiveDecisionVoterIds.Count != snapshot.ActiveDecisionVotesCount ||
                    (string.IsNullOrEmpty(snapshot.ActiveDecisionId) &&
                     (snapshot.ActiveDecisionVoterIds.Count != 0 || snapshot.ActiveDecisionTrustAccumulated != 0)))
                    return Reject("DECISION_VOTE_DETAILS_MISMATCH", out rejection);

                var voterIds = new HashSet<string>();
                for (int i = 0; i < snapshot.ActiveDecisionVoterIds.Count; i++)
                {
                    string voterId = snapshot.ActiveDecisionVoterIds[i];
                    if (string.IsNullOrWhiteSpace(voterId) || voterId.Length > 32 ||
                        !playerById.ContainsKey(voterId) || !voterIds.Add(voterId))
                        return Reject("INVALID_DECISION_VOTER_ID", out rejection);
                }
            }

            var speculatorIds = new HashSet<int>();
            for (int i = 0; i < snapshot.Speculators.Count; i++)
            {
                var speculator = snapshot.Speculators[i];
                if (speculator == null || speculator.Id < 1 || !speculatorIds.Add(speculator.Id) ||
                    speculator.Position < 0 || speculator.Position > 100 ||
                    string.IsNullOrWhiteSpace(speculator.Name) || speculator.Name.Length > 40 ||
                    string.IsNullOrWhiteSpace(speculator.Color) || speculator.Color.Length > 16)
                    return Reject("INVALID_SPECULATOR_SUMMARY", out rejection);
            }

            for (int tileId = 0; tileId < CommonspolySnapshotMapper.TileStateCount; tileId++)
            {
                var wireState = snapshot.TileStates[tileId];
                var tile = source.Tiles == null ? null : source.Tiles.FirstOrDefault(t => t != null && t.Id == tileId);
                bool statefulTile = tile != null && tile.HasExplicitState;
                if (wireState != "PRIVATE" && wireState != "PUBLIC" &&
                    wireState != "COMMON" && wireState != "NONE")
                    return Reject("INVALID_TILE_STATE_VALUE", out rejection);
                if (statefulTile && wireState == "NONE")
                    return Reject("MISSING_EXPLICIT_TILE_STATE", out rejection);
                if (!statefulTile && wireState != "NONE")
                    return Reject("STATE_ASSIGNED_TO_STATELESS_TILE", out rejection);
            }

            if (string.IsNullOrWhiteSpace(room.RulesetMode) ||
                (room.RulesetMode != "OFFICIAL" && room.RulesetMode != "EXPANDED"))
                return Reject("UNKNOWN_ROOM_RULESET", out rejection);

            var next = source.DeepClone();
            next.Mode = GameMode.OnlineMultiplayer;
            next.Round = snapshot.Round;
            next.ActivePlayerIndex = snapshot.ActivePlayerIndex;
            next.Phase = phase;
            next.CurrentDiceRoll = snapshot.CurrentDiceRoll == 0 ? (int?)null : snapshot.CurrentDiceRoll;
            next.CurrentGlobalCardId = EmptyToNull(snapshot.CurrentGlobalCardId);
            next.CurrentSituationCardId = EmptyToNull(snapshot.CurrentSituationCardId);
            next.WeatherMode = weatherMode;
            next.WeatherIntensity = snapshot.WeatherIntensityPercent / 100.0;
            next.Result = gameResult;
            next.ResultDetails = snapshot.GameResultDetails ?? string.Empty;
            next.Ruleset = room.RulesetMode == "EXPANDED" ? RulesetMode.Expanded : RulesetMode.Official;

            if (!string.IsNullOrWhiteSpace(room.Difficulty))
            {
                DifficultyLevel difficulty;
                if (!TryParseDifficulty(room.Difficulty, out difficulty))
                    return Reject("UNKNOWN_ROOM_DIFFICULTY", out rejection);
                next.Difficulty = difficulty;
            }

            var localPlayersById = next.Players.ToDictionary(p => p.Id, p => p);
            next.Players = snapshot.Players.Select(row => localPlayersById[row.Id]).ToList();

            foreach (var player in next.Players)
            {
                var row = playerById[player.Id];
                player.Name = row.Name;
                player.Color = row.Color;
                player.Controller = row.Controller == "BOT" ? ControllerType.Bot : ControllerType.Human;
                player.Care = row.Care;
                player.Occupy = row.Occupy;
                player.Share = row.Share;
                player.Regenerate = row.Regenerate;
                player.NeighborhoodReputation = row.NeighborhoodReputation;
                player.Wellness = row.Wellness;
                player.Legitimacy = row.Legitimacy;
                player.Position = row.Position;
                player.IsDetained = row.IsDetained;
                player.DetentionRoundsLeft = row.DetentionRoundsLeft;
                player.InAgora = row.InAgora;
                player.RoundsInAgora = row.RoundsInAgora;
            }

            next.Speculators = snapshot.Speculators.Select(s => new SpeculatorState
            {
                Id = s.Id,
                Position = s.Position,
                Name = s.Name,
                Color = s.Color
            }).ToList();

            for (int tileId = 0; tileId < CommonspolySnapshotMapper.TileStateCount; tileId++)
            {
                var tile = next.Tiles.FirstOrDefault(t => t != null && t.Id == tileId);
                if (tile == null || !tile.HasExplicitState)
                    continue;

                tile.State = snapshot.TileStates[tileId] == "PRIVATE" ? GoodState.Private :
                    snapshot.TileStates[tileId] == "PUBLIC" ? GoodState.Public : GoodState.Common;
            }

            next.PendingDetentionRescue = snapshot.ActiveModal == "DETENTION_RESCUE";
            next.PendingAgoraVote = snapshot.ActiveModal == "AGORA_INSURRECTION" || phase == GamePhase.AgoraCouncil;

            if (string.IsNullOrEmpty(snapshot.ActiveCrisisId))
            {
                next.ActiveCrisis = null;
            }
            else
            {
                var crisis = CrisisRules.RecreateForSnapshot(
                    snapshot.ActiveCrisisId, snapshot.ActiveCrisisTurns, snapshot.Round);
                if (crisis == null)
                    return Reject("UNKNOWN_ACTIVE_CRISIS_TEMPLATE", out rejection);
                next.ActiveCrisis = crisis;
            }

            if (string.IsNullOrEmpty(snapshot.ActiveDecisionId))
            {
                next.NeighborhoodDecision = null;
            }
            else
            {
                if (next.NeighborhoodDecision == null || next.NeighborhoodDecision.Id != snapshot.ActiveDecisionId)
                {
                    next.NeighborhoodDecision = NeighborhoodDecisionRules.Create(next, snapshot.ActiveDecisionId);
                    warnings.Add("NEIGHBORHOOD_VOTE_IDENTITIES_NOT_INCLUDED_IN_SNAPSHOT");
                }

                if (snapshot.HasActiveDecisionVoteDetails)
                {
                    next.NeighborhoodDecision.VotesCast = new List<string>(snapshot.ActiveDecisionVoterIds);
                    next.NeighborhoodDecision.TrustAccumulated = snapshot.ActiveDecisionTrustAccumulated;
                    next.NeighborhoodDecision.RequiredTrust = snapshot.ActiveDecisionRequiredTrust;
                }
                else
                {
                    var remoteVoteMarkers = new List<string>();
                    for (int i = 0; i < snapshot.ActiveDecisionVotesCount; i++)
                        remoteVoteMarkers.Add(RemoteVoteMarkerPrefix + i);
                    next.NeighborhoodDecision.VotesCast = remoteVoteMarkers;
                    if (snapshot.ActiveDecisionVotesCount > 0)
                        warnings.Add("NEIGHBORHOOD_VOTE_IDENTITIES_AND_TRUST_NOT_INCLUDED_IN_SNAPSHOT");
                }
            }

            next.TurnsSinceLastWeatherEvent = snapshot.TurnsSinceLastWeatherEvent;
            next.TurnsSinceLastCrisis = snapshot.TurnsSinceLastCrisis;
            next.LastCrisisId = EmptyToNull(snapshot.LastCrisisId);
            next.LastWeatherKind = ParseLastWeatherKind(snapshot.LastWeatherKind);
            next.WeatherAdvancedConfig = next.WeatherAdvancedConfig ?? new WeatherAdvancedConfig();
            next.WeatherAdvancedConfig.EventFrequencyMultiplier = snapshot.WeatherEventFrequencyMultiplier;
            next.WeatherAdvancedConfig.MinCooldownTurns = snapshot.WeatherMinCooldownTurns;

            if (snapshot.HasActiveWeatherEventDetails)
            {
                DynamicWeatherEvent weatherEvent;
                if (!TryParseWeatherEvent(snapshot.ActiveWeatherEvent, out weatherEvent, out rejection))
                    return false;
                next.ActiveWeatherEvent = weatherEvent;
            }
            else
            {
                next.ActiveWeatherEvent = null;
                warnings.Add("DYNAMIC_WEATHER_EVENT_DETAILS_NOT_INCLUDED_IN_LEGACY_SNAPSHOT");
            }

            updated = next;
            return true;
        }

        private static bool IsKnownLastWeatherKind(string value)
        {
            return string.IsNullOrEmpty(value) || value == "DROUGHT" ||
                value == "TORRENTIAL_RAIN" || value == "HEATWAVE" ||
                value == "FROST_WAVE" || value == "SOLAR_BLOOM";
        }

        private static DynamicWeatherEventKind? ParseLastWeatherKind(string value)
        {
            switch (value)
            {
                case "DROUGHT": return DynamicWeatherEventKind.Drought;
                case "TORRENTIAL_RAIN": return DynamicWeatherEventKind.TorrentialRain;
                case "HEATWAVE": return DynamicWeatherEventKind.Heatwave;
                case "FROST_WAVE": return DynamicWeatherEventKind.FrostWave;
                case "SOLAR_BLOOM": return DynamicWeatherEventKind.SolarBloom;
                default: return null;
            }
        }

        private static bool TryParseWeatherEvent(
            NetworkWeatherEventSummary source,
            out DynamicWeatherEvent result,
            out string rejection)
        {
            result = null;
            rejection = null;
            if (source == null) return true;

            DynamicWeatherEventKind kind;
            switch (source.Kind)
            {
                case "DROUGHT": kind = DynamicWeatherEventKind.Drought; break;
                case "TORRENTIAL_RAIN": kind = DynamicWeatherEventKind.TorrentialRain; break;
                case "HEATWAVE": kind = DynamicWeatherEventKind.Heatwave; break;
                case "FROST_WAVE": kind = DynamicWeatherEventKind.FrostWave; break;
                case "SOLAR_BLOOM": kind = DynamicWeatherEventKind.SolarBloom; break;
                default: return Reject("UNKNOWN_WEATHER_EVENT_KIND", out rejection);
            }

            WeatherType weatherType;
            switch (source.WeatherType)
            {
                case "RAIN": weatherType = WeatherType.Rain; break;
                case "SNOW": weatherType = WeatherType.Snow; break;
                case "SUNNY": weatherType = WeatherType.Sunny; break;
                case "DROUGHT": weatherType = WeatherType.Drought; break;
                case "TEMPERATE": weatherType = WeatherType.Temperate; break;
                default: return Reject("UNKNOWN_WEATHER_EVENT_TYPE", out rejection);
            }

            DynamicWeatherSeverity severity;
            switch (source.Severity)
            {
                case "HAZARD": severity = DynamicWeatherSeverity.Hazard; break;
                case "WARNING": severity = DynamicWeatherSeverity.Warning; break;
                case "BENEFICIAL": severity = DynamicWeatherSeverity.Beneficial; break;
                default: return Reject("UNKNOWN_WEATHER_EVENT_SEVERITY", out rejection);
            }

            if (string.IsNullOrWhiteSpace(source.Id) || source.Id.Length > 64 ||
                string.IsNullOrWhiteSpace(source.Title) || source.Title.Length > 64 ||
                (source.Description ?? string.Empty).Length > 240 ||
                (source.AlertMessage ?? string.Empty).Length > 180 ||
                source.TurnsRemaining < 1 || source.TurnsRemaining > 20 ||
                source.TotalTurns < source.TurnsRemaining || source.TotalTurns > 20 ||
                source.TriggeredAtRound < 1 || source.TriggeredAtRound > 20 ||
                source.UnlockCostDelta < -6 || source.UnlockCostDelta > 6 ||
                source.ResourceYieldDelta < -3 || source.ResourceYieldDelta > 3 ||
                source.AffectedTileIds == null || source.AffectedTileIds.Count < 1 ||
                source.AffectedTileIds.Count > 5 ||
                source.AffectedTileNames == null ||
                source.AffectedTileNames.Count != source.AffectedTileIds.Count ||
                source.AffectedGoodTypes == null || source.AffectedGoodTypes.Count > 4)
                return Reject("INVALID_WEATHER_EVENT_FIELDS", out rejection);

            var tileIds = new HashSet<int>();
            for (int i = 0; i < source.AffectedTileIds.Count; i++)
                if (source.AffectedTileIds[i] < 0 || source.AffectedTileIds[i] >= CommonspolySnapshotMapper.TileStateCount ||
                    !tileIds.Add(source.AffectedTileIds[i]) ||
                    string.IsNullOrWhiteSpace(source.AffectedTileNames[i]) ||
                    source.AffectedTileNames[i].Length > 40)
                    return Reject("INVALID_WEATHER_EVENT_AFFECTED_TILE", out rejection);

            var goods = new List<GoodType>();
            for (int i = 0; i < source.AffectedGoodTypes.Count; i++)
            {
                GoodType good;
                switch (source.AffectedGoodTypes[i])
                {
                    case "HEALTH": good = GoodType.Health; break;
                    case "URBAN": good = GoodType.Urban; break;
                    case "KNOWLEDGE": good = GoodType.Knowledge; break;
                    case "ENVIRONMENT": good = GoodType.Environment; break;
                    default: return Reject("INVALID_WEATHER_EVENT_GOOD_TYPE", out rejection);
                }
                if (goods.Contains(good)) return Reject("DUPLICATE_WEATHER_EVENT_GOOD_TYPE", out rejection);
                goods.Add(good);
            }

            result = new DynamicWeatherEvent
            {
                Id = source.Id,
                Kind = kind,
                WeatherType = weatherType,
                Title = source.Title,
                Description = source.Description ?? string.Empty,
                AlertMessage = source.AlertMessage ?? string.Empty,
                AffectedTileIds = new List<int>(source.AffectedTileIds),
                AffectedTileNames = new List<string>(source.AffectedTileNames),
                AffectedGoodTypes = goods,
                UnlockCostDelta = source.UnlockCostDelta,
                ResourceYieldDelta = source.ResourceYieldDelta,
                TurnsRemaining = source.TurnsRemaining,
                TotalTurns = source.TotalTurns,
                Severity = severity,
                TriggeredAtRound = source.TriggeredAtRound
            };
            return true;
        }

        private static bool TryParsePhase(string value, out GamePhase phase)
        {
            switch (value)
            {
                case "TITLE": phase = GamePhase.Title; return true;
                case "SETUP": phase = GamePhase.Setup; return true;
                case "GLOBAL_CARD": phase = GamePhase.GlobalCard; return true;
                case "PLAYER_TURN_READY": phase = GamePhase.PlayerTurnReady; return true;
                case "DICE_ROLLING": phase = GamePhase.DiceRolling; return true;
                case "MOVE_ANIMATING": phase = GamePhase.MoveAnimating; return true;
                case "TILE_ACTION_DECISION": phase = GamePhase.TileActionDecision; return true;
                case "AGORA_COUNCIL": phase = GamePhase.AgoraCouncil; return true;
                case "SPECULATOR_TURN": phase = GamePhase.SpeculatorTurn; return true;
                case "ROUND_TRANSITION": phase = GamePhase.RoundTransition; return true;
                case "GAME_OVER": phase = GamePhase.GameOver; return true;
                default: phase = GamePhase.Title; return false;
            }
        }

        private static bool TryParseResult(string value, out GameResult result)
        {
            switch (value)
            {
                case "NONE": result = GameResult.None; return true;
                case "VICTORY": result = GameResult.Victory; return true;
                case "DRAW": result = GameResult.Draw; return true;
                case "DEFEAT": result = GameResult.Defeat; return true;
                default: result = GameResult.None; return false;
            }
        }

        private static bool TryParseWeather(string value, out WeatherMode mode)
        {
            switch (value)
            {
                case "AUTO": mode = WeatherMode.Auto; return true;
                case "RAIN": mode = WeatherMode.Rain; return true;
                case "SNOW": mode = WeatherMode.Snow; return true;
                case "SUNNY": mode = WeatherMode.Sunny; return true;
                default: mode = WeatherMode.Auto; return false;
            }
        }

        private static bool TryParseDifficulty(string value, out DifficultyLevel difficulty)
        {
            switch (value)
            {
                case "MAD_MAX": difficulty = DifficultyLevel.MadMax; return true;
                case "EN_TRANSICION": difficulty = DifficultyLevel.InTransition; return true;
                case "COMUNLANDIA": difficulty = DifficultyLevel.Comunlandia; return true;
                default: difficulty = DifficultyLevel.InTransition; return false;
            }
        }

        private static bool IsKnownModal(string value)
        {
            switch (value)
            {
                case "NONE":
                case "GLOBAL_CARD":
                case "SITUATION_CARD":
                case "SPECULATOR_ATTACK":
                case "AGORA_INSURRECTION":
                case "DETENTION_RESCUE":
                case "TRAGEDY_VOTE":
                case "BUREAUCRACY":
                case "CROWDFUNDING":
                case "ACHIEVEMENTS":
                case "RULES":
                case "NEIGHBORHOOD_DECISION":
                    return true;
                default:
                    return false;
            }
        }

        private static string EmptyToNull(string value)
        {
            return string.IsNullOrEmpty(value) ? null : value;
        }

        private static bool Reject(string code, out string rejection)
        {
            rejection = code;
            return false;
        }
    }
}
