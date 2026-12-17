using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Randomness;

namespace Commonspoly.Core.Rules
{
    /// <summary>Turn, rescue and round-cycle transitions around the already ported actions.</summary>
    public static class TurnCycleRules
    {
        public static RuleResult AdvancePlayer(GameState source)
        {
            if (source == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.PlayerTurnReady && source.Phase != GamePhase.TileActionDecision)
                return RuleResult.Fail("INVALID_PHASE", "No corresponde avanzar el turno de participantes.", source);
            if (source.Players == null || source.Players.Count == 0)
                return RuleResult.Fail("NO_PLAYERS", "No hay participantes.", source);
            if (source.ActivePlayerIndex < 0 || source.ActivePlayerIndex >= source.Players.Count)
                return RuleResult.Fail("INVALID_ACTIVE_PLAYER", "El índice de participante activo está fuera de rango.", source);

            var nextIndex = source.ActivePlayerIndex + 1;
            var eventAdvance = AdvanceDynamicEvents(source);
            var eventState = eventAdvance.State;
            RuleResult result;

            if (nextIndex < source.Players.Count)
            {
                var next = eventState.DeepClone();
                next.ActivePlayerIndex = nextIndex;
                next.CurrentDiceRoll = null;
                next.Phase = GamePhase.PlayerTurnReady;
                result = RuleResult.Ok(
                    "Turno del siguiente participante.", next, "game.turn.next_player",
                    next.ActivePlayer.Name);
            }
            else
            {
                var speculators = SpeculatorTurnRules.Execute(eventState);
                if (!speculators.Success)
                    return RuleResult.Fail(speculators.ErrorCode, speculators.Message, source);
                result = RuleResult.Ok(speculators.Message, speculators.State,
                    speculators.MessageKey, speculators.MessageArguments);
            }

            result.AdditionalMessages.AddRange(eventAdvance.AdditionalMessages);
            return result;
        }

        private sealed class DynamicEventAdvance
        {
            public GameState State;
            public readonly List<RuleMessage> AdditionalMessages = new List<RuleMessage>();
        }

        private static DynamicEventAdvance AdvanceDynamicEvents(GameState source)
        {
            var advance = new DynamicEventAdvance { State = source.DeepClone() };
            var next = advance.State;
            if (next.Ruleset == RulesetMode.Official)
            {
                next.ActiveCrisis = null;
                next.TurnsSinceLastCrisis = 0;
                next.ActiveWeatherEvent = null;
                next.TurnsSinceLastWeatherEvent = 0;
                return advance;
            }

            var random = new DeterministicRandom(next.RandomState);
            var crisis = CrisisRules.EvaluateTurn(
                next.ActiveCrisis,
                next.TurnsSinceLastCrisis,
                next.Round,
                next.LastCrisisId,
                random);
            next.ActiveCrisis = crisis.Next;
            next.TurnsSinceLastCrisis = crisis.TurnsSinceLast;
            next.LastCrisisId = crisis.LastCrisisId;
            if (!string.IsNullOrWhiteSpace(crisis.MessageKey))
                advance.AdditionalMessages.Add(new RuleMessage(
                    crisis.MessageKey, crisis.MessageArguments));

            var weather = DynamicWeatherRules.EvaluateTurn(
                next.ActiveWeatherEvent,
                next.TurnsSinceLastWeatherEvent,
                next.Tiles,
                next.Round,
                next.LastWeatherKind,
                next.WeatherAdvancedConfig,
                random);
            next.ActiveWeatherEvent = weather.Next;
            next.TurnsSinceLastWeatherEvent = weather.TurnsSinceLast;
            next.LastWeatherKind = weather.LastKind;
            if (!string.IsNullOrWhiteSpace(weather.MessageKey))
                advance.AdditionalMessages.Add(new RuleMessage(
                    weather.MessageKey, weather.MessageArguments));

            next.RandomState = random.State;
            return advance;
        }

        public static RuleResult ResolveDetentionRescue(GameState source, string rescuerId, string victimId)
        {
            if (source == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.SpeculatorTurn || !source.PendingDetentionRescue)
                return RuleResult.Fail("NO_RESCUE_PENDING", "No hay un rescate pendiente.", source);

            var victimSource = source.Players.FirstOrDefault(p => p.Id == victimId);
            var rescuerSource = source.Players.FirstOrDefault(p => p.Id == rescuerId);
            if (victimSource == null || rescuerSource == null || victimSource.Id == rescuerSource.Id ||
                !victimSource.IsDetained || victimSource.DetentionRoundsLeft <= 0 || rescuerSource.IsDetained)
                return RuleResult.Fail("INVALID_RESCUE_TARGET", "El rescate requiere una persona detenida con condena pendiente y otra persona que no esté detenida.", source);

            var perRound = ReputationRules.GetEffectiveBailCostPerRound(victimSource, rescuerSource, source.Ruleset);
            var totalCost = victimSource.DetentionRoundsLeft * perRound;
            if (rescuerSource.Wellness <= totalCost)
                return RuleResult.Fail("INSUFFICIENT_WELLNESS", "La persona rescatadora debe conservar al menos 1 Bienestar.", source);

            var next = source.DeepClone();
            var rescuer = next.Players.First(p => p.Id == rescuerId);
            var victim = next.Players.First(p => p.Id == victimId);
            var refund = rescuer.Id == "carolina" ? 1 : 0;
            rescuer.Wellness = rescuer.Wellness - totalCost + refund;
            ReputationRules.ApplyDelta(rescuer, 4, "Rescate solidario de " + victim.Name, next.Round,
                "reputation.reason.solidarity_rescue", new[] { victim.Name });
            victim.IsDetained = false;
            victim.DetentionRoundsLeft = 0;
            next.PendingDetentionRescue = false;
            next.Phase = GamePhase.RoundTransition;
            return RuleResult.Ok(
                rescuer.Name + " pagó " + totalCost + " Bienestar y rescató a " + victim.Name + " (+4 Reputación Vecinal).",
                next, "game.rescue.detention", rescuer.Name,
                totalCost.ToString(System.Globalization.CultureInfo.InvariantCulture), victim.Name);
        }


        /// <summary>Proactive rescue performed by a bot during its own regular turn.</summary>
        public static RuleResult ResolveInTurnRescue(GameState source, string rescuerId, string victimId)
        {
            if (source == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.PlayerTurnReady || source.ActivePlayer == null ||
                source.ActivePlayer.Id != rescuerId)
                return RuleResult.Fail("INVALID_RESCUER_TURN", "El rescate debe realizarlo la persona activa durante su turno.", source);

            var victimSource = source.Players.FirstOrDefault(p => p.Id == victimId);
            var rescuerSource = source.ActivePlayer;
            if (victimSource == null || victimSource.Id == rescuerSource.Id ||
                !victimSource.IsDetained || victimSource.DetentionRoundsLeft <= 0 || rescuerSource.IsDetained)
                return RuleResult.Fail("INVALID_RESCUE_TARGET", "El rescate requiere otra persona detenida con condena pendiente y una persona rescatadora libre.", source);

            var perRound = ReputationRules.GetEffectiveBailCostPerRound(victimSource, rescuerSource, source.Ruleset);
            var totalCost = victimSource.DetentionRoundsLeft * perRound;
            if (rescuerSource.Wellness <= totalCost)
                return RuleResult.Fail("INSUFFICIENT_WELLNESS", "El rescate requiere conservar al menos 1 Bienestar.", source);

            var next = source.DeepClone();
            var rescuer = next.ActivePlayer;
            var victim = next.Players.First(p => p.Id == victimId);
            var refund = rescuer.Id == "carolina" ? 1 : 0;
            rescuer.Wellness = rescuer.Wellness - totalCost + refund;
            ReputationRules.ApplyDelta(rescuer, 4, "Rescate solidario de " + victim.Name, next.Round,
                "reputation.reason.solidarity_rescue", new[] { victim.Name });
            victim.IsDetained = false;
            victim.DetentionRoundsLeft = 0;
            next.Phase = GamePhase.PlayerTurnReady;
            return RuleResult.Ok(
                rescuer.Name + " rescató a " + victim.Name + " pagando " + totalCost +
                " Bienestar (+4 Reputación Vecinal). El turno del rescatador continúa.",
                next, "game.rescue.in_turn", rescuer.Name, victim.Name,
                totalCost.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        public static RuleResult SkipDetentionRescue(GameState source)
        {
            if (source == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.SpeculatorTurn || !source.PendingDetentionRescue)
                return RuleResult.Fail("NO_RESCUE_PENDING", "No hay un rescate pendiente.", source);
            var next = source.DeepClone();
            next.PendingDetentionRescue = false;
            next.Phase = GamePhase.RoundTransition;
            return RuleResult.Ok("Se continúa sin rescatar a la persona detenida.", next,
                "game.rescue.skipped");
        }

        public static RuleResult FinishSpeculatorTurnAndStartNextRound(GameState source)
        {
            if (source == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.RoundTransition || source.PendingDetentionRescue)
                return RuleResult.Fail("ROUND_NOT_READY", "La fase de especuladores o el rescate todavía no se han resuelto.", source);
            if (source.PendingAgoraVote ||
                !string.IsNullOrWhiteSpace(source.CurrentSituationCardId) ||
                !string.IsNullOrWhiteSpace(source.CurrentGlobalCardId))
                return RuleResult.Fail("ROUND_PENDING_DECISION",
                    "No se puede iniciar otra ronda mientras quede una votación o carta pendiente.", source);

            var nextRound = source.Round + 1;
            var ending = GameEndRules.Evaluate(source, nextRound);
            if (ending.IsGameOver)
                return RuleResult.Ok(ending.State.ResultDetails, ending.State);

            var next = source.DeepClone();
            next.Round = nextRound;
            next.ActivePlayerIndex = 0;
            next.CurrentDiceRoll = null;
            next.Phase = GamePhase.PlayerTurnReady;

            // The original game draws one Global Card at the start of every round after round 1.
            var globalCard = CardRuntimeRules.DrawGlobalCard(next);
            if (!globalCard.Success)
                return RuleResult.Fail(globalCard.ErrorCode, globalCard.Message, source);
            return RuleResult.Ok("Comienza la ronda " + nextRound + " con una Carta Global.",
                globalCard.State, "game.turn.round_started",
                nextRound.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
