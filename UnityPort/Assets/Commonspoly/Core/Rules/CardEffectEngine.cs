using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    public sealed class CardEffectResult
    {
        public string CardId;
        public string Message;
        public string OutcomeKey = "default";
        public string MessageKey;
        public string[] MessageArguments = new string[0];
        public List<RuleMessage> AdditionalMessages = new List<RuleMessage>();
        public Dictionary<string, object> OutcomeParams = new Dictionary<string, object>();
        public bool Applied;
    }

    /// <summary>
    /// Executable card effects ported from src/data/cards.ts.
    /// This layer deliberately contains no Unity APIs, so the same effect can be
    /// validated in EditMode tests and executed by local or server-authoritative games.
    /// </summary>
    public static class CardEffectEngine
    {
        public static CardEffectResult ApplyGlobal(GameState state, string cardId)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (state.Players == null || state.Tiles == null)
                throw new InvalidOperationException("The match state is incomplete.");

            var players = state.Players;
            var tiles = state.Tiles;
            var result = new CardEffectResult { CardId = cardId, Applied = true };
            int count;

            switch (cardId)
            {
                case "g_clima":
                    count = tiles.Count(t => t.GoodType == GoodType.Environment && t.State == GoodState.Common);
                    if (count >= 3)
                    {
                        players.ForEach(p => p.Wellness += 1);
                        Set(result, "success", "¡Gracias a los refugios verdes comunes, cada personaje gana +1 Punto de Bienestar!");
                    }
                    else Set(result, "fail", "El calor arrecia pero no hay suficientes espacios verdes comunes consolidados aún.");
                    break;

                case "g_huelga_cuidados":
                    players.ForEach(p => p.Legitimacy += 2);
                    Set(result, "default", "¡La huelga de cuidados une los lazos colectivos! Cada personaje recibe +2 Puntos de Legitimidad.");
                    break;

                case "g_fondos_buitre":
                    count = 0;
                    foreach (var p in players)
                        if (p.Wellness < 4 && p.Wellness > 1) { p.Wellness -= 1; count++; }
                    Set(result, "default", $"La escalada del coste de vida golpea a los más vulnerables ({count} personajes pierden 1 Bienestar).", ("count", count));
                    break;

                case "g_ciencia_abierta":
                    count = tiles.Count(t => t.GoodType == GoodType.Knowledge && t.State == GoodState.Common);
                    if (count >= 2)
                    {
                        players.ForEach(p => p.Wellness += 1);
                        Set(result, "success", "¡La liberación de patentes médicas alivia a toda la población! Todos ganan +1 Bienestar.");
                    }
                    else Set(result, "fail", "El conocimiento sigue en manos privadas y corporativas; no se activó la mejora.");
                    break;

                case "g_asamblea_barrial":
                    players.ForEach(p => { p.Legitimacy += 1; p.Wellness += 1; });
                    Set(result, "default", "¡La asamblea barrial fortalece el tejido comunitario! Todos ganan +1 Bienestar y +1 Legitimidad.");
                    break;

                case "g_inflacion":
                    count = 0;
                    foreach (var p in players)
                    {
                        var tile = tiles.FirstOrDefault(t => t.Id == p.Position);
                        if (tile == null || (tile.State != GoodState.Common && tile.Category != TileCategory.InalienableCommon))
                        {
                            p.Wellness = Math.Max(1, p.Wellness - 1);
                            count++;
                        }
                    }
                    Set(result, "default", $"Facturas desorbitadas: {count} personajes desprotegidos fuera de bienes comunes pierden 1 Bienestar.", ("count", count));
                    break;

                case "g_red_solidaridad":
                    players.ForEach(p => p.Wellness += 1);
                    Set(result, "default", "¡Canastas agroecológicas frescas para todo el mundo! Cada personaje suma +1 Bienestar.");
                    break;

                case "g_auditoria_deuda":
                    count = tiles.Count(t =>
                        (t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry) &&
                        (t.State == GoodState.Public || t.State == GoodState.Common));
                    if (count >= 6)
                    {
                        players.ForEach(p => p.Legitimacy += 2);
                        Set(result, "success", $"¡Auditoría exitosa ({count} bienes protegidos)! Toda la mesa gana +2 Legitimidad.", ("count", count));
                    }
                    else Set(result, "fail", "La opacidad financiera frena la auditoría: aún faltan bienes públicos o comunes.");
                    break;

                case "g_agua_comun":
                    count = 0;
                    foreach (var p in players)
                        if (p.Wellness < 5) { p.Wellness += 2; count++; }
                    if (count > 0)
                        Set(result, "boosted", $"¡Agua común para todas! {count} personajes vulnerables recuperan +2 Bienestar.", ("count", count));
                    else
                        Set(result, "stable", "Todas las jugadoras ya cuentan con hidratación y bienestar estable.", ("count", 0));
                    break;

                case "g_soberania_tecnologica":
                    count = 0;
                    foreach (var p in players)
                        if (p.Share >= 4) { p.Legitimacy += 2; count++; }
                    Set(result, "default", $"Redes federadas activas: {count} referentes del conocimiento ganan +2 Legitimidad.", ("count", count));
                    break;

                case "g_derecho_ciudad":
                    count = tiles.Count(t => t.GoodType == GoodType.Urban && t.State == GoodState.Common);
                    if (count >= 2)
                    {
                        players.ForEach(p => { p.Wellness += 1; p.Legitimacy += 1; });
                        Set(result, "success", "¡Victoria vecinal contra la gentrificación! Todos ganan +1 Bienestar y +1 Legitimidad.");
                    }
                    else Set(result, "fail", "El mercado inmobiliario sigue tenso; consolidar bienes urbanos comunes desbloqueará fuerza.");
                    break;

                case "g_semillas_libres":
                    count = 0;
                    foreach (var p in players)
                        if (p.Regenerate >= 3) { p.Wellness += 2; count++; }
                    Set(result, "default", $"Cosecha comunitaria compartida: {count} personajes ganan +2 Bienestar.", ("count", count));
                    break;

                case "g_turismo_depredador":
                    var urbanPrivate = tiles.Count(t => t.GoodType == GoodType.Urban && t.State == GoodState.Private);
                    var urbanCommon = tiles.Count(t => t.GoodType == GoodType.Urban && t.State == GoodState.Common);
                    if (urbanPrivate > urbanCommon)
                    {
                        players.ForEach(p => p.Legitimacy = Math.Max(0, p.Legitimacy - 1));
                        Set(result, "hit", "La turistificación vacía los barrios: cada personaje pierde 1 Punto de Legitimidad.");
                    }
                    else Set(result, "safe", "El vecindario organizado frena los pisos turísticos ilegales sin pérdidas.");
                    break;

                case "g_transicion_energetica":
                    players.ForEach(p => p.Wellness += 1);
                    Set(result, "default", "Autoconsumo compartido en marcha: cada personaje recibe +1 Punto de Bienestar.");
                    break;

                case "g_renta_basica":
                    count = 0;
                    foreach (var p in players)
                        if (p.Wellness < 6) { p.Wellness += 2; count++; }
                    Set(result, "default", $"Piso digno garantizado: {count} personajes reciben +2 Bienestar.", ("count", count));
                    break;

                case "g_banco_tiempo":
                    players.ForEach(p => { p.Wellness += 1; p.Legitimacy += 1; });
                    Set(result, "default", "¡Intercambio recíproco en los barrios! Cada personaje gana +1 Bienestar y +1 Legitimidad.");
                    break;

                case "g_patentes_salud":
                    count = 0;
                    foreach (var p in players)
                    {
                        var tile = tiles.FirstOrDefault(t => t.Id == p.Position);
                        var safe = tile != null && (tile.State == GoodState.Common || tile.Category == TileCategory.InalienableCommon);
                        if (!safe && p.Care < 4 && p.Wellness > 1) { p.Wellness -= 1; count++; }
                    }
                    Set(result, "default", $"Copago sanitario regresivo: {count} personajes pierden 1 Punto de Bienestar.", ("count", count));
                    break;

                case "g_educacion_popular":
                    players.ForEach(p => p.Legitimacy += 2);
                    Set(result, "default", "¡Debate colectivo vibrante! Todos los personajes obtienen +2 Puntos de Legitimidad.");
                    break;

                case "g_movilidad_sostenible":
                    count = 0;
                    foreach (var p in players)
                        if (!p.IsDetained) { p.Wellness += 1; count++; }
                    Set(result, "default", $"Ciudad respirable: {count} personajes activos ganan +1 Punto de Bienestar.", ("count", count));
                    break;

                case "g_fondo_resiliencia":
                    var vulnerable = players.Where(p => p.IsDetained || p.Wellness <= 2).ToList();
                    if (vulnerable.Count > 0)
                    {
                        vulnerable.ForEach(p => p.Wellness += 2);
                        Set(result, "rescue", $"Apoyo mutuo de emergencia activado para {vulnerable.Count} compañeras vulnerables (+2 Bienestar).", ("count", vulnerable.Count));
                    }
                    else
                    {
                        players.ForEach(p => p.Legitimacy += 1);
                        Set(result, "preventive", "La caja común refuerza la cohesión preventiva (+1 Legitimidad para todas).");
                    }
                    break;

                default:
                    return new CardEffectResult { CardId = cardId, Applied = false, OutcomeKey = "unknown", Message = "Efecto global todavía no registrado." };
            }

            return result;
        }

        public static CardEffectResult ApplySituation(GameState state, string playerId, string cardId)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var player = state.Players?.FirstOrDefault(p => p.Id == playerId);
            if (player == null) throw new ArgumentException("Unknown player ID: " + playerId, nameof(playerId));
            var result = new CardEffectResult { CardId = cardId, Applied = true };
            var name = player.Name;

            switch (cardId)
            {
                case "sit_taller_reparacion":
                    player.Wellness += 2; player.Legitimacy += 1;
                    Set(result, "default", $"{name} aprendió a reparar sus herramientas de forma autónoma (+2 Bienestar, +1 Legitimidad).", ("name", name));
                    break;
                case "sit_redada":
                    if (!player.HasCitizenship)
                    {
                        player.Wellness = Math.Max(1, player.Wellness - 2);
                        Set(result, "noCitizen", $"{name} sufrió el hostigamiento del control migratorio (-2 Bienestar).", ("name", name));
                    }
                    else
                    {
                        player.Legitimacy += 1;
                        Set(result, "citizen", $"{name} apoyó como testigo solidario frenando la violencia institucional (+1 Legitimidad).", ("name", name));
                    }
                    break;
                case "sit_caja_resistencia":
                    var wellCost = Math.Min(1, Math.Max(0, player.Wellness - 1));
                    player.Wellness -= wellCost; player.Legitimacy += 2;
                    Set(result, "default", $"{name} donó a la caja de resistencia comunitaria (-{wellCost} Bienestar, +2 Legitimidad).", ("name", name), ("cost", wellCost));
                    break;
                case "sit_desalojo_frenado":
                    player.Legitimacy += 3;
                    Set(result, "default", $"¡Desahucio paralizado en el portal! {name} refuerza la moral de lucha (+3 Legitimidad).", ("name", name));
                    break;
                case "sit_agotamiento":
                    player.Wellness = Math.Max(1, player.Wellness - 2);
                    Set(result, "default", $"{name} necesita frenar y recibir cuidados (-2 Bienestar).", ("name", name));
                    break;
                case "sit_server_comunitario":
                    player.Legitimacy += 2;
                    Set(result, "default", $"{name} desplegó infraestructura digital soberana (+2 Legitimidad).", ("name", name));
                    break;
                case "sit_asamblea_inquilinas":
                    player.Legitimacy += 2; player.Wellness += 1;
                    Set(result, "default", $"{name} articula la asamblea de bloque (+1 Bienestar, +2 Legitimidad).", ("name", name));
                    break;
                case "sit_huerta_escolar":
                    player.Wellness += 2;
                    Set(result, "default", $"{name} cosecha verduras frescas en la huerta escolar (+2 Bienestar).", ("name", name));
                    break;
                case "sit_multa_protesta":
                    player.Wellness = Math.Max(1, player.Wellness - 1); player.Legitimacy += 2;
                    Set(result, "default", $"{name} afronta una multa solidaria (-1 Bienestar, +2 Legitimidad).", ("name", name));
                    break;
                case "sit_radio_libre":
                    player.Legitimacy += 2; player.Wellness += 1;
                    Set(result, "default", $"{name} amplifica la voz del barrio en radio libre (+1 Bienestar, +2 Legitimidad).", ("name", name));
                    break;
                case "sit_cuidados_compartidos":
                    player.Wellness += 3;
                    Set(result, "default", $"{name} disfruta de tiempo liberado gracias a los cuidados compartidos (+3 Bienestar).", ("name", name));
                    break;
                case "sit_especulacion_alquiler":
                    var loss = player.SocialClass == "BAJA" ? 2 : 1;
                    player.Wellness = Math.Max(1, player.Wellness - loss);
                    Set(result, "default", $"{name} soporta el encarecimiento especulativo (-{loss} Bienestar).", ("name", name), ("loss", loss));
                    break;
                case "sit_comedor_popular":
                    player.Wellness += 2; player.Legitimacy += 1;
                    Set(result, "default", $"{name} comparte mesa en el comedor popular (+2 Bienestar, +1 Legitimidad).", ("name", name));
                    break;
                case "sit_bici_taller":
                    player.Wellness += 1; player.Legitimacy += 2;
                    Set(result, "default", $"{name} toma la calle en bici (+1 Bienestar, +2 Legitimidad).", ("name", name));
                    break;
                case "sit_brecha_digital":
                    if (player.Share >= 4)
                    {
                        player.Legitimacy += 1;
                        Set(result, "highShare", $"{name} sortea el muro de pago con recursos abiertos (+1 Legitimidad).", ("name", name));
                    }
                    else
                    {
                        player.Legitimacy = Math.Max(0, player.Legitimacy - 1);
                        Set(result, "lowShare", $"{name} queda excluida por licencias cerradas (-1 Legitimidad).", ("name", name));
                    }
                    break;
                case "sit_apoyo_mutuo":
                    player.Legitimacy += 2;
                    Set(result, "default", $"{name} refuerza la despensa solidaria (+2 Legitimidad).", ("name", name));
                    break;
                case "sit_reconversion_solar":
                    player.Wellness += 2; player.Legitimacy += 1;
                    Set(result, "default", $"{name} conecta energía limpia vecinal (+2 Bienestar, +1 Legitimidad).", ("name", name));
                    break;
                case "sit_guarderia_comunitaria":
                    player.Wellness += 2; player.Legitimacy += 2;
                    Set(result, "default", $"{name} impulsa la escuelita comunitaria (+2 Bienestar, +2 Legitimidad).", ("name", name));
                    break;
                case "sit_corte_suministro":
                    player.Wellness = Math.Max(1, player.Wellness - 2);
                    Set(result, "default", $"{name} resiste un corte de suministro injusto (-2 Bienestar).", ("name", name));
                    break;
                case "sit_archivo_memoria":
                    player.Legitimacy += 2;
                    Set(result, "default", $"{name} documenta la memoria vecinal en dominio público (+2 Legitimidad).", ("name", name));
                    break;
                case "sit_banco_herramientas":
                    player.Wellness += 2; player.Legitimacy += 1;
                    Set(result, "default", $"{name} estrena la biblioteca de herramientas (+2 Bienestar, +1 Legitimidad).", ("name", name));
                    break;
                case "sit_defensa_costa":
                    player.Wellness += 1; player.Legitimacy += 2;
                    Set(result, "default", $"{name} defiende el litoral común (+1 Bienestar, +2 Legitimidad).", ("name", name));
                    break;
                case "sit_medicina_integrativa":
                    player.Wellness += 3;
                    Set(result, "default", $"{name} recibe sostén psicosocial colectivo (+3 Bienestar).", ("name", name));
                    break;
                case "sit_consulta_ciudadana":
                    player.Legitimacy += 3;
                    Set(result, "default", $"{name} lidera la consulta participativa (+3 Legitimidad).", ("name", name));
                    break;
                default:
                    return new CardEffectResult { CardId = cardId, Applied = false, OutcomeKey = "unknown", Message = "Efecto de situación todavía no registrado." };
            }
            return result;
        }

        private static void Set(CardEffectResult result, string outcomeKey, string message, params (string Key, object Value)[] values)
        {
            result.OutcomeKey = outcomeKey;
            result.Message = message;
            result.MessageKey = "game.card.effect." + result.CardId + "." + outcomeKey;
            result.MessageArguments = new string[values.Length];
            for (var i = 0; i < values.Length; i++)
            {
                var pair = values[i];
                result.OutcomeParams[pair.Key] = pair.Value;
                result.MessageArguments[i] = Convert.ToString(pair.Value, CultureInfo.InvariantCulture) ?? string.Empty;
            }
        }
    }
}
