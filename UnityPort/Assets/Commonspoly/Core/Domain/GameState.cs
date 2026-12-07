using System;
using System.Collections.Generic;

namespace Commonspoly.Core.Domain
{
    [Serializable]
    public sealed class GameState
    {
        public GamePhase Phase = GamePhase.Title;
        public int Round = 1;
        public int ActivePlayerIndex;
        public int? CurrentDiceRoll;
        public DifficultyLevel Difficulty = DifficultyLevel.InTransition;
        public RulesetMode Ruleset = RulesetMode.Official;
        public List<PlayerState> Players = new List<PlayerState>();
        public List<SpeculatorState> Speculators = new List<SpeculatorState>();
        public List<BoardTile> Tiles = new List<BoardTile>();
        public GameResult Result = GameResult.None;
        public string ResultDetails;
        public uint RandomSeed;
        public int GlobalDeckCursor;
        public int SituationDeckCursor;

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
                Round = Round,
                ActivePlayerIndex = ActivePlayerIndex,
                CurrentDiceRoll = CurrentDiceRoll,
                Difficulty = Difficulty,
                Ruleset = Ruleset,
                Result = Result,
                ResultDetails = ResultDetails,
                RandomSeed = RandomSeed,
                GlobalDeckCursor = GlobalDeckCursor,
                SituationDeckCursor = SituationDeckCursor
            };
            foreach (var player in Players) copy.Players.Add(player.Clone());
            foreach (var speculator in Speculators) copy.Speculators.Add((SpeculatorState)speculator.MemberwiseClone());
            foreach (var tile in Tiles) copy.Tiles.Add(tile.Clone());
            return copy;
        }
    }
}
