using System;
using System.Collections.Generic;
using Commonspoly.Core.Data;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Randomness;

namespace Commonspoly.Core.Rules
{
    public sealed class CardFlowResult
    {
        public bool Success;
        public string ErrorCode;
        public string Message;
        public string MessageKey;
        public string[] MessageArguments;
        public List<RuleMessage> AdditionalMessages = new List<RuleMessage>();
        public GameState State;
        public CardDefinition Card;
        public CardEffectResult Effect;
    }

    /// <summary>
    /// Owns deck cursor and card-phase transitions while keeping effects in CardEffectEngine.
    /// Queue IDs and RNG state are stored in GameState for deterministic replay/resume.
    /// </summary>
    public static class CardRuntimeRules
    {
        public static CardFlowResult DrawGlobalCard(GameState source)
        {
            if (source == null) return Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.CurrentGlobalCardId != null)
                return Fail("GLOBAL_CARD_PENDING", "Ya hay una carta global pendiente.", source);

            var next = source.DeepClone();
            var random = new DeterministicRandom(next.RandomState);
            var draw = CardDeckUtility.Draw(CardCatalog.GlobalCards, next.GlobalDeckIds, next.GlobalDeckCursor, random);
            next.GlobalDeckIds = draw.NextQueueIds;
            next.GlobalDeckCursor = draw.NextCursor;
            next.RandomState = random.State;
            next.CurrentGlobalCardId = draw.Card.Id;
            next.Phase = GamePhase.GlobalCard;
            return new CardFlowResult
            {
                Success = true,
                Message = "Carta global robada; pendiente de aplicar.",
                MessageKey = "game.card.global.drawn",
                MessageArguments = new string[0],
                State = next,
                Card = draw.Card
            };
        }

        public static CardFlowResult AcknowledgeGlobalCard(GameState source)
        {
            if (source == null) return Fail("STATE_NULL", "No hay partida cargada.", null);
            if (string.IsNullOrWhiteSpace(source.CurrentGlobalCardId))
                return Fail("NO_GLOBAL_CARD", "No hay una carta global pendiente.", source);
            var next = source.DeepClone();
            var effect = CardEffectEngine.ApplyGlobal(next, next.CurrentGlobalCardId);
            if (!effect.Applied)
                return new CardFlowResult { Success = false, ErrorCode = "UNKNOWN_GLOBAL_CARD", Message = effect.Message, State = source };
            var card = CardCatalog.GlobalCards.Find(c => c.Id == next.CurrentGlobalCardId);
            next.CurrentGlobalCardId = null;
            next.Phase = GamePhase.PlayerTurnReady;
            return new CardFlowResult
            {
                Success = true,
                Message = effect.Message,
                MessageKey = effect.MessageKey,
                MessageArguments = effect.MessageArguments,
                AdditionalMessages = new List<RuleMessage>(effect.AdditionalMessages),
                State = next,
                Card = card,
                Effect = effect
            };
        }

        /// <summary>Draws and marks a situation card as pending for the current player's decision/modal.</summary>
        public static CardFlowResult DrawSituationCard(GameState source)
        {
            if (source == null) return Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.ActivePlayer == null) return Fail("ACTIVE_PLAYER_INVALID", "No hay participante activo.", source);
            if (source.CurrentSituationCardId != null)
                return Fail("SITUATION_CARD_PENDING", "Ya hay una carta de situación pendiente.", source);

            var next = source.DeepClone();
            var random = new DeterministicRandom(next.RandomState);
            var draw = CardDeckUtility.Draw(CardCatalog.SituationCards, next.SituationDeckIds, next.SituationDeckCursor, random);
            next.SituationDeckIds = draw.NextQueueIds;
            next.SituationDeckCursor = draw.NextCursor;
            next.RandomState = random.State;
            next.CurrentSituationCardId = draw.Card.Id;
            return new CardFlowResult
            {
                Success = true,
                Message = "Carta de situación robada; pendiente de resolución.",
                MessageKey = "game.card.situation.drawn",
                MessageArguments = new string[0],
                State = next,
                Card = draw.Card
            };
        }

        /// <summary>Applies the current situation card to the active player, as the original card action does.</summary>
        public static CardFlowResult ApplyCurrentSituationCard(GameState source)
        {
            if (source == null) return Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.ActivePlayer == null) return Fail("ACTIVE_PLAYER_INVALID", "No hay participante activo.", source);
            if (string.IsNullOrWhiteSpace(source.CurrentSituationCardId))
                return Fail("NO_SITUATION_CARD", "No hay una carta de situación pendiente.", source);

            var next = source.DeepClone();
            var activePlayer = next.ActivePlayer;
            var playerId = activePlayer.Id;
            var cardId = next.CurrentSituationCardId;
            var previousWellness = activePlayer.Wellness;
            var previousLegitimacy = activePlayer.Legitimacy;
            var effect = CardEffectEngine.ApplySituation(next, playerId, cardId);
            if (!effect.Applied)
                return new CardFlowResult { Success = false, ErrorCode = "UNKNOWN_SITUATION_CARD", Message = effect.Message, State = source };
            var card = CardCatalog.SituationCards.Find(c => c.Id == cardId);
            var random = new DeterministicRandom(next.RandomState);
            WeatherRules.ApplySituationCardClimateModifier(
                next,
                next.ActivePlayer,
                previousWellness,
                previousLegitimacy,
                effect,
                random);
            next.RandomState = random.State;
            next.CurrentSituationCardId = null;
            return new CardFlowResult
            {
                Success = true,
                Message = effect.Message,
                MessageKey = effect.MessageKey,
                MessageArguments = effect.MessageArguments,
                AdditionalMessages = new List<RuleMessage>(effect.AdditionalMessages),
                State = next,
                Card = card,
                Effect = effect
            };
        }

        private static CardFlowResult Fail(string code, string message, GameState state)
        {
            return new CardFlowResult { Success = false, ErrorCode = code, Message = message, State = state };
        }
    }
}
