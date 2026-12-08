using System;
using System.Collections.Generic;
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
                GameResult = ToWireGameResult(state.Result),
                GameResultDetails = Limit(state.ResultDetails, 240, string.Empty)
            };

            MapPlayers(state.Players, snapshot.Players);
            MapSpeculators(state.Speculators, snapshot.Speculators);
            MapTiles(state.Tiles, snapshot.TileStates);
            return snapshot;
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
