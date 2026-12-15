#if UNITY_EDITOR
using System.Collections.Generic;
using Commonspoly.Core.Data;
using Commonspoly.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Commonspoly.Tests
{
    /// <summary>
    /// Regression tests for locale resolution and catalog extension.
    /// These tests validate presentation lookup only; they do not alter Core rules.
    /// </summary>
    public sealed class CommonspolyLocalizationTests
    {
        private const string PreferenceKey = "commonspoly.locale";
        private bool _hadSavedLocale;
        private string _savedLocale;
        private string _previousLocale;

        [SetUp]
        public void SetUp()
        {
            _hadSavedLocale = PlayerPrefs.HasKey(PreferenceKey);
            _savedLocale = PlayerPrefs.GetString(PreferenceKey, string.Empty);
            _previousLocale = CommonspolyLocalization.CurrentLocale;
        }

        [TearDown]
        public void TearDown()
        {
            CommonspolyLocalization.SetLocale(_previousLocale, false);
            if (_hadSavedLocale) PlayerPrefs.SetString(PreferenceKey, _savedLocale);
            else PlayerPrefs.DeleteKey(PreferenceKey);
            PlayerPrefs.Save();
        }

        [Test]
        public void BuiltInCatalogs_ContainCoreMenuHudAndAccessibilityKeys()
        {
            CommonspolyLocalization.SetLocale("es", false);
            Assert.AreEqual("Idioma", CommonspolyLocalization.Get("ui.language"));
            Assert.AreEqual("JUGAR SOLO", CommonspolyLocalization.Get("menu.solo"));
            Assert.AreEqual("RONDA", CommonspolyLocalization.Get("hud.round"));
            Assert.AreEqual("Reducir tamaño del texto", CommonspolyLocalization.Get("ui.text_size.decrease"));

            CommonspolyLocalization.SetLocale("en", false);
            Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyLocalization.Get("ui.language")));
            Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyLocalization.Get("menu.solo")));
            Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyLocalization.Get("hud.round")));
            Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyLocalization.Get("ui.text_size.decrease")));
        }

        [Test]
        public void BuiltInCatalogs_IncludeEnvironmentalHistoryAndCardHeadings()
        {
            CommonspolyLocalization.SetLocale("es", false);
            Assert.AreEqual("ACONTECIMIENTO GLOBAL", CommonspolyLocalization.Get("card.global.heading"));
            Assert.AreEqual("CRISIS CRÍTICA", CommonspolyLocalization.Get("environment.crisis.critical"));
            Assert.AreEqual("FIN DE EVENTO CLIMÁTICO", CommonspolyLocalization.Get("history.weather.ended"));
            Assert.AreEqual("Salud", CommonspolyLocalization.Get("good.type.Health"));

            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual("GLOBAL EVENT", CommonspolyLocalization.Get("card.global.heading"));
            Assert.AreEqual("CRITICAL CRISIS", CommonspolyLocalization.Get("environment.crisis.critical"));
            Assert.AreEqual("WEATHER EVENT ENDED", CommonspolyLocalization.Get("history.weather.ended"));
            Assert.AreEqual("Health", CommonspolyLocalization.Get("good.type.Health"));
        }

        [Test]
        public void BuiltInCatalogs_IncludeCentralizedSpanishHudAndActionLabels()
        {
            CommonspolyLocalization.SetLocale("es", false);
            Assert.AreEqual("JUEGO COOPERATIVO", CommonspolyLocalization.Get("hud.cooperative_game"));
            Assert.AreEqual("CONSULTA VECINAL", CommonspolyLocalization.Get("action.neighborhood_vote"));
            Assert.AreEqual("Elegí una acción. También podés usar ESPACIO para lanzar el dado.",
                CommonspolyLocalization.Get("action.your_turn.description"));
            Assert.AreEqual("CRISIS · {0} · {1} turnos", CommonspolyLocalization.Get("hud.atmosphere.crisis"));
            Assert.AreEqual("PARTIDA FINALIZADA", CommonspolyLocalization.Get("hud.phase.game_over"));
            Assert.AreEqual("Ocupación ", CommonspolyLocalization.Get("hud.stats.occupy"));
            Assert.AreEqual("Regeneración ", CommonspolyLocalization.Get("hud.stats.regenerate"));
            Assert.AreEqual("Públicos ", CommonspolyLocalization.Get("hud.public"));
            Assert.AreEqual(" bienes. Elegidos: ", CommonspolyLocalization.Get("action.tragedy.selected"));

            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual("COOPERATIVE GAME", CommonspolyLocalization.Get("hud.cooperative_game"));
            Assert.AreEqual("NEIGHBORHOOD POLL", CommonspolyLocalization.Get("action.neighborhood_vote"));
        }

        [Test]
        public void Resolver_UsesExactLocaleThenParentThenSpanish()
        {
            CommonspolyLocalization.RegisterCatalog("qa", new Dictionary<string, string>
            {
                { "qa.exact", "exact" },
                { "qa.parent", "parent" }
            });
            CommonspolyLocalization.RegisterCatalog("qa-XY", new Dictionary<string, string>
            {
                { "qa.exact", "regional" }
            });

            CommonspolyLocalization.SetLocale("qa-XY", false);
            Assert.AreEqual("regional", CommonspolyLocalization.Get("qa.exact"));
            Assert.AreEqual("parent", CommonspolyLocalization.Get("qa.parent"));
            Assert.AreEqual("Idioma", CommonspolyLocalization.Get("ui.language"));
        }

        [Test]
        public void Resolver_UsesCallerFallbackThenKeyWhenCatalogsMiss()
        {
            CommonspolyLocalization.SetLocale("zz-ZZ", false);
            Assert.AreEqual("custom fallback", CommonspolyLocalization.Get("qa.not.present", "custom fallback"));
            Assert.AreEqual("qa.not.present", CommonspolyLocalization.Get("qa.not.present"));
        }

        [Test]
        public void LocaleTags_NormalizeUnderscoreAndExposeRightToLeftMetadata()
        {
            CommonspolyLocalization.SetLocale("ar_EG", false);
            Assert.AreEqual("ar-EG", CommonspolyLocalization.CurrentLocale);
            Assert.IsTrue(CommonspolyLocalization.IsRightToLeft);

            CommonspolyLocalization.SetLocale("es_AR", false);
            Assert.AreEqual("es-AR", CommonspolyLocalization.CurrentLocale);
            Assert.IsFalse(CommonspolyLocalization.IsRightToLeft);
        }

        [Test]
        public void EnglishBoardPresentation_CoversAllFiftySevenTiles()
        {
            var tiles = BoardTileCatalog.CreateInitialTiles();
            Assert.AreEqual(BoardTileCatalog.ExpectedNodeCount, tiles.Count);

            CommonspolyLocalization.SetLocale("en", false);
            foreach (var tile in tiles)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyBoardText.Name(tile)),
                    "Missing English board name for " + tile.Code);
                Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyBoardText.Description(tile)),
                    "Missing English board description for " + tile.Code);
            }

            var start = tiles.Find(tile => tile.Code == "SALIDA");
            Assert.AreEqual("START", CommonspolyBoardText.Name(start));
            Assert.AreEqual("Starting point for all Characters and Speculators.",
                CommonspolyBoardText.Description(start));

            var commons = tiles.Find(tile => tile.Code == "COOPERATIVA");
            Assert.AreEqual("Cooperative", CommonspolyBoardText.Name(commons));
            Assert.That(CommonspolyBoardText.Description(commons), Does.Contain("Inalienable Common Good"));
        }

        [Test]
        public void BuiltInTutorialCatalogs_ContainAllSevenSectionsInSpanishAndEnglish()
        {
            for (var page = 1; page <= 7; page++)
            {
                var titleKey = "tutorial." + page + ".title";
                var bodyKey = "tutorial." + page + ".body";

                CommonspolyLocalization.SetLocale("es", false);
                Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyLocalization.Get(titleKey)),
                    "Missing Spanish tutorial title: " + titleKey);
                Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyLocalization.Get(bodyKey)),
                    "Missing Spanish tutorial body: " + bodyKey);

                CommonspolyLocalization.SetLocale("en", false);
                Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyLocalization.Get(titleKey)),
                    "Missing English tutorial title: " + titleKey);
                Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyLocalization.Get(bodyKey)),
                    "Missing English tutorial body: " + bodyKey);
            }

            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual("COLLECTIVE GOAL", CommonspolyLocalization.Get("tutorial.1.title"));
            Assert.AreEqual("IN-GAME HELP", CommonspolyLocalization.Get("tutorial.7.title"));
        }

        [Test]
        public void EnglishCardPresentation_HasExpectedCoverageForGlobalAndSituationCards()
        {
            Assert.AreEqual(44, CommonspolyCardText.TranslationCount);
            Assert.IsTrue(CommonspolyCardText.HasEnglishTranslation("g_clima", "title"));
            Assert.IsTrue(CommonspolyCardText.HasEnglishTranslation("g_clima", "description"));
            Assert.AreEqual(2, CommonspolyCardText.EnglishFieldCount("g_clima"));
            Assert.IsTrue(CommonspolyCardText.HasEnglishTranslation("sit_apoyo_mutuo", "title"));
            Assert.IsTrue(CommonspolyCardText.HasEnglishTranslation("sit_apoyo_mutuo", "description"));
            Assert.IsTrue(CommonspolyCardText.HasEnglishTranslation("sit_apoyo_mutuo", "impact"));
            Assert.AreEqual(3, CommonspolyCardText.EnglishFieldCount("sit_apoyo_mutuo"));
            Assert.IsFalse(CommonspolyCardText.HasEnglishTranslation("missing_card", "title"));
        }

        [Test]
        public void EnvironmentalUiFormat_UsesLocaleCatalogAndCulture()
        {
            CommonspolyLocalization.RegisterCatalog("en-GB", new Dictionary<string, string>
            {
                { "qa.environment.summary", "Affected: {0} · remaining: {1:N0}" }
            });
            CommonspolyLocalization.SetLocale("en-GB", false);

            var formatted = CommonspolyEnvironmentalText.UiFormat(
                "qa.environment.summary",
                "Afectados: {0} · restantes: {1:N0}",
                "Affected: {0} · remaining: {1:N0}",
                "goods", 1250);

            Assert.That(formatted, Does.Contain("Affected: goods"));
            Assert.That(formatted, Does.Contain("1,250"));
        }

        [Test]
        public void SetLocale_PersistsWhenRequestedAndCanBeUsedWithoutPersistence()
        {
            CommonspolyLocalization.SetLocale("en", true);
            Assert.AreEqual("en", PlayerPrefs.GetString(PreferenceKey));

            CommonspolyLocalization.SetLocale("es", false);
            Assert.AreEqual("en", PlayerPrefs.GetString(PreferenceKey));
        }

        [Test]
        public void SetLocale_PersistsAlreadyActiveLocaleWhenRequested()
        {
            PlayerPrefs.DeleteKey(PreferenceKey);
            var activeLocale = CommonspolyLocalization.CurrentLocale;

            CommonspolyLocalization.SetLocale(activeLocale, true);

            Assert.AreEqual(activeLocale, PlayerPrefs.GetString(PreferenceKey));
        }

        [Test]
        public void Format_UsesCurrentLocaleCulture()
        {
            CommonspolyLocalization.RegisterCatalog("fr-FR", new Dictionary<string, string>
            {
                { "qa.number", "Valeur : {0:N1}" }
            });
            CommonspolyLocalization.SetLocale("fr-FR", false);
            var formatted = CommonspolyLocalization.Format("qa.number", "Value: {0:N1}", 1234.5);
            Assert.That(formatted, Does.Contain("1"));
            Assert.That(formatted, Does.Contain("234"));
            Assert.That(formatted, Does.Contain("5"));
        }
    }
}
#endif
