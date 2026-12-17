#if UNITY_EDITOR
using System.Collections.Generic;
using Commonspoly.Core.Data;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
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
        public void SessionStatusText_LocalizesDynamicGameplayNarratives()
        {
            const string resourceMessage =
                "Mara transformó \"Parque\" en Bien Común por 3 Bienestar. (+1 Legitimidad: Agitación Cultural)";
            const string donationMessage =
                "Sol donó 2 Bienestar a Luna en Crowdfunding (+4 Legitimidad, +1 Reputación Vecinal).";
            const string movementMessage =
                "Movimiento resuelto; falta aplicar el efecto de la casilla y avanzar el turno. Dado: 4 · destino: 13.";
            const string tragedyMessage = "La Tragedia privatizó 2 bienes seleccionados.";
            const string voteMessage =
                "Sofía (TRUSTED · confianza 82%, peso 1.5x) votó in-situ (+2 Bienestar, +3 Legitimidad, +2 Reputación Vecinal · quórum 1.50/2.0). ¡Quórum alcanzado! Se consolidó un nuevo Bien Común.";

            CommonspolyLocalization.SetLocale("es", false);
            Assert.AreEqual(resourceMessage, CommonspolySessionStatusText.Localize(resourceMessage));
            Assert.AreEqual(donationMessage, CommonspolySessionStatusText.Localize(donationMessage));
            Assert.AreEqual(tragedyMessage, CommonspolySessionStatusText.Localize(tragedyMessage));

            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual(
                "Mara transformed \"Parque\" into Common Good for 3 Wellbeing. (+1 Legitimacy: Cultural Agitation)",
                CommonspolySessionStatusText.Localize(resourceMessage));
            Assert.AreEqual(
                "Sol donated 2 Wellbeing to Luna through Crowdfunding (+4 Legitimacy, +1 Neighborhood Reputation).",
                CommonspolySessionStatusText.Localize(donationMessage));
            Assert.AreEqual(
                "Movement resolved; the tile effect and turn advancement are still pending. · die: 4 · destination: 13",
                CommonspolySessionStatusText.Localize(movementMessage));
            Assert.AreEqual(
                "Mara transformed Parque into a Public Good for 2 Wellbeing.",
                CommonspolySessionStatusText.Localize("Mara transformó Parque en bien público por 2 Bienestar."));
            Assert.AreEqual(
                "Carolina remains detained (2 rounds left) and loses this turn. No tile was found at the current position.",
                CommonspolySessionStatusText.Localize(
                    "Carolina continúa detenido (2 rondas restantes); pierde este turno. No se encontró una casilla para la posición actual."));
            Assert.AreEqual("The Tragedy of the Commons privatized 2 selected goods.",
                CommonspolySessionStatusText.Localize(tragedyMessage));
            Assert.AreEqual(
                "Sofía (TRUSTED · 82% trust, 1.5x weight) voted in person (+2 Wellbeing, +3 Legitimacy, +2 Neighborhood Reputation · quorum 1.50/2.0). Quorum reached! A new Common Good was established.",
                CommonspolySessionStatusText.Localize(voteMessage));
        }

        [Test]
        public void NetworkErrorText_MapsKnownCodesAndHidesUnknownBackendDetails()
        {
            CommonspolyLocalization.SetLocale("es", false);
            Assert.AreEqual("La sala está completa.", CommonspolyNetworkErrorText.ToPlayerMessage("ROOM_FULL"));
            Assert.AreEqual("No se pudo conectar con la sala. Comprobá tu conexión e intentá nuevamente.", CommonspolyNetworkErrorText.ToPlayerMessage("NOT_CONNECTED"));
            Assert.AreEqual("No se pudo completar la operación. Revisá tu conexión e intentá nuevamente.", CommonspolyNetworkErrorText.ToPlayerMessage("UNRECOGNIZED_BACKEND_SECRET: private detail"));
            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual("The room is full.", CommonspolyNetworkErrorText.ToPlayerMessage("ROOM_FULL"));
            Assert.AreEqual("The operation could not be completed. Check your connection and try again.", CommonspolyNetworkErrorText.ToPlayerMessage("UNRECOGNIZED_BACKEND_SECRET"));
        }
        [Test]
        public void HudEnumCatalogs_CoverEveryValueUsedByTheRuntimePresentation()
        {
            var keys = new[]
            {
                "hud.mode.value.Solo", "hud.mode.value.LocalMultiplayer", "hud.mode.value.OnlineMultiplayer",
                "hud.difficulty.value.MadMax", "hud.difficulty.value.InTransition", "hud.difficulty.value.Comunlandia",
                "hud.rules.value.Official", "hud.rules.value.Expanded",
                "hud.result.value.None", "hud.result.value.Victory", "hud.result.value.Draw", "hud.result.value.Defeat",
                "hud.controller.value.Human", "hud.controller.value.Bot",
                "hud.good_type.value.Health", "hud.good_type.value.Urban", "hud.good_type.value.Knowledge", "hud.good_type.value.Environment",
                "hud.phase.value.Title", "hud.phase.value.Setup", "hud.phase.value.DiceRolling",
                "hud.phase.value.MoveAnimating", "hud.phase.value.AgoraCouncil", "hud.phase.value.SpeculatorTurn",
                "hud.phase.player_turn", "hud.phase.tile_decision", "hud.phase.global_card",
                "hud.phase.round_transition", "hud.phase.game_over"
            };

            foreach (var locale in new[] { "es", "en" })
            {
                CommonspolyLocalization.SetLocale(locale, false);
                foreach (var key in keys)
                {
                    var value = CommonspolyLocalization.Get(key, null);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value),
                        "Missing " + locale + " runtime HUD enum/phase translation: " + key);
                    Assert.AreNotEqual(key, value,
                        "Runtime HUD enum/phase key leaked into " + locale + " UI: " + key);
                }
            }

            // These are canonical character names, not translatable enum labels.
            var roster = OfficialCharacterCatalog.CreateCharacters();
            Assert.AreEqual(OfficialCharacterCatalog.ExpectedCharacterCount, roster.Count);
            CollectionAssert.AreEqual(
                new[] { "carolina", "chelsea", "matsuko", "moha", "prafulla", "temple", "whina", "yayo" },
                roster.ConvertAll(player => player.Id));
            CollectionAssert.AreEqual(
                new[] { "Carolina", "Chelsea", "Matsuko", "Moha", "Prafulla", "Temple", "Whina", "Yayo" },
                roster.ConvertAll(player => player.Name));

            Assert.AreEqual(OfficialCharacterCatalog.ExpectedCharacterCount, CommonspolyCharacterText.EnglishBonusCount);
            CommonspolyLocalization.SetLocale("en", false);
            foreach (var player in roster)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyCharacterText.BonusTitle(player)),
                    "Missing English bonus title for " + player.Id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyCharacterText.BonusShortLabel(player)),
                    "Missing English bonus summary for " + player.Id);
                Assert.IsFalse(CommonspolyCharacterText.BonusTitle(player).StartsWith("character."),
                    "Raw character localization key leaked for " + player.Id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyCharacterText.Biography(player)),
                    "Missing English biography for " + player.Id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(CommonspolyCharacterText.BonusDescription(player)),
                    "Missing English bonus description for " + player.Id);
            }

            CommonspolyLocalization.SetLocale("es", false);
            foreach (var player in roster)
            {
                Assert.AreEqual(player.UniqueBonusTitle, CommonspolyCharacterText.BonusTitle(player));
                Assert.AreEqual(player.UniqueBonusShortLabel, CommonspolyCharacterText.BonusShortLabel(player));
                Assert.AreEqual(player.Bio, CommonspolyCharacterText.Biography(player));
                Assert.AreEqual(player.UniqueBonusDescription, CommonspolyCharacterText.BonusDescription(player));
            }
        }
        [Test]
        public void NeighborhoodVoteOutcome_UsesLocalizedReputationTierAndNonQuorumMessage()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 20261215u,
                PlayerCount = 4,
                SpeculatorCount = 0,
                Mode = GameMode.Solo
            });
            state.ActivePlayer.Position = 4;
            state.NeighborhoodDecision = NeighborhoodDecisionRules.Create(state);

            var result = NeighborhoodDecisionRules.CastCurrentPlayerVote(state);

            Assert.IsTrue(result.Success);
            Assert.AreEqual("game.neighborhood.vote", result.MessageKey);
            Assert.AreEqual("NEUTRAL", result.MessageArguments[1]);

            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual(
                result.State.ActivePlayer.Name +
                " (Neutral · 65% trust, 1x weight) voted in person (+2 Wellbeing, +2 Legitimacy, +2 Neighborhood Reputation · quorum 1.00/2.0).",
                CommonspolySessionStatusText.Localize(result.MessageKey, result.MessageArguments, result.Message));
        }

        [Test]
        public void NeighborhoodVoteOutcome_UsesSeparateLocalizedQuorumMessage()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 20261216u,
                PlayerCount = 4,
                SpeculatorCount = 0,
                Mode = GameMode.Solo
            });
            state.ActivePlayer.Position = 4;
            state.ActivePlayer.NeighborhoodReputation = 10;
            state.NeighborhoodDecision = NeighborhoodDecisionRules.Create(state);

            var result = NeighborhoodDecisionRules.CastCurrentPlayerVote(state);

            Assert.IsTrue(result.Success);
            Assert.IsTrue(result.QuorumReached);
            Assert.AreEqual("game.neighborhood.vote.quorum", result.MessageKey);
            Assert.AreEqual("EXEMPLARY", result.MessageArguments[1]);

            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual(
                result.State.ActivePlayer.Name +
                " (Exemplary · 95% trust, 2x weight) voted in person (+2 Wellbeing, +3 Legitimacy, +2 Neighborhood Reputation · quorum 2.00/2.0). Quorum reached! A new Common Good was established.",
                CommonspolySessionStatusText.Localize(result.MessageKey, result.MessageArguments, result.Message));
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
        public void BuiltInCatalogs_LocalizeDynamicHistoryAndResultFallbackTemplates()
        {
            CommonspolyLocalization.SetLocale("es", false);
            Assert.AreEqual("Ronda 7", CommonspolyLocalization.Format("history.entry.round", "Ronda {0}", 7));
            Assert.AreEqual("Parque · PRIVADO → COMÚN.",
                CommonspolyLocalization.Format("history.good.transformed.detail", "{0} · {1} → {2}.",
                    "Parque", "PRIVADO", "COMÚN"));
            Assert.AreEqual("El resultado de la partida no tiene una explicación disponible.",
                CommonspolyLocalization.Get("hud.result.details.unavailable"));

            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual("Round 7", CommonspolyLocalization.Format("history.entry.round", "Round {0}", 7));
            Assert.AreEqual("Park · PRIVATE → COMMON.",
                CommonspolyLocalization.Format("history.good.transformed.detail", "{0} · {1} → {2}.",
                    "Park", "PRIVATE", "COMMON"));
            Assert.AreEqual("No explanation is available for this match result.",
                CommonspolyLocalization.Get("hud.result.details.unavailable"));
        }

        [Test]
        public void HudDynamicTemplates_AreLocalizedInSpanishAndEnglish()
        {
            CommonspolyLocalization.SetLocale("es", false);
            Assert.AreEqual("Casilla 5", CommonspolyLocalization.Format("hud.player.tile", "Casilla {0}", 5));
            Assert.AreEqual("Detenida (2 turnos)",
                CommonspolyLocalization.Format("hud.player.detained.rounds", "Detenida ({0} turnos)", 2));
            Assert.AreEqual("Sol rescata a Luna · 3 Bienestar",
                CommonspolyLocalization.Format("action.rescue.target", "{0} rescata a {1} · {2} Bienestar", "Sol", "Luna", 3));
            Assert.AreEqual("Seleccioná exactamente 3 bienes. Elegidos: 1 / 3",
                CommonspolyLocalization.Format("action.tragedy.progress",
                    "Seleccioná exactamente {0} bienes. Elegidos: {1} / {2}", 3, 1, 3));
            Assert.AreEqual("Referéndum de Asignación de Espacios Vecinales",
                CommonspolyLocalization.Get("decision.nd_referendum.title"));

            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual("Tile 5", CommonspolyLocalization.Format("hud.player.tile", "Tile {0}", 5));
            Assert.AreEqual("Detained (2 turns)",
                CommonspolyLocalization.Format("hud.player.detained.rounds", "Detained ({0} turns)", 2));
            Assert.AreEqual("Sol rescues Luna · 3 Wellbeing",
                CommonspolyLocalization.Format("action.rescue.target", "{0} rescues {1} · {2} Wellbeing", "Sol", "Luna", 3));
            Assert.AreEqual("Select exactly 3 goods. Selected: 1 / 3",
                CommonspolyLocalization.Format("action.tragedy.progress",
                    "Select exactly {0} goods. Selected: {1} / {2}", 3, 1, 3));
            Assert.AreEqual("Neighborhood Space Allocation Referendum",
                CommonspolyLocalization.Get("decision.nd_referendum.title"));
            Assert.AreEqual("Round", CommonspolyLocalization.Get("history.entry.round.prefix"));
        }

        [Test]
        public void SessionStatusText_LocalizesSessionAndCommonRuleMessages()
        {
            CommonspolyLocalization.SetLocale("es", false);
            Assert.AreEqual("Partida pausada localmente.",
                CommonspolySessionStatusText.Localize("Partida pausada localmente."));
            Assert.AreEqual("No hay partida cargada.",
                CommonspolySessionStatusText.Localize("No hay partida cargada."));
            Assert.AreEqual("El anfitrión rechazó la acción.",
                CommonspolySessionStatusText.Localize("El anfitrión rechazó la acción: PERMISSION_DENIED"));

            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual("Game paused locally.",
                CommonspolySessionStatusText.Localize("Partida pausada localmente."));
            Assert.AreEqual("No game is loaded.",
                CommonspolySessionStatusText.Localize("No hay partida cargada."));
            Assert.AreEqual("There is not enough Wellbeing to deprivatize this good.",
                CommonspolySessionStatusText.Localize("No hay suficiente Bienestar para desprivatizar este bien."));
            Assert.AreEqual("The host rejected the action.",
                CommonspolySessionStatusText.Localize("El anfitrión rechazó la acción: PERMISSION_DENIED"));
            Assert.AreEqual("Unmapped rule status",
                CommonspolySessionStatusText.Localize("Unmapped rule status"));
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
        public void BuiltInPresentationCatalogs_CoverEveryLiteralHudMenuAndLobbyKey()
        {
            var keys = new[]
            {
                "action.agora_assembly",
                "action.agora_assembly.description",
                "action.apply_global_card",
                "action.bureaucracy",
                "action.bureaucracy.description",
                "action.call_neighborhood_referendum",
                "action.cast_vote",
                "action.commonize",
                "action.community_turn",
                "action.community_turn.description",
                "action.confirm_collective_privatization",
                "action.contribution",
                "action.crowdfunding",
                "action.crowdfunding.description",
                "action.neighborhood_vote",
                "action.neighborhood_vote.description",
                "action.pass",
                "action.resolve_situation",
                "action.resource_decision",
                "action.resource_decision.description",
                "action.roll_dice",
                "action.skip_rescue",
                "action.solidarity_rescue",
                "action.solidarity_rescue.description",
                "action.stay_agora",
                "action.tragedy",
                "action.tragedy.select_exactly",
                "action.tragedy.selected",
                "action.vote_at_polling_station",
                "action.your_turn",
                "action.your_turn.description",
                "history.good.transformed",
                "history.match.started",
                "history.round.new",
                "hud.active_player",
                "hud.agora",
                "hud.collective_legitimacy",
                "hud.common",
                "hud.commoning",
                "hud.community",
                "hud.controls.desktop",
                "hud.cooperative_game",
                "hud.current_turn",
                "hud.decision.agora",
                "hud.decision.bureaucracy",
                "hud.decision.crowdfunding",
                "hud.decision.global",
                "hud.decision.neighborhood_vote",
                "hud.decision.prepare_move",
                "hud.decision.rescue",
                "hud.decision.resource",
                "hud.decision.situation",
                "hud.decision.tragedy",
                "hud.decision_center",
                "hud.decisions",
                "hud.detained",
                "hud.detained_status",
                "hud.difficulty",
                "hud.game_over",
                "hud.good_state.common",
                "hud.good_state.private",
                "hud.good_state.public",
                "hud.goods_commoning",
                "hud.guide",
                "hud.help",
                "hud.history",
                "hud.history.close",
                "hud.history.empty",
                "hud.history.title",
                "hud.impact",
                "hud.in_agora",
                "hud.legitimacy",
                "hud.main_menu",
                "hud.metric.legitimacy.short",
                "hud.metric.reputation.short",
                "hud.metric.wellbeing.short",
                "hud.mode",
                "hud.neighborhood_quorum",
                "hud.next",
                "hud.participants",
                "hud.pause",
                "hud.pause.description",
                "hud.pause.title",
                "hud.phase.game_over",
                "hud.phase.global_card",
                "hud.phase.player_turn",
                "hud.phase.round_transition",
                "hud.phase.tile_decision",
                "hud.previous",
                "hud.private",
                "hud.public",
                "hud.reputation",
                "hud.result.details.draw",
                "hud.result.details.victory",
                "hud.resume",
                "hud.round",
                "hud.rules",
                "hud.speculators",
                "hud.stats.care",
                "hud.stats.occupy",
                "hud.stats.regenerate",
                "hud.stats.share",
                "hud.tile",
                "hud.votes_cast",
                "hud.wellbeing",
                "lobby.account",
                "lobby.alias",
                "lobby.character",
                "lobby.code",
                "lobby.connect_prompt",
                "lobby.create",
                "lobby.current",
                "lobby.description",
                "lobby.difficulty",
                "lobby.disconnected",
                "lobby.email",
                "lobby.join",
                "lobby.join.title",
                "lobby.launch",
                "lobby.leave",
                "lobby.login",
                "lobby.not_in_room",
                "lobby.participant",
                "lobby.password",
                "lobby.public",
                "lobby.ready",
                "lobby.refresh",
                "lobby.room.join",
                "lobby.rooms",
                "lobby.rooms.empty",
                "lobby.status.auth_session_missing",
                "lobby.status.authenticating",
                "lobby.status.bridge_missing",
                "lobby.status.character",
                "lobby.status.configure_transport",
                "lobby.status.connected",
                "lobby.status.connecting",
                "lobby.status.create_sent",
                "lobby.status.disconnected",
                "lobby.status.failed",
                "lobby.status.in_game",
                "lobby.status.launch_sent",
                "lobby.status.left",
                "lobby.status.login_required",
                "lobby.status.match_finished",
                "lobby.status.not_ready",
                "lobby.status.ready",
                "lobby.status.reconnecting",
                "lobby.status.refreshing",
                "lobby.status.searching",
                "lobby.status.session_missing",
                "lobby.status.started",
                "lobby.status.transport_missing",
                "lobby.status.waiting_players",
                "lobby.title",
                "lobby.verified",
                "menu.choose_mode",
                "menu.difficulty",
                "menu.difficulty.value.commonland",
                "menu.difficulty.value.madmax",
                "menu.difficulty.value.transition",
                "menu.error",
                "menu.language",
                "menu.local",
                "menu.local.description",
                "menu.online",
                "menu.online.firebase",
                "menu.online.unavailable",
                "menu.players",
                "menu.players.tooltip",
                "menu.setup",
                "menu.solo",
                "menu.solo.description",
                "menu.start.online",
                "menu.start.solo",
                "menu.status",
                "menu.subtitle",
                "ui.accessibility",
                "ui.close_help",
                "ui.disabled",
                "ui.enabled",
                "ui.high_contrast",
                "ui.text_size.decrease",
                "ui.text_size.increase"
            };

            foreach (var locale in new[] { "es", "en" })
            {
                CommonspolyLocalization.SetLocale(locale, false);
                foreach (var key in keys)
                {
                    var value = CommonspolyLocalization.Get(key, null);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value),
                        "Missing " + locale + " presentation translation: " + key);
                    Assert.AreNotEqual(key, value,
                        "Presentation key leaked into " + locale + " UI: " + key);
                }
            }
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
            Assert.AreEqual(44, CardCatalog.GlobalCards.Count + CardCatalog.SituationCards.Count);

            foreach (var card in CardCatalog.GlobalCards)
            {
                Assert.IsTrue(CommonspolyCardText.HasEnglishTranslation(card.Id, "title"),
                    "Missing English global-card title: " + card.Id);
                Assert.IsTrue(CommonspolyCardText.HasEnglishTranslation(card.Id, "description"),
                    "Missing English global-card description: " + card.Id);
                Assert.AreEqual(2, CommonspolyCardText.EnglishFieldCount(card.Id), card.Id);
                Assert.IsNotEmpty(CommonspolyCardText.Get(card.Id, "title", card.Title, true), card.Id);
                Assert.IsNotEmpty(CommonspolyCardText.Get(card.Id, "description", card.Description, true), card.Id);
            }

            foreach (var card in CardCatalog.SituationCards)
            {
                Assert.IsTrue(CommonspolyCardText.HasEnglishTranslation(card.Id, "title"),
                    "Missing English situation-card title: " + card.Id);
                Assert.IsTrue(CommonspolyCardText.HasEnglishTranslation(card.Id, "description"),
                    "Missing English situation-card description: " + card.Id);
                Assert.IsTrue(CommonspolyCardText.HasEnglishTranslation(card.Id, "impact"),
                    "Missing English situation-card impact: " + card.Id);
                Assert.AreEqual(3, CommonspolyCardText.EnglishFieldCount(card.Id), card.Id);
                Assert.IsNotEmpty(CommonspolyCardText.Get(card.Id, "title", card.Title, true), card.Id);
                Assert.IsNotEmpty(CommonspolyCardText.Get(card.Id, "description", card.Description, true), card.Id);
                Assert.IsNotEmpty(CommonspolyCardText.Get(card.Id, "impact", card.ImpactText, true), card.Id);
            }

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
