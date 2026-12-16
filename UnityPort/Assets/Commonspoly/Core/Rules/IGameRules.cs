using System.Collections.Generic;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    public interface IGameRules
    {
        GameState CreateNewGame(NewGameConfig config);
        RuleResult TryRollAndMove(GameState state);
        RuleResult TryRollAndMove(GameState state, int diceValue);
        RuleResult TryAdvanceTurn(GameState state);
        TurnFlowResult TryRollMoveAndResolve(GameState state, int diceValue);
        TurnFlowResult ResolvePlayerLanding(GameState state);
        TurnFlowResult ResolveAgoraArrival(GameState state);
        TurnFlowResult StayInAgora(GameState state);
        TurnFlowResult ResolveResourceDecision(GameState state, bool unlock);
        TurnFlowResult ResolveBureaucracy(GameState state, int targetTileId);
        TurnFlowResult ResolveCrowdfunding(GameState state, string recipientId, int amount);
        TurnFlowResult ResolveTragedyVote(GameState state, IReadOnlyCollection<int> selectedTileIds);
        TurnFlowResult ResolveSituationCard(GameState state);
        TurnFlowResult ResolveAgoraVote(GameState state, GoodType category);
        TurnFlowResult ResolveInTurnRescue(GameState state, string rescuerId, string victimId);
        TurnFlowResult ResolveDetentionRescue(GameState state, string rescuerId, string victimId);
        TurnFlowResult SkipDetentionRescue(GameState state);
        TurnFlowResult FinishRoundAndDrawGlobalCard(GameState state);
        TurnFlowResult AcknowledgeGlobalCard(GameState state);
        RuleResult ValidateState(GameState state);
    }

    public sealed class NewGameConfig
    {
        public uint Seed = 1u;
        public GameMode Mode = GameMode.Solo;
        public DifficultyLevel Difficulty = DifficultyLevel.InTransition;
        public RulesetMode Ruleset = RulesetMode.Official;
        public int PlayerCount = 4;
        public int HumanPlayerCount = -1;
        public int SpeculatorCount = 2;
        public bool IncludeGameMaster;
        public InitialDifficultyRolls SetupRolls = new InitialDifficultyRolls();
        public List<string> SelectedCharacterIds = new List<string>();
    }

    /// <summary>A secondary, structured player-facing notice emitted by a rule transition.</summary>
    public sealed class RuleMessage
    {
        public string MessageKey;
        public string[] MessageArguments;

        public RuleMessage(string messageKey, params string[] messageArguments)
        {
            MessageKey = messageKey;
            MessageArguments = messageArguments ?? new string[0];
        }
    }

    public sealed class RuleResult
    {
        public bool Success;
        public string ErrorCode;
        public string Message;
        public string MessageKey;
        public string[] MessageArguments;
        public List<RuleMessage> AdditionalMessages = new List<RuleMessage>();
        public GameState State;
        public MovementResolution Movement;
        public static RuleResult Fail(string code, string message, GameState state)
            => new RuleResult { Success = false, ErrorCode = code, Message = message, State = state };
        public static RuleResult Ok(
            string message, GameState state, string messageKey = null, params string[] messageArguments)
            => new RuleResult
            {
                Success = true,
                Message = message,
                MessageKey = messageKey,
                MessageArguments = messageArguments,
                State = state
            };
    }
}
