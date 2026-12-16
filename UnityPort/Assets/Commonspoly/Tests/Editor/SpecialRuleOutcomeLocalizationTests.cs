using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using Commonspoly.Presentation;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class SpecialRuleOutcomeLocalizationTests
    {
        [SetUp]
        public void SetSpanishLocale()
        {
            CommonspolyLocalization.SetLocale("es", false);
        }

        private static GameState NewState()
        {
            return new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 20261215u,
                PlayerCount = 4,
                SpeculatorCount = 2,
                Mode = GameMode.Solo
            });
        }

        [Test]
        public void AutomaticTileOutcomeKeysExistInSpanishAndEnglishCatalogs()
        {
            var keys = new[]
            {
                "game.tile.no_landing",
                "game.tile.start",
                "game.tile.bureaucracy_decision",
                "game.tile.crowdfunding_decision",
                "game.tile.assembly",
                "game.tile.bank",
                "game.tile.casino",
                "game.tile.detention",
                "game.tile.tragedy.empty",
                "game.tile.tragedy.decision",
                "game.tile.inalienable",
                "game.tile.common_resource",
                "game.tile.resource_decision",
                "game.tile.default"
            };

            foreach (var locale in new[] { "es", "en" })
            {
                CommonspolyLocalization.SetLocale(locale, false);
                foreach (var key in keys)
                    Assert.AreNotEqual("__missing__", CommonspolyLocalization.Get(key, "__missing__"), locale + ": " + key);
            }
        }

        [Test]
        public void StartTileReturnsStructuredBonusMessage()
        {
            var state = NewState();
            state.Phase = GamePhase.TileActionDecision;
            state.ActivePlayer.Position = 0;

            var result = TileLandingRules.Resolve(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual("game.tile.start", result.MessageKey);
            Assert.AreEqual(1, result.MessageArguments.Length);
            CommonspolyLocalization.SetLocale("en", false);
            var rendered = CommonspolySessionStatusText.Localize(result.MessageKey, result.MessageArguments, result.Message);
            StringAssert.Contains("Wellbeing", rendered);
            StringAssert.Contains("Legitimacy", rendered);
        }

        [Test]
        public void ResolvePlayerLandingPreservesStructuredTileOutcomeAfterAdvancing()
        {
            var state = NewState();
            state.Phase = GamePhase.TileActionDecision;
            state.ActivePlayer.Position = 0;

            var result = GameTurnCoordinator.ResolvePlayerLanding(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual("game.tile.start", result.MessageKey);
            Assert.AreEqual("1", result.MessageArguments[0]);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
        }

        [Test]
        public void RollMoveAndResolvePreservesStructuredTileOutcomeAfterAdvancing()
        {
            var state = NewState();
            state.Phase = GamePhase.PlayerTurnReady;
            state.ActivePlayer.Position = 39;

            var result = GameTurnCoordinator.RollMoveAndResolve(state, 1);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual("game.tile.start", result.MessageKey);
            Assert.AreEqual("1", result.MessageArguments[0]);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
        }

        [Test]
        public void BankLandingReturnsStructuredOutcome()
        {
            var state = NewState();
            var bank = state.Tiles.First(t => t.SpecialType == SpecialTileType.Bank);
            state.ActivePlayer.Position = bank.Id;
            state.Phase = GamePhase.TileActionDecision;

            var result = TileLandingRules.Resolve(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual("game.tile.bank", result.MessageKey);
            CommonspolyLocalization.SetLocale("en", false);
            StringAssert.Contains("Wellbeing", CommonspolySessionStatusText.Localize(
                result.MessageKey, result.MessageArguments, result.Message));
        }

        [Test]
        public void CommonGoodLandingUsesLocalizedBoardTileName()
        {
            var state = NewState();
            var tile = state.Tiles.First(t =>
                t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry);
            tile.State = GoodState.Common;
            state.ActivePlayer.Position = tile.Id;
            state.Phase = GamePhase.TileActionDecision;

            var result = TileLandingRules.Resolve(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual("game.tile.common_resource", result.MessageKey);
            Assert.AreEqual(tile.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), result.MessageArguments[0]);
            CommonspolyLocalization.SetLocale("en", false);
            var rendered = CommonspolySessionStatusText.Localize(result.MessageKey, result.MessageArguments, result.Message);
            StringAssert.Contains("Wellbeing", rendered);
            StringAssert.Contains("Legitimacy", rendered);
        }

        [Test]
        public void SpecialRuleOutcomeKeysExistInSpanishAndEnglishCatalogs()
        {
            var keys = new[]
            {
                "game.agora.assembly_started",
                "game.agora.stay",
                "game.agora.insurrection",
                "game.speculators.turn.rescue_pending",
                "game.speculators.turn.round_ready",
                "game.turn.next_player",
                "game.turn.round_started",
                "game.rescue.detention",
                "game.rescue.in_turn",
                "game.rescue.skipped"
            };

            foreach (var locale in new[] { "es", "en" })
            {
                CommonspolyLocalization.SetLocale(locale, false);
                foreach (var key in keys)
                    Assert.AreNotEqual("__missing__", CommonspolyLocalization.Get(key, "__missing__"), locale + ": " + key);
            }
        }

        [Test]
        public void AgoraAssemblyAndInsurrectionCarryStructuredOutcomes()
        {
            var state = NewState();
            state.Phase = GamePhase.AgoraCouncil;
            state.PendingAgoraVote = true;
            foreach (var player in state.Players)
            {
                player.InAgora = true;
                player.Position = 100;
                player.Legitimacy = 10;
            }

            var assembly = AgoraRules.ResolveArrival(state);
            Assert.IsTrue(assembly.Success, assembly.ErrorCode);
            Assert.AreEqual("game.agora.assembly_started", assembly.MessageKey);

            var vote = GameTurnCoordinator.ResolveAgoraVote(state, GoodType.Health);
            Assert.IsTrue(vote.Success, vote.ErrorCode);
            Assert.AreEqual("game.agora.insurrection", vote.MessageKey);
            Assert.AreEqual(2, vote.MessageArguments.Length);
            CommonspolyLocalization.SetLocale("en", false);
            var rendered = CommonspolySessionStatusText.Localize(vote.MessageKey, vote.MessageArguments, vote.Message);
            StringAssert.Contains("Health", rendered);
            StringAssert.Contains("Neighborhood Reputation", rendered);
        }

        [Test]
        public void StayingInAgoraReturnsStructuredParticipantAndRoundArguments()
        {
            var state = NewState();
            state.Phase = GamePhase.PlayerTurnReady;
            state.ActivePlayer.InAgora = true;
            state.ActivePlayer.Position = 100;
            var playerName = state.ActivePlayer.Name;

            var result = GameTurnCoordinator.StayInAgora(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual("game.agora.stay", result.MessageKey);
            CollectionAssert.AreEqual(new[] { playerName, "1" }, result.MessageArguments);
        }

        [Test]
        public void DetentionRescueCarriesVictimRescuerAndCostArguments()
        {
            var state = NewState();
            state.Phase = GamePhase.SpeculatorTurn;
            state.PendingDetentionRescue = true;
            var victim = state.Players[0];
            var rescuer = state.Players[1];
            victim.IsDetained = true;
            victim.DetentionRoundsLeft = 2;
            rescuer.Wellness = 20;

            var result = GameTurnCoordinator.ResolveDetentionRescue(state, rescuer.Id, victim.Id);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual("game.rescue.detention", result.MessageKey);
            Assert.AreEqual(3, result.MessageArguments.Length);
            CommonspolyLocalization.SetLocale("en", false);
            var rendered = CommonspolySessionStatusText.Localize(result.MessageKey, result.MessageArguments, result.Message);
            StringAssert.Contains(rescuer.Name, rendered);
            StringAssert.Contains(victim.Name, rendered);
            StringAssert.Contains("Wellbeing", rendered);
        }

        [Test]
        public void SkipRescueAndNextPlayerUseStableMessageKeys()
        {
            var skippedState = NewState();
            skippedState.Phase = GamePhase.SpeculatorTurn;
            skippedState.PendingDetentionRescue = true;
            var skipped = GameTurnCoordinator.SkipDetentionRescue(skippedState);
            Assert.IsTrue(skipped.Success, skipped.ErrorCode);
            Assert.AreEqual("game.rescue.skipped", skipped.MessageKey);

            var turnState = NewState();
            turnState.Phase = GamePhase.PlayerTurnReady;
            turnState.ActivePlayerIndex = 0;
            var next = TurnCycleRules.AdvancePlayer(turnState);
            Assert.IsTrue(next.Success, next.ErrorCode);
            Assert.AreEqual("game.turn.next_player", next.MessageKey);
            Assert.AreEqual(turnState.Players[1].Name, next.MessageArguments[0]);
        }

        [Test]
        public void SpeculatorRoundAndRoundStartCarryStructuredMessageMetadata()
        {
            var state = NewState();
            state.Phase = GamePhase.PlayerTurnReady;
            state.ActivePlayerIndex = state.Players.Count - 1;
            state.Speculators.Clear();

            var speculators = TurnCycleRules.AdvancePlayer(state);
            Assert.IsTrue(speculators.Success, speculators.ErrorCode);
            Assert.AreEqual("game.speculators.turn.round_ready", speculators.MessageKey);
            Assert.AreEqual("0", speculators.MessageArguments[0]);

            var nextState = speculators.State;
            nextState.Phase = GamePhase.RoundTransition;
            nextState.PendingDetentionRescue = false;
            var round = TurnCycleRules.FinishSpeculatorTurnAndStartNextRound(nextState);
            Assert.IsTrue(round.Success, round.ErrorCode);
            Assert.AreEqual("game.turn.round_started", round.MessageKey);
            Assert.AreEqual("2", round.MessageArguments[0]);
        }

        [Test]
        public void EnvironmentalHistoryRendersAgainUsingTheActiveLocale()
        {
            var entry = CommonspolyHistoryEntry.Environmental(
                4,
                "history.crisis.started", "NUEVA CRISIS", "NEW CRISIS",
                "history.event.remaining",
                "{0} · {1} turnos restantes.",
                "{0} · {1} turns remaining.",
                false,
                "crisis_urban_bubble",
                DynamicWeatherEventKind.Drought,
                "Burbuja Especulativa Urbana",
                3,
                false);

            CommonspolyLocalization.SetLocale("es", false);
            var spanish = entry.Render();
            StringAssert.Contains("Ronda 4", spanish);
            StringAssert.Contains("NUEVA CRISIS", spanish);
            StringAssert.Contains("Burbuja Especulativa Urbana", spanish);
            StringAssert.Contains("3 turnos restantes", spanish);

            CommonspolyLocalization.SetLocale("en", false);
            var english = entry.Render();
            StringAssert.Contains("Round 4", english);
            StringAssert.Contains("NEW CRISIS", english);
            StringAssert.Contains("Urban Speculative Bubble", english);
            StringAssert.Contains("3 turns remaining", english);
        }

        [Test]
        public void WeatherHistoryKeepsItsStableKindAndLocalizesLifecycle()
        {
            var entry = CommonspolyHistoryEntry.Environmental(
                7,
                "history.weather.ended", "FIN DE EVENTO CLIMÁTICO", "WEATHER EVENT ENDED",
                "history.event.ended.detail",
                "{0} · acontecimiento finalizado o reemplazado.",
                "{0} · event ended or replaced.",
                true,
                "weather_torrentialrain_7_12",
                DynamicWeatherEventKind.TorrentialRain,
                "Lluvia Torrencial",
                0,
                true);

            CommonspolyLocalization.SetLocale("es", false);
            var spanish = entry.Render();
            StringAssert.Contains("FIN DE EVENTO CLIMÁTICO", spanish);
            StringAssert.Contains("Lluvia Torrencial", spanish);
            StringAssert.Contains("acontecimiento finalizado", spanish);

            CommonspolyLocalization.SetLocale("en", false);
            var english = entry.Render();
            StringAssert.Contains("WEATHER EVENT ENDED", english);
            StringAssert.Contains("Torrential Rain", english);
            StringAssert.Contains("event ended or replaced", english);
        }
    }
}
