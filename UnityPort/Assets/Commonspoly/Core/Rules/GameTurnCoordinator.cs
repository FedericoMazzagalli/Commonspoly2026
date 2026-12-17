using System.Collections.Generic;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    public enum TurnFlowStage
    {
        PlayerTurnReady,
        AwaitingGlobalCard,
        AwaitingResourceDecision,
        AwaitingSituationCard,
        AwaitingBureaucracyDecision,
        AwaitingCrowdfundingDecision,
        AwaitingTragedyVote,
        AwaitingAgoraCouncil,
        AwaitingDetentionRescue,
        RoundTransition,
        GameOver
    }

    /// <summary>
    /// Application-facing orchestration for a single player action.
    /// Pure rule classes remain independently callable; this coordinator joins
    /// movement, automatic landing effects, explicit decisions and turn advance.
    /// </summary>
    public sealed class TurnFlowResult
    {
        public bool Success;
        public string ErrorCode;
        public string Message;
        public string MessageKey;
        public string[] MessageArguments;
        public List<RuleMessage> AdditionalMessages = new List<RuleMessage>();
        public GameState State;
        public TurnFlowStage Stage;
        public MovementResolution Movement;
        public LandingResolution Landing;

        public static TurnFlowResult Fail(string code, string message, GameState state)
        {
            return new TurnFlowResult
            {
                Success = false,
                ErrorCode = code,
                Message = message,
                State = state,
                Stage = GameTurnCoordinator.StageFor(state)
            };
        }
    }

    public static class GameTurnCoordinator
    {
        /// <summary>
        /// Rolls, moves and resolves automatic effects. The method stops at any
        /// human-facing choice instead of advancing past a pending decision.
        /// </summary>
        public static TurnFlowResult RollMoveAndResolve(GameState source, int diceValue)
        {
            var movement = MovementRules.TryRollAndMove(source, diceValue);
            if (!movement.Success)
                return TurnFlowResult.Fail(movement.ErrorCode, movement.Message, movement.State);

            // A detained player can lose the turn without moving. AdvancePlayer
            // already produced the correct next phase in this branch.
            if (movement.Movement == null)
                return FromState(movement.State, movement.Message,
                    messageKey: movement.MessageKey,
                    messageArguments: movement.MessageArguments,
                    additionalMessages: movement.AdditionalMessages);

            if (movement.State.Phase == GamePhase.AgoraCouncil)
            {
                var agora = AgoraRules.ResolveArrival(movement.State);
                if (!agora.Success)
                    return TurnFlowResult.Fail(agora.ErrorCode, agora.Message, agora.State);
                return FromState(agora.State, agora.Message, movement.Movement);
            }

            var landing = TileLandingRules.Resolve(movement.State);
            if (!landing.Success)
                return TurnFlowResult.Fail(landing.ErrorCode, landing.Message, landing.State);

            if (landing.Kind == LandingResolutionKind.TurnCanAdvance ||
                landing.Kind == LandingResolutionKind.NoLandingTile)
            {
                var advanced = TurnCycleRules.AdvancePlayer(landing.State);
                if (!advanced.Success)
                    return TurnFlowResult.Fail(advanced.ErrorCode, advanced.Message, advanced.State);
                return FromState(advanced.State, landing.Message, movement.Movement, landing,
                    landing.MessageKey, landing.MessageArguments, CollectAdvanceNotices(advanced));
            }

            return new TurnFlowResult
            {
                Success = true,
                Message = landing.Message,
                MessageKey = landing.MessageKey,
                MessageArguments = landing.MessageArguments,
                State = landing.State,
                Stage = StageForLanding(landing.Kind),
                Movement = movement.Movement,
                Landing = landing
            };
        }

        public static TurnFlowResult ResolvePlayerLanding(GameState source)
        {
            var landing = TileLandingRules.Resolve(source);
            if (!landing.Success)
                return TurnFlowResult.Fail(landing.ErrorCode, landing.Message, landing.State);

            if (landing.Kind == LandingResolutionKind.TurnCanAdvance ||
                landing.Kind == LandingResolutionKind.NoLandingTile)
            {
                var advanced = TurnCycleRules.AdvancePlayer(landing.State);
                if (!advanced.Success)
                    return TurnFlowResult.Fail(advanced.ErrorCode, advanced.Message, advanced.State);
                return FromState(advanced.State, landing.Message, null, landing,
                    landing.MessageKey, landing.MessageArguments, CollectAdvanceNotices(advanced));
            }

            return new TurnFlowResult
            {
                Success = true,
                Message = landing.Message,
                MessageKey = landing.MessageKey,
                MessageArguments = landing.MessageArguments,
                State = landing.State,
                Stage = StageForLanding(landing.Kind),
                Landing = landing
            };
        }

        public static TurnFlowResult ResolveAgoraArrival(GameState source)
        {
            var result = AgoraRules.ResolveArrival(source);
            if (!result.Success)
                return TurnFlowResult.Fail(result.ErrorCode, result.Message, result.State);
            return FromState(result.State, result.Message,
                messageKey: result.MessageKey, messageArguments: result.MessageArguments);
        }

        public static TurnFlowResult StayInAgora(GameState source)
        {
            var result = AgoraRules.StayInAgora(source);
            if (!result.Success)
                return TurnFlowResult.Fail(result.ErrorCode, result.Message, result.State);
            return FromState(result.State, result.Message,
                messageKey: result.MessageKey, messageArguments: result.MessageArguments);
        }

        public static TurnFlowResult ResolveResourceDecision(GameState source, bool unlock)
        {
            var result = unlock
                ? ResourceActionRules.UnlockCurrentTile(source)
                : ResourceActionRules.PassCurrentTile(source);
            if (!result.Success)
                return TurnFlowResult.Fail(result.ErrorCode, result.Message, result.State);
            if (result.GameOver)
                return FromState(result.State, result.Message,
                    messageKey: result.MessageKey, messageArguments: result.MessageArguments);
            return AdvanceAfterDecision(result.State, result.Message,
                result.MessageKey, result.MessageArguments);
        }

        public static TurnFlowResult ResolveBureaucracy(GameState source, int targetTileId)
        {
            var result = TileLandingRules.ResolveBureaucracy(source, targetTileId);
            if (!result.Success)
            {
                // The original flow closes the Bureaucracy modal and advances when
                // the player cannot pay or no valid private asset can be selected.
                if (result.ErrorCode == "INSUFFICIENT_WELLNESS" ||
                    result.ErrorCode == "INVALID_BUREAUCRACY_TARGET")
                    return AdvanceAfterDecision(source, result.Message);
                return TurnFlowResult.Fail(result.ErrorCode, result.Message, result.State);
            }
            return AdvanceAfterDecision(result.State, result.Message,
                result.MessageKey, result.MessageArguments);
        }

        public static TurnFlowResult ResolveCrowdfunding(GameState source, string recipientId, int amount)
        {
            var result = TileLandingRules.ResolveCrowdfunding(source, recipientId, amount);
            if (!result.Success)
            {
                // The original flow advances without a donation when the recipient
                // is invalid or the donor cannot preserve at least one Wellness.
                if (result.ErrorCode == "INVALID_RECIPIENT" ||
                    result.ErrorCode == "INSUFFICIENT_WELLNESS")
                    return AdvanceAfterDecision(source, result.Message);
                return TurnFlowResult.Fail(result.ErrorCode, result.Message, result.State);
            }
            return AdvanceAfterDecision(result.State, result.Message,
                result.MessageKey, result.MessageArguments);
        }

        public static TurnFlowResult ResolveTragedyVote(GameState source, IReadOnlyCollection<int> selectedTileIds)
        {
            var result = TileLandingRules.ResolveTragedy(source, selectedTileIds);
            if (!result.Success)
                return TurnFlowResult.Fail(result.ErrorCode, result.Message, result.State);
            return AdvanceAfterDecision(result.State, result.Message,
                result.MessageKey, result.MessageArguments);
        }

        public static TurnFlowResult ResolveSituationCard(GameState source)
        {
            var result = CardRuntimeRules.ApplyCurrentSituationCard(source);
            if (!result.Success)
                return TurnFlowResult.Fail(result.ErrorCode, result.Message, result.State);
            return AdvanceAfterDecision(result.State, result.Message,
                result.MessageKey, result.MessageArguments, result.AdditionalMessages);
        }

        public static TurnFlowResult ResolveAgoraVote(GameState source, GoodType category)
        {
            var result = AgoraRules.ExecuteInsurrection(source, category);
            if (!result.Success)
                return TurnFlowResult.Fail(result.ErrorCode, result.Message, result.State);
            return FromState(result.State, result.Message,
                messageKey: result.MessageKey, messageArguments: result.MessageArguments);
        }

        public static TurnFlowResult ResolveInTurnRescue(GameState source, string rescuerId, string victimId)
        {
            var result = TurnCycleRules.ResolveInTurnRescue(source, rescuerId, victimId);
            if (!result.Success)
                return TurnFlowResult.Fail(result.ErrorCode, result.Message, result.State);
            return FromState(result.State, result.Message,
                messageKey: result.MessageKey, messageArguments: result.MessageArguments);
        }

        public static TurnFlowResult ResolveDetentionRescue(GameState source, string rescuerId, string victimId)
        {
            var result = TurnCycleRules.ResolveDetentionRescue(source, rescuerId, victimId);
            if (!result.Success)
                return TurnFlowResult.Fail(result.ErrorCode, result.Message, result.State);
            return FromState(result.State, result.Message,
                messageKey: result.MessageKey, messageArguments: result.MessageArguments);
        }

        public static TurnFlowResult SkipDetentionRescue(GameState source)
        {
            var result = TurnCycleRules.SkipDetentionRescue(source);
            if (!result.Success)
                return TurnFlowResult.Fail(result.ErrorCode, result.Message, result.State);
            return FromState(result.State, result.Message,
                messageKey: result.MessageKey, messageArguments: result.MessageArguments);
        }

        public static TurnFlowResult FinishRoundAndDrawGlobalCard(GameState source)
        {
            var result = TurnCycleRules.FinishSpeculatorTurnAndStartNextRound(source);
            if (!result.Success)
                return TurnFlowResult.Fail(result.ErrorCode, result.Message, result.State);
            return FromState(result.State, result.Message,
                messageKey: result.MessageKey, messageArguments: result.MessageArguments);
        }

        public static TurnFlowResult AcknowledgeGlobalCard(GameState source)
        {
            var result = CardRuntimeRules.AcknowledgeGlobalCard(source);
            if (!result.Success)
                return TurnFlowResult.Fail(result.ErrorCode, result.Message, result.State);
            return FromState(result.State, result.Message,
                messageKey: result.MessageKey, messageArguments: result.MessageArguments,
                additionalMessages: result.AdditionalMessages);
        }

        private static TurnFlowResult AdvanceAfterDecision(
            GameState state, string decisionMessage, string messageKey = null,
            string[] messageArguments = null, List<RuleMessage> actionNotices = null)
        {
            if (state == null)
                return TurnFlowResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            if (state.Phase == GamePhase.GameOver)
                return FromState(state, decisionMessage,
                    messageKey: messageKey, messageArguments: messageArguments,
                    additionalMessages: actionNotices);
            var advanced = TurnCycleRules.AdvancePlayer(state);
            if (!advanced.Success)
                return TurnFlowResult.Fail(advanced.ErrorCode, advanced.Message, advanced.State);
            var combinedNotices = new List<RuleMessage>();
            if (actionNotices != null) combinedNotices.AddRange(actionNotices);
            if (!string.IsNullOrWhiteSpace(advanced.MessageKey))
                combinedNotices.Add(new RuleMessage(advanced.MessageKey, advanced.MessageArguments));
            if (advanced.AdditionalMessages != null)
                combinedNotices.AddRange(advanced.AdditionalMessages);
            return FromState(advanced.State, decisionMessage,
                messageKey: messageKey, messageArguments: messageArguments,
                additionalMessages: combinedNotices);
        }

        private static List<RuleMessage> CollectAdvanceNotices(RuleResult advanced)
        {
            var notices = new List<RuleMessage>();
            if (advanced == null) return notices;
            if (!string.IsNullOrWhiteSpace(advanced.MessageKey))
                notices.Add(new RuleMessage(advanced.MessageKey, advanced.MessageArguments));
            if (advanced.AdditionalMessages != null)
                notices.AddRange(advanced.AdditionalMessages);
            return notices;
        }

        private static TurnFlowResult FromState(
            GameState state,
            string message,
            MovementResolution movement = null,
            LandingResolution landing = null,
            string messageKey = null,
            string[] messageArguments = null,
            List<RuleMessage> additionalMessages = null)
        {
            return new TurnFlowResult
            {
                Success = true,
                Message = message,
                MessageKey = messageKey,
                MessageArguments = messageArguments,
                AdditionalMessages = additionalMessages == null
                    ? new List<RuleMessage>() : new List<RuleMessage>(additionalMessages),
                State = state,
                Stage = StageFor(state),
                Movement = movement,
                Landing = landing
            };
        }

        private static TurnFlowStage StageForLanding(LandingResolutionKind kind)
        {
            switch (kind)
            {
                case LandingResolutionKind.NeedsResourceDecision: return TurnFlowStage.AwaitingResourceDecision;
                case LandingResolutionKind.NeedsSituationCard: return TurnFlowStage.AwaitingSituationCard;
                case LandingResolutionKind.NeedsBureaucracyDecision: return TurnFlowStage.AwaitingBureaucracyDecision;
                case LandingResolutionKind.NeedsCrowdfundingDecision: return TurnFlowStage.AwaitingCrowdfundingDecision;
                case LandingResolutionKind.NeedsTragedyDecision: return TurnFlowStage.AwaitingTragedyVote;
                default: return TurnFlowStage.PlayerTurnReady;
            }
        }

        internal static TurnFlowStage StageFor(GameState state)
        {
            if (state == null) return TurnFlowStage.GameOver;
            switch (state.Phase)
            {
                case GamePhase.GameOver: return TurnFlowStage.GameOver;
                case GamePhase.GlobalCard: return TurnFlowStage.AwaitingGlobalCard;
                case GamePhase.AgoraCouncil: return TurnFlowStage.AwaitingAgoraCouncil;
                case GamePhase.SpeculatorTurn when state.PendingDetentionRescue:
                    return TurnFlowStage.AwaitingDetentionRescue;
                case GamePhase.RoundTransition:
                    return TurnFlowStage.RoundTransition;
                default:
                    return TurnFlowStage.PlayerTurnReady;
            }
        }
    }
}