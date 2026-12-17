using System.Linq;
using Commonspoly.Core.Data;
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

        private static void ConfigureGoods(GameState state, GoodType type, int commonCount, int privateCount, TileCategory category = TileCategory.Resource)
        {
            foreach (var tile in state.Tiles)
            {
                tile.GoodType = null;
                tile.State = GoodState.Private;
            }

            var selected = state.Tiles.Take(commonCount + privateCount).ToList();
            for (var i = 0; i < selected.Count; i++)
            {
                selected[i].GoodType = type;
                selected[i].Category = category;
                selected[i].State = i < commonCount ? GoodState.Common : GoodState.Private;
            }
        }

        private static void AssertGlobalOutcome(GameState state, string cardId, string expectedOutcome)
        {
            var effect = CardEffectEngine.ApplyGlobal(state, cardId);
            Assert.IsTrue(effect.Applied, cardId);
            Assert.AreEqual(expectedOutcome, effect.OutcomeKey, cardId);
            Assert.AreEqual("game.card.effect." + cardId + "." + expectedOutcome, effect.MessageKey);
            Assert.IsNotNull(effect.MessageArguments);
            Assert.AreEqual(0, effect.AdditionalMessages.Count,
                "Global card outcomes currently have no secondary notices; do not silently imply otherwise.");

            CommonspolyLocalization.SetLocale("en", false);
            var rendered = CommonspolySessionStatusText.Localize(
                effect.MessageKey, effect.MessageArguments, effect.Message);
            Assert.IsNotEmpty(rendered, cardId);
            Assert.AreNotEqual(effect.Message, rendered,
                "English must use the registered outcome template: " + effect.MessageKey);
            StringAssert.DoesNotContain("game.card.effect.", rendered);
        }

        [Test]
        public void GlobalCardConditionalOutcomesAreLocalizedForEverySuccessFailureAndSafetyBranch()
        {
            var state = NewState();
            ConfigureGoods(state, GoodType.Environment, 3, 0);
            AssertGlobalOutcome(state, "g_clima", "success");
            ConfigureGoods(state, GoodType.Environment, 0, 3);
            AssertGlobalOutcome(state, "g_clima", "fail");

            ConfigureGoods(state, GoodType.Knowledge, 2, 0);
            AssertGlobalOutcome(state, "g_ciencia_abierta", "success");
            ConfigureGoods(state, GoodType.Knowledge, 0, 2);
            AssertGlobalOutcome(state, "g_ciencia_abierta", "fail");

            ConfigureGoods(state, GoodType.Health, 6, 0);
            AssertGlobalOutcome(state, "g_auditoria_deuda", "success");
            ConfigureGoods(state, GoodType.Health, 0, 6);
            AssertGlobalOutcome(state, "g_auditoria_deuda", "fail");

            foreach (var player in state.Players) player.Wellness = 4;
            AssertGlobalOutcome(state, "g_agua_comun", "boosted");
            foreach (var player in state.Players) player.Wellness = 5;
            AssertGlobalOutcome(state, "g_agua_comun", "stable");

            ConfigureGoods(state, GoodType.Urban, 2, 0);
            AssertGlobalOutcome(state, "g_derecho_ciudad", "success");
            ConfigureGoods(state, GoodType.Urban, 0, 2);
            AssertGlobalOutcome(state, "g_derecho_ciudad", "fail");

            ConfigureGoods(state, GoodType.Urban, 0, 2);
            AssertGlobalOutcome(state, "g_turismo_depredador", "hit");
            ConfigureGoods(state, GoodType.Urban, 1, 1);
            AssertGlobalOutcome(state, "g_turismo_depredador", "safe");

            foreach (var player in state.Players)
            {
                player.IsDetained = false;
                player.Wellness = 2;
            }
            AssertGlobalOutcome(state, "g_fondo_resiliencia", "rescue");
            foreach (var player in state.Players)
            {
                player.IsDetained = false;
                player.Wellness = 4;
            }
            AssertGlobalOutcome(state, "g_fondo_resiliencia", "preventive");
        }

        [Test]
        public void CardDrawStatusMessagesAreStructuredAndLocalizedInBothLocales()
        {
            var global = CardRuntimeRules.DrawGlobalCard(NewState());
            var situationState = NewState();
            var situationTile = situationState.Tiles.First(tile => tile.Category == TileCategory.Situation);
            situationState.ActivePlayer.Position = situationTile.Id;
            situationState.Phase = GamePhase.TileActionDecision;
            var situation = GameTurnCoordinator.ResolvePlayerLanding(situationState);

            Assert.IsTrue(global.Success);
            Assert.IsTrue(situation.Success, situation.ErrorCode);
            Assert.AreEqual("game.card.global.drawn", global.MessageKey);
            Assert.AreEqual("game.card.situation.drawn", situation.MessageKey);
            Assert.AreEqual(TurnFlowStage.AwaitingSituationCard, situation.Stage);

            CommonspolyLocalization.SetLocale("es", false);
            StringAssert.Contains("Carta global robada",
                CommonspolySessionStatusText.Localize(global.MessageKey, global.MessageArguments, global.Message));
            StringAssert.Contains("Carta de situación robada",
                CommonspolySessionStatusText.Localize(situation.MessageKey, situation.MessageArguments, situation.Message));

            CommonspolyLocalization.SetLocale("en", false);
            StringAssert.Contains("Global card drawn",
                CommonspolySessionStatusText.Localize(global.MessageKey, global.MessageArguments, global.Message));
            StringAssert.Contains("Situation card drawn",
                CommonspolySessionStatusText.Localize(situation.MessageKey, situation.MessageArguments, situation.Message));
        }

        [Test]
        public void GlobalCardApplicationPreservesStructuredOutcomeAndLocalizesThroughTheHud()
        {
            var drawn = CardRuntimeRules.DrawGlobalCard(NewState());
            Assert.IsTrue(drawn.Success, drawn.ErrorCode);
            Assert.IsNotNull(drawn.Card);
            Assert.AreEqual(GamePhase.GlobalCard, drawn.State.Phase);

            var applied = CardRuntimeRules.AcknowledgeGlobalCard(drawn.State);
            Assert.IsTrue(applied.Success, applied.ErrorCode);
            Assert.IsNotNull(applied.Effect);
            Assert.AreEqual(drawn.Card.Id, applied.Card.Id);
            Assert.AreEqual(GamePhase.PlayerTurnReady, applied.State.Phase);
            Assert.IsNull(applied.State.CurrentGlobalCardId);
            Assert.AreEqual(
                "game.card.effect." + applied.Card.Id + "." + applied.Effect.OutcomeKey,
                applied.MessageKey);
            CollectionAssert.AreEqual(applied.Effect.MessageArguments, applied.MessageArguments);

            CommonspolyLocalization.SetLocale("es", false);
            var spanish = CommonspolySessionStatusText.Localize(
                applied.MessageKey, applied.MessageArguments, applied.Message);
            Assert.AreEqual(applied.Message, spanish,
                "Spanish keeps the canonical card-effect wording as its fallback.");

            CommonspolyLocalization.SetLocale("en", false);
            var english = CommonspolySessionStatusText.Localize(
                applied.MessageKey, applied.MessageArguments, applied.Message);
            Assert.IsNotEmpty(english);
            Assert.AreNotEqual(applied.Message, english,
                "English must render the catalog template, not leak the Spanish fallback.");
            StringAssert.DoesNotContain("game.card.effect.", english);
        }

        [Test]
        public void ResistanceFundCardReportsTheActualWellbeingCost()
        {
            var state = NewState();
            var player = state.ActivePlayer;
            player.Wellness = 1;

            var result = CardEffectEngine.ApplySituation(state, player.Id, "sit_caja_resistencia");

            Assert.IsTrue(result.Applied);
            Assert.AreEqual("game.card.effect.sit_caja_resistencia.default", result.MessageKey);
            CollectionAssert.AreEqual(new[] { player.Name, "0" }, result.MessageArguments);
            Assert.AreEqual(1, player.Wellness);
            Assert.AreEqual(2, player.Legitimacy);

            CommonspolyLocalization.SetLocale("en", false);
            var rendered = CommonspolySessionStatusText.Localize(
                result.MessageKey, result.MessageArguments, result.Message);
            StringAssert.Contains("(-0 Wellbeing, +2 Legitimacy)", rendered);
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
            var detentionReason = result.State.Players.First(player => player.Id == rescuer.Id).ReputationHistory[0];
            Assert.AreEqual("reputation.reason.solidarity_rescue", detentionReason.ReasonKey);
            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual("Solidarity rescue of " + victim.Name,
                CommonspolyReputationText.LocalizeReason(detentionReason));

            var inTurnState = NewState();
            inTurnState.Phase = GamePhase.PlayerTurnReady;
            inTurnState.ActivePlayerIndex = 1;
            var inTurnVictim = inTurnState.Players[0];
            var inTurnRescuer = inTurnState.ActivePlayer;
            inTurnVictim.IsDetained = true;
            inTurnVictim.DetentionRoundsLeft = 1;
            inTurnRescuer.Wellness = 20;
            var inTurn = GameTurnCoordinator.ResolveInTurnRescue(
                inTurnState, inTurnRescuer.Id, inTurnVictim.Id);
            Assert.IsTrue(inTurn.Success, inTurn.ErrorCode);
            var inTurnReason = inTurn.State.Players.First(player => player.Id == inTurnRescuer.Id)
                .ReputationHistory[0];
            Assert.AreEqual("reputation.reason.solidarity_rescue", inTurnReason.ReasonKey);
            Assert.AreEqual("Solidarity rescue of " + inTurnVictim.Name,
                CommonspolyReputationText.LocalizeReason(inTurnReason));
            CommonspolyLocalization.SetLocale("es", false);
            Assert.AreEqual("Rescate solidario de " + inTurnVictim.Name,
                CommonspolyReputationText.LocalizeReason(inTurnReason));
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
        public void TurnTransitionNoticesRenderInBothLocalesAndSurviveCoordinatorAdvance()
        {
            var state = NewState();
            state.Phase = GamePhase.TileActionDecision;
            state.ActivePlayer.Position = 0;

            var result = GameTurnCoordinator.ResolvePlayerLanding(state);
            Assert.IsTrue(result.Success, result.ErrorCode);
            var nextPlayerNotice = result.AdditionalMessages.FirstOrDefault(
                notice => notice.MessageKey == "game.turn.next_player");
            Assert.IsNotNull(nextPlayerNotice, "The coordinator must retain the next-player transition.");
            Assert.AreEqual(state.Players[1].Name, nextPlayerNotice.MessageArguments[0]);

            CommonspolyLocalization.SetLocale("es", false);
            StringAssert.Contains("Turno de " + state.Players[1].Name,
                CommonspolySessionStatusText.LocalizeNotice(nextPlayerNotice));
            var speculatorNotice = new RuleMessage(
                "game.speculators.turn.round_ready", "3");
            StringAssert.Contains("3 acciones",
                CommonspolySessionStatusText.LocalizeNotice(speculatorNotice));

            CommonspolyLocalization.SetLocale("en", false);
            StringAssert.Contains("It is " + state.Players[1].Name + "'s turn",
                CommonspolySessionStatusText.LocalizeNotice(nextPlayerNotice));
            StringAssert.Contains("3 actions",
                CommonspolySessionStatusText.LocalizeNotice(speculatorNotice));
            var rescueNotice = new RuleMessage(
                "game.speculators.turn.rescue_pending", "2");
            StringAssert.Contains("decide whether to rescue",
                CommonspolySessionStatusText.LocalizeNotice(rescueNotice));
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

        [Test]
        public void DynamicEventRuleResultsCarryStructuredLifecycleKeys()
        {
            var crisis = CrisisRules.RecreateForSnapshot("crisis_urban_bubble", 1, 3);
            var crisisResult = CrisisRules.EvaluateTurn(
                crisis, 0, 3, crisis.Id,
                new Commonspoly.Core.Randomness.DeterministicRandom(11u));
            Assert.IsNull(crisisResult.Next);
            Assert.AreEqual("game.crisis.ended", crisisResult.MessageKey);
            CollectionAssert.AreEqual(
                new[] { "crisis_urban_bubble", crisis.Title },
                crisisResult.MessageArguments);

            var weather = new DynamicWeatherEvent
            {
                Id = "weather_test_1",
                Kind = DynamicWeatherEventKind.TorrentialRain,
                Title = "Lluvia Torrencial",
                TurnsRemaining = 1,
                TotalTurns = 4
            };
            var weatherResult = DynamicWeatherRules.EvaluateTurn(
                weather, 0, NewState().Tiles, 3, weather.Kind,
                new WeatherAdvancedConfig { EventFrequencyMultiplier = 0.0 },
                new Commonspoly.Core.Randomness.DeterministicRandom(12u));
            Assert.IsNull(weatherResult.Next);
            Assert.AreEqual("game.weather.ended", weatherResult.MessageKey);
            CollectionAssert.AreEqual(
                new[] { "TorrentialRain", "Lluvia Torrencial" },
                weatherResult.MessageArguments);
        }

        [Test]
        public void DynamicEventTriggerResultsCarryStructuredLifecycleKeys()
        {
            CrisisTurnResult triggeredCrisis = null;
            for (uint seed = 1; seed <= 1000 && triggeredCrisis == null; seed++)
            {
                var candidate = CrisisRules.EvaluateTurn(
                    null, 10, 4, null,
                    new Commonspoly.Core.Randomness.DeterministicRandom(seed));
                if (candidate.Triggered != null) triggeredCrisis = candidate;
            }
            Assert.IsNotNull(triggeredCrisis, "A seeded crisis should trigger within the deterministic sample.");
            Assert.AreEqual("game.crisis.started", triggeredCrisis.MessageKey);
            Assert.AreEqual(3, triggeredCrisis.MessageArguments.Length);
            Assert.AreEqual(triggeredCrisis.Triggered.Id, triggeredCrisis.MessageArguments[0]);
            Assert.AreEqual(triggeredCrisis.Triggered.Title, triggeredCrisis.MessageArguments[1]);

            WeatherTurnResult triggeredWeather = null;
            var tiles = NewState().Tiles;
            var weatherConfig = new WeatherAdvancedConfig
            {
                EventFrequencyMultiplier = 2.0,
                MinCooldownTurns = 1
            };
            for (uint seed = 1; seed <= 1000 && triggeredWeather == null; seed++)
            {
                var candidate = DynamicWeatherRules.EvaluateTurn(
                    null, 10, tiles, 4, null, weatherConfig,
                    new Commonspoly.Core.Randomness.DeterministicRandom(seed));
                if (candidate.Triggered != null) triggeredWeather = candidate;
            }
            Assert.IsNotNull(triggeredWeather, "A seeded weather event should trigger within the deterministic sample.");
            Assert.AreEqual("game.weather.started", triggeredWeather.MessageKey);
            Assert.AreEqual(6, triggeredWeather.MessageArguments.Length);
            Assert.AreEqual(triggeredWeather.Triggered.Kind.ToString(), triggeredWeather.MessageArguments[0]);
            Assert.AreEqual(triggeredWeather.Triggered.Title, triggeredWeather.MessageArguments[1]);
        }

        [Test]
        public void TurnCoordinatorPreservesSimultaneousCrisisAndWeatherNotices()
        {
            var state = NewState();
            state.Ruleset = RulesetMode.Expanded;
            state.ActivePlayer.Position = 0;
            state.Phase = GamePhase.TileActionDecision;
            state.ActiveCrisis = CrisisRules.RecreateForSnapshot(
                "crisis_urban_bubble", 1, state.Round);
            state.ActiveWeatherEvent = new DynamicWeatherEvent
            {
                Id = "weather_test_expiring",
                Kind = DynamicWeatherEventKind.FrostWave,
                Title = "Temporal de Nieve y Helada",
                TurnsRemaining = 1,
                TotalTurns = 3
            };
            state.WeatherAdvancedConfig = new WeatherAdvancedConfig
            {
                EventFrequencyMultiplier = 0.0
            };

            var result = GameTurnCoordinator.ResolvePlayerLanding(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual("game.tile.start", result.MessageKey);
            Assert.AreEqual(2, result.AdditionalMessages.Count);
            Assert.AreEqual("game.crisis.ended", result.AdditionalMessages[0].MessageKey);
            Assert.AreEqual("game.weather.ended", result.AdditionalMessages[1].MessageKey);
            Assert.IsNull(result.State.ActiveCrisis);
            Assert.IsNull(result.State.ActiveWeatherEvent);
        }

        [Test]
        public void DynamicEventNoticesHaveSpanishAndEnglishTranslations()
        {
            var keys = new[]
            {
                "game.crisis.started",
                "game.crisis.ended",
                "game.weather.started",
                "game.weather.ended",
                "environment.tiles.none"
            };

            foreach (var locale in new[] { "es", "en" })
            {
                CommonspolyLocalization.SetLocale(locale, false);
                foreach (var key in keys)
                    Assert.AreNotEqual("__missing__", CommonspolyLocalization.Get(key, "__missing__"),
                        locale + ": " + key);
            }
        }

        [Test]
        public void StructuredCrisisAndWeatherNoticesRenderInTheActiveLanguage()
        {
            var state = NewState();
            var tile = state.Tiles.First(t => t.Category == TileCategory.Resource);
            var crisisNotice = new RuleMessage(
                "game.crisis.started",
                "crisis_urban_bubble", "Burbuja Especulativa Urbana", "3");
            var weatherNotice = new RuleMessage(
                "game.weather.started",
                "Drought", "Sequía Prolongada",
                tile.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "4", "+2", "-1");

            CommonspolyLocalization.SetLocale("es", false);
            var spanishCrisis = CommonspolySessionStatusText.LocalizeNotice(crisisNotice);
            StringAssert.Contains("Nueva crisis", spanishCrisis);
            StringAssert.Contains("Burbuja Especulativa Urbana", spanishCrisis);
            var spanishWeather = CommonspolySessionStatusText.LocalizeNotice(weatherNotice);
            StringAssert.Contains("Nuevo evento climático", spanishWeather);
            StringAssert.Contains("Sequía Prolongada", spanishWeather);

            CommonspolyLocalization.SetLocale("en", false);
            var englishCrisis = CommonspolySessionStatusText.LocalizeNotice(crisisNotice);
            StringAssert.Contains("New crisis", englishCrisis);
            StringAssert.Contains("Urban Speculative Bubble", englishCrisis);
            var englishWeather = CommonspolySessionStatusText.LocalizeNotice(weatherNotice);
            StringAssert.Contains("New weather event", englishWeather);
            StringAssert.Contains("Prolonged Drought", englishWeather);
            StringAssert.Contains(CommonspolyBoardText.Name(tile), englishWeather);
            StringAssert.Contains("+2", englishWeather);
            StringAssert.Contains("-1", englishWeather);
        }

        [Test]
        public void WeatherConditionTitlesAndDescriptionsAreLocalizedForEveryType()
        {
            var expected = new[]
            {
                new { Type = WeatherType.Rain, Key = "rain", Es = "Lluvia", En = "Rain" },
                new { Type = WeatherType.Snow, Key = "snow", Es = "Nieve", En = "Snow" },
                new { Type = WeatherType.Sunny, Key = "sunny", Es = "Día soleado", En = "Sunny day" },
                new { Type = WeatherType.Drought, Key = "drought", Es = "Sequía", En = "Drought" },
                new { Type = WeatherType.Temperate, Key = "temperate", Es = "Brisa templada", En = "Mild breeze" }
            };

            foreach (var item in expected)
            {
                CommonspolyLocalization.SetLocale("es", false);
                Assert.AreEqual(item.Es, CommonspolyEnvironmentalText.WeatherConditionTitle(item.Type));
                Assert.IsFalse(string.IsNullOrWhiteSpace(
                    CommonspolyEnvironmentalText.WeatherConditionDescription(item.Type)));
                Assert.AreNotEqual("__missing__", CommonspolyLocalization.Get(
                    "weather.condition." + item.Key + ".description", "__missing__"));

                CommonspolyLocalization.SetLocale("en", false);
                Assert.AreEqual(item.En, CommonspolyEnvironmentalText.WeatherConditionTitle(item.Type));
                Assert.IsFalse(string.IsNullOrWhiteSpace(
                    CommonspolyEnvironmentalText.WeatherConditionDescription(item.Type)));
                Assert.AreNotEqual("__missing__", CommonspolyLocalization.Get(
                    "weather.condition." + item.Key + ".description", "__missing__"));
            }
        }

        [Test]
        public void EnvironmentalHudAndBoardLabelsExistInBothBuiltInCatalogs()
        {
            var keys = new[]
            {
                "hud.environment.title",
                "hud.environment.crisis",
                "hud.environment.weather",
                "hud.environment.current",
                "environment.highlight.crisis",
                "environment.highlight.weather",
                "environment.affected_participant",
                "environment.status_line",
                "environment.weather.balance_summary"
            };

            foreach (var locale in new[] { "es", "en" })
            {
                CommonspolyLocalization.SetLocale(locale, false);
                foreach (var key in keys)
                    Assert.AreNotEqual("__missing__", CommonspolyLocalization.Get(key, "__missing__"),
                        locale + ": " + key);
            }
        }

        [Test]
        public void BaselineWeatherBalanceSummaryUsesLocalizedTextAndCounts()
        {
            var state = NewState();
            state.WeatherMode = WeatherMode.Rain;
            var environment = state.Tiles.Where(t => t.GoodType == GoodType.Environment).ToList();
            Assert.GreaterOrEqual(environment.Count, 2);
            foreach (var tile in environment) tile.State = GoodState.Private;
            environment[0].State = GoodState.Common;
            environment[1].State = GoodState.Common;
            var weather = WeatherRules.ResolveWeather(state);

            CommonspolyLocalization.SetLocale("es", false);
            var spanish = CommonspolyEnvironmentalText.WeatherConditionSummary(weather);
            StringAssert.Contains("2 bienes medioambientales comunes", spanish);
            StringAssert.Contains("Las lluvias nutren el territorio.", spanish);

            CommonspolyLocalization.SetLocale("en", false);
            var english = CommonspolyEnvironmentalText.WeatherConditionSummary(weather);
            StringAssert.Contains("2 environmental commons", english);
            StringAssert.Contains("Rainfall nourishes the land.", english);
        }

        [Test]
        public void WeatherAlertUsesLocalizedTileNamesAndGoodCategories()
        {
            var state = NewState();
            CommonspolyLocalization.SetLocale("en", false);
            var tile = state.Tiles.First(t => t.Category == TileCategory.Resource &&
                !string.Equals(CommonspolyBoardText.Name(t), t.DisplayName,
                    System.StringComparison.Ordinal));
            var weather = new DynamicWeatherEvent
            {
                Id = "weather_localization_test",
                Kind = DynamicWeatherEventKind.Drought,
                Title = "Sequía Prolongada",
                AffectedTileIds = new System.Collections.Generic.List<int> { tile.Id },
                AffectedTileNames = new System.Collections.Generic.List<string> { tile.DisplayName },
                AffectedGoodTypes = new System.Collections.Generic.List<GoodType> { GoodType.Environment }
            };

            CommonspolyLocalization.SetLocale("en", false);
            var alert = CommonspolyEnvironmentalText.WeatherAlert(weather);
            StringAssert.Contains("Prolonged Drought", alert);
            StringAssert.Contains(CommonspolyBoardText.Name(tile), alert);
            StringAssert.DoesNotContain(tile.DisplayName, alert);
            StringAssert.Contains("environmental disruption", alert);
        }

        [Test]
        public void SituationCardWeatherModifierProducesASecondaryStructuredNotice()
        {
            var favorableState = NewState();
            favorableState.Ruleset = RulesetMode.Expanded;
            favorableState.WeatherMode = WeatherMode.Sunny;
            var favorablePlayer = favorableState.ActivePlayer;
            favorablePlayer.Wellness = 7;
            var favorableEffect = new CardEffectResult();

            Assert.IsTrue(WeatherRules.ApplySituationCardClimateModifier(
                favorableState, favorablePlayer, 6, favorablePlayer.Legitimacy,
                favorableEffect, new Commonspoly.Core.Randomness.DeterministicRandom(21u)));
            Assert.AreEqual(1, favorableEffect.AdditionalMessages.Count);
            Assert.AreEqual("game.weather.situation.favorable",
                favorableEffect.AdditionalMessages[0].MessageKey);
            CollectionAssert.AreEqual(
                new[] { "condition", "Sunny", "Día soleado" },
                favorableEffect.AdditionalMessages[0].MessageArguments);

            var adverseState = NewState();
            adverseState.Ruleset = RulesetMode.Expanded;
            adverseState.WeatherMode = WeatherMode.Snow;
            var adverseEffect = new CardEffectResult();
            WeatherRules.ApplySituationCardClimateModifier(
                adverseState, adverseState.ActivePlayer, 0, adverseState.ActivePlayer.Legitimacy,
                adverseEffect, new Commonspoly.Core.Randomness.DeterministicRandom(22u));
            Assert.AreEqual(1, adverseEffect.AdditionalMessages.Count);
            StringAssert.StartsWith("game.weather.situation.adverse.",
                adverseEffect.AdditionalMessages[0].MessageKey);
        }

        [Test]
        public void SituationCardWeatherNoticeSurvivesCardRuntimeAndTurnCoordinator()
        {
            var state = NewState();
            state.Ruleset = RulesetMode.Expanded;
            state.WeatherMode = WeatherMode.Sunny;
            state.Phase = GamePhase.TileActionDecision;
            state.CurrentSituationCardId = CardCatalog.SituationCards[0].Id;

            var result = GameTurnCoordinator.ResolveSituationCard(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            var favorableNotice = result.AdditionalMessages.FirstOrDefault(message =>
                message.MessageKey == "game.weather.situation.favorable");
            Assert.IsNotNull(favorableNotice,
                "The climate modifier notice must survive CardRuntimeRules and GameTurnCoordinator.");

            CommonspolyLocalization.SetLocale("es", false);
            var spanishHudNotice = CommonspolySessionStatusText.LocalizeNotice(favorableNotice);
            StringAssert.Contains("Clima óptimo", spanishHudNotice);
            StringAssert.Contains("Día soleado", spanishHudNotice);

            CommonspolyLocalization.SetLocale("en", false);
            var englishHudNotice = CommonspolySessionStatusText.LocalizeNotice(favorableNotice);
            StringAssert.Contains("Favorable weather", englishHudNotice);
            StringAssert.Contains("Sunny day", englishHudNotice);
        }

        [Test]
        public void AdverseSituationWeatherResilienceAndMitigationNoticesLocalizeWithoutChangingTheirEffects()
        {
            var resilienceState = NewState();
            resilienceState.Ruleset = RulesetMode.Expanded;
            resilienceState.WeatherMode = WeatherMode.Snow;
            var resiliencePlayer = resilienceState.ActivePlayer;
            resiliencePlayer.Wellness = 8;
            var resilienceEffect = new CardEffectResult();

            Assert.IsTrue(WeatherRules.ApplySituationCardClimateModifier(
                resilienceState, resiliencePlayer, 7, resiliencePlayer.Legitimacy,
                resilienceEffect, new Commonspoly.Core.Randomness.DeterministicRandom(7u)));
            Assert.AreEqual("game.weather.situation.adverse.resilience",
                resilienceEffect.AdditionalMessages[0].MessageKey);
            Assert.AreEqual(8, resiliencePlayer.Wellness);

            var mitigatedState = NewState();
            mitigatedState.Ruleset = RulesetMode.Expanded;
            mitigatedState.WeatherMode = WeatherMode.Snow;
            var mitigatedPlayer = mitigatedState.ActivePlayer;
            mitigatedPlayer.Wellness = 8;
            var mitigatedEffect = new CardEffectResult();

            Assert.IsTrue(WeatherRules.ApplySituationCardClimateModifier(
                mitigatedState, mitigatedPlayer, 7, mitigatedPlayer.Legitimacy,
                mitigatedEffect, new Commonspoly.Core.Randomness.DeterministicRandom(1u)));
            Assert.AreEqual("game.weather.situation.adverse.mitigated",
                mitigatedEffect.AdditionalMessages[0].MessageKey);
            Assert.AreEqual(7, mitigatedPlayer.Wellness);

            CommonspolyLocalization.SetLocale("es", false);
            var spanishResilience = CommonspolySessionStatusText.LocalizeNotice(
                resilienceEffect.AdditionalMessages[0]);
            var spanishMitigated = CommonspolySessionStatusText.LocalizeNotice(
                mitigatedEffect.AdditionalMessages[0]);
            StringAssert.Contains("resiliencia vecinal", spanishResilience);
            StringAssert.Contains("mitigación parcial", spanishMitigated);
            StringAssert.Contains("Nieve", spanishResilience);
            StringAssert.Contains("Nieve", spanishMitigated);

            CommonspolyLocalization.SetLocale("en", false);
            var englishResilience = CommonspolySessionStatusText.LocalizeNotice(
                resilienceEffect.AdditionalMessages[0]);
            var englishMitigated = CommonspolySessionStatusText.LocalizeNotice(
                mitigatedEffect.AdditionalMessages[0]);
            StringAssert.Contains("community resilience", englishResilience);
            StringAssert.Contains("partial mitigation", englishMitigated);
            StringAssert.Contains("Snow", englishResilience);
            StringAssert.Contains("Snow", englishMitigated);
        }

        [Test]
        public void SituationCardWeatherNoticesResolveConditionAndDynamicEventTitles()
        {
            var conditionNotice = new RuleMessage(
                "game.weather.situation.favorable",
                "condition", "Sunny", "Día soleado");
            var eventNotice = new RuleMessage(
                "game.weather.situation.adverse.resilience",
                "event", "TorrentialRain", "Lluvia Torrencial");

            CommonspolyLocalization.SetLocale("es", false);
            var spanishCondition = CommonspolySessionStatusText.LocalizeNotice(conditionNotice);
            var spanishEvent = CommonspolySessionStatusText.LocalizeNotice(eventNotice);
            StringAssert.Contains("Clima óptimo", spanishCondition);
            StringAssert.Contains("Día soleado", spanishCondition);
            StringAssert.Contains("Clima adverso", spanishEvent);
            StringAssert.Contains("Lluvia Torrencial", spanishEvent);

            CommonspolyLocalization.SetLocale("en", false);
            var englishCondition = CommonspolySessionStatusText.LocalizeNotice(conditionNotice);
            var englishEvent = CommonspolySessionStatusText.LocalizeNotice(eventNotice);
            StringAssert.Contains("Favorable weather", englishCondition);
            StringAssert.Contains("Sunny day", englishCondition);
            StringAssert.Contains("Adverse weather", englishEvent);
            StringAssert.Contains("Torrential Rain", englishEvent);
        }

        [Test]
        public void NeighborhoodVoteValidationFailuresCarryLocalizedStableKeys()
        {
            var noGame = NeighborhoodDecisionRules.CastCurrentPlayerVote(null);
            Assert.AreEqual("STATE_NULL", noGame.ErrorCode);
            Assert.AreEqual("session.status.no_game", noGame.MessageKey);

            var noDecisionState = NewState();
            var noDecision = NeighborhoodDecisionRules.CastCurrentPlayerVote(noDecisionState);
            Assert.AreEqual("NO_DECISION", noDecision.ErrorCode);
            Assert.AreEqual("session.status.no_referendum", noDecision.MessageKey);

            var wrongStationState = NeighborhoodDecisionRules.Create(NewState());
            var nonPollingTile = wrongStationState.Tiles.First(tile =>
                !wrongStationState.NeighborhoodDecision.TargetTileIds.Contains(tile.Id));
            wrongStationState.ActivePlayer.Position = nonPollingTile.Id;
            var wrongStation = NeighborhoodDecisionRules.CastCurrentPlayerVote(wrongStationState);
            Assert.AreEqual("NOT_AT_POLLING_STATION", wrongStation.ErrorCode);
            Assert.AreEqual("session.status.not_at_polling_station", wrongStation.MessageKey);

            var duplicateVoteState = NeighborhoodDecisionRules.Create(NewState());
            var voter = duplicateVoteState.ActivePlayer;
            voter.Position = duplicateVoteState.NeighborhoodDecision.TargetTileIds[0];
            duplicateVoteState.NeighborhoodDecision.VotesCast.Add(voter.Id);
            var duplicateVote = NeighborhoodDecisionRules.CastCurrentPlayerVote(duplicateVoteState);
            Assert.AreEqual("ALREADY_VOTED", duplicateVote.ErrorCode);
            Assert.AreEqual("session.status.already_voted", duplicateVote.MessageKey);

            CommonspolyLocalization.SetLocale("en", false);
            StringAssert.Contains("No game is loaded.", CommonspolySessionStatusText.Localize(
                noGame.MessageKey, noGame.MessageArguments, noGame.Message));
            StringAssert.Contains("There is no active neighborhood referendum.",
                CommonspolySessionStatusText.Localize(
                    noDecision.MessageKey, noDecision.MessageArguments, noDecision.Message));
            StringAssert.Contains("polling-station tile",
                CommonspolySessionStatusText.Localize(
                    wrongStation.MessageKey, wrongStation.MessageArguments, wrongStation.Message));
            StringAssert.Contains("has already voted",
                CommonspolySessionStatusText.Localize(
                    duplicateVote.MessageKey, duplicateVote.MessageArguments, duplicateVote.Message));
        }

        [Test]
        public void NeighborhoodReferendumLifecycleStatusesLocalizeWithoutSpanishTextParsing()
        {
            var pollingFallback = "Llegaste a una urna vecinal. Tu reputación determina el peso de tu voto.";
            var referendumFallback =
                "Referéndum vecinal convocado. Las urnas habilitadas son las casillas 4, 14, 24 y 31.";

            CommonspolyLocalization.SetLocale("es", false);
            StringAssert.Contains("urna vecinal", CommonspolySessionStatusText.Localize(
                "session.status.polling_station", null, pollingFallback));
            StringAssert.Contains("Referéndum vecinal convocado", CommonspolySessionStatusText.Localize(
                "session.status.referendum_created", null, referendumFallback));

            CommonspolyLocalization.SetLocale("en", false);
            StringAssert.Contains("polling station", CommonspolySessionStatusText.Localize(
                "session.status.polling_station", null, pollingFallback));
            StringAssert.Contains("Neighborhood referendum called", CommonspolySessionStatusText.Localize(
                "session.status.referendum_created", null, referendumFallback));
        }

        [Test]
        public void ReputationHistoryReasonUsesActiveLocaleAndKeepsLegacyFallback()
        {
            var player = NewState().Players[0];
            ReputationRules.ApplyDelta(player, 2, "Participación en referéndum barrial", 1,
                "reputation.reason.neighborhood_vote", new string[0]);

            var entry = player.ReputationHistory[0];
            Assert.AreEqual("reputation.reason.neighborhood_vote", entry.ReasonKey);
            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual("Neighborhood referendum participation",
                CommonspolyReputationText.LocalizeReason(entry));

            var agoraPlayer = NewState().Players[0];
            ReputationRules.ApplyDelta(agoraPlayer, 1, "Sostuvo el Ágora esperando refuerzos", 2,
                "reputation.reason.agora_stay", new string[0]);
            ReputationRules.ApplyDelta(agoraPlayer, 3, "Insurrección colectiva en el Ágora Central", 3,
                "reputation.reason.agora_insurrection", new string[0]);
            Assert.AreEqual("Kept the Agora assembly going while waiting for reinforcements",
                CommonspolyReputationText.LocalizeReason(agoraPlayer.ReputationHistory[0]));
            Assert.AreEqual("Collective uprising in the Central Agora",
                CommonspolyReputationText.LocalizeReason(agoraPlayer.ReputationHistory[1]));

            CommonspolyLocalization.SetLocale("es", false);
            Assert.AreEqual("Sostuvo el Ágora esperando refuerzos",
                CommonspolyReputationText.LocalizeReason(agoraPlayer.ReputationHistory[0]));
            Assert.AreEqual("Insurrección colectiva en el Ágora Central",
                CommonspolyReputationText.LocalizeReason(agoraPlayer.ReputationHistory[1]));
            Assert.AreEqual("Participación en referéndum barrial",
                CommonspolyReputationText.LocalizeReason(entry));

            entry.ReasonKey = string.Empty;
            Assert.AreEqual("Participación en referéndum barrial",
                CommonspolyReputationText.LocalizeReason(entry));
        }

        [Test]
        public void ReputationHistoryOverlayCatalogFormatsEntriesInBothLocales()
        {
            var keys = new[]
            {
                "hud.history.reputation.title",
                "hud.history.reputation.empty",
                "history.reputation.entry"
            };
            foreach (var locale in new[] { "es", "en" })
            {
                CommonspolyLocalization.SetLocale(locale, false);
                foreach (var key in keys)
                    Assert.AreNotEqual("__missing__", CommonspolyLocalization.Get(key, "__missing__"), locale + ": " + key);
                var rendered = CommonspolyLocalization.Format("history.reputation.entry",
                    "{0} · Round {1} · {2} reputation", "Player", 3, "+2");
                StringAssert.Contains("Player", rendered);
                StringAssert.Contains("+2", rendered);
            }
        }

    }
}
