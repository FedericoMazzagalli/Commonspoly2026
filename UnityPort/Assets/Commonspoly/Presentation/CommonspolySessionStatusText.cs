using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;

namespace Commonspoly.Presentation
{
    /// <summary>
    /// Localizes session-owned status messages without coupling Core rules to UI catalogs.
    /// Unmapped Core rule messages retain their source text until migrated to stable keys.
    /// </summary>
    public static class CommonspolySessionStatusText
    {
        private static readonly Dictionary<string, string> ExactKeys =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "Partida preparada.", "session.status.prepared" },
                { "Partida pausada localmente.", "session.status.paused" },
                { "Partida reanudada.", "session.status.resumed" },
                { "Preparando partida online; esperando confirmación del servidor.", "session.status.online_preparing" },
                { "Partida online iniciada.", "session.status.online_started" },
                { "No se pudo iniciar la partida online. La sala sigue en espera.", "session.status.online_start_failed" },
                { "Llegaste a una urna vecinal. Tu reputación determina el peso de tu voto.", "session.status.polling_station" },
                { "Referéndum vecinal convocado. Las urnas habilitadas son las casillas 4, 14, 24 y 31.", "session.status.referendum_created" },
                { "El anfitrión aceptó la acción. Sincronizando el tablero…", "session.status.host_syncing" },
                { "El anfitrión confirmó la acción.", "session.status.host_confirmed" },
                { "La acción anterior sigue pendiente de confirmación del anfitrión.", "session.status.action_pending" },
                { "No está conectado el puente de red de esta partida.", "session.status.network_bridge_missing" },
                { "Acción enviada al anfitrión. Esperando confirmación…", "session.status.action_sent" },
                { "No se recibió un resultado de turno.", "session.status.no_turn_result" },
                { "No hay partida cargada.", "session.status.no_game" },
                { "Ya hay una carta global pendiente.", "session.status.global_card_pending" },
                { "Carta global robada; pendiente de aplicar.", "session.status.global_card_drawn" },
                { "No hay una carta global pendiente.", "session.status.no_global_card" },
                { "No hay participante activo.", "session.status.no_active_player" },
                { "Ya hay una carta de situación pendiente.", "session.status.situation_card_pending" },
                { "Carta de situación robada; pendiente de resolución.", "session.status.situation_card_drawn" },
                { "No hay una carta de situación pendiente.", "session.status.no_situation_card" },
                { "Faltan jugadores, especuladores o tablero.", "session.status.state_incomplete" },
                { "No corresponde ejecutar el turno de especuladores.", "session.status.invalid_speculator_turn" },
                { "El participante entró al Ágora Central; falta resolver la asamblea.", "session.status.entered_agora" },
                { "Movimiento resuelto; falta aplicar el efecto de la casilla y avanzar el turno.", "session.status.movement_resolved" },
                { "No hay una decisión de casilla pendiente.", "session.status.no_tile_decision" },
                { "La casilla actual no es un bien transformable.", "session.status.not_transformable" },
                { "El bien ya está en estado Común.", "session.status.already_common" },
                { "No hay suficiente Bienestar para desprivatizar este bien.", "session.status.insufficient_wellbeing" },
                { "Decisión de pasar registrada.", "session.status.pass_registered" },
                { "No hay un referéndum vecinal convocado.", "session.status.no_referendum" },
                { "Para votar debes estar en una casilla de urna habilitada (4, 14, 24 o 31).", "session.status.not_at_polling_station" },
                { "Este participante ya emitió su voto en el referéndum.", "session.status.already_voted" },
                { "No se encontró una casilla para la posición actual.", "session.status.no_landing_tile" },
                { "La asamblea debe consensuar hasta tres bienes comunes para privatizar.", "session.status.tragedy_consensus" },
                { "La selección de bienes no puede ser nula.", "session.status.null_tragedy_selection" },
                { "El participante no está resolviendo la Tragedia de los Comunes.", "session.status.not_on_tragedy_tile" },
                { "No quedan bienes comunes elegibles para privatizar.", "session.status.no_tragedy_targets" }
            };

        /// <summary>Localizes one structured event notice emitted by the Core turn rules.</summary>
        public static string LocalizeNotice(RuleMessage notice)
        {
            if (notice == null || string.IsNullOrWhiteSpace(notice.MessageKey))
                return string.Empty;

            var args = notice.MessageArguments ?? new string[0];
            string template;
            object[] values;
            DynamicWeatherEventKind weatherKind;
            switch (notice.MessageKey)
            {
                case "game.crisis.started":
                    if (args.Length < 3) return string.Empty;
                    template = CommonspolyLocalization.Get(
                        notice.MessageKey, "Nueva crisis: {0}. Duración: {1} turnos.");
                    values = new object[]
                    {
                        CommonspolyEnvironmentalText.CrisisTitle(args[0], args[1]),
                        args[2]
                    };
                    break;

                case "game.crisis.ended":
                    if (args.Length < 2) return string.Empty;
                    template = CommonspolyLocalization.Get(
                        notice.MessageKey, "Finalizó la crisis: {0}.");
                    values = new object[]
                    {
                        CommonspolyEnvironmentalText.CrisisTitle(args[0], args[1])
                    };
                    break;

                case "game.weather.started":
                {
                    if (args.Length < 6) return string.Empty;
                    if (!Enum.TryParse(args[0], true, out weatherKind))
                        return string.Empty;
                    var affectedNames = new List<string>();
                    foreach (var id in (args[2] ?? string.Empty).Split(
                        new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        int tileId;
                        if (int.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out tileId))
                            affectedNames.Add(CommonspolyBoardText.NameById(tileId));
                    }
                    var affected = affectedNames.Count == 0
                        ? CommonspolyEnvironmentalText.Ui(
                            "environment.tiles.none", "sin casillas asignadas", "no tiles assigned")
                        : string.Join(", ", affectedNames.ToArray());
                    template = CommonspolyLocalization.Get(
                        notice.MessageKey,
                        "Nuevo evento climático: {0} · afecta {1} durante {2} turnos (variación de coste {3}; rendimiento {4}).");
                    values = new object[]
                    {
                        CommonspolyEnvironmentalText.WeatherTitle(weatherKind, args[1]),
                        affected,
                        args[3],
                        args[4],
                        args[5]
                    };
                    break;
                }

                case "game.weather.situation.favorable":
                case "game.weather.situation.adverse.resilience":
                case "game.weather.situation.adverse.mitigated":
                {
                    if (args.Length < 3) return string.Empty;
                    var weatherName = LocalizeWeatherContext(args);
                    if (string.IsNullOrWhiteSpace(weatherName)) return string.Empty;
                    var fallback = notice.MessageKey == "game.weather.situation.favorable"
                        ? "Clima óptimo ({0}): bonificación de éxito +1 recurso."
                        : notice.MessageKey == "game.weather.situation.adverse.resilience"
                            ? "Clima adverso ({0}): superado con resiliencia vecinal."
                            : "Clima adverso ({0}): desafío superado con mitigación parcial.";
                    template = CommonspolyLocalization.Get(notice.MessageKey, fallback);
                    values = new object[] { weatherName };
                    break;
                }

                case "game.turn.next_player":
                    if (args.Length < 1) return string.Empty;
                    template = CommonspolyLocalization.Get(notice.MessageKey, "Turno de {0}.");
                    values = new object[] { args[0] };
                    break;

                case "game.speculators.turn.rescue_pending":
                case "game.speculators.turn.round_ready":
                    if (args.Length < 1) return string.Empty;
                    template = CommonspolyLocalization.Get(
                        notice.MessageKey,
                        notice.MessageKey == "game.speculators.turn.rescue_pending"
                            ? "Turno de especuladores finalizado con {0} acciones; hay que decidir si rescatar a la persona detenida."
                            : "Turno de especuladores finalizado con {0} acciones; la ronda puede avanzar.");
                    values = new object[] { args[0] };
                    break;

                case "game.weather.ended":
                {
                    if (args.Length < 2) return string.Empty;
                    if (!Enum.TryParse(args[0], true, out weatherKind))
                        return string.Empty;
                    template = CommonspolyLocalization.Get(
                        notice.MessageKey, "Finalizó el evento climático: {0}.");
                    values = new object[]
                    {
                        CommonspolyEnvironmentalText.WeatherTitle(weatherKind, args[1])
                    };
                    break;
                }

                default:
                    return string.Empty;
            }

            try
            {
                return string.Format(CommonspolyLocalization.CultureInfoForCurrentLocale(),
                    template, values);
            }
            catch (FormatException)
            {
                return string.Empty;
            }
        }

        private static string LocalizeWeatherContext(string[] arguments)
        {
            if (arguments == null || arguments.Length < 3) return string.Empty;

            if (string.Equals(arguments[0], "event", StringComparison.OrdinalIgnoreCase))
            {
                DynamicWeatherEventKind kind;
                if (!Enum.TryParse(arguments[1], true, out kind)) return string.Empty;
                return CommonspolyEnvironmentalText.WeatherTitle(kind, arguments[2]);
            }

            if (string.Equals(arguments[0], "condition", StringComparison.OrdinalIgnoreCase))
            {
                WeatherType type;
                if (!Enum.TryParse(arguments[1], true, out type)) return string.Empty;
                return CommonspolyEnvironmentalText.WeatherConditionTitle(type);
            }

            return string.Empty;
        }

        public static string Localize(string messageKey, string[] messageArguments, string fallbackMessage)
        {
            if (string.IsNullOrWhiteSpace(messageKey))
                return Localize(fallbackMessage);

            string fallbackTemplate;
            switch (messageKey)
            {
                case "game.card.global.drawn":
                    fallbackTemplate = "Carta global robada; pendiente de aplicar.";
                    break;
                case "game.card.situation.drawn":
                    fallbackTemplate = "Carta de situación robada; pendiente de resolución.";
                    break;
                case "game.resource.commonized":
                    fallbackTemplate = "{0} transformó \"{1}\" en Bien Común por {2} Bienestar.{3}";
                    break;
                case "game.resource.publicized":
                    fallbackTemplate = "{0} transformó \"{1}\" en Bien Público por {2} Bienestar.";
                    break;
                case "game.resource.pass_registered":
                    fallbackTemplate = "Decisión de pasar registrada.";
                    break;
                case "game.crowdfunding.donation":
                    fallbackTemplate = "{0} donó {1} Bienestar a {2} en Crowdfunding (+{3} Legitimidad, +{4} Reputación Vecinal).";
                    break;
                case "game.tragedy.privatized":
                    fallbackTemplate = "La Tragedia privatizó {0} bienes seleccionados.";
                    break;
                case "game.neighborhood.vote":
                    fallbackTemplate = "{0} ({1} · confianza {2}%, peso {3}x) votó in-situ (+2 Bienestar, +{4} Legitimidad, +2 Reputación Vecinal · quórum {5}/{6}).";
                    break;
                case "game.neighborhood.vote.quorum":
                    fallbackTemplate = "{0} ({1} · confianza {2}%, peso {3}x) votó in-situ (+2 Bienestar, +{4} Legitimidad, +2 Reputación Vecinal · quórum {5}/{6}). ¡Quórum alcanzado! Se consolidó un nuevo Bien Común.";
                    break;
                case "game.movement.roll.entered_agora":
                    fallbackTemplate = "El participante entró al Ágora Central; falta resolver la asamblea. Dado: {0} · destino: {1}.";
                    break;
                case "game.movement.roll.resolved":
                    fallbackTemplate = "Movimiento resuelto; falta aplicar el efecto de la casilla y avanzar el turno. Dado: {0} · destino: {1}.";
                    break;
                default:
                    if (messageKey.StartsWith("game.", StringComparison.Ordinal) ||
                        messageKey.StartsWith("session.status.", StringComparison.Ordinal))
                        fallbackTemplate = fallbackMessage ?? string.Empty;
                    else
                        return Localize(fallbackMessage);
                    break;
            }

            var template = CommonspolyLocalization.Get(messageKey, fallbackTemplate);
            var sourceArguments = messageArguments ?? new string[0];
            var arguments = new object[sourceArguments.Length];
            for (var i = 0; i < sourceArguments.Length; i++)
                arguments[i] = sourceArguments[i] ?? string.Empty;

            if ((messageKey == "game.resource.commonized" || messageKey == "game.resource.publicized") &&
                arguments.Length > 1)
            {
                int tileId;
                if (int.TryParse(Convert.ToString(arguments[1], CultureInfo.InvariantCulture),
                    NumberStyles.Integer, CultureInfo.InvariantCulture, out tileId))
                    arguments[1] = CommonspolyBoardText.NameById(tileId);
            }

            if (messageKey == "game.resource.commonized" && arguments.Length > 3)
            {
                var bonusKey = Convert.ToString(arguments[3], CultureInfo.InvariantCulture);
                arguments[3] = string.IsNullOrEmpty(bonusKey)
                    ? string.Empty
                    : CommonspolyLocalization.Get(bonusKey, string.Empty);
            }

            if (messageKey == "game.tile.common_resource" && arguments.Length > 0)
            {
                int tileId;
                if (int.TryParse(Convert.ToString(arguments[0], CultureInfo.InvariantCulture),
                    NumberStyles.Integer, CultureInfo.InvariantCulture, out tileId))
                    arguments[0] = CommonspolyBoardText.NameById(tileId);
            }

            if (messageKey == "game.tile.resource_decision" && arguments.Length > 0)
            {
                var stateId = Convert.ToString(arguments[0], CultureInfo.InvariantCulture);
                arguments[0] = CommonspolyLocalization.Get(
                    "hud.good_state." + (stateId ?? string.Empty).ToLowerInvariant(), stateId);
            }

            if (messageKey == "game.agora.insurrection" && arguments.Length > 1)
            {
                var categoryId = Convert.ToString(arguments[1], CultureInfo.InvariantCulture);
                arguments[1] = CommonspolyLocalization.Get("good.type." + categoryId, categoryId);
            }

            if ((messageKey == "game.neighborhood.vote" ||
                 messageKey == "game.neighborhood.vote.quorum") && arguments.Length > 1)
            {
                var tierId = Convert.ToString(arguments[1], CultureInfo.InvariantCulture);
                arguments[1] = CommonspolyLocalization.Get("reputation.tier." + tierId, tierId);
            }

            try
            {
                return string.Format(CommonspolyLocalization.CultureInfoForCurrentLocale(),
                    template, arguments);
            }
            catch (FormatException)
            {
                return Localize(fallbackMessage);
            }
        }

        private static string LocalizeBonus(string bonus)
        {
            switch (bonus)
            {
                case " (+1 Legitimidad: Agitación Cultural)":
                    return CommonspolyLocalization.Get("session.status.bonus.cultural", bonus);
                case " (+1 Legitimidad: Sabiduría Ancestral)":
                    return CommonspolyLocalization.Get("session.status.bonus.ancestral", bonus);
                case " (+1 Bienestar: Economía Ecofeminista)":
                    return CommonspolyLocalization.Get("session.status.bonus.ecofeminist", bonus);
                default:
                    return bonus;
            }
        }

        public static string Localize(string message)
        {
            if (string.IsNullOrEmpty(message)) return message ?? string.Empty;

            string key;
            if (ExactKeys.TryGetValue(message, out key))
                return CommonspolyLocalization.Get(key, message);

            var roll = Regex.Match(message,
                @"^(?<base>El participante entró al Ágora Central; falta resolver la asamblea\.|Movimiento resuelto; falta aplicar el efecto de la casilla y avanzar el turno\.) Dado: (?<dice>\d+) · destino: (?<destination>\d+)\.$");
            if (roll.Success)
                return CommonspolyLocalization.Format("session.status.roll_destination",
                    "{0} · dado: {1} · destino: {2}",
                    Localize(roll.Groups["base"].Value), roll.Groups["dice"].Value,
                    roll.Groups["destination"].Value);

            var detained = Regex.Match(message,
                @"^(?<player>.+?) continúa detenido \((?<rounds>\d+) rondas restantes\); pierde este turno\. (?<details>.*)$");
            if (detained.Success)
                return CommonspolyLocalization.Format("session.status.detained_skip",
                    "{0} continúa detenido ({1} rondas restantes); pierde este turno. {2}",
                    detained.Groups["player"].Value, detained.Groups["rounds"].Value,
                    Localize(detained.Groups["details"].Value));

            var commonization = Regex.Match(message,
                "^(.+?) transformó \"(.+?)\" en (Bien Común|Bien Público) por (\\d+) Bienestar\\.(.*)$");
            if (commonization.Success)
            {
                var stateKey = commonization.Groups[3].Value == "Bien Común"
                    ? "session.status.state.common" : "session.status.state.public";
                var stateLabel = CommonspolyLocalization.Get(stateKey, commonization.Groups[3].Value);
                var bonus = LocalizeBonus(commonization.Groups[5].Value);
                return CommonspolyLocalization.Format("session.status.transform",
                    "{0} transformó \"{1}\" en {2} por {3} Bienestar.{4}",
                    commonization.Groups[1].Value, commonization.Groups[2].Value, stateLabel,
                    commonization.Groups[4].Value, bonus);
            }

            var publicGood = Regex.Match(message,
                "^(.+?) transformó (.+?) en bien público por (\\d+) Bienestar\\.$");
            if (publicGood.Success)
                return CommonspolyLocalization.Format("session.status.public_transform",
                    "{0} transformó {1} en bien público por {2} Bienestar.",
                    publicGood.Groups[1].Value, publicGood.Groups[2].Value,
                    publicGood.Groups[3].Value);

            var crowdfunding = Regex.Match(message,
                "^(.+?) donó (\\d+) Bienestar a (.+?) en Crowdfunding \\(\\+(\\d+) Legitimidad, \\+(\\d+) Reputación Vecinal\\)\\.$");
            if (crowdfunding.Success)
                return CommonspolyLocalization.Format("session.status.crowdfunding",
                    "{0} donó {1} Bienestar a {2} en Crowdfunding (+{3} Legitimidad, +{4} Reputación Vecinal).",
                    crowdfunding.Groups[1].Value, crowdfunding.Groups[2].Value,
                    crowdfunding.Groups[3].Value, crowdfunding.Groups[4].Value,
                    crowdfunding.Groups[5].Value);

            var tragedy = Regex.Match(message, "^La Tragedia privatizó (\\d+) bienes seleccionados\\.$");
            if (tragedy.Success)
                return CommonspolyLocalization.Format("session.status.tragedy",
                    "La Tragedia privatizó {0} bienes seleccionados.", tragedy.Groups[1].Value);

            var neighborhoodVote = Regex.Match(message,
                @"^(?<player>.+?) \((?<tier>[A-Z_]+) · confianza (?<trust>\d+)%, peso (?<weight>[\d.,]+)x\) votó in-situ \(\+2 Bienestar, \+(?<legitimacy>\d+) Legitimidad, \+2 Reputación Vecinal · quórum (?<accumulated>[\d.,]+)/(?<required>[\d.,]+)\)\.(?<outcome>.*)$");
            if (neighborhoodVote.Success)
            {
                var outcome = neighborhoodVote.Groups["outcome"].Value.Contains("¡Quórum alcanzado!")
                    ? CommonspolyLocalization.Get("session.status.neighborhood_quorum_reached",
                        " ¡Quórum alcanzado! Se consolidó un nuevo Bien Común.")
                    : string.Empty;
                return CommonspolyLocalization.Format("session.status.neighborhood_vote",
                    "{0} ({1} · confianza {2}%, peso {3}x) votó in-situ (+2 Bienestar, +{4} Legitimidad, +2 Reputación Vecinal · quórum {5}/{6}).{7}",
                    neighborhoodVote.Groups["player"].Value, neighborhoodVote.Groups["tier"].Value,
                    neighborhoodVote.Groups["trust"].Value, neighborhoodVote.Groups["weight"].Value,
                    neighborhoodVote.Groups["legitimacy"].Value, neighborhoodVote.Groups["accumulated"].Value,
                    neighborhoodVote.Groups["required"].Value, outcome);
            }

            if (message.StartsWith("El anfitrión rechazó la acción:", StringComparison.Ordinal))
                return CommonspolyLocalization.Get("session.status.host_rejected", "El anfitrión rechazó la acción.");
            if (message.StartsWith("No se pudo enviar la acción:", StringComparison.Ordinal))
                return CommonspolyLocalization.Get("session.status.action_send_failed",
                    "No se pudo enviar la acción. Revisá la conexión e intentá nuevamente.");
            if (message.StartsWith("No se pudo verificar el recibo", StringComparison.Ordinal))
                return CommonspolyLocalization.Get("session.status.receipt_failed",
                    "No se pudo verificar el recibo. Esperando sincronización del tablero…");
            if (message.StartsWith("Estado online actualizado", StringComparison.Ordinal))
                return CommonspolyLocalization.Get("session.status.online_state_updated",
                    "Estado online actualizado desde el anfitrión.");

            return message;
        }
    }
}
