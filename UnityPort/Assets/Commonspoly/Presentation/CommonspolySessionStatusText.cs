using System;
using System.Collections.Generic;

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

        public static string Localize(string message)
        {
            if (string.IsNullOrEmpty(message)) return message ?? string.Empty;

            string key;
            if (ExactKeys.TryGetValue(message, out key))
                return CommonspolyLocalization.Get(key, message);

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
