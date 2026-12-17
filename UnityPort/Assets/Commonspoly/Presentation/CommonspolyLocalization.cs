using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Commonspoly.Presentation
{
    /// <summary>
    /// Extensible localization registry. Locale identifiers use BCP-47-style tags
    /// (for example es-AR, pt-BR, zh-Hans, sr-Latn or ar).
    /// Missing entries fall back through the parent locale and then the configured
    /// default locale. Translation packs can be registered by the game or DLC.
    /// </summary>
    public static class CommonspolyLocalization
    {
        private const string PreferenceKey = "commonspoly.locale";
        private const string DefaultLocale = "es";
        private static readonly Dictionary<string, Dictionary<string, string>> Catalogs =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        private static string _locale;
        private static bool _initialized;

        public static event Action LocaleChanged;

        public static string CurrentLocale
        {
            get { EnsureInitialized(); return _locale; }
        }

        public static bool IsRightToLeft
        {
            get
            {
                EnsureInitialized();
                var language = _locale.Split('-')[0].ToLowerInvariant();
                return language == "ar" || language == "he" || language == "fa" ||
                       language == "ur" || language == "ps" || language == "sd" ||
                       language == "ug" || language == "yi";
            }
        }

        public static void RegisterCatalog(string locale, IDictionary<string, string> entries)
        {
            if (string.IsNullOrWhiteSpace(locale))
                throw new ArgumentException("Locale code cannot be empty.", nameof(locale));
            if (entries == null)
                throw new ArgumentNullException(nameof(entries));

            var normalized = NormalizeLocale(locale);
            Dictionary<string, string> catalog;
            if (!Catalogs.TryGetValue(normalized, out catalog))
            {
                catalog = new Dictionary<string, string>(StringComparer.Ordinal);
                Catalogs.Add(normalized, catalog);
            }

            foreach (var entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry.Key) || entry.Value == null)
                    continue;
                catalog[entry.Key] = entry.Value;
            }
        }

        public static void SetLocale(string locale, bool persist = true)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(locale))
                locale = DefaultLocale;

            var normalized = NormalizeLocale(locale);
            if (string.Equals(_locale, normalized, StringComparison.OrdinalIgnoreCase))
            {
                // A caller may confirm the already-active locale after startup.
                // Persist it even when no LocaleChanged event is necessary.
                if (persist)
                {
                    PlayerPrefs.SetString(PreferenceKey, _locale);
                    PlayerPrefs.Save();
                }
                return;
            }

            _locale = normalized;
            if (persist)
            {
                PlayerPrefs.SetString(PreferenceKey, _locale);
                PlayerPrefs.Save();
            }
            LocaleChanged?.Invoke();
        }

        public static string Get(string key, string fallback = null)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(key))
                return fallback ?? string.Empty;

            string value;
            var candidate = _locale;
            while (!string.IsNullOrEmpty(candidate))
            {
                Dictionary<string, string> catalog;
                if (Catalogs.TryGetValue(candidate, out catalog) &&
                    catalog.TryGetValue(key, out value))
                    return value;

                var separator = candidate.LastIndexOf('-');
                candidate = separator > 0 ? candidate.Substring(0, separator) : null;
            }

            Dictionary<string, string> defaultCatalog;
            if (Catalogs.TryGetValue(DefaultLocale, out defaultCatalog) &&
                defaultCatalog.TryGetValue(key, out value))
                return value;

            return fallback ?? key;
        }

        public static string Format(string key, string fallback, params object[] arguments)
        {
            return string.Format(CultureInfoForCurrentLocale(), Get(key, fallback), arguments);
        }

        /// <summary>
        /// Resolves card presentation copy independently from gameplay rules.
        /// Missing translations intentionally fall back to the source card text.
        /// </summary>
        public static string CardText(string cardId, string field, string sourceText)
        {
            if (string.IsNullOrWhiteSpace(cardId) || string.IsNullOrWhiteSpace(field))
                return sourceText ?? string.Empty;
            var catalogValue = Get("card." + cardId + "." + field, sourceText);
            if (!string.Equals(catalogValue, sourceText, StringComparison.Ordinal))
                return catalogValue;
            return CommonspolyCardText.Get(cardId, field, sourceText,
                CurrentLocale.StartsWith("en", StringComparison.OrdinalIgnoreCase));
        }

        public static CultureInfo CultureInfoForCurrentLocale()
        {
            EnsureInitialized();
            try { return CultureInfo.GetCultureInfo(_locale); }
            catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            RegisterBuiltInCatalogs();

            var saved = PlayerPrefs.GetString(PreferenceKey, string.Empty);
            _locale = string.IsNullOrWhiteSpace(saved)
                ? DetectSystemLocale()
                : NormalizeLocale(saved);
        }

        private static string NormalizeLocale(string locale)
        {
            var cleaned = locale.Trim().Replace('_', '-');
            try { return CultureInfo.GetCultureInfo(cleaned).Name; }
            catch (CultureNotFoundException) { return cleaned; }
        }

        private static string DetectSystemLocale()
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Spanish: return "es";
                case SystemLanguage.English: return "en";
                case SystemLanguage.Portuguese: return "pt";
                case SystemLanguage.French: return "fr";
                case SystemLanguage.German: return "de";
                case SystemLanguage.Italian: return "it";
                case SystemLanguage.Dutch: return "nl";
                case SystemLanguage.Russian: return "ru";
                case SystemLanguage.Japanese: return "ja";
                case SystemLanguage.Korean: return "ko";
                case SystemLanguage.Chinese: return "zh-Hans";
                case SystemLanguage.Arabic: return "ar";
                case SystemLanguage.Hebrew: return "he";
                case SystemLanguage.Polish: return "pl";
                case SystemLanguage.Turkish: return "tr";
                case SystemLanguage.Ukrainian: return "uk";
                case SystemLanguage.Swedish: return "sv";
                case SystemLanguage.Norwegian: return "nb";
                case SystemLanguage.Danish: return "da";
                case SystemLanguage.Finnish: return "fi";
                case SystemLanguage.Czech: return "cs";
                case SystemLanguage.Hungarian: return "hu";
                case SystemLanguage.Greek: return "el";
                case SystemLanguage.Thai: return "th";
                case SystemLanguage.Vietnamese: return "vi";
                case SystemLanguage.Indonesian: return "id";
                case SystemLanguage.SerboCroatian: return "sr";
                case SystemLanguage.Romanian: return "ro";
                case SystemLanguage.Bulgarian: return "bg";
                case SystemLanguage.Slovak: return "sk";
                case SystemLanguage.Slovenian: return "sl";
                case SystemLanguage.Catalan: return "ca";
                case SystemLanguage.Basque: return "eu";
                case SystemLanguage.Icelandic: return "is";
                case SystemLanguage.Lithuanian: return "lt";
                case SystemLanguage.Latvian: return "lv";
                case SystemLanguage.Estonian: return "et";
                case SystemLanguage.Afrikaans: return "af";
                default: return DefaultLocale;
            }
        }

        private static void RegisterBuiltInCatalogs()
        {
            RegisterCatalog("es", new Dictionary<string, string>
            {
                { "ui.language", "Idioma" },
                { "ui.language.auto", "Automático" },
                { "ui.settings", "Configuración" },
                { "ui.accessibility", "Accesibilidad" },
                { "ui.text_size", "Tamaño del texto" },
                { "ui.high_contrast", "Alto contraste" },
                { "ui.text_size.decrease", "Reducir tamaño del texto" },
                { "ui.text_size.increase", "Aumentar tamaño del texto" },
                { "ui.enabled", "activado" },
                { "ui.disabled", "desactivado" },
                { "ui.back", "Volver" },
                { "ui.close", "Cerrar" },
                { "ui.previous", "Anterior" },
                { "ui.next", "Siguiente" },
                { "ui.help", "Ayuda" },
                { "ui.history", "Historial" },
                { "menu.subtitle", "JUGAR EN COMUNIDAD" },
                { "menu.setup", "CONFIGURACIÓN DE PARTIDA" },
                { "menu.players", "Participantes locales" },
                { "menu.players.tooltip", "Cantidad de personajes que participan en la partida local." },
                { "menu.difficulty", "Dificultad" },
                { "menu.difficulty.value.transition", "En transición" },
                { "menu.difficulty.value.commonland", "Comúnlandia" },
                { "menu.difficulty.value.madmax", "Mad Max" },
                { "menu.choose_mode", "ELEGÍ CÓMO JUGAR" },
                { "menu.solo", "JUGAR SOLO" },
                { "menu.solo.description", "Una persona juega junto a participantes controlados por la IA." },
                { "menu.local", "MULTIJUGADOR LOCAL" },
                { "menu.local.description", "De 2 a 8 participantes en el mismo dispositivo, por turnos." },
                { "menu.online", "MULTIJUGADOR ONLINE" },
                { "menu.online.firebase", "Vestíbulo online · requiere proyecto Firebase configurado y cuentas verificadas." },
                { "menu.online.unavailable", "Online todavía no disponible en esta compilación: falta integrar Firebase App, Auth y Firestore." },
                { "menu.status", "Elegí una modalidad para comenzar." },
                { "menu.start.solo", "Preparando partida individual…" },
                { "menu.start.local", "Preparando partida local para {0} participantes…" },
                { "menu.start.online", "Abriendo el vestíbulo online…" },
                { "menu.error", "No se pudo iniciar: " },
                { "menu.language", "Idioma" },
                { "hud.round", "RONDA" },
                { "hud.mode", "MODO" },
                { "hud.difficulty", "DIFICULTAD" },
                { "hud.rules", "REGLAS" },
                { "hud.current_turn", "TURNO ACTUAL" },
                { "hud.history", "HISTORIAL" },
                { "hud.help", "AYUDA" },
                { "hud.guide", "GUÍA DE JUEGO" },
                { "hud.previous", "← ANTERIOR" },
                { "hud.next", "SIGUIENTE →" },
                { "hud.history.title", "HISTORIAL DE ACONTECIMIENTOS" },
                { "hud.history.description", "Registro de esta partida · hasta {0} entradas recientes." },
                { "hud.history.empty", "Todavía no se registraron acontecimientos." },
                { "history.match.started", "PARTIDA INICIADA" },
                { "history.round.started", "Comienza la ronda {0}." },
                { "history.good.transformed", "TRANSFORMACIÓN DE BIEN" },
                { "history.round.new", "NUEVA RONDA" },
                { "history.round.progress", "La partida avanza a la ronda {0} / 20." },
                { "history.entry.round", "Ronda {0}" },
                { "history.entry.round.prefix", "Ronda" },
                { "history.good.transformed.detail", "{0} · {1} → {2}." },
                { "hud.result.details.unavailable", "El resultado de la partida no tiene una explicación disponible." },
                { "hud.controls.desktop", "TECLADO · TAB / MAYÚS+TAB: recorrer · ENTER/ESPACIO: activar · ESC: pausa     MANDO · Cruceta: recorrer · A: activar · START: pausa     CÁMARA · Botón derecho: rotar · Botón central: desplazar · Rueda: zoom · INICIO: restablecer" },
                { "hud.history.close", "CERRAR HISTORIAL" },
                { "hud.pause", "Pausar partida" },
                { "hud.pause.title", "PARTIDA EN PAUSA" },
                { "hud.pause.description", "La partida y las decisiones locales están detenidas." },
                { "hud.resume", "CONTINUAR" },
                { "hud.main_menu", "VOLVER AL MENÚ PRINCIPAL" },
                { "tutorial.1.title", "OBJETIVO COLECTIVO" },
                { "tutorial.2.title", "BIENESTAR Y LEGITIMIDAD" },
                { "tutorial.3.title", "LOS BIENES COMUNES" },
                { "tutorial.4.title", "TURNO Y MOVIMIENTO" },
                { "tutorial.5.title", "CARTAS Y ACONTECIMIENTOS" },
                { "tutorial.6.title", "ÁGORA Y DECISIONES COLECTIVAS" },
                { "tutorial.7.title", "AYUDA DURANTE LA PARTIDA" },
                { "tutorial.1.body", "Commonspoly es un juego cooperativo. La comunidad debe organizarse para ampliar y sostener los bienes comunes, fortalecer el bienestar y construir legitimidad. La partida se desarrolla durante un máximo de 20 rondas. Las condiciones exactas de victoria o derrota dependen del reglamento seleccionado." },
                { "tutorial.2.body", "BIENESTAR representa la capacidad material para afrontar decisiones y situaciones. LEGITIMIDAD expresa el reconocimiento y la fuerza colectiva. Observá los indicadores de cada participante y los objetivos compartidos: una decisión puede beneficiar a una persona y afectar al conjunto." },
                { "tutorial.3.body", "Los bienes pueden ser PRIVADOS, PÚBLICOS o COMUNES. Las acciones de juego pueden transformar su estado. La comunalización amplía la gestión compartida; algunas cartas o decisiones pueden poner bienes comunes en riesgo. Consultá el tablero y el historial para seguir cada transformación." },
                { "tutorial.4.body", "En tu turno, usá LANZAR DADO para moverte por el tablero. Al llegar a una casilla, leé la información y resolvé la decisión que aparezca. Algunas acciones son obligatorias y otras opcionales. En partidas locales, respetá el orden de participantes; en modo individual, la IA controla los demás personajes." },
                { "tutorial.5.body", "Las cartas de situación y globales introducen efectos y decisiones. También pueden aparecer crisis y acontecimientos climáticos con duración limitada. Revisá sus avisos en el tablero y el panel de acontecimientos activos. El HISTORIAL conserva los cambios observados durante esta partida." },
                { "tutorial.6.body", "El Ágora reúne decisiones de alcance colectivo. Según la situación, podrás votar, impulsar una insurrección o decidir cómo actuar. Las consultas vecinales y las acciones solidarias requieren mirar el estado de la comunidad, no solamente los recursos propios." },
                { "tutorial.7.body", "Usá HISTORIAL para revisar acontecimientos anteriores. La pestaña COMUNIDAD muestra participantes, recursos e indicadores; DECISIONES reúne las acciones disponibles. Teclado: TAB para recorrer, ENTER o ESPACIO para activar, ESC para pausa. Con mando: cruceta para recorrer, A para activar y START para pausa." },
                { "lobby.title", "VESTÍBULO ONLINE · JUGAR EN COMUNIDAD" },
                { "lobby.description", "Creá una sala, compartí el código o sumate a una partida pública." },
                { "lobby.account", "CUENTA" },
                { "lobby.email", "Correo electrónico" },
                { "lobby.password", "Contraseña" },
                { "lobby.verified", "Se requiere una cuenta con correo verificado." },
                { "lobby.participant", "TU PARTICIPANTE" },
                { "lobby.alias", "Alias" },
                { "lobby.character", "Personaje" },
                { "lobby.difficulty", "Dificultad" },
                { "lobby.public", "Publicar sala en el listado" },
                { "lobby.login", "INICIAR SESIÓN" },
                { "lobby.create", "CREAR SALA" },
                { "lobby.join.title", "UNIRSE CON CÓDIGO" },
                { "lobby.code", "Código de 6 caracteres" },
                { "lobby.join", "UNIRME" },
                { "lobby.rooms", "SALAS PÚBLICAS" },
                { "lobby.refresh", "ACTUALIZAR LISTA" },
                { "lobby.current", "TU SALA" },
                { "lobby.not_in_room", "Todavía no estás en una sala." },
                { "lobby.ready", "CAMBIAR DISPONIBILIDAD" },
                { "lobby.launch", "INICIAR PARTIDA (ANFITRIÓN)" },
                { "lobby.leave", "SALIR DE LA SALA" },
                { "lobby.disconnected", "Desconectado · iniciá sesión para continuar." },
                { "lobby.connect_prompt", "Conectá tu cuenta para entrar al vestíbulo." },
                { "ui.close_help", "CERRAR AYUDA" },
                { "lobby.status.character", "Selección de personaje enviada; esperando confirmación de la sala." },
                { "lobby.status.transport_missing", "Falta configurar el transporte autenticado." },
                { "lobby.status.authenticating", "Autenticando y verificando el correo…" },
                { "lobby.status.login_required", "Primero iniciá sesión con una cuenta verificada." },
                { "lobby.status.session_missing", "La sesión de red no fue inicializada." },
                { "lobby.status.create_sent", "Solicitud de creación enviada. Esperando confirmación de Firestore…" },
                { "lobby.status.configure_transport", "Configurá primero el transporte." },
                { "lobby.status.auth_session_missing", "La sesión autenticada no está preparada." },
                { "lobby.status.searching", "Buscando sala y verificando tu invitación…" },
                { "lobby.status.refreshing", "Actualizando salas públicas…" },
                { "lobby.status.bridge_missing", "Falta asignar CommonspolyNetworkGameBridge en la escena." },
                { "lobby.status.launch_sent", "Solicitud de inicio enviada. Esperando confirmación autoritativa…" },
                { "lobby.status.left", "Saliste de la sala." },
                { "lobby.status.started", "Partida iniciada · presioná Escape para volver al vestíbulo." },
                { "lobby.status.in_game", "Partida en curso · Escape oculta este panel." },
                { "lobby.status.connecting", "Conectando…" },
                { "lobby.status.connected", "Conectado · cuenta autenticada." },
                { "lobby.status.reconnecting", "Reconectando…" },
                { "lobby.status.failed", "Falló la conexión o autenticación." },
                { "lobby.status.disconnected", "Desconectado." },
                { "hud.result.details.victory", "¡Victoria Comunitaria Total! Todos los bienes transformables se han convertido en Bienes Comunes." },
                { "hud.result.details.draw", "¡Empate social! No quedan bienes privados, aunque aún conviven bienes públicos y comunes." },
                { "hud.result.details.defeat", "Fin de las 20 rondas. Quedan {0} bienes en manos privadas. Los Especuladores han frenado la transformación radical." },
                { "hud.metric.wellbeing.short", "B" },
                { "hud.metric.legitimacy.short", "L" },
                { "hud.metric.reputation.short", "R" },
                { "hud.difficulty.value.MadMax", "Mad Max" },
                { "hud.difficulty.value.InTransition", "En transición" },
                { "hud.difficulty.value.Comunlandia", "Comúnlandia" },
                { "hud.rules.value.Official", "Oficial" },
                { "hud.rules.value.Expanded", "Ampliado" },
                { "hud.result.value.None", "Sin resultado" },
                { "hud.result.value.Victory", "Victoria colectiva" },
                { "hud.result.value.Draw", "Empate" },
                { "hud.result.value.Defeat", "Derrota" },
                { "hud.controller.value.Human", "Persona" },
                { "hud.controller.value.Bot", "IA" },
                { "hud.good_type.value.Health", "Salud" },
                { "hud.good_type.value.Urban", "Urbano" },
                { "hud.good_type.value.Knowledge", "Conocimiento" },
                { "hud.good_type.value.Environment", "Medioambiente" },
                { "lobby.rooms.empty", "No hay salas públicas disponibles en este momento." },
                { "lobby.room.join", "ENTRAR" },
                { "lobby.status.joining_room", "Ingresando a {0}…" },
                { "lobby.status.ready", "Disponibilidad enviada." },
                { "lobby.status.not_ready", "Disponibilidad retirada." },
                { "lobby.status.waiting_players", "Sala conectada · esperando participantes." },
                { "lobby.status.match_finished", "Partida finalizada." },
                { "lobby.room_code", "CÓDIGO: {0}" },
                { "lobby.status.action_rejected", "Acción rechazada · {0}: {1}" },
                { "lobby.status.error", "Error: {0}" },
                { "lobby.error.unknown", "No se pudo completar la operación. Revisá tu conexión e intentá nuevamente." },
                { "lobby.error.connection", "No se pudo conectar con la sala. Comprobá tu conexión e intentá nuevamente." },
                { "lobby.error.auth", "No se pudo verificar tu cuenta. Volvé a iniciar sesión y comprobá tu correo." },
                { "lobby.error.room", "La sala ya no está disponible o cambió de estado. Actualizá la lista e intentá nuevamente." },
                { "lobby.error.full", "La sala está completa." },
                { "lobby.error.permission", "No tenés permisos para realizar esa acción en esta sala." },
                { "lobby.error.selection", "Ese personaje ya fue elegido o no está disponible. Elegí otro." },
                { "lobby.error.input", "Hay datos incompletos o inválidos. Revisalos e intentá nuevamente." },
                { "lobby.error.action_rejected", "La acción no pudo completarse. Revisá el estado de la sala e intentá nuevamente." },
                { "hud.mode.value.Solo", "Individual" },
                { "hud.mode.value.LocalMultiplayer", "Multijugador local" },
                { "hud.mode.value.OnlineMultiplayer", "Multijugador online" },
                { "hud.phase.value.Title", "TÍTULO" },
                { "hud.phase.value.Setup", "CONFIGURACIÓN" },
                { "hud.phase.value.DiceRolling", "LANZAMIENTO DE DADO" },
                { "hud.phase.value.MoveAnimating", "MOVIMIENTO" },
                { "hud.phase.value.AgoraCouncil", "CONSEJO DEL ÁGORA" },
                                { "card.global.heading", "ACONTECIMIENTO GLOBAL" },
                { "card.situation.heading", "SITUACIÓN" },
                { "environment.crisis.ended", "CRISIS FINALIZADA" },
                { "environment.crisis.ended_description", "El acontecimiento colectivo ha concluido." },
                { "environment.crisis.critical", "CRISIS CRÍTICA" },
                { "environment.crisis.opportunity", "OPORTUNIDAD COLECTIVA" },
                { "environment.crisis.alert", "ALERTA COLECTIVA" },
                { "environment.affects_all_goods", "Afecta a todos los bienes." },
                { "environment.affected_good", "Bien afectado: {0}." },
                { "environment.impact.remaining", "{0} · {1} turnos restantes" },
                { "environment.collective_event", "ACONTECIMIENTO COLECTIVO" },
                { "environment.crisis.last_turn", "ÚLTIMO TURNO DE CRISIS" },
                { "environment.crisis.active", "CRISIS EN CURSO · {0} TURNOS" },
                { "environment.crisis.active_description", "El efecto colectivo continúa activo." },
                { "environment.weather.ended", "EVENTO CLIMÁTICO FINALIZADO" },
                { "environment.weather.ended_description", "El fenómeno meteorológico ha concluido." },
                { "environment.weather.hazard", "FENÓMENO ADVERSO" },
                { "environment.weather.beneficial", "FENÓMENO FAVORABLE" },
                { "environment.weather.notice", "AVISO METEOROLÓGICO" },
                { "environment.tiles", "Casillas: {0}" },
                { "environment.goods", "Bienes: {0}" },
                { "environment.weather.event", "EVENTO CLIMÁTICO" },
                { "environment.weather.last_turn", "ÚLTIMO TURNO DE EVENTO CLIMÁTICO" },
                { "environment.weather.active", "CLIMA EN CURSO · {0} TURNOS" },
                { "environment.weather.active_description", "El efecto meteorológico continúa activo." },
                { "environment.turns", " turnos" },
                { "environment.weather.status_hazard", "CLIMA ADVERSO" },
                { "environment.weather.status_beneficial", "CLIMA FAVORABLE" },
                { "environment.weather.status_notice", "AVISO CLIMÁTICO" },
                { "history.crisis.ended", "FIN DE CRISIS" },
                { "history.crisis.started", "NUEVA CRISIS" },
                { "history.crisis.updated", "ACTUALIZACIÓN DE CRISIS" },
                { "history.weather.ended", "FIN DE EVENTO CLIMÁTICO" },
                { "history.weather.started", "NUEVO EVENTO CLIMÁTICO" },
                { "history.weather.updated", "ACTUALIZACIÓN CLIMÁTICA" },
                { "history.event.ended.detail", "{0} · acontecimiento finalizado o reemplazado." },
                { "history.event.remaining", "{0} · {1} turnos restantes." },
                { "game.crisis.started", "Nueva crisis: {0}. Duración: {1} turnos." },
                { "game.crisis.ended", "Finalizó la crisis: {0}." },
                { "game.weather.started", "Nuevo evento climático: {0} · afecta {1} durante {2} turnos (variación de coste {3}; rendimiento {4})." },
                { "game.weather.ended", "Finalizó el evento climático: {0}." },
                { "environment.tiles.none", "sin casillas asignadas" },
                { "weather.alert", "{0} ({1}) en {2}." },
                { "weather.condition.rain.title", "Lluvia" },
                { "weather.condition.rain.description", "Las lluvias nutren el territorio." },
                { "weather.condition.snow.title", "Nieve" },
                { "weather.condition.snow.description", "La nieve ralentiza las actividades al aire libre." },
                { "weather.condition.sunny.title", "Día soleado" },
                { "weather.condition.sunny.description", "La luz solar favorece los espacios comunes." },
                { "weather.condition.drought.title", "Sequía" },
                { "weather.condition.drought.description", "La sequía tensiona los recursos ambientales." },
                { "weather.condition.temperate.title", "Brisa templada" },
                { "weather.condition.temperate.description", "Una brisa moderada acompaña la actividad comunitaria." },
                { "environment.weather.balance_summary", "Equilibrio ecológico del tablero: {0} bienes medioambientales comunes de {1}." },
                { "environment.highlight.crisis", "CRISIS" },
                { "environment.highlight.weather", "CLIMA" },
                { "environment.affected_participant", "PARTICIPANTE AFECTADO · {0}" },
                { "environment.status_line", "{0} · {1} · {2} turnos" },
                { "game.weather.situation.favorable", "Clima óptimo ({0}): bonificación de éxito +1 recurso." },
                { "game.weather.situation.adverse.resilience", "Clima adverso ({0}): superado con resiliencia vecinal." },
                { "game.weather.situation.adverse.mitigated", "Clima adverso ({0}): desafío superado con mitigación parcial." },
                { "good.type.Health", "Salud" },
                { "good.type.Urban", "Urbano" },
                { "good.type.Knowledge", "Conocimiento" },
                { "good.type.Environment", "Medioambiente" },
{ "hud.phase.value.SpeculatorTurn", "TURNO DE ESPECULADORES" },
                { "hud.cooperative_game", "JUEGO COOPERATIVO" },
                { "hud.game_over", "PARTIDA FINALIZADA" },
                { "hud.good_state.private", "PRIVADO" },
                { "hud.good_state.public", "PÚBLICO" },
                { "hud.good_state.common", "COMÚN" },
                { "hud.community", "COMUNIDAD" },
                { "hud.active_player", "PERSONA ACTIVA" },
                { "hud.tile", "Casilla " },
                { "hud.agora", "Ágora" },
                { "hud.detained", "Detenida " },
                { "hud.player.tile", "Casilla {0}" },
                { "hud.player.detained.rounds", "Detenida ({0} turnos)" },
                { "hud.player.detained.status", "DETENIDA · {0} turnos" },
                { "hud.player.stats", "Cuidados {0} · Ocupación {1} · Compartir {2} · Regeneración {3}" },
                { "hud.resources.counts", "Privados {0} · Públicos {1} · Comunes {2}" },
                { "hud.speculator.position", "{0} · casilla {1}" },
                { "hud.neighborhood.votes_cast", "Votos emitidos: {0}" },
                { "hud.neighborhood.quorum.values", "{0} / {1}" },
                { "decision.nd_referendum.title", "Referéndum de Asignación de Espacios Vecinales" },
                { "decision.nd_referendum.description", "El vecindario convoca una votación in situ para decidir el destino de los solares y locales comunes. Desplazate a las urnas habilitadas en Cooperativa (4), Red P2P (14), Centro Social (24) y Tienda Ecológica (31). La confianza vecinal determina el peso de cada voto." },
                { "hud.wellbeing", "BIENESTAR" },
                { "hud.legitimacy", "LEGITIMIDAD" },
                { "hud.reputation", "REPUTACIÓN" },
                { "hud.stats.care", "Cuidados " },
                { "hud.stats.share", "Compartir " },
                { "hud.stats.occupy", "Ocupación " },
                { "hud.stats.regenerate", "Regeneración " },
                { "hud.participants", "PARTICIPANTES" },
                { "hud.in_agora", "EN ÁGORA" },
                { "hud.detained_status", "DETENIDA · " },
                { "hud.goods_commoning", "BIENES Y COMUNALIZACIÓN" },
                { "hud.private", "Privados " },
                { "hud.public", "Públicos " },
                { "hud.common", "Comunes " },
                { "hud.commoning", "Comunalización" },
                { "hud.collective_legitimacy", "Legitimidad colectiva" },
                { "hud.speculators", "ESPECULADORES" },
                { "hud.neighborhood_quorum", "Quórum vecinal" },
                { "hud.votes_cast", "Votos emitidos: " },
                { "hud.decision_center", "CENTRO DE DECISIONES" },
                { "action.apply_global_card", "APLICAR CARTA GLOBAL" },
                { "action.neighborhood_vote", "CONSULTA VECINAL" },
                { "action.neighborhood_vote.description", "Tu reputación determina el peso y la confianza de este voto." },
                { "action.cast_vote", "EMITIR VOTO" },
                { "action.resource_decision", "DECISIÓN SOBRE EL BIEN" },
                { "action.resource_decision.description", "Elegí si avanzar con la desprivatización y comunalización del recurso." },
                { "action.commonize", "DESPRIVATIZAR / COMUNALIZAR" },
                { "action.pass", "PASAR" },
                { "action.resolve_situation", "RESOLVER SITUACIÓN" },
                { "action.bureaucracy", "BUROCRACIA" },
                { "action.bureaucracy.description", "Elegí un bien privado para aplicar la acción." },
                { "action.crowdfunding", "CROWDFUNDING" },
                { "action.crowdfunding.description", "Elegí a quién apoyar y definí el aporte de Bienestar." },
                { "action.contribution", "APORTE" },
                { "action.bureaucracy.target", "{0} · n.º {1}" },
                { "action.crowdfunding.target", "{0} · Bienestar {1}" },
                { "action.rescue.target", "{0} rescata a {1} · {2} Bienestar" },
                { "action.tragedy.progress", "Seleccioná exactamente {0} bienes. Elegidos: {1} / {2}" },
                { "action.tragedy", "TRAGEDIA DE LOS COMUNES" },
                { "action.tragedy.select_exactly", "Seleccioná exactamente " },
                { "action.tragedy.selected", " bienes. Elegidos: " },
                { "action.confirm_collective_privatization", "CONFIRMAR PRIVATIZACIÓN COLECTIVA" },
                { "action.agora_assembly", "ASAMBLEA DEL ÁGORA" },
                { "action.agora_assembly.description", "¿Qué categoría de bienes querés priorizar para la comunalización?" },
                { "action.solidarity_rescue", "RESCATE SOLIDARIO" },
                { "action.solidarity_rescue.description", "La comunidad puede liberar a una persona detenida mediante Bienestar." },
                { "action.skip_rescue", "CONTINUAR SIN RESCATAR" },
                { "action.your_turn", "TU TURNO" },
                { "action.your_turn.description", "Elegí una acción. También podés usar ESPACIO para lanzar el dado." },
                { "action.stay_agora", "PERMANECER EN EL ÁGORA" },
                { "action.call_neighborhood_referendum", "CONVOCAR REFERÉNDUM VECINAL" },
                { "action.vote_at_polling_station", "VOTAR EN ESTA URNA" },
                { "action.roll_dice", "LANZAR DADO" },
                { "action.community_turn", "TURNO DE LA COMUNIDAD" },
                { "action.community_turn.description", "La partida está procesando una acción de otro participante." },
                { "hud.decisions", "DECISIONES" },
                { "hud.impact", "IMPACTO" },
                { "hud.atmosphere.crisis", "CRISIS · {0} · {1} turnos" },
                { "hud.atmosphere.event", "CLIMA · {0} · {1} turnos" },
                { "hud.atmosphere.current", "CLIMA · {0} · intensidad {1}" },
                { "hud.environment.title", "CLIMA Y CRISIS" },
                { "hud.environment.crisis", "CRISIS · {0} · {1} turnos restantes" },
                { "hud.environment.weather", "EVENTO CLIMÁTICO · {0} · {1} turnos restantes" },
                { "hud.environment.current", "{0} · intensidad {1}" },
                { "hud.phase.player_turn", "TURNO DE PARTICIPANTE" },
                { "hud.phase.tile_decision", "DECISIÓN DE CASILLA" },
                { "hud.phase.global_card", "CARTA GLOBAL" },
                { "hud.phase.round_transition", "CIERRE DE RONDA" },
                { "hud.phase.game_over", "PARTIDA FINALIZADA" },
                { "hud.decision.global", "Momento colectivo" },
                { "hud.decision.neighborhood_vote", "Votación en urna" },
                { "hud.decision.resource", "Transformar un bien" },
                { "hud.decision.situation", "Carta de situación" },
                { "hud.decision.bureaucracy", "Intervención burocrática" },
                { "hud.decision.crowdfunding", "Apoyo entre participantes" },
                { "hud.decision.tragedy", "Defensa de los comunes" },
                { "hud.decision.agora", "Decisión asamblearia" },
                { "hud.decision.rescue", "Liberación solidaria" },
                { "hud.decision.prepare_move", "Preparar movimiento" },
                { "session.status.prepared", "Partida preparada." },
                { "session.status.paused", "Partida pausada localmente." },
                { "session.status.resumed", "Partida reanudada." },
                { "session.status.online_preparing", "Preparando partida online; esperando confirmación del servidor." },
                { "session.status.online_started", "Partida online iniciada." },
                { "session.status.online_start_failed", "No se pudo iniciar la partida online. La sala sigue en espera." },
                { "session.status.polling_station", "Llegaste a una urna vecinal. Tu reputación determina el peso de tu voto." },
                { "session.status.referendum_created", "Referéndum vecinal convocado. Las urnas habilitadas son las casillas 4, 14, 24 y 31." },
                { "session.status.host_syncing", "El anfitrión aceptó la acción. Sincronizando el tablero…" },
                { "session.status.host_confirmed", "El anfitrión confirmó la acción." },
                { "session.status.host_rejected", "El anfitrión rechazó la acción." },
                { "session.status.action_pending", "La acción anterior sigue pendiente de confirmación del anfitrión." },
                { "session.status.network_bridge_missing", "No está conectado el puente de red de esta partida." },
                { "session.status.action_sent", "Acción enviada al anfitrión. Esperando confirmación…" },
                { "session.status.action_send_failed", "No se pudo enviar la acción. Revisá la conexión e intentá nuevamente." },
                { "session.status.receipt_failed", "No se pudo verificar el recibo. Esperando sincronización del tablero…" },
                { "session.status.no_turn_result", "No se recibió un resultado de turno." },
                { "session.status.online_state_updated", "Estado online actualizado desde el anfitrión." },
                { "session.status.no_game", "No hay partida cargada." },
                { "session.status.global_card_pending", "Ya hay una carta global pendiente." },
                { "session.status.global_card_drawn", "Carta global robada; pendiente de aplicar." },
                { "session.status.no_global_card", "No hay una carta global pendiente." },
                { "session.status.no_active_player", "No hay participante activo." },
                { "session.status.situation_card_pending", "Ya hay una carta de situación pendiente." },
                { "session.status.situation_card_drawn", "Carta de situación robada; pendiente de resolución." },
                { "session.status.no_situation_card", "No hay una carta de situación pendiente." },
                { "session.status.state_incomplete", "Faltan jugadores, especuladores o tablero." },
                { "session.status.invalid_speculator_turn", "No corresponde ejecutar el turno de especuladores." },
                { "session.status.entered_agora", "El participante entró al Ágora Central; falta resolver la asamblea." },
                { "session.status.movement_resolved", "Movimiento resuelto; falta aplicar el efecto de la casilla y avanzar el turno." },
                { "session.status.no_tile_decision", "No hay una decisión de casilla pendiente." },
                { "session.status.not_transformable", "La casilla actual no es un bien transformable." },
                { "session.status.already_common", "El bien ya está en estado Común." },
                { "session.status.insufficient_wellbeing", "No hay suficiente Bienestar para desprivatizar este bien." },
                { "session.status.pass_registered", "Decisión de pasar registrada." },
                { "session.status.no_referendum", "No hay un referéndum vecinal convocado." },
                { "session.status.not_at_polling_station", "Para votar debes estar en una casilla de urna habilitada (4, 14, 24 o 31)." },
                { "session.status.already_voted", "Este participante ya emitió su voto en el referéndum." },
                { "session.status.no_landing_tile", "No se encontró una casilla para la posición actual." },
                { "session.status.tragedy_consensus", "La asamblea debe consensuar hasta tres bienes comunes para privatizar." },
                { "session.status.null_tragedy_selection", "La selección de bienes no puede ser nula." },
                { "session.status.not_on_tragedy_tile", "El participante no está resolviendo la Tragedia de los Comunes." },
                { "session.status.no_tragedy_targets", "No quedan bienes comunes elegibles para privatizar." },
                { "session.status.roll_destination", "{0} · dado: {1} · destino: {2}" },
                { "session.status.detained_skip", "{0} continúa detenido ({1} rondas restantes); pierde este turno. {2}" },
                { "session.status.transform", "{0} transformó \"{1}\" en {2} por {3} Bienestar.{4}" },
                { "session.status.public_transform", "{0} transformó {1} en bien público por {2} Bienestar." },
                { "session.status.crowdfunding", "{0} donó {1} Bienestar a {2} en Crowdfunding (+{3} Legitimidad, +{4} Reputación Vecinal)." },
                { "session.status.tragedy", "La Tragedia privatizó {0} bienes seleccionados." },
                { "session.status.neighborhood_vote", "{0} ({1} · confianza {2}%, peso {3}x) votó in-situ (+2 Bienestar, +{4} Legitimidad, +2 Reputación Vecinal · quórum {5}/{6}).{7}" },
                { "session.status.neighborhood_quorum_reached", " ¡Quórum alcanzado! Se consolidó un nuevo Bien Común." },
                { "session.status.state.common", "Bien Común" },
                { "session.status.state.public", "Bien Público" },
                { "game.resource.commonized", "{0} transformó \"{1}\" en Bien Común por {2} Bienestar.{3}" },
                { "game.resource.publicized", "{0} transformó \"{1}\" en Bien Público por {2} Bienestar." },
                { "game.resource.pass_registered", "Decisión de pasar registrada." },
                { "game.crowdfunding.donation", "{0} donó {1} Bienestar a {2} en Crowdfunding (+{3} Legitimidad, +{4} Reputación Vecinal)." },
                { "game.tragedy.privatized", "La Tragedia privatizó {0} bienes seleccionados." },
                { "game.neighborhood.vote", "{0} ({1} · confianza {2}%, peso {3}x) votó in-situ (+2 Bienestar, +{4} Legitimidad, +2 Reputación Vecinal · quórum {5}/{6})." },
                { "game.neighborhood.vote.quorum", "{0} ({1} · confianza {2}%, peso {3}x) votó in-situ (+2 Bienestar, +{4} Legitimidad, +2 Reputación Vecinal · quórum {5}/{6}). ¡Quórum alcanzado! Se consolidó un nuevo Bien Común." },
                { "game.movement.roll.entered_agora", "El participante entró al Ágora Central; falta resolver la asamblea. Dado: {0} · destino: {1}." },
                { "game.movement.roll.resolved", "Movimiento resuelto; falta aplicar el efecto de la casilla y avanzar el turno. Dado: {0} · destino: {1}." },
                { "reputation.tier.EXEMPLARY", "Ejemplar" },
                { "reputation.tier.TRUSTED", "Confiable" },
                { "reputation.tier.NEUTRAL", "Neutral" },
                { "reputation.tier.SUSPECT", "Sospechosa" },
                { "reputation.tier.DISTRUSTED", "Desconfiable" },
                { "reputation.reason.neighborhood_vote", "Participación en referéndum barrial" },
                { "session.status.bonus.cultural", " (+1 Legitimidad: Agitación Cultural)" },
                { "session.status.bonus.ancestral", " (+1 Legitimidad: Sabiduría Ancestral)" },
                { "session.status.bonus.ecofeminist", " (+1 Bienestar: Economía Ecofeminista)" },
            
                { "game.agora.assembly_started", "¡Insurrección colectiva! La comunidad se reúne en el Ágora para elegir qué categoría comunalizar." },
                { "game.agora.stay", "{0} mantiene la asamblea en el Ágora (-1 Bienestar, +1 Reputación Vecinal, ronda {1})." },
                { "game.agora.insurrection", "¡Voto colectivo triunfante! Se comunalizaron {0} bienes de la categoría {1}. Toda la comunidad salió del Ágora con +3 Reputación Vecinal." },
                { "game.speculators.turn.rescue_pending", "Turno de especuladores finalizado con {0} acciones; hay que decidir si rescatar a la persona detenida." },
                { "game.speculators.turn.round_ready", "Turno de especuladores finalizado con {0} acciones; la ronda puede avanzar." },
                { "game.turn.next_player", "Turno de {0}." },
                { "game.turn.round_started", "Comienza la ronda {0} con una Carta Global." },
                { "game.rescue.detention", "{0} pagó {1} Bienestar y rescató a {2} (+4 Reputación Vecinal)." },
                { "game.rescue.in_turn", "{0} rescató a {1} pagando {2} Bienestar (+4 Reputación Vecinal). El turno del rescatador continúa." },
                { "game.rescue.skipped", "Se continúa sin rescatar a la persona detenida." }
            ,
                { "game.tile.no_landing", "No se encontró una casilla para la posición actual." },
                { "game.tile.start", "Descansa en SALIDA (+{0} Bienestar, +1 Legitimidad)." },
                { "game.tile.bureaucracy_decision", "Debe resolverse la decisión de Burocracia." },
                { "game.tile.crowdfunding_decision", "Debe resolverse la decisión de Crowdfunding." },
                { "game.tile.assembly", "Participó en la Asamblea barrial (-2 Bienestar, +2 Legitimidad, +2 Reputación Vecinal)." },
                { "game.tile.bank", "¡Cayó en el Banco privado! Pierde 6 Bienestar y -2 Reputación Vecinal." },
                { "game.tile.casino", "¡Cayó en el Casino! Pierde 6 Legitimidad y -2 Reputación Vecinal." },
                { "game.tile.detention", "Retenido en el Centro de Detención durante 1 ronda." },
                { "game.tile.tragedy.empty", "Tragedia de los Comunes: no había bienes comunes que sacrificar." },
                { "game.tile.tragedy.decision", "La asamblea debe consensuar hasta tres bienes comunes para privatizar." },
                { "game.tile.inalienable", "Visita el espacio común inalienable (+2 Bienestar, +2 Legitimidad)." },
                { "game.tile.common_resource", "Disfruta del bien común «{0}» (+{1} Bienestar, +{2} Legitimidad)." },
                { "game.tile.resource_decision", "El bien está {0}: el participante puede desbloquearlo o pasar." },
                { "game.tile.default", "La casilla no requiere una decisión adicional." }
            });
            RegisterCatalog("en", new Dictionary<string, string>
            {
                { "ui.language", "Language" },
                { "ui.language.auto", "Automatic" },
                { "ui.settings", "Settings" },
                { "ui.accessibility", "Accessibility" },
                { "ui.text_size", "Text size" },
                { "ui.high_contrast", "High contrast" },
                { "ui.text_size.decrease", "Decrease text size" },
                { "ui.text_size.increase", "Increase text size" },
                { "ui.enabled", "enabled" },
                { "ui.disabled", "disabled" },
                { "ui.back", "Back" },
                { "ui.close", "Close" },
                { "ui.previous", "Previous" },
                { "ui.next", "Next" },
                { "ui.help", "Help" },
                { "ui.history", "History" },
                { "menu.subtitle", "PLAY TOGETHER" },
                { "menu.setup", "MATCH SETTINGS" },
                { "menu.players", "Local participants" },
                { "menu.players.tooltip", "Number of characters taking part in the local match." },
                { "menu.difficulty", "Difficulty" },
                { "menu.difficulty.value.transition", "In Transition" },
                { "menu.difficulty.value.commonland", "Commonland" },
                { "menu.difficulty.value.madmax", "Mad Max" },
                { "menu.choose_mode", "CHOOSE HOW TO PLAY" },
                { "menu.solo", "PLAY SOLO" },
                { "menu.solo.description", "One person plays alongside AI-controlled participants." },
                { "menu.local", "LOCAL MULTIPLAYER" },
                { "menu.local.description", "2 to 8 participants on the same device, taking turns." },
                { "menu.online", "ONLINE MULTIPLAYER" },
                { "menu.online.firebase", "Online lobby · requires a configured Firebase project and verified accounts." },
                { "menu.online.unavailable", "Online is not available in this build: Firebase App, Auth and Firestore integration is still required." },
                { "menu.status", "Choose a mode to begin." },
                { "menu.start.solo", "Preparing solo match…" },
                { "menu.start.local", "Preparing local match for {0} participants…" },
                { "menu.start.online", "Opening online lobby…" },
                { "menu.error", "Could not start: " },
                { "menu.language", "Language" },
                { "hud.round", "ROUND" },
                { "hud.mode", "MODE" },
                { "hud.difficulty", "DIFFICULTY" },
                { "hud.rules", "RULES" },
                { "hud.current_turn", "CURRENT TURN" },
                { "hud.history", "HISTORY" },
                { "hud.help", "HELP" },
                { "hud.guide", "GAME GUIDE" },
                { "hud.previous", "← PREVIOUS" },
                { "hud.next", "NEXT →" },
                { "hud.history.title", "EVENT HISTORY" },
                { "hud.history.description", "This match log · up to {0} recent entries." },
                { "hud.history.empty", "No events have been recorded yet." },
                { "history.match.started", "MATCH STARTED" },
                { "history.round.started", "Round {0} begins." },
                { "history.good.transformed", "GOOD TRANSFORMED" },
                { "history.round.new", "NEW ROUND" },
                { "history.round.progress", "The match advances to round {0} / 20." },
                { "history.entry.round", "Round {0}" },
                { "history.entry.round.prefix", "Round" },
                { "history.good.transformed.detail", "{0} · {1} → {2}." },
                { "hud.result.details.unavailable", "No explanation is available for this match result." },
                { "hud.controls.desktop", "KEYBOARD · TAB / SHIFT+TAB: navigate · ENTER/SPACE: activate · ESC: pause     CONTROLLER · D-pad: navigate · A: activate · START: pause     CAMERA · Right mouse: rotate · Middle mouse: pan · Wheel: zoom · HOME: reset" },
                { "hud.history.close", "CLOSE HISTORY" },
                { "hud.pause", "Pause game" },
                { "hud.pause.title", "GAME PAUSED" },
                { "hud.pause.description", "The match and local decisions are paused." },
                { "hud.resume", "RESUME" },
                { "hud.main_menu", "RETURN TO MAIN MENU" },
                // Community panel and player actions.
                { "hud.community", "COMMUNITY" },
                { "hud.active_player", "ACTIVE PLAYER" },
                { "hud.tile", "Tile " },
                { "hud.agora", "Agora" },
                { "hud.detained", "Detained " },
                { "hud.player.tile", "Tile {0}" },
                { "hud.player.detained.rounds", "Detained ({0} turns)" },
                { "hud.player.detained.status", "DETAINED · {0} turns" },
                { "hud.player.stats", "Care {0} · Occupy {1} · Share {2} · Regeneration {3}" },
                { "hud.resources.counts", "Private {0} · Public {1} · Common {2}" },
                { "hud.speculator.position", "{0} · tile {1}" },
                { "hud.neighborhood.votes_cast", "Votes cast: {0}" },
                { "hud.neighborhood.quorum.values", "{0} / {1}" },
                { "decision.nd_referendum.title", "Neighborhood Space Allocation Referendum" },
                { "decision.nd_referendum.description", "The neighborhood calls an on-site vote to decide the future of vacant lots and common spaces. Travel to the polling stations at Cooperative (4), P2P Network (14), Community Center (24) and Eco Store (31). Neighborhood trust determines each vote's weight." },
                { "hud.wellbeing", "WELLBEING" },
                { "hud.legitimacy", "LEGITIMACY" },
                { "hud.reputation", "REPUTATION" },
                { "hud.stats.care", "Care " },
                { "hud.stats.occupy", "Occupy " },
                { "hud.stats.share", "Share " },
                { "hud.stats.regenerate", "Regeneration " },
                { "hud.participants", "PARTICIPANTS" },
                { "hud.in_agora", "IN AGORA" },
                { "hud.detained_status", "DETAINED · " },
                { "hud.goods_commoning", "GOODS AND COMMONING" },
                { "hud.private", "Private " },
                { "hud.public", "Public " },
                { "hud.common", "Common " },
                { "hud.commoning", "Commoning" },
                { "hud.collective_legitimacy", "Collective legitimacy" },
                { "hud.speculators", "SPECULATORS" },
                { "hud.neighborhood_quorum", "Neighborhood quorum" },
                { "hud.votes_cast", "Votes cast: " },
                { "hud.decision_center", "DECISION CENTER" },
                { "action.apply_global_card", "APPLY GLOBAL CARD" },
                { "action.neighborhood_vote", "NEIGHBORHOOD POLL" },
                { "action.neighborhood_vote.description", "Your reputation determines the weight and trust of this vote." },
                { "action.cast_vote", "CAST VOTE" },
                { "action.resource_decision", "RESOURCE DECISION" },
                { "action.resource_decision.description", "Choose whether to move forward with deprivatizing and commoning this resource." },
                { "action.commonize", "DEPRIVATIZE / COMMON" },
                { "action.resolve_situation", "RESOLVE SITUATION" },
                { "action.bureaucracy", "BUREAUCRACY" },
                { "action.bureaucracy.description", "Choose a private good to apply this action to." },
                { "action.crowdfunding", "CROWDFUNDING" },
                { "action.crowdfunding.description", "Choose whom to support and set the Wellbeing contribution." },
                { "action.contribution", "CONTRIBUTION" },
                { "action.bureaucracy.target", "{0} · no. {1}" },
                { "action.crowdfunding.target", "{0} · Wellbeing {1}" },
                { "action.rescue.target", "{0} rescues {1} · {2} Wellbeing" },
                { "action.tragedy.progress", "Select exactly {0} goods. Selected: {1} / {2}" },
                { "action.tragedy", "TRAGEDY OF THE COMMONS" },
                { "action.tragedy.select_exactly", "Select exactly " },
                { "action.tragedy.selected", " goods. Selected: " },
                { "action.confirm_collective_privatization", "CONFIRM COLLECTIVE PRIVATIZATION" },
                { "action.agora_assembly", "AGORA ASSEMBLY" },
                { "action.agora_assembly.description", "Which category of goods should be prioritized for commoning?" },
                { "action.solidarity_rescue", "SOLIDARITY RESCUE" },
                { "action.solidarity_rescue.description", "The community can free a detained participant by spending Wellbeing." },
                { "action.skip_rescue", "CONTINUE WITHOUT RESCUE" },
                { "action.your_turn", "YOUR TURN" },
                { "action.your_turn.description", "Choose an action. You can also press SPACE to roll the die." },
                { "action.stay_agora", "STAY IN THE AGORA" },
                { "action.call_neighborhood_referendum", "CALL A NEIGHBORHOOD REFERENDUM" },
                { "action.vote_at_polling_station", "VOTE AT THIS POLLING STATION" },
                { "action.community_turn", "COMMUNITY TURN" },
                { "action.community_turn.description", "The match is processing another participant's action." },
                { "hud.phase.tile_decision", "TILE DECISION" },
                { "hud.decision.neighborhood_vote", "Neighborhood poll" },
                { "hud.decision.resource", "Transform a good" },
                { "hud.decision.situation", "Situation card" },
                { "hud.decision.bureaucracy", "Bureaucratic intervention" },
                { "hud.decision.crowdfunding", "Support another participant" },
                { "hud.decision.tragedy", "Defend the commons" },
                { "hud.decision.agora", "Assembly decision" },
                { "hud.decision.rescue", "Solidarity release" },
                { "hud.decision.global", "Collective moment" },
                { "hud.decision.prepare_move", "Prepare movement" },
                { "session.status.prepared", "Game ready." },
                { "session.status.paused", "Game paused locally." },
                { "session.status.resumed", "Game resumed." },
                { "session.status.online_preparing", "Preparing the online match; waiting for server confirmation." },
                { "session.status.online_started", "Online match started." },
                { "session.status.online_start_failed", "Could not start the online match. The room is still waiting." },
                { "session.status.polling_station", "You reached a neighborhood polling station. Your reputation determines the weight of your vote." },
                { "session.status.referendum_created", "Neighborhood referendum called. Polling stations are at spaces 4, 14, 24 and 31." },
                { "session.status.host_syncing", "The host accepted the action. Synchronizing the board…" },
                { "session.status.host_confirmed", "The host confirmed the action." },
                { "session.status.host_rejected", "The host rejected the action." },
                { "session.status.action_pending", "The previous action is still awaiting host confirmation." },
                { "session.status.network_bridge_missing", "This match is not connected to a network bridge." },
                { "session.status.action_sent", "Action sent to the host. Waiting for confirmation…" },
                { "session.status.action_send_failed", "The action could not be sent. Check the connection and try again." },
                { "session.status.receipt_failed", "The receipt could not be verified. Waiting for board synchronization…" },
                { "session.status.no_turn_result", "No turn result was received." },
                { "session.status.online_state_updated", "Online state updated by the host." },
                { "session.status.no_game", "No game is loaded." },
                { "session.status.global_card_pending", "A global card is already pending." },
                { "session.status.global_card_drawn", "A global card was drawn and is waiting to be applied." },
                { "session.status.no_global_card", "There is no pending global card." },
                { "session.status.no_active_player", "There is no active participant." },
                { "session.status.situation_card_pending", "A situation card is already pending." },
                { "session.status.situation_card_drawn", "A situation card was drawn and is waiting to be resolved." },
                { "session.status.no_situation_card", "There is no pending situation card." },
                { "session.status.state_incomplete", "Players, speculators or the board are missing." },
                { "session.status.invalid_speculator_turn", "The speculator turn cannot be run at this stage." },
                { "session.status.entered_agora", "The participant entered the Central Agora; the assembly still needs to be resolved." },
                { "session.status.movement_resolved", "Movement resolved; the tile effect and turn advancement are still pending." },
                { "session.status.no_tile_decision", "There is no pending tile decision." },
                { "session.status.not_transformable", "The current tile is not a transformable good." },
                { "session.status.already_common", "This good is already Common." },
                { "session.status.insufficient_wellbeing", "There is not enough Wellbeing to deprivatize this good." },
                { "session.status.pass_registered", "Pass decision recorded." },
                { "session.status.no_referendum", "There is no active neighborhood referendum." },
                { "session.status.not_at_polling_station", "To vote, you must be on an enabled polling-station tile (4, 14, 24 or 31)." },
                { "session.status.already_voted", "This participant has already voted in the referendum." },
                { "session.status.no_landing_tile", "No tile was found at the current position." },
                { "session.status.tragedy_consensus", "The assembly must agree on up to three Common Goods to privatize." },
                { "session.status.null_tragedy_selection", "The selected goods list cannot be null." },
                { "session.status.not_on_tragedy_tile", "The participant is not resolving the Tragedy of the Commons." },
                { "session.status.no_tragedy_targets", "There are no eligible Common Goods left to privatize." },
                { "session.status.roll_destination", "{0} · die: {1} · destination: {2}" },
                { "session.status.detained_skip", "{0} remains detained ({1} rounds left) and loses this turn. {2}" },
                { "session.status.transform", "{0} transformed \"{1}\" into {2} for {3} Wellbeing.{4}" },
                { "session.status.public_transform", "{0} transformed {1} into a Public Good for {2} Wellbeing." },
                { "session.status.crowdfunding", "{0} donated {1} Wellbeing to {2} through Crowdfunding (+{3} Legitimacy, +{4} Neighborhood Reputation)." },
                { "session.status.tragedy", "The Tragedy of the Commons privatized {0} selected goods." },
                { "session.status.neighborhood_vote", "{0} ({1} · {2}% trust, {3}x weight) voted in person (+2 Wellbeing, +{4} Legitimacy, +2 Neighborhood Reputation · quorum {5}/{6}).{7}" },
                { "session.status.neighborhood_quorum_reached", " Quorum reached! A new Common Good was established." },
                { "session.status.state.common", "Common Good" },
                { "session.status.state.public", "Public Good" },
                { "game.resource.commonized", "{0} transformed \"{1}\" into a Common Good for {2} Wellbeing.{3}" },
                { "game.resource.publicized", "{0} transformed \"{1}\" into a Public Good for {2} Wellbeing." },
                { "game.resource.pass_registered", "Pass decision recorded." },
                { "game.crowdfunding.donation", "{0} donated {1} Wellbeing to {2} through Crowdfunding (+{3} Legitimacy, +{4} Neighborhood Reputation)." },
                { "game.tragedy.privatized", "The Tragedy of the Commons privatized {0} selected goods." },
                { "game.neighborhood.vote", "{0} ({1} · {2}% trust, {3}x weight) voted in person (+2 Wellbeing, +{4} Legitimacy, +2 Neighborhood Reputation · quorum {5}/{6})." },
                { "game.neighborhood.vote.quorum", "{0} ({1} · {2}% trust, {3}x weight) voted in person (+2 Wellbeing, +{4} Legitimacy, +2 Neighborhood Reputation · quorum {5}/{6}). Quorum reached! A new Common Good was established." },
                { "game.movement.roll.entered_agora", "The participant entered the Central Agora; the assembly must still be resolved. Die: {0} · destination: {1}." },
                { "game.movement.roll.resolved", "Movement resolved; the tile effect and turn advancement are still pending. Die: {0} · destination: {1}." },
                { "reputation.tier.EXEMPLARY", "Exemplary" },
                { "reputation.tier.TRUSTED", "Trusted" },
                { "reputation.tier.NEUTRAL", "Neutral" },
                { "reputation.tier.SUSPECT", "Suspect" },
                { "reputation.tier.DISTRUSTED", "Distrusted" },
                { "reputation.reason.neighborhood_vote", "Neighborhood referendum participation" },
                { "session.status.bonus.cultural", " (+1 Legitimacy: Cultural Agitation)" },
                { "session.status.bonus.ancestral", " (+1 Legitimacy: Ancestral Wisdom)" },
                { "session.status.bonus.ecofeminist", " (+1 Wellbeing: Ecofeminist Economy)" },
                // Shared action, tile-state and phase labels.
                { "action.pass", "PASS" },
                { "hud.good_state.private", "PRIVATE" },
                { "hud.good_state.public", "PUBLIC" },
                { "hud.good_state.common", "COMMON" },
                { "hud.phase.player_turn", "PARTICIPANT TURN" },
                { "hud.phase.global_card", "GLOBAL CARD" },
                { "hud.phase.round_transition", "ROUND CLOSE" },
                { "hud.phase.game_over", "MATCH FINISHED" },
                { "hud.cooperative_game", "COOPERATIVE GAME" },
                { "tutorial.1.title", "COLLECTIVE GOAL" },
                { "tutorial.2.title", "WELLBEING AND LEGITIMACY" },
                { "tutorial.3.title", "THE COMMONS" },
                { "tutorial.4.title", "TURN AND MOVEMENT" },
                { "tutorial.5.title", "CARDS AND EVENTS" },
                { "tutorial.6.title", "AGORA AND COLLECTIVE DECISIONS" },
                { "tutorial.7.title", "IN-GAME HELP" },
                { "tutorial.1.body", "Commonspoly is a cooperative game. The community works together to expand and sustain the commons, improve wellbeing and build legitimacy. A match lasts up to 20 rounds. Exact victory and defeat conditions depend on the selected ruleset." },
                { "tutorial.2.body", "WELLBEING represents the material capacity to face decisions and situations. LEGITIMACY expresses collective recognition and strength. Watch each participant's indicators and the shared goals: a decision may benefit one person while affecting everyone." },
                { "tutorial.3.body", "Goods can be PRIVATE, PUBLIC or COMMON. Game actions can change their status. Commoning expands shared management; some cards or decisions may put the commons at risk. Check the board and history to follow each change." },
                { "tutorial.4.body", "On your turn, use ROLL DICE to move around the board. When you land on a tile, read its information and resolve the decision shown. Some actions are mandatory and others optional. In local matches, follow the participant order; in solo mode, AI controls the other characters." },
                { "tutorial.5.body", "Situation and global cards introduce effects and decisions. Crises and climate events may also occur for a limited time. Check their alerts on the board and the active-events panel. HISTORY keeps a record of changes observed during this match." },
                { "tutorial.6.body", "The Agora brings together decisions that affect the whole community. Depending on the situation, you may vote, promote an uprising or decide how to act. Neighborhood consultations and solidarity actions require considering the community's state, not only your own resources." },
                { "tutorial.7.body", "Use HISTORY to review previous events. The COMMUNITY tab shows participants, resources and indicators; DECISIONS lists available actions. Keyboard: TAB to navigate, ENTER or SPACE to activate, ESC to pause. Controller: D-pad to navigate, A to activate and START to pause." },
                { "lobby.title", "ONLINE LOBBY · PLAY TOGETHER" },
                { "lobby.description", "Create a room, share its code or join a public match." },
                { "lobby.account", "ACCOUNT" },
                { "lobby.email", "Email" },
                { "lobby.password", "Password" },
                { "lobby.verified", "A verified email account is required." },
                { "lobby.participant", "YOUR PLAYER" },
                { "lobby.alias", "Display name" },
                { "lobby.character", "Character" },
                { "lobby.difficulty", "Difficulty" },
                { "lobby.public", "List room publicly" },
                { "lobby.login", "SIGN IN" },
                { "lobby.create", "CREATE ROOM" },
                { "lobby.join.title", "JOIN WITH CODE" },
                { "lobby.code", "6-character code" },
                { "lobby.join", "JOIN" },
                { "lobby.rooms", "PUBLIC ROOMS" },
                { "lobby.refresh", "REFRESH LIST" },
                { "lobby.current", "YOUR ROOM" },
                { "lobby.not_in_room", "You are not in a room yet." },
                { "lobby.ready", "TOGGLE READY" },
                { "lobby.launch", "START MATCH (HOST)" },
                { "lobby.leave", "LEAVE ROOM" },
                { "lobby.disconnected", "Disconnected · sign in to continue." },
                { "lobby.connect_prompt", "Connect your account to enter the lobby." },
                { "ui.close_help", "CLOSE HELP" },
                { "lobby.status.character", "Character selection sent; waiting for room confirmation." },
                { "lobby.status.transport_missing", "Authenticated transport is not configured." },
                { "lobby.status.authenticating", "Authenticating and verifying email…" },
                { "lobby.status.login_required", "Sign in with a verified account first." },
                { "lobby.status.session_missing", "The network session has not been initialized." },
                { "lobby.status.create_sent", "Room creation request sent. Waiting for Firestore confirmation…" },
                { "lobby.status.configure_transport", "Configure the transport first." },
                { "lobby.status.auth_session_missing", "The authenticated session is not ready." },
                { "lobby.status.searching", "Finding room and validating your invitation…" },
                { "lobby.status.refreshing", "Refreshing public rooms…" },
                { "lobby.status.bridge_missing", "CommonspolyNetworkGameBridge is not assigned in the scene." },
                { "lobby.status.launch_sent", "Start request sent. Waiting for authoritative confirmation…" },
                { "lobby.status.left", "You left the room." },
                { "lobby.status.started", "Match started · press Escape to return to the lobby." },
                { "lobby.status.in_game", "Match in progress · Escape hides this panel." },
                { "lobby.status.connecting", "Connecting…" },
                { "lobby.status.connected", "Connected · account authenticated." },
                { "lobby.status.reconnecting", "Reconnecting…" },
                { "lobby.status.failed", "Connection or authentication failed." },
                { "lobby.status.disconnected", "Disconnected." },
                { "lobby.rooms.empty", "No public rooms are available right now." },
                { "lobby.room.join", "JOIN" },
                { "lobby.status.joining_room", "Joining {0}…" },
                { "lobby.status.ready", "Ready status submitted." },
                { "lobby.status.not_ready", "Ready status withdrawn." },
                { "lobby.status.waiting_players", "Room connected · waiting for participants." },
                { "lobby.status.match_finished", "Match finished." },
                { "lobby.room_code", "CODE: {0}" },
                { "lobby.status.action_rejected", "Action rejected · {0}: {1}" },
                { "lobby.status.error", "Error: {0}" },
                { "lobby.error.unknown", "The operation could not be completed. Check your connection and try again." },
                { "lobby.error.connection", "Could not connect to the room. Check your connection and try again." },
                { "lobby.error.auth", "Your account could not be verified. Sign in again and check your email." },
                { "lobby.error.room", "The room is no longer available or its state changed. Refresh the list and try again." },
                { "lobby.error.full", "The room is full." },
                { "lobby.error.permission", "You do not have permission to perform that action in this room." },
                { "lobby.error.selection", "That character is already selected or unavailable. Choose another." },
                { "lobby.error.input", "Some information is missing or invalid. Review it and try again." },
                { "lobby.error.action_rejected", "The action could not be completed. Check the room state and try again." },
                // Additional HUD navigation and atmospheric status labels.
                { "hud.decisions", "DECISIONS" },
                { "hud.game_over", "MATCH FINISHED" },
                { "hud.impact", "IMPACT" },
                { "action.roll_dice", "ROLL DICE" },
                { "hud.atmosphere.crisis", "CRISIS · {0} · {1} turns" },
                { "hud.atmosphere.event", "WEATHER · {0} · {1} turns" },
                { "hud.atmosphere.current", "WEATHER · {0} · intensity {1}" },
                { "hud.environment.title", "CLIMATE & CRISES" },
                { "hud.environment.crisis", "CRISIS · {0} · {1} turns remaining" },
                { "hud.environment.weather", "WEATHER EVENT · {0} · {1} turns remaining" },
                { "hud.environment.current", "{0} · intensity {1}" },
                { "hud.result.details.victory", "Total Community Victory! All transformable goods have become Common Goods." },
                { "hud.result.details.draw", "Social draw! No private goods remain, although public and common goods still coexist." },
                { "hud.result.details.defeat", "The 20 rounds have ended. {0} goods remain in private hands. The Speculators have halted the radical transformation." },
                { "hud.metric.wellbeing.short", "W" },
                { "hud.metric.legitimacy.short", "L" },
                { "hud.metric.reputation.short", "R" },
                { "hud.difficulty.value.MadMax", "Mad Max" },
                { "hud.difficulty.value.InTransition", "In Transition" },
                { "hud.difficulty.value.Comunlandia", "Commonland" },
                { "hud.rules.value.Official", "Official" },
                { "hud.rules.value.Expanded", "Expanded" },
                { "hud.result.value.None", "No result" },
                { "hud.result.value.Victory", "Collective victory" },
                { "hud.result.value.Draw", "Draw" },
                { "hud.result.value.Defeat", "Defeat" },
                { "hud.controller.value.Human", "Person" },
                { "hud.controller.value.Bot", "AI" },
                { "hud.good_type.value.Health", "Health" },
                { "hud.good_type.value.Urban", "Urban" },
                { "hud.good_type.value.Knowledge", "Knowledge" },
                { "hud.good_type.value.Environment", "Environment" },
                { "hud.phase.value.Title", "TITLE" },
                { "hud.phase.value.Setup", "SETUP" },
                { "hud.phase.value.DiceRolling", "DICE ROLL" },
                { "hud.phase.value.MoveAnimating", "MOVING" },
                { "hud.phase.value.AgoraCouncil", "AGORA COUNCIL" },
                { "hud.phase.value.SpeculatorTurn", "SPECULATOR TURN" },
                { "hud.mode.value.Solo", "Solo" },
                { "hud.mode.value.LocalMultiplayer", "Local multiplayer" },
                                { "card.global.heading", "GLOBAL EVENT" },
                { "card.situation.heading", "SITUATION" },
                { "environment.crisis.ended", "CRISIS ENDED" },
                { "environment.crisis.ended_description", "The collective event has ended." },
                { "environment.crisis.critical", "CRITICAL CRISIS" },
                { "environment.crisis.opportunity", "COLLECTIVE OPPORTUNITY" },
                { "environment.crisis.alert", "COLLECTIVE ALERT" },
                { "environment.affects_all_goods", "Affects all goods." },
                { "environment.affected_good", "Affected good: {0}." },
                { "environment.impact.remaining", "{0} · {1} turns remaining" },
                { "environment.collective_event", "COLLECTIVE EVENT" },
                { "environment.crisis.last_turn", "FINAL CRISIS TURN" },
                { "environment.crisis.active", "CRISIS ACTIVE · {0} TURNS" },
                { "environment.crisis.active_description", "The collective effect remains active." },
                { "environment.weather.ended", "WEATHER EVENT ENDED" },
                { "environment.weather.ended_description", "The weather event has ended." },
                { "environment.weather.hazard", "HAZARDOUS WEATHER" },
                { "environment.weather.beneficial", "BENEFICIAL WEATHER" },
                { "environment.weather.notice", "WEATHER NOTICE" },
                { "environment.tiles", "Tiles: {0}" },
                { "environment.goods", "Goods: {0}" },
                { "environment.weather.event", "WEATHER EVENT" },
                { "environment.weather.last_turn", "FINAL WEATHER EVENT TURN" },
                { "environment.weather.active", "WEATHER ACTIVE · {0} TURNS" },
                { "environment.weather.active_description", "The weather effect remains active." },
                { "environment.turns", " turns" },
                { "environment.weather.status_hazard", "HAZARDOUS WEATHER" },
                { "environment.weather.status_beneficial", "BENEFICIAL WEATHER" },
                { "environment.weather.status_notice", "WEATHER NOTICE" },
                { "history.crisis.ended", "CRISIS ENDED" },
                { "history.crisis.started", "NEW CRISIS" },
                { "history.crisis.updated", "CRISIS UPDATED" },
                { "history.weather.ended", "WEATHER EVENT ENDED" },
                { "history.weather.started", "NEW WEATHER EVENT" },
                { "history.weather.updated", "WEATHER UPDATED" },
                { "history.event.ended.detail", "{0} · event ended or replaced." },
                { "history.event.remaining", "{0} · {1} turns remaining." },
                { "game.crisis.started", "New crisis: {0}. Duration: {1} turns." },
                { "game.crisis.ended", "Crisis ended: {0}." },
                { "game.weather.started", "New weather event: {0} · affects {1} for {2} turns (unlock-cost change {3}; yield change {4})." },
                { "game.weather.ended", "Weather event ended: {0}." },
                { "environment.tiles.none", "no tiles assigned" },
                { "weather.alert", "{0} ({1}) in {2}." },
                { "weather.condition.rain.title", "Rain" },
                { "weather.condition.rain.description", "Rainfall nourishes the land." },
                { "weather.condition.snow.title", "Snow" },
                { "weather.condition.snow.description", "Snow slows outdoor activity." },
                { "weather.condition.sunny.title", "Sunny day" },
                { "weather.condition.sunny.description", "Sunlight supports shared spaces." },
                { "weather.condition.drought.title", "Drought" },
                { "weather.condition.drought.description", "Drought puts pressure on environmental resources." },
                { "weather.condition.temperate.title", "Mild breeze" },
                { "weather.condition.temperate.description", "A mild breeze accompanies community activity." },
                { "environment.weather.balance_summary", "Board ecological balance: {0} environmental commons out of {1}." },
                { "environment.highlight.crisis", "CRISIS" },
                { "environment.highlight.weather", "WEATHER" },
                { "environment.affected_participant", "AFFECTED PARTICIPANT · {0}" },
                { "environment.status_line", "{0} · {1} · {2} turns" },
                { "game.weather.situation.favorable", "Favorable weather ({0}): success bonus +1 resource." },
                { "game.weather.situation.adverse.resilience", "Adverse weather ({0}): overcome through community resilience." },
                { "game.weather.situation.adverse.mitigated", "Adverse weather ({0}): challenge overcome with partial mitigation." },
                { "good.type.Health", "Health" },
                { "good.type.Urban", "Urban" },
                { "good.type.Knowledge", "Knowledge" },
                { "good.type.Environment", "Environment" },
{ "hud.mode.value.OnlineMultiplayer", "Online multiplayer" },
                { "game.card.effect.g_clima.success", "Thanks to shared green shelters, every participant gains +1 Wellbeing." },
                { "game.card.effect.g_clima.fail", "The heat is intensifying, but there are not enough established shared green spaces yet." },
                { "game.card.effect.g_huelga_cuidados.default", "The care strike strengthens collective bonds. Every participant gains +2 Legitimacy." },
                { "game.card.effect.g_fondos_buitre.default", "The rising cost of living hits the most vulnerable ({0} participants lose 1 Wellbeing)." },
                { "game.card.effect.g_ciencia_abierta.success", "The release of medical patents benefits the whole population. Everyone gains +1 Wellbeing." },
                { "game.card.effect.g_ciencia_abierta.fail", "Knowledge remains in private corporate hands; the improvement was not activated." },
                { "game.card.effect.g_asamblea_barrial.default", "The neighborhood assembly strengthens community ties. Everyone gains +1 Wellbeing and +1 Legitimacy." },
                { "game.card.effect.g_inflacion.default", "Runaway bills: {0} unprotected participants outside the commons lose 1 Wellbeing." },
                { "game.card.effect.g_red_solidaridad.default", "Fresh agroecological food baskets for everyone. Each participant gains +1 Wellbeing." },
                { "game.card.effect.g_auditoria_deuda.success", "Successful audit ({0} protected goods)! Everyone gains +2 Legitimacy." },
                { "game.card.effect.g_auditoria_deuda.fail", "Financial opacity blocks the audit: more public or common goods are still needed." },
                { "game.card.effect.g_agua_comun.boosted", "Shared water for everyone! {0} vulnerable participants recover +2 Wellbeing." },
                { "game.card.effect.g_agua_comun.stable", "All participants already have stable hydration and wellbeing." },
                { "game.card.effect.g_soberania_tecnologica.default", "Federated networks are active: {0} knowledge stewards gain +2 Legitimacy." },
                { "game.card.effect.g_derecho_ciudad.success", "Neighborhood victory against gentrification! Everyone gains +1 Wellbeing and +1 Legitimacy." },
                { "game.card.effect.g_derecho_ciudad.fail", "The housing market remains tense; establishing common urban goods will unlock collective strength." },
                { "game.card.effect.g_semillas_libres.default", "Shared community harvest: {0} participants gain +2 Wellbeing." },
                { "game.card.effect.g_turismo_depredador.hit", "Touristification empties neighborhoods: every participant loses 1 Legitimacy." },
                { "game.card.effect.g_turismo_depredador.safe", "Organized neighbors stop illegal tourist rentals without any losses." },
                { "game.card.effect.g_transicion_energetica.default", "Shared self-consumption is underway: every participant gains +1 Wellbeing." },
                { "game.card.effect.g_renta_basica.default", "A dignified living floor is guaranteed: {0} participants receive +2 Wellbeing." },
                { "game.card.effect.g_banco_tiempo.default", "Reciprocal neighborhood exchange! Everyone gains +1 Wellbeing and +1 Legitimacy." },
                { "game.card.effect.g_patentes_salud.default", "Regressive healthcare co-payments: {0} participants lose 1 Wellbeing." },
                { "game.card.effect.g_educacion_popular.default", "A vibrant collective debate! Everyone gains +2 Legitimacy." },
                { "game.card.effect.g_movilidad_sostenible.default", "A breathable city: {0} active participants gain +1 Wellbeing." },
                { "game.card.effect.g_fondo_resiliencia.rescue", "Emergency mutual aid is activated for {0} vulnerable participants (+2 Wellbeing)." },
                { "game.card.effect.g_fondo_resiliencia.preventive", "The common fund strengthens preventive cohesion (+1 Legitimacy for everyone)." },
                { "game.card.effect.sit_taller_reparacion.default", "{0} learned to repair their tools independently (+2 Wellbeing, +1 Legitimacy)." },
                { "game.card.effect.sit_redada.noCitizen", "{0} suffered harassment during an immigration check (-2 Wellbeing)." },
                { "game.card.effect.sit_redada.citizen", "{0} acted as a supportive witness and helped stop institutional violence (+1 Legitimacy)." },
                { "game.card.effect.sit_caja_resistencia.default", "{0} contributed to the community strike fund (-1 Wellbeing, +2 Legitimacy)." },
                { "game.card.effect.sit_desalojo_frenado.default", "Eviction halted at the doorway! {0} boosts the morale of the struggle (+3 Legitimacy)." },
                { "game.card.effect.sit_agotamiento.default", "{0} needs to slow down and receive care (-2 Wellbeing)." },
                { "game.card.effect.sit_server_comunitario.default", "{0} deployed sovereign digital infrastructure (+2 Legitimacy)." },
                { "game.card.effect.sit_asamblea_inquilinas.default", "{0} organized the tenants' block assembly (+1 Wellbeing, +2 Legitimacy)." },
                { "game.card.effect.sit_huerta_escolar.default", "{0} harvested fresh vegetables in the school garden (+2 Wellbeing)." },
                { "game.card.effect.sit_multa_protesta.default", "{0} faced a solidarity fine (-1 Wellbeing, +2 Legitimacy)." },
                { "game.card.effect.sit_radio_libre.default", "{0} amplified the neighborhood's voice on a free radio station (+1 Wellbeing, +2 Legitimacy)." },
                { "game.card.effect.sit_cuidados_compartidos.default", "{0} enjoys liberated time thanks to shared care (+3 Wellbeing)." },
                { "game.card.effect.sit_especulacion_alquiler.default", "{0} faces speculative rent increases (-{1} Wellbeing)." },
                { "game.card.effect.sit_comedor_popular.default", "{0} shares a meal at the community kitchen (+2 Wellbeing, +1 Legitimacy)." },
                { "game.card.effect.sit_bici_taller.default", "{0} takes to the streets by bicycle (+1 Wellbeing, +2 Legitimacy)." },
                { "game.card.effect.sit_brecha_digital.highShare", "{0} gets around the paywall using open resources (+1 Legitimacy)." },
                { "game.card.effect.sit_brecha_digital.lowShare", "{0} is excluded by closed licenses (-1 Legitimacy)." },
                { "game.card.effect.sit_apoyo_mutuo.default", "{0} strengthens the solidarity pantry (+2 Legitimacy)." },
                { "game.card.effect.sit_reconversion_solar.default", "{0} connects the neighborhood to clean energy (+2 Wellbeing, +1 Legitimacy)." },
                { "game.card.effect.sit_guarderia_comunitaria.default", "{0} promotes the community preschool (+2 Wellbeing, +2 Legitimacy)." },
                { "game.card.effect.sit_corte_suministro.default", "{0} resists an unjust service cut (-2 Wellbeing)." },
                { "game.card.effect.sit_archivo_memoria.default", "{0} documents neighborhood memory in the public domain (+2 Legitimacy)." },
                { "game.card.effect.sit_banco_herramientas.default", "{0} opens the tool library (+2 Wellbeing, +1 Legitimacy)." },
                { "game.card.effect.sit_defensa_costa.default", "{0} defends the common coastline (+1 Wellbeing, +2 Legitimacy)." },
                { "game.card.effect.sit_medicina_integrativa.default", "{0} receives collective psychosocial support (+3 Wellbeing)." },
                { "game.card.effect.sit_consulta_ciudadana.default", "{0} leads the participatory consultation (+3 Legitimacy)." }
            ,
                { "game.agora.assembly_started", "Collective uprising! The community gathers in the Agora to choose which category to turn into commons." },
                { "game.agora.stay", "{0} keeps the Agora assembly going (-1 Wellbeing, +1 Neighborhood Reputation, round {1})." },
                { "game.agora.insurrection", "Collective vote successful! {0} goods in the {1} category became Common. Everyone left the Agora with +3 Neighborhood Reputation." },
                { "game.speculators.turn.rescue_pending", "Speculator turn ended with {0} actions; the group must decide whether to rescue the detained participant." },
                { "game.speculators.turn.round_ready", "Speculator turn ended with {0} actions; the round can advance." },
                { "game.turn.next_player", "It is {0}'s turn." },
                { "game.turn.round_started", "Round {0} begins with a Global Card." },
                { "game.rescue.detention", "{0} spent {1} Wellbeing to rescue {2} (+4 Neighborhood Reputation)." },
                { "game.rescue.in_turn", "{0} rescued {1} for {2} Wellbeing (+4 Neighborhood Reputation). The rescuer's turn continues." },
                { "game.rescue.skipped", "The group continues without rescuing the detained participant." }
            ,
                { "game.tile.no_landing", "No tile was found at the current position." },
                { "game.tile.start", "Rest at START (+{0} Wellbeing, +1 Legitimacy)." },
                { "game.tile.bureaucracy_decision", "The Bureaucracy decision must be resolved." },
                { "game.tile.crowdfunding_decision", "The Crowdfunding decision must be resolved." },
                { "game.tile.assembly", "Joined the neighborhood Assembly (-2 Wellbeing, +2 Legitimacy, +2 Neighborhood Reputation)." },
                { "game.tile.bank", "Landed on the private Bank! Lose 6 Wellbeing and -2 Neighborhood Reputation." },
                { "game.tile.casino", "Landed on the Casino! Lose 6 Legitimacy and -2 Neighborhood Reputation." },
                { "game.tile.detention", "Detained at the Detention Center for 1 round." },
                { "game.tile.tragedy.empty", "Tragedy of the Commons: there were no Common Goods to sacrifice." },
                { "game.tile.tragedy.decision", "The assembly must agree on up to three Common Goods to privatize." },
                { "game.tile.inalienable", "Visited an inalienable common space (+2 Wellbeing, +2 Legitimacy)." },
                { "game.tile.common_resource", "Enjoyed the Common Good “{0}” (+{1} Wellbeing, +{2} Legitimacy)." },
                { "game.tile.resource_decision", "The good is {0}: the participant may unlock it or pass." },
                { "game.tile.default", "No additional action is required on this tile." }
            });
        }
    }
}
