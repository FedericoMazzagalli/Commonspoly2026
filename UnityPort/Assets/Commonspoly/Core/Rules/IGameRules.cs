using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    /// <summary>
    /// Boundary for deterministic game rules. UI, animation and networking must call
    /// this layer rather than mutating the domain state directly.
    /// </summary>
    public interface IGameRules
    {
        GameState CreateNewGame(NewGameConfig config);
        RuleResult TryRollAndMove(GameState state, int diceValue);
        RuleResult TryAdvanceTurn(GameState state);
        RuleResult ValidateState(GameState state);
    }

    public sealed class NewGameConfig
    {
        public uint Seed;
        public GameMode Mode = GameMode.Solo;
        public DifficultyLevel Difficulty = DifficultyLevel.InTransition;
        public RulesetMode Ruleset = RulesetMode.Official;
        public int PlayerCount = 4;
        public int SpeculatorCount = 2;
        public bool IncludeGameMaster;
    }

    public sealed class RuleResult
    {
        public bool Success;
        public string ErrorCode;
        public string Message;
        public GameState State;
        public static RuleResult Fail(string code, string message, GameState state)
            => new RuleResult { Success = false, ErrorCode = code, Message = message, State = state };
        public static RuleResult Ok(string message, GameState state)
            => new RuleResult { Success = true, Message = message, State = state };
    }
}
