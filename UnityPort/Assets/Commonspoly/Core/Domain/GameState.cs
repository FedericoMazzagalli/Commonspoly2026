using System;
using System.Collections.Generic;
using Commonspoly.Core.Rules;

namespace Commonspoly.Core.Domain
{
    [Serializable]
    public sealed class GameState
    {
        public GamePhase Phase = GamePhase.Title;
        public GameMode Mode = GameMode.Solo;
        public int Round = 1;
        public int ActivePlayerIndex;
        public int? CurrentDiceRoll;
        public DifficultyLevel Difficulty = DifficultyLevel.InTransition;
        public RulesetMode Ruleset = RulesetMode.Official;
        public InitialDifficultyRolls SetupRolls = new InitialDifficultyRolls();
        public List<PlayerState> Players = new List<PlayerState>();
        public List<SpeculatorState> Speculators = new List<SpeculatorState>();
        public List<BoardTile> Tiles = new List<BoardTile>();
        public GameResult Result = GameResult.None;
        public string ResultDetails;
        public uint RandomSeed;
        public uint RandomState;
        public List<string> GlobalDeckIds = new List<string>();
        public int GlobalDeckCursor;
        public string CurrentGlobalCardId;
        public List<string> SituationDeckIds = new List<string>();
        public int SituationDeckCursor;
        public string CurrentSituationCardId;
        public List<SpeculatorActionRecord> SpeculatorActionLogs = new List<SpeculatorActionRecord>();
        public bool PendingDetentionRescue;
        public bool PendingAgoraVote;
        public UnexpectedCrisisEvent ActiveCrisis;
        public int TurnsSinceLastCrisis;
        public string LastCrisisId;
        public DynamicWeatherEvent ActiveWeatherEvent;
        public int TurnsSinceLastWeatherEvent;
        public DynamicWeatherEventKind? LastWeatherKind;
        public WeatherAdvancedConfig WeatherAdvancedConfig = new WeatherAdvancedConfig();
        public WeatherMode WeatherMode = WeatherMode.Auto;
        public double WeatherIntensity = 0.85;
        public NeighborhoodDecisionState NeighborhoodDecision;

        public PlayerState ActivePlayer
        {
            get
            {
                if (Players == null || Players.Count == 0) return null;
                if (ActivePlayerIndex < 0 || ActivePlayerIndex >= Players.Count) return null;
                return Players[ActivePlayerIndex];
            }
        }

        public GameState DeepClone()
        {
            var copy = new GameState
            {
                Phase = Phase,
                Mode = Mode,
                Round = Round,
                ActivePlayerIndex = ActivePlayerIndex,
                CurrentDiceRoll = CurrentDiceRoll,
                Difficulty = Difficulty,
                Ruleset = Ruleset,
                SetupRolls = SetupRolls?.Clone(),
                Result = Result,
                ResultDetails = ResultDetails,
                RandomSeed = RandomSeed,
                RandomState = RandomState,
                GlobalDeckIds = GlobalDeckIds == null ? new List<string>() : new List<string>(GlobalDeckIds),
                GlobalDeckCursor = GlobalDeckCursor,
                CurrentGlobalCardId = CurrentGlobalCardId,
                SituationDeckIds = SituationDeckIds == null ? new List<string>() : new List<string>(SituationDeckIds),
                SituationDeckCursor = SituationDeckCursor,
                CurrentSituationCardId = CurrentSituationCardId,
                PendingDetentionRescue = PendingDetentionRescue,
                PendingAgoraVote = PendingAgoraVote,
                ActiveCrisis = ActiveCrisis?.Clone(),
                TurnsSinceLastCrisis = TurnsSinceLastCrisis,
                LastCrisisId = LastCrisisId,
                ActiveWeatherEvent = ActiveWeatherEvent?.Clone(),
                TurnsSinceLastWeatherEvent = TurnsSinceLastWeatherEvent,
                LastWeatherKind = LastWeatherKind,
                WeatherAdvancedConfig = WeatherAdvancedConfig?.Clone(),
                WeatherMode = WeatherMode,
                WeatherIntensity = WeatherIntensity,
                NeighborhoodDecision = NeighborhoodDecision?.Clone()
            };
            if (Players != null) foreach (var player in Players) copy.Players.Add(player.Clone());
            if (Speculators != null)
                foreach (var speculator in Speculators)
                    copy.Speculators.Add((SpeculatorState)speculator.MemberwiseClone());
            if (Tiles != null) foreach (var tile in Tiles) copy.Tiles.Add(tile.Clone());
            if (SpeculatorActionLogs != null)
                foreach (var action in SpeculatorActionLogs) copy.SpeculatorActionLogs.Add(action.Clone());
            return copy;
        }
    }
}
