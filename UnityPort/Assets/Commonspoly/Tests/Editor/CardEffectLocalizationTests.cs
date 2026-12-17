using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using Commonspoly.Presentation;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CardEffectLocalizationTests
    {
        private static GameState NewState()
        {
            return new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 20261215u,
                PlayerCount = 4,
                SpeculatorCount = 0,
                Mode = GameMode.Solo
            });
        }

        [Test]
        public void EveryGlobalAndSituationCardOutcomeHasAnEnglishCatalogEntry()
        {
            CommonspolyLocalization.SetLocale("en", false);
            var keys = new[]
            {
                "game.card.effect.g_clima.success",
                "game.card.effect.g_clima.fail",
                "game.card.effect.g_huelga_cuidados.default",
                "game.card.effect.g_fondos_buitre.default",
                "game.card.effect.g_ciencia_abierta.success",
                "game.card.effect.g_ciencia_abierta.fail",
                "game.card.effect.g_asamblea_barrial.default",
                "game.card.effect.g_inflacion.default",
                "game.card.effect.g_red_solidaridad.default",
                "game.card.effect.g_auditoria_deuda.success",
                "game.card.effect.g_auditoria_deuda.fail",
                "game.card.effect.g_agua_comun.boosted",
                "game.card.effect.g_agua_comun.stable",
                "game.card.effect.g_soberania_tecnologica.default",
                "game.card.effect.g_derecho_ciudad.success",
                "game.card.effect.g_derecho_ciudad.fail",
                "game.card.effect.g_semillas_libres.default",
                "game.card.effect.g_turismo_depredador.hit",
                "game.card.effect.g_turismo_depredador.safe",
                "game.card.effect.g_transicion_energetica.default",
                "game.card.effect.g_renta_basica.default",
                "game.card.effect.g_banco_tiempo.default",
                "game.card.effect.g_patentes_salud.default",
                "game.card.effect.g_educacion_popular.default",
                "game.card.effect.g_movilidad_sostenible.default",
                "game.card.effect.g_fondo_resiliencia.rescue",
                "game.card.effect.g_fondo_resiliencia.preventive",
                "game.card.effect.sit_taller_reparacion.default",
                "game.card.effect.sit_redada.noCitizen",
                "game.card.effect.sit_redada.citizen",
                "game.card.effect.sit_caja_resistencia.default",
                "game.card.effect.sit_desalojo_frenado.default",
                "game.card.effect.sit_agotamiento.default",
                "game.card.effect.sit_server_comunitario.default",
                "game.card.effect.sit_asamblea_inquilinas.default",
                "game.card.effect.sit_huerta_escolar.default",
                "game.card.effect.sit_multa_protesta.default",
                "game.card.effect.sit_radio_libre.default",
                "game.card.effect.sit_cuidados_compartidos.default",
                "game.card.effect.sit_especulacion_alquiler.default",
                "game.card.effect.sit_comedor_popular.default",
                "game.card.effect.sit_bici_taller.default",
                "game.card.effect.sit_brecha_digital.highShare",
                "game.card.effect.sit_brecha_digital.lowShare",
                "game.card.effect.sit_apoyo_mutuo.default",
                "game.card.effect.sit_reconversion_solar.default",
                "game.card.effect.sit_guarderia_comunitaria.default",
                "game.card.effect.sit_corte_suministro.default",
                "game.card.effect.sit_archivo_memoria.default",
                "game.card.effect.sit_banco_herramientas.default",
                "game.card.effect.sit_defensa_costa.default",
                "game.card.effect.sit_medicina_integrativa.default",
                "game.card.effect.sit_consulta_ciudadana.default"
            };

            foreach (var key in keys)
                Assert.AreNotEqual("__missing__", CommonspolyLocalization.Get(key, "__missing__"), key);
        }

        private static TurnFlowResult ResolveSituation(string cardId, System.Action<PlayerState> configure)
        {
            var state = NewState();
            state.CurrentSituationCardId = cardId;
            if (configure != null) configure(state.ActivePlayer);
            return GameTurnCoordinator.ResolveSituationCard(state);
        }

        private static void AssertSituationVariant(
            string cardId, System.Action<PlayerState> configure, string outcome, string expectedEnglish)
        {
            var result = ResolveSituation(cardId, configure);
            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual("game.card.effect." + cardId + "." + outcome, result.MessageKey);
            CommonspolyLocalization.SetLocale("en", false);
            var rendered = CommonspolySessionStatusText.Localize(
                result.MessageKey, result.MessageArguments, result.Message);
            StringAssert.Contains(expectedEnglish, rendered);
            StringAssert.DoesNotContain("game.card.effect.", rendered);
        }

        [Test]
        public void ConditionalSituationCardVariantsPassThroughCoordinatorAndHudLocalization()
        {
            AssertSituationVariant("sit_redada", player => player.HasCitizenship = false,
                "noCitizen", "immigration check");
            AssertSituationVariant("sit_redada", player => player.HasCitizenship = true,
                "citizen", "supportive witness");
            AssertSituationVariant("sit_brecha_digital", player => player.Share = 4,
                "highShare", "open resources");
            AssertSituationVariant("sit_brecha_digital", player => player.Share = 3,
                "lowShare", "closed licenses");
        }

        [Test]
        public void SituationCardDynamicArgumentsPreserveActualAppliedCostsInEnglishHud()
        {
            AssertSituationVariant("sit_caja_resistencia", player => player.Wellness = 1,
                "default", "(-0 Wellbeing, +2 Legitimacy)");
            AssertSituationVariant("sit_caja_resistencia", player => player.Wellness = 5,
                "default", "(-1 Wellbeing, +2 Legitimacy)");
            AssertSituationVariant("sit_especulacion_alquiler", player => player.SocialClass = "BAJA",
                "default", "(-2 Wellbeing)");
            AssertSituationVariant("sit_especulacion_alquiler", player => player.SocialClass = "MEDIA",
                "default", "(-1 Wellbeing)");
        }

        [Test]
        public void GlobalCardStructuredOutcomePassesThroughTurnCoordinator()
        {
            var state = NewState();
            state.CurrentGlobalCardId = "g_fondos_buitre";
            var result = GameTurnCoordinator.AcknowledgeGlobalCard(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual("game.card.effect.g_fondos_buitre.default", result.MessageKey);
            Assert.AreEqual(1, result.MessageArguments.Length);
            CommonspolyLocalization.SetLocale("en", false);
            var rendered = CommonspolySessionStatusText.Localize(result.MessageKey, result.MessageArguments, result.Message);
            StringAssert.StartsWith("The rising cost of living", rendered);
            StringAssert.Contains("Wellbeing", rendered);
        }

        [Test]
        public void SituationCardStructuredOutcomePassesThroughTurnCoordinator()
        {
            var state = NewState();
            var playerName = state.ActivePlayer.Name;
            state.CurrentSituationCardId = "sit_taller_reparacion";
            var result = GameTurnCoordinator.ResolveSituationCard(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual("game.card.effect.sit_taller_reparacion.default", result.MessageKey);
            CollectionAssert.AreEqual(new[] { playerName }, result.MessageArguments);
            CommonspolyLocalization.SetLocale("en", false);
            var rendered = CommonspolySessionStatusText.Localize(result.MessageKey, result.MessageArguments, result.Message);
            StringAssert.Contains(playerName + " learned to repair", rendered);
            StringAssert.Contains("Wellbeing", rendered);
        }
    }
}
