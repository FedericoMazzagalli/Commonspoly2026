using System;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using Commonspoly.Core.Data;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using UnityEngine;

namespace Commonspoly.Presentation
{
    [Serializable]
    public struct CommonspolySaveMetadata
    {
        public string AutosaveReason;
        public string LastEndedTurnBy;
        public int AutosaveCount;
        public bool PendingRoundAdvance;
    }

    /// <summary>
    /// Versioned local save codec. JsonUtility only sees DTOs whose fields are Unity-serializable;
    /// nullable domain values are represented by an explicit presence flag plus a primitive value.
    /// Card behavior is never serialized: stable card IDs are stored for catalog rehydration.
    /// </summary>
    public static class CommonspolyGameSaveCodec
    {
        public const int CurrentSchemaVersion = 1;

        [Serializable]
        private sealed class SaveEnvelope
        {
            public int schemaVersion;
            public string savedAtUtc;
            public bool autoResumeOnReload;
            public string autosaveReason;
            public string lastEndedTurnBy;
            public int autosaveCount;
            public bool pendingRoundAdvance;
            public GameStateSaveData state;
        }

        [Serializable]
        private sealed class GameStateSaveData
        {
            public int phase;
            public int mode;
            public int round;
            public int activePlayerIndex;
            public bool hasCurrentDiceRoll;
            public int currentDiceRoll;
            public int difficulty;
            public int ruleset;
            public InitialDifficultyRolls setupRolls;
            public PlayerSaveData[] players;
            public SpeculatorState[] speculators;
            public BoardTileSaveData[] tiles;
            public int result;
            public string resultDetails;
            public string randomSeed;
            public string randomState;
            public string[] globalDeckIds;
            public int globalDeckCursor;
            public string currentGlobalCardId;
            public string[] situationDeckIds;
            public int situationDeckCursor;
            public string currentSituationCardId;
            public SpeculatorActionSaveData[] speculatorActionLogs;
            public bool pendingDetentionRescue;
            public bool pendingAgoraVote;
            public CrisisSaveData activeCrisis;
            public int turnsSinceLastCrisis;
            public string lastCrisisId;
            public DynamicWeatherEvent activeWeatherEvent;
            public int turnsSinceLastWeatherEvent;
            public bool hasLastWeatherKind;
            public int lastWeatherKind;
            public WeatherAdvancedConfig weatherAdvancedConfig;
            public int weatherMode;
            public double weatherIntensity;
            public NeighborhoodDecisionState neighborhoodDecision;
        }

        [Serializable]
        private sealed class PlayerSaveData
        {
            public string id;
            public string name;
            public string bio;
            public string identityTag;
            public bool hasCitizenship;
            public string socialClass;
            public string color;
            public string accentColor;
            public int care;
            public int occupy;
            public int share;
            public int regenerate;
            public string uniqueBonusId;
            public string uniqueBonusTitle;
            public string uniqueBonusShortLabel;
            public string uniqueBonusDescription;
            public bool hasUniqueBonusGoodType;
            public int uniqueBonusGoodType;
            public int wellness;
            public int legitimacy;
            public int position;
            public bool isDetained;
            public int detentionRoundsLeft;
            public bool inAgora;
            public int roundsInAgora;
            public int controller;
            public int neighborhoodReputation;
            public ReputationEvent[] reputationHistory;
        }

        [Serializable]
        private sealed class BoardTileSaveData
        {
            public int id;
            public string code;
            public string displayName;
            public string description;
            public int category;
            public bool hasGoodType;
            public int goodType;
            public int state;
            public bool hasExplicitState;
            public int specialType;
            public string transformedById;
            public string transformedByName;
            public bool hasTransformedAtRound;
            public int transformedAtRound;
            public string columnId;
            public bool hasColumnIndex;
            public int columnIndex;
            public float x;
            public float z;
            public float width;
            public float depth;
            public float rotation;
        }

        [Serializable]
        private sealed class SpeculatorActionSaveData
        {
            public string id;
            public int round;
            public int speculatorId;
            public string speculatorName;
            public string speculatorColor;
            public int kind;
            public int fromTileId;
            public int toTileId;
            public string tileName;
            public int diceRoll;
            public bool hasPreviousTileState;
            public int previousTileState;
            public bool hasNextTileState;
            public int nextTileState;
            public string targetPlayerName;
            public bool hasDeltaPoints;
            public int deltaPoints;
            public bool hasDetentionRounds;
            public int detentionRounds;
            public string details;
        }

        [Serializable]
        private sealed class CrisisSaveData
        {
            public string id;
            public string title;
            public string description;
            public bool hasAffectedGoodType;
            public int affectedGoodType;
            public bool affectsAllGoods;
            public int unlockCostDelta;
            public int commonYieldDelta;
            public int turnsRemaining;
            public int totalTurns;
            public int severity;
            public int triggeredAtRound;
        }

        public static string Serialize(
            GameState state,
            bool autoResumeOnReload = true,
            string autosaveReason = "CHECKPOINT",
            string lastEndedTurnBy = null,
            int autosaveCount = 0,
            bool pendingRoundAdvance = false)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            RuleResult validation = new BasicGameRules().ValidateState(state);
            if (!validation.Success)
                throw new InvalidOperationException("SAVE_STATE_INVALID:" + validation.ErrorCode);
            if (state.SetupRolls == null)
                throw new InvalidOperationException("SAVE_SETUP_ROLLS_MISSING");
            state.SetupRolls.Validate();
            if (double.IsNaN(state.WeatherIntensity) || double.IsInfinity(state.WeatherIntensity) ||
                state.WeatherIntensity < 0.0 || state.WeatherIntensity > 1.0)
                throw new InvalidOperationException("SAVE_WEATHER_INTENSITY_INVALID");
            if (state.GlobalDeckIds == null ||
                !IsCompleteDeck(state.GlobalDeckIds, CardCatalog.GlobalCards) ||
                state.SituationDeckIds == null ||
                !IsCompleteDeck(state.SituationDeckIds, CardCatalog.SituationCards) ||
                (!string.IsNullOrEmpty(state.CurrentGlobalCardId) &&
                    !CardCatalog.GlobalCards.Any(card => card.Id == state.CurrentGlobalCardId)) ||
                (!string.IsNullOrEmpty(state.CurrentSituationCardId) &&
                    !CardCatalog.SituationCards.Any(card => card.Id == state.CurrentSituationCardId)) ||
                (state.Phase == GamePhase.GlobalCard && string.IsNullOrEmpty(state.CurrentGlobalCardId)))
                throw new InvalidOperationException("SAVE_CARD_REFERENCE_INVALID");
            if (state.Phase == GamePhase.TileActionDecision && state.ActivePlayer != null &&
                state.Tiles != null &&
                state.Tiles.Any(tile => tile != null &&
                    tile.Id == state.ActivePlayer.Position && tile.Category == TileCategory.Situation) &&
                string.IsNullOrEmpty(state.CurrentSituationCardId))
                throw new InvalidOperationException("SAVE_SITUATION_CARD_MISSING");
            if (state.Phase == GamePhase.RoundTransition &&
                (state.PendingDetentionRescue || state.PendingAgoraVote ||
                 !string.IsNullOrEmpty(state.CurrentGlobalCardId) ||
                 !string.IsNullOrEmpty(state.CurrentSituationCardId)))
                throw new InvalidOperationException("SAVE_ROUND_TRANSITION_HAS_PENDING_DECISION");

            GameStateSaveData data = ToSaveData(state);
            var envelope = new SaveEnvelope
            {
                schemaVersion = CurrentSchemaVersion,
                savedAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                autoResumeOnReload = autoResumeOnReload,
                autosaveReason = NormalizeAutosaveReason(autosaveReason),
                lastEndedTurnBy = lastEndedTurnBy,
                autosaveCount = Math.Max(0, autosaveCount),
                pendingRoundAdvance = pendingRoundAdvance,
                state = data
            };
            return JsonUtility.ToJson(envelope, false);
        }

        public static bool TryDeserialize(string json, out GameState state, out string error, bool force = false)
        {
            state = null;
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "SAVE_EMPTY";
                return false;
            }

            try
            {
                SaveEnvelope envelope = JsonUtility.FromJson<SaveEnvelope>(json);
                if (envelope == null || envelope.schemaVersion != CurrentSchemaVersion)
                {
                    error = "SAVE_SCHEMA_UNSUPPORTED";
                    return false;
                }
                if (!force && !envelope.autoResumeOnReload)
                {
                    error = "SAVE_AUTO_RESUME_DISABLED";
                    return false;
                }
                if (envelope.state == null)
                {
                    error = "SAVE_STATE_MISSING";
                    return false;
                }

                GameState candidate;
                if (!TryFromSaveData(envelope.state, out candidate, out error))
                    return false;

                RuleResult validation = new BasicGameRules().ValidateState(candidate);
                if (!validation.Success)
                {
                    error = "SAVE_STATE_INVALID:" + validation.ErrorCode;
                    return false;
                }

                state = candidate;
                return true;
            }
            catch (Exception exception)
            {
                error = "SAVE_DECODE_FAILED:" + exception.GetType().Name;
                return false;
            }
        }

        public static bool TryReadMetadata(
            string json,
            out string autosaveReason,
            out string lastEndedTurnBy,
            out int autosaveCount)
        {
            bool ignoredPendingRoundAdvance;
            return TryReadMetadata(json, out autosaveReason, out lastEndedTurnBy,
                out autosaveCount, out ignoredPendingRoundAdvance);
        }

        public static bool TryReadMetadata(
            string json,
            out string autosaveReason,
            out string lastEndedTurnBy,
            out int autosaveCount,
            out bool pendingRoundAdvance)
        {
            autosaveReason = "CHECKPOINT";
            lastEndedTurnBy = null;
            autosaveCount = 0;
            pendingRoundAdvance = false;
            GameState ignoredState;
            string ignoredError;
            if (!TryDeserialize(json, out ignoredState, out ignoredError, true))
                return false;

            try
            {
                SaveEnvelope envelope = JsonUtility.FromJson<SaveEnvelope>(json);
                if (envelope == null) return false;
                autosaveReason = NormalizeAutosaveReason(envelope.autosaveReason);
                lastEndedTurnBy = envelope.lastEndedTurnBy;
                autosaveCount = Math.Max(0, envelope.autosaveCount);
                pendingRoundAdvance = envelope.pendingRoundAdvance;
                if (pendingRoundAdvance &&
                    (ignoredState.Phase != GamePhase.SpeculatorTurn ||
                     !ignoredState.PendingDetentionRescue))
                    return false;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string NormalizeAutosaveReason(string reason)
        {
            switch (reason)
            {
                case "TURN_END":
                case "ROUND_END":
                case "GAME_OVER":
                case "MANUAL":
                case "CHECKPOINT":
                    return reason;
                default:
                    return "CHECKPOINT";
            }
        }

        private static GameStateSaveData ToSaveData(GameState state)
        {
            if (state.Players == null || state.Speculators == null || state.Tiles == null ||
                state.GlobalDeckIds == null || state.SituationDeckIds == null ||
                state.SpeculatorActionLogs == null)
                throw new ArgumentException("Game state contains a missing required collection.", nameof(state));

            return new GameStateSaveData
            {
                phase = (int)state.Phase,
                mode = (int)state.Mode,
                round = state.Round,
                activePlayerIndex = state.ActivePlayerIndex,
                hasCurrentDiceRoll = state.CurrentDiceRoll.HasValue,
                currentDiceRoll = state.CurrentDiceRoll.GetValueOrDefault(),
                difficulty = (int)state.Difficulty,
                ruleset = (int)state.Ruleset,
                setupRolls = state.SetupRolls == null ? null : state.SetupRolls.Clone(),
                players = state.Players.Select(ToSaveData).ToArray(),
                speculators = state.Speculators.Select(CloneSpeculator).ToArray(),
                tiles = state.Tiles.Select(ToSaveData).ToArray(),
                result = (int)state.Result,
                resultDetails = state.ResultDetails,
                randomSeed = state.RandomSeed.ToString(CultureInfo.InvariantCulture),
                randomState = state.RandomState.ToString(CultureInfo.InvariantCulture),
                globalDeckIds = state.GlobalDeckIds.ToArray(),
                globalDeckCursor = state.GlobalDeckCursor,
                currentGlobalCardId = state.CurrentGlobalCardId,
                situationDeckIds = state.SituationDeckIds.ToArray(),
                situationDeckCursor = state.SituationDeckCursor,
                currentSituationCardId = state.CurrentSituationCardId,
                speculatorActionLogs = state.SpeculatorActionLogs.Select(ToSaveData).ToArray(),
                pendingDetentionRescue = state.PendingDetentionRescue,
                pendingAgoraVote = state.PendingAgoraVote,
                activeCrisis = state.ActiveCrisis == null ? null : ToSaveData(state.ActiveCrisis),
                turnsSinceLastCrisis = state.TurnsSinceLastCrisis,
                lastCrisisId = state.LastCrisisId,
                activeWeatherEvent = state.ActiveWeatherEvent == null ? null : state.ActiveWeatherEvent.Clone(),
                turnsSinceLastWeatherEvent = state.TurnsSinceLastWeatherEvent,
                hasLastWeatherKind = state.LastWeatherKind.HasValue,
                lastWeatherKind = state.LastWeatherKind.HasValue ? (int)state.LastWeatherKind.Value : 0,
                weatherAdvancedConfig = state.WeatherAdvancedConfig == null ? null : state.WeatherAdvancedConfig.Clone(),
                weatherMode = (int)state.WeatherMode,
                weatherIntensity = state.WeatherIntensity,
                neighborhoodDecision = state.NeighborhoodDecision == null ? null : state.NeighborhoodDecision.Clone()
            };
        }

        private static PlayerSaveData ToSaveData(PlayerState player)
        {
            if (player == null) throw new ArgumentException("Game state contains a null player.");
            return new PlayerSaveData
            {
                id = player.Id, name = player.Name, bio = player.Bio, identityTag = player.IdentityTag,
                hasCitizenship = player.HasCitizenship, socialClass = player.SocialClass,
                color = player.Color, accentColor = player.AccentColor,
                care = player.Care, occupy = player.Occupy, share = player.Share, regenerate = player.Regenerate,
                uniqueBonusId = player.UniqueBonusId, uniqueBonusTitle = player.UniqueBonusTitle,
                uniqueBonusShortLabel = player.UniqueBonusShortLabel, uniqueBonusDescription = player.UniqueBonusDescription,
                hasUniqueBonusGoodType = player.UniqueBonusGoodType.HasValue,
                uniqueBonusGoodType = player.UniqueBonusGoodType.HasValue ? (int)player.UniqueBonusGoodType.Value : 0,
                wellness = player.Wellness, legitimacy = player.Legitimacy, position = player.Position,
                isDetained = player.IsDetained, detentionRoundsLeft = player.DetentionRoundsLeft,
                inAgora = player.InAgora, roundsInAgora = player.RoundsInAgora,
                controller = (int)player.Controller, neighborhoodReputation = player.NeighborhoodReputation,
                reputationHistory = player.ReputationHistory == null ? new ReputationEvent[0] : player.ReputationHistory.ToArray()
            };
        }

        private static BoardTileSaveData ToSaveData(BoardTile tile)
        {
            if (tile == null) throw new ArgumentException("Game state contains a null board tile.");
            return new BoardTileSaveData
            {
                id = tile.Id, code = tile.Code, displayName = tile.DisplayName, description = tile.Description,
                category = (int)tile.Category, hasGoodType = tile.GoodType.HasValue,
                goodType = tile.GoodType.HasValue ? (int)tile.GoodType.Value : 0,
                state = (int)tile.State, hasExplicitState = tile.HasExplicitState, specialType = (int)tile.SpecialType,
                transformedById = tile.TransformedById, transformedByName = tile.TransformedByName,
                hasTransformedAtRound = tile.TransformedAtRound.HasValue,
                transformedAtRound = tile.TransformedAtRound.GetValueOrDefault(),
                columnId = tile.ColumnId, hasColumnIndex = tile.ColumnIndex.HasValue,
                columnIndex = tile.ColumnIndex.GetValueOrDefault(),
                x = tile.X, z = tile.Z, width = tile.Width, depth = tile.Depth, rotation = tile.Rotation
            };
        }

        private static SpeculatorActionSaveData ToSaveData(SpeculatorActionRecord action)
        {
            if (action == null) throw new ArgumentException("Game state contains a null speculator action.");
            return new SpeculatorActionSaveData
            {
                id = action.Id, round = action.Round, speculatorId = action.SpeculatorId,
                speculatorName = action.SpeculatorName, speculatorColor = action.SpeculatorColor,
                kind = (int)action.Kind, fromTileId = action.FromTileId, toTileId = action.ToTileId,
                tileName = action.TileName, diceRoll = action.DiceRoll,
                hasPreviousTileState = action.PreviousTileState.HasValue,
                previousTileState = action.PreviousTileState.HasValue ? (int)action.PreviousTileState.Value : 0,
                hasNextTileState = action.NextTileState.HasValue,
                nextTileState = action.NextTileState.HasValue ? (int)action.NextTileState.Value : 0,
                targetPlayerName = action.TargetPlayerName,
                hasDeltaPoints = action.DeltaPoints.HasValue, deltaPoints = action.DeltaPoints.GetValueOrDefault(),
                hasDetentionRounds = action.DetentionRounds.HasValue, detentionRounds = action.DetentionRounds.GetValueOrDefault(),
                details = action.Details
            };
        }

        private static CrisisSaveData ToSaveData(UnexpectedCrisisEvent crisis)
        {
            return new CrisisSaveData
            {
                id = crisis.Id, title = crisis.Title, description = crisis.Description,
                hasAffectedGoodType = crisis.AffectedGoodType.HasValue,
                affectedGoodType = crisis.AffectedGoodType.HasValue ? (int)crisis.AffectedGoodType.Value : 0,
                affectsAllGoods = crisis.AffectsAllGoods, unlockCostDelta = crisis.UnlockCostDelta,
                commonYieldDelta = crisis.CommonYieldDelta, turnsRemaining = crisis.TurnsRemaining,
                totalTurns = crisis.TotalTurns, severity = (int)crisis.Severity, triggeredAtRound = crisis.TriggeredAtRound
            };
        }

        private static SpeculatorState CloneSpeculator(SpeculatorState source)
        {
            if (source == null) throw new ArgumentException("Game state contains a null speculator.");
            return new SpeculatorState { Id = source.Id, Position = source.Position, Name = source.Name, Color = source.Color };
        }

        private static bool TryFromSaveData(GameStateSaveData data, out GameState state, out string error)
        {
            state = null;
            error = null;
            uint seed, randomState;
            if (!TryParseUInt(data.randomSeed, out seed) || !TryParseUInt(data.randomState, out randomState))
                return Fail("SAVE_RANDOM_STATE_INVALID", out error);
            if (!IsEnumValue<GamePhase>(data.phase) || !IsEnumValue<GameMode>(data.mode) ||
                !IsEnumValue<DifficultyLevel>(data.difficulty) || !IsEnumValue<RulesetMode>(data.ruleset) ||
                !IsEnumValue<GameResult>(data.result) || !IsEnumValue<WeatherMode>(data.weatherMode))
                return Fail("SAVE_ENUM_INVALID", out error);
            if (data.setupRolls == null || data.players == null || data.players.Length < 2 ||
                data.players.Length > 8 || data.speculators == null || data.speculators.Length > 3 ||
                data.tiles == null || data.globalDeckIds == null || data.situationDeckIds == null ||
                data.speculatorActionLogs == null)
                return Fail("SAVE_COLLECTION_INVALID", out error);
            if (data.round < 1 || data.round > 20 || data.activePlayerIndex < 0 ||
                data.activePlayerIndex >= data.players.Length ||
                data.globalDeckCursor < 0 || data.globalDeckCursor > data.globalDeckIds.Length ||
                data.situationDeckCursor < 0 || data.situationDeckCursor > data.situationDeckIds.Length)
                return Fail("SAVE_INDEX_INVALID", out error);
            if (data.hasCurrentDiceRoll && (data.currentDiceRoll < 1 || data.currentDiceRoll > 6))
                return Fail("SAVE_DICE_INVALID", out error);
            if (data.hasLastWeatherKind && !IsEnumValue<DynamicWeatherEventKind>(data.lastWeatherKind))
                return Fail("SAVE_WEATHER_KIND_INVALID", out error);
            if (double.IsNaN(data.weatherIntensity) || double.IsInfinity(data.weatherIntensity) ||
                data.weatherIntensity < 0.0 || data.weatherIntensity > 1.0)
                return Fail("SAVE_WEATHER_INTENSITY_INVALID", out error);
            if (!IsCompleteDeck(data.globalDeckIds, CardCatalog.GlobalCards) ||
                !IsCompleteDeck(data.situationDeckIds, CardCatalog.SituationCards))
                return Fail("SAVE_DECK_CARD_INVALID", out error);
            if (!string.IsNullOrEmpty(data.currentGlobalCardId) &&
                !CardCatalog.GlobalCards.Any(card => card.Id == data.currentGlobalCardId))
                return Fail("SAVE_GLOBAL_CARD_UNKNOWN", out error);
            if (!string.IsNullOrEmpty(data.currentSituationCardId) &&
                !CardCatalog.SituationCards.Any(card => card.Id == data.currentSituationCardId))
                return Fail("SAVE_SITUATION_CARD_UNKNOWN", out error);
            if ((GamePhase)data.phase == GamePhase.GlobalCard &&
                string.IsNullOrEmpty(data.currentGlobalCardId))
                return Fail("SAVE_GLOBAL_CARD_MISSING", out error);
            if ((GamePhase)data.phase == GamePhase.RoundTransition &&
                (data.pendingDetentionRescue || data.pendingAgoraVote ||
                 !string.IsNullOrEmpty(data.currentGlobalCardId) ||
                 !string.IsNullOrEmpty(data.currentSituationCardId)))
                return Fail("SAVE_ROUND_TRANSITION_HAS_PENDING_DECISION", out error);
            if (data.activeWeatherEvent != null &&
                (!IsEnumValue<DynamicWeatherEventKind>((int)data.activeWeatherEvent.Kind) ||
                 !IsEnumValue<WeatherType>((int)data.activeWeatherEvent.WeatherType) ||
                 !IsEnumValue<DynamicWeatherSeverity>((int)data.activeWeatherEvent.Severity) ||
                 (data.activeWeatherEvent.AffectedGoodTypes != null &&
                  data.activeWeatherEvent.AffectedGoodTypes.Any(kind => !Enum.IsDefined(typeof(GoodType), kind)))))
                return Fail("SAVE_ACTIVE_WEATHER_INVALID", out error);

            var players = data.players.Select(FromSaveData).ToArray();
            if (players.Any(p => p == null))
                return Fail("SAVE_PLAYER_INVALID", out error);
            var tiles = data.tiles.Select(FromSaveData).ToArray();
            if (tiles.Any(t => t == null))
                return Fail("SAVE_TILE_INVALID", out error);
            var actions = data.speculatorActionLogs.Select(FromSaveData).ToArray();
            if (actions.Any(a => a == null))
                return Fail("SAVE_ACTION_INVALID", out error);
            if (data.speculators.Any(speculator => speculator == null ||
                speculator.Position < 0 || speculator.Position >= 40))
                return Fail("SAVE_SPECULATOR_POSITION_INVALID", out error);

            var validTileIds = new HashSet<int>(tiles.Select(tile => tile.Id));
            if (players.Any(player => !validTileIds.Contains(player.Position)))
                return Fail("SAVE_PLAYER_POSITION_INVALID", out error);

            var stateCandidate = new GameState
            {
                Phase = (GamePhase)data.phase, Mode = (GameMode)data.mode,
                Round = data.round, ActivePlayerIndex = data.activePlayerIndex,
                CurrentDiceRoll = data.hasCurrentDiceRoll ? (int?)data.currentDiceRoll : null,
                Difficulty = (DifficultyLevel)data.difficulty, Ruleset = (RulesetMode)data.ruleset,
                SetupRolls = data.setupRolls.Clone(), Players = players,
                Speculators = data.speculators.Select(CloneSpeculator).ToList(),
                Tiles = tiles, Result = (GameResult)data.result, ResultDetails = data.resultDetails,
                RandomSeed = seed, RandomState = randomState,
                GlobalDeckIds = data.globalDeckIds.ToList(), GlobalDeckCursor = data.globalDeckCursor,
                CurrentGlobalCardId = data.currentGlobalCardId,
                SituationDeckIds = data.situationDeckIds.ToList(), SituationDeckCursor = data.situationDeckCursor,
                CurrentSituationCardId = data.currentSituationCardId,
                SpeculatorActionLogs = actions.ToList(),
                PendingDetentionRescue = data.pendingDetentionRescue, PendingAgoraVote = data.pendingAgoraVote,
                ActiveCrisis = data.activeCrisis == null ? null : FromSaveData(data.activeCrisis),
                TurnsSinceLastCrisis = data.turnsSinceLastCrisis, LastCrisisId = data.lastCrisisId,
                ActiveWeatherEvent = data.activeWeatherEvent == null ? null : data.activeWeatherEvent.Clone(),
                TurnsSinceLastWeatherEvent = data.turnsSinceLastWeatherEvent,
                LastWeatherKind = data.hasLastWeatherKind ? (DynamicWeatherEventKind?)data.lastWeatherKind : null,
                WeatherAdvancedConfig = data.weatherAdvancedConfig == null ? null : data.weatherAdvancedConfig.Clone(),
                WeatherMode = (WeatherMode)data.weatherMode, WeatherIntensity = data.weatherIntensity,
                NeighborhoodDecision = data.neighborhoodDecision == null ? null : data.neighborhoodDecision.Clone()
            };

            try
            {
                stateCandidate.SetupRolls.Validate();
            }
            catch
            {
                return Fail("SAVE_SETUP_ROLLS_INVALID", out error);
            }
            if (double.IsNaN(stateCandidate.WeatherIntensity) ||
                double.IsInfinity(stateCandidate.WeatherIntensity) ||
                stateCandidate.WeatherIntensity < 0.0 || stateCandidate.WeatherIntensity > 1.0)
                return Fail("SAVE_WEATHER_INTENSITY_INVALID", out error);

            // Animation phases are transient and cannot be resumed without their
            // coroutine/timer. Return to a safe decision point, matching the source game's load behavior.
            if (stateCandidate.Phase == GamePhase.DiceRolling ||
                stateCandidate.Phase == GamePhase.MoveAnimating)
            {
                stateCandidate.Phase = GamePhase.PlayerTurnReady;
                stateCandidate.CurrentDiceRoll = null;
            }

            if (stateCandidate.Phase == GamePhase.TileActionDecision)
            {
                PlayerState activePlayer = stateCandidate.ActivePlayer;
                BoardTile activeTile = activePlayer == null
                    ? null
                    : stateCandidate.Tiles.FirstOrDefault(tile => tile.Id == activePlayer.Position);
                if (activeTile != null && activeTile.Category == TileCategory.Situation &&
                    string.IsNullOrEmpty(stateCandidate.CurrentSituationCardId))
                    return Fail("SAVE_SITUATION_CARD_MISSING", out error);
            }

            state = stateCandidate;
            return true;
        }

        private static PlayerState FromSaveData(PlayerSaveData data)
        {
            if (data == null || !IsEnumValue<ControllerType>(data.controller) ||
                (data.hasUniqueBonusGoodType && !IsEnumValue<GoodType>(data.uniqueBonusGoodType)))
                return null;
            return new PlayerState
            {
                Id = data.id, Name = data.name, Bio = data.bio, IdentityTag = data.identityTag,
                HasCitizenship = data.hasCitizenship, SocialClass = data.socialClass,
                Color = data.color, AccentColor = data.accentColor,
                Care = data.care, Occupy = data.occupy, Share = data.share, Regenerate = data.regenerate,
                UniqueBonusId = data.uniqueBonusId, UniqueBonusTitle = data.uniqueBonusTitle,
                UniqueBonusShortLabel = data.uniqueBonusShortLabel, UniqueBonusDescription = data.uniqueBonusDescription,
                UniqueBonusGoodType = data.hasUniqueBonusGoodType ? (GoodType?)data.uniqueBonusGoodType : null,
                Wellness = data.wellness, Legitimacy = data.legitimacy, Position = data.position,
                IsDetained = data.isDetained, DetentionRoundsLeft = data.detentionRoundsLeft,
                InAgora = data.inAgora, RoundsInAgora = data.roundsInAgora,
                Controller = (ControllerType)data.controller,
                NeighborhoodReputation = data.neighborhoodReputation,
                ReputationHistory = data.reputationHistory == null ? new System.Collections.Generic.List<ReputationEvent>() : data.reputationHistory.ToList()
            };
        }

        private static BoardTile FromSaveData(BoardTileSaveData data)
        {
            if (data == null || !IsEnumValue<TileCategory>(data.category) ||
                !IsEnumValue<GoodState>(data.state) || !IsEnumValue<SpecialTileType>(data.specialType) ||
                (data.hasGoodType && !IsEnumValue<GoodType>(data.goodType)))
                return null;
            return new BoardTile
            {
                Id = data.id, Code = data.code, DisplayName = data.displayName, Description = data.description,
                Category = (TileCategory)data.category,
                GoodType = data.hasGoodType ? (GoodType?)data.goodType : null,
                State = (GoodState)data.state, HasExplicitState = data.hasExplicitState,
                SpecialType = (SpecialTileType)data.specialType,
                TransformedById = data.transformedById, TransformedByName = data.transformedByName,
                TransformedAtRound = data.hasTransformedAtRound ? (int?)data.transformedAtRound : null,
                ColumnId = data.columnId, ColumnIndex = data.hasColumnIndex ? (int?)data.columnIndex : null,
                X = data.x, Z = data.z, Width = data.width, Depth = data.depth, Rotation = data.rotation
            };
        }

        private static SpeculatorActionRecord FromSaveData(SpeculatorActionSaveData data)
        {
            if (data == null || !IsEnumValue<SpeculatorActionKind>(data.kind) ||
                (data.hasPreviousTileState && !IsEnumValue<GoodState>(data.previousTileState)) ||
                (data.hasNextTileState && !IsEnumValue<GoodState>(data.nextTileState)))
                return null;
            return new SpeculatorActionRecord
            {
                Id = data.id, Round = data.round, SpeculatorId = data.speculatorId,
                SpeculatorName = data.speculatorName, SpeculatorColor = data.speculatorColor,
                Kind = (SpeculatorActionKind)data.kind, FromTileId = data.fromTileId, ToTileId = data.toTileId,
                TileName = data.tileName, DiceRoll = data.diceRoll,
                PreviousTileState = data.hasPreviousTileState ? (GoodState?)data.previousTileState : null,
                NextTileState = data.hasNextTileState ? (GoodState?)data.nextTileState : null,
                TargetPlayerName = data.targetPlayerName,
                DeltaPoints = data.hasDeltaPoints ? (int?)data.deltaPoints : null,
                DetentionRounds = data.hasDetentionRounds ? (int?)data.detentionRounds : null,
                Details = data.details
            };
        }

        private static UnexpectedCrisisEvent FromSaveData(CrisisSaveData data)
        {
            if (!IsEnumValue<CrisisSeverity>(data.severity) ||
                (data.hasAffectedGoodType && !IsEnumValue<GoodType>(data.affectedGoodType)))
                throw new ArgumentException("SAVE_CRISIS_ENUM_INVALID");
            return new UnexpectedCrisisEvent
            {
                Id = data.id, Title = data.title, Description = data.description,
                AffectedGoodType = data.hasAffectedGoodType ? (GoodType?)data.affectedGoodType : null,
                AffectsAllGoods = data.affectsAllGoods, UnlockCostDelta = data.unlockCostDelta,
                CommonYieldDelta = data.commonYieldDelta, TurnsRemaining = data.turnsRemaining,
                TotalTurns = data.totalTurns, Severity = (CrisisSeverity)data.severity,
                TriggeredAtRound = data.triggeredAtRound
            };
        }

        private static bool IsCompleteDeck(
            IList<string> savedIds, IList<CardDefinition> catalog)
        {
            if (savedIds == null || catalog == null || savedIds.Count != catalog.Count)
                return false;
            var expected = new HashSet<string>(
                catalog.Where(card => card != null && !string.IsNullOrWhiteSpace(card.Id))
                    .Select(card => card.Id), StringComparer.Ordinal);
            if (expected.Count != catalog.Count || savedIds.Any(string.IsNullOrWhiteSpace))
                return false;
            var actual = new HashSet<string>(savedIds, StringComparer.Ordinal);
            return actual.Count == savedIds.Count && expected.SetEquals(actual);
        }

        private static bool TryParseUInt(string value, out uint result)
        {
            return uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result);
        }

        private static bool IsEnumValue<T>(int value) where T : struct
        {
            return Enum.IsDefined(typeof(T), value);
        }

        private static bool Fail(string code, out string error)
        {
            error = code;
            return false;
        }
    }

    /// <summary>
    /// File-backed local save slot under Application.persistentDataPath.
    /// A previous PlayerPrefs payload is migrated on first successful read.
    /// WebGL uses Unity's IDBFS bridge to flush the persistent filesystem to IndexedDB.
    /// Online matches remain server-authoritative and are never written here.
    /// </summary>
    public static class CommonspolyLocalSaveStore
    {
        public const string SaveFileName = "commonspoly_unity_saved_game_v1.json";
        public const string LegacyPlayerPrefsKey = "commonspoly_unity_saved_game_v1";
        private const string BackupSuffix = ".bak";
        private const string TemporarySuffix = ".tmp";

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void CommonspolySyncPersistentFs(string callbackObjectName);
#endif

        public static string PrimarySavePath
        {
            get
            {
                string persistentRoot = Application.persistentDataPath;
                if (string.IsNullOrWhiteSpace(persistentRoot))
                    throw new InvalidOperationException("SAVE_PERSISTENT_PATH_UNAVAILABLE");
                return Path.Combine(persistentRoot, SaveFileName);
            }
        }

        public static string BackupSavePath
        {
            get { return PrimarySavePath + BackupSuffix; }
        }

        public static bool HasSave
        {
            get
            {
                try
                {
                    return File.Exists(PrimarySavePath) ||
                           File.Exists(BackupSavePath) ||
                           PlayerPrefs.HasKey(LegacyPlayerPrefsKey);
                }
                catch
                {
                    try { return PlayerPrefs.HasKey(LegacyPlayerPrefsKey); }
                    catch { return false; }
                }
            }
        }

        public static bool TrySave(GameState state, out string error)
        {
            return TrySave(state, "CHECKPOINT", null, out error);
        }

        public static bool TrySave(
            GameState state, string autosaveReason, string lastEndedTurnBy, out string error)
        {
            bool pendingRoundAdvance = state != null &&
                state.Phase == GamePhase.SpeculatorTurn && state.PendingDetentionRescue;
            return TrySave(state, autosaveReason, lastEndedTurnBy,
                pendingRoundAdvance, out error);
        }

        public static bool TrySave(
            GameState state, string autosaveReason, string lastEndedTurnBy,
            bool pendingRoundAdvance, out string error)
        {
            error = null;
            if (state == null)
            {
                error = "SAVE_STATE_MISSING";
                return false;
            }
            if (state.Mode == GameMode.OnlineMultiplayer)
            {
                error = "SAVE_ONLINE_SERVER_AUTHORITATIVE";
                return false;
            }
            bool stateRequiresRoundAdvance =
                state.Phase == GamePhase.SpeculatorTurn && state.PendingDetentionRescue;
            if (pendingRoundAdvance != stateRequiresRoundAdvance)
            {
                error = "SAVE_PENDING_ROUND_ADVANCE_STATE_MISMATCH";
                return false;
            }

            try
            {
                string reason = NormalizeAutosaveReason(autosaveReason);
                CommonspolySaveMetadata previousMetadata = ReadPreviousMetadata();
                int nextCount = previousMetadata.AutosaveCount;
                if (reason == "TURN_END" || reason == "ROUND_END" || reason == "GAME_OVER")
                    nextCount = nextCount == int.MaxValue ? int.MaxValue : nextCount + 1;
                string effectiveEndedTurnBy = string.IsNullOrEmpty(lastEndedTurnBy)
                    ? previousMetadata.LastEndedTurnBy
                    : lastEndedTurnBy;

                string json = CommonspolyGameSaveCodec.Serialize(
                    state, true, reason, effectiveEndedTurnBy, nextCount, pendingRoundAdvance);
                return TryWriteJson(json, out error);
            }
            catch (Exception exception)
            {
                error = "SAVE_WRITE_FAILED:" + exception.GetType().Name;
                return false;
            }
        }

        private static CommonspolySaveMetadata ReadPreviousMetadata()
        {
            string[] candidates = { PrimarySavePath, BackupSavePath };
            foreach (string candidate in candidates)
            {
                try
                {
                    if (!File.Exists(candidate)) continue;
                    string reason;
                    string endedBy;
                    int count;
                    bool pendingRoundAdvance;
                    if (CommonspolyGameSaveCodec.TryReadMetadata(
                        File.ReadAllText(candidate, Encoding.UTF8),
                        out reason, out endedBy, out count, out pendingRoundAdvance))
                    {
                        return new CommonspolySaveMetadata
                        {
                            AutosaveReason = reason,
                            LastEndedTurnBy = endedBy,
                            AutosaveCount = count,
                            PendingRoundAdvance = pendingRoundAdvance
                        };
                    }
                }
                catch
                {
                    // An unreadable or invalid slot cannot contribute metadata.
                }
            }
            return new CommonspolySaveMetadata
            {
                AutosaveReason = "CHECKPOINT"
            };
        }

        private static string NormalizeAutosaveReason(string reason)
        {
            switch (reason)
            {
                case "TURN_END":
                case "ROUND_END":
                case "GAME_OVER":
                case "MANUAL":
                case "CHECKPOINT":
                    return reason;
                default:
                    return "CHECKPOINT";
            }
        }

        private static bool TryWriteJson(string json, out string error)
        {
            error = null;
            string primary = PrimarySavePath;
            string backup = BackupSavePath;
            string temporary = primary + TemporarySuffix;
            string directory = Path.GetDirectoryName(primary);
            if (string.IsNullOrWhiteSpace(directory))
            {
                error = "SAVE_PERSISTENT_PATH_UNAVAILABLE";
                return false;
            }

            bool movedPrimaryToBackup = false;
            try
            {
                Directory.CreateDirectory(directory);
                byte[] bytes = new UTF8Encoding(false).GetBytes(json);
#if UNITY_WEBGL && !UNITY_EDITOR
                const FileOptions storageOptions = FileOptions.None;
#else
                const FileOptions storageOptions = FileOptions.WriteThrough;
#endif
                using (var stream = new FileStream(
                    temporary, FileMode.Create, FileAccess.Write, FileShare.None,
                    8192, storageOptions))
                {
                    stream.Write(bytes, 0, bytes.Length);
#if UNITY_WEBGL && !UNITY_EDITOR
                    stream.Flush();
#else
                    stream.Flush(true);
#endif
                }

                // Verify the complete temporary file before replacing a known-good save.
                string temporaryJson = File.ReadAllText(temporary, Encoding.UTF8);
                GameState verified;
                string verifyError;
                string verifiedReason;
                string verifiedEndedBy;
                int verifiedCount;
                bool verifiedPendingRoundAdvance;
                if (!CommonspolyGameSaveCodec.TryDeserialize(
                        temporaryJson, out verified, out verifyError, true) ||
                    verified == null || verified.Mode == GameMode.OnlineMultiplayer ||
                    !CommonspolyGameSaveCodec.TryReadMetadata(
                        temporaryJson, out verifiedReason, out verifiedEndedBy,
                        out verifiedCount, out verifiedPendingRoundAdvance))
                {
                    error = "SAVE_TEMPORARY_VERIFY_FAILED:" + (verifyError ?? "SAVE_METADATA_INVALID");
                    File.Delete(temporary);
                    return false;
                }

                if (File.Exists(primary))
                {
                    string existingReason;
                    string existingEndedBy;
                    int existingCount;
                    bool existingPendingRoundAdvance;
                    bool primaryIsValid = CommonspolyGameSaveCodec.TryReadMetadata(
                        File.ReadAllText(primary, Encoding.UTF8),
                        out existingReason, out existingEndedBy, out existingCount,
                        out existingPendingRoundAdvance);

                    if (primaryIsValid)
                    {
                        if (File.Exists(backup)) File.Delete(backup);
                        File.Move(primary, backup);
                        movedPrimaryToBackup = true;
                    }
                    else
                    {
                        // Never rotate a corrupt primary over a known-good backup.
                        // If the new primary move fails, the previous backup remains recoverable.
                        File.Delete(primary);
                    }
                }

                try
                {
                    File.Move(temporary, primary);
                }
                catch
                {
                    if (!File.Exists(primary) && movedPrimaryToBackup && File.Exists(backup))
                        File.Move(backup, primary);
                    throw;
                }

                return true;
            }
            catch (Exception exception)
            {
                try
                {
                    if (File.Exists(temporary)) File.Delete(temporary);
                    if (!File.Exists(primary) && movedPrimaryToBackup && File.Exists(backup))
                        File.Move(backup, primary);
                }
                catch
                {
                    // Keep whichever complete primary/backup file remains recoverable.
                }

                error = "SAVE_FILE_WRITE_FAILED:" + exception.GetType().Name;
                return false;
            }
        }

        public static bool TryLoad(out GameState state, out string error, bool force = false)
        {
            CommonspolySaveMetadata ignoredMetadata;
            return TryLoad(out state, out ignoredMetadata, out error, force);
        }

        public static bool TryLoad(
            out GameState state, out CommonspolySaveMetadata metadata,
            out string error, bool force = false)
        {
            state = null;
            metadata = new CommonspolySaveMetadata
            {
                AutosaveReason = "CHECKPOINT"
            };
            error = null;
            string primaryError = null;

            try
            {
                string primary = PrimarySavePath;
                string backup = BackupSavePath;
                if (File.Exists(primary))
                {
                    if (TryLoadFile(primary, force, out state, out metadata, out primaryError))
                        return RejectOnlineLoadedState(ref state, ref error);

                    // An intentional opt-out must not silently fall back to an older
                    // backup and resume a different checkpoint.
                    if (primaryError == "SAVE_AUTO_RESUME_DISABLED")
                    {
                        error = primaryError;
                        return false;
                    }
                }

                // A crash may leave a fully written and validated temporary file
                // after the previous primary was moved aside but before the final rename.
                // Prefer that newer complete checkpoint over an older backup.
                string temporary = primary + TemporarySuffix;
                if (File.Exists(temporary))
                {
                    GameState temporaryState;
                    CommonspolySaveMetadata temporaryMetadata;
                    string temporaryError;
                    if (TryLoadFile(
                        temporary, force, out temporaryState, out temporaryMetadata,
                        out temporaryError))
                    {
                        if (!RejectOnlineLoadedState(ref temporaryState, ref error))
                            return false;

                        string temporaryJson = File.ReadAllText(temporary, Encoding.UTF8);
                        string promoteError;
                        if (!TryWriteJson(temporaryJson, out promoteError))
                        {
                            // Keep the recoverable candidate for another launch/write attempt.
                            try
                            {
                                File.WriteAllText(temporary, temporaryJson, new UTF8Encoding(false));
                            }
                            catch (Exception preserveException)
                            {
                                Debug.LogWarning(
                                    "Commonspoly recovered its temporary save in memory but could not preserve it: " +
                                    preserveException.GetType().Name);
                            }
                            Debug.LogWarning(
                                "Commonspoly loaded its temporary checkpoint but could not promote it: " +
                                promoteError);
                        }
                        state = temporaryState;
                        metadata = temporaryMetadata;
                        return true;
                    }

                    if (temporaryError == "SAVE_AUTO_RESUME_DISABLED")
                    {
                        error = temporaryError;
                        return false;
                    }
                }

                if (File.Exists(backup))
                {
                    string backupError;
                    if (TryLoadFile(backup, force, out state, out metadata, out backupError))
                    {
                        RejectOnlineLoadedState(ref state, ref error);
                        if (state == null) return false;

                        // Repair the primary file while retaining the backup itself.
                        try { File.Copy(backup, primary, true); }
                        catch (Exception repairException)
                        {
                            Debug.LogWarning("Commonspoly recovered its backup but could not repair the primary save: " +
                                repairException.GetType().Name);
                        }
                        return true;
                    }
                    if (string.IsNullOrEmpty(primaryError)) primaryError = backupError;
                }

                // Migrate saves created by the previous PlayerPrefs-backed implementation.
                if (PlayerPrefs.HasKey(LegacyPlayerPrefsKey))
                {
                    string legacyJson = PlayerPrefs.GetString(LegacyPlayerPrefsKey);
                    GameState legacyState;
                    string legacyError;
                    if (CommonspolyGameSaveCodec.TryDeserialize(
                        legacyJson, out legacyState, out legacyError, force))
                    {
                        string legacyReason;
                        string legacyEndedBy;
                        int legacyCount;
                        bool legacyPendingRoundAdvance;
                        if (!CommonspolyGameSaveCodec.TryReadMetadata(
                            legacyJson, out legacyReason, out legacyEndedBy,
                            out legacyCount, out legacyPendingRoundAdvance))
                        {
                            error = "SAVE_METADATA_INVALID";
                            return false;
                        }
                        metadata = new CommonspolySaveMetadata
                        {
                            AutosaveReason = legacyReason,
                            LastEndedTurnBy = legacyEndedBy,
                            AutosaveCount = legacyCount,
                            PendingRoundAdvance = legacyPendingRoundAdvance
                        };
                        if (legacyState.Mode == GameMode.OnlineMultiplayer)
                        {
                            error = "SAVE_ONLINE_SERVER_AUTHORITATIVE";
                            return false;
                        }

                        string migrationError;
                        if (TryWriteJson(legacyJson, out migrationError))
                        {
                            PlayerPrefs.DeleteKey(LegacyPlayerPrefsKey);
                            PlayerPrefs.Save();
                        }
                        else
                        {
                            Debug.LogWarning("Commonspoly could not migrate the legacy save yet: " + migrationError);
                        }

                        state = legacyState;
                        return true;
                    }
                    if (string.IsNullOrEmpty(primaryError)) primaryError = legacyError;
                }

                error = string.IsNullOrEmpty(primaryError) ? "SAVE_NOT_FOUND" : primaryError;
                return false;
            }
            catch (Exception exception)
            {
                state = null;
                error = "SAVE_FILE_READ_FAILED:" + exception.GetType().Name;
                return false;
            }
        }

        private static bool TryLoadFile(
            string path, bool force, out GameState state,
            out CommonspolySaveMetadata metadata, out string error)
        {
            state = null;
            metadata = new CommonspolySaveMetadata
            {
                AutosaveReason = "CHECKPOINT"
            };
            error = null;
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (!CommonspolyGameSaveCodec.TryDeserialize(json, out state, out error, force))
                    return false;
                string reason;
                string endedBy;
                int count;
                bool pendingRoundAdvance;
                if (!CommonspolyGameSaveCodec.TryReadMetadata(
                    json, out reason, out endedBy, out count, out pendingRoundAdvance))
                {
                    state = null;
                    error = "SAVE_METADATA_INVALID";
                    return false;
                }
                metadata = new CommonspolySaveMetadata
                {
                    AutosaveReason = reason,
                    LastEndedTurnBy = endedBy,
                    AutosaveCount = count,
                    PendingRoundAdvance = pendingRoundAdvance
                };
                return true;
            }
            catch (Exception exception)
            {
                error = "SAVE_FILE_READ_FAILED:" + exception.GetType().Name;
                return false;
            }
        }

        private static bool RejectOnlineLoadedState(ref GameState state, ref string error)
        {
            if (state != null && state.Mode == GameMode.OnlineMultiplayer)
            {
                state = null;
                error = "SAVE_ONLINE_SERVER_AUTHORITATIVE";
                return false;
            }
            return state != null;
        }

        /// <summary>
        /// WebGL writes to its virtual persistent filesystem first. This requests
        /// IDBFS synchronization; completion is reported to the supplied GameObject.
        /// Desktop and mobile file writes are flushed synchronously by FileStream.
        /// </summary>
        public static void Flush(string callbackObjectName = null)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (string.IsNullOrWhiteSpace(callbackObjectName))
            {
                Debug.LogWarning("Commonspoly WebGL storage flush requires a callback GameObject.");
                return;
            }
            try
            {
                CommonspolySyncPersistentFs(callbackObjectName);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Commonspoly could not request an IndexedDB flush: " +
                    exception.GetType().Name);
            }
#endif
        }

        public static void Clear()
        {
            try
            {
                DeleteIfExists(PrimarySavePath);
                DeleteIfExists(BackupSavePath);
                DeleteIfExists(PrimarySavePath + TemporarySuffix);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Commonspoly could not remove every local save file: " +
                    exception.GetType().Name);
            }

            try
            {
                PlayerPrefs.DeleteKey(LegacyPlayerPrefsKey);
                PlayerPrefs.Save();
            }
            catch
            {
                // A legacy preference cleanup failure must not crash gameplay.
            }
        }

        private static void DeleteIfExists(string path)
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
