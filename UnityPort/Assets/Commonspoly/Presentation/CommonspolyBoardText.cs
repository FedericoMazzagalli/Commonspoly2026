using System.Collections.Generic;
using Commonspoly.Core.Domain;

namespace Commonspoly.Presentation
{
    /// <summary>Localized board names keyed by stable tile code. Rules and tile IDs remain unchanged.</summary>
    public static class CommonspolyBoardText
    {
        private static readonly Dictionary<string, string> EnglishNames =
            new Dictionary<string, string>
            {
                { "SALIDA", "START" },
                { "COSTA", "Coast" },
                { "HOSPITAL", "Hospital" },
                { "SIT_1", "Situation" },
                { "COOPERATIVA", "Cooperative" },
                { "TRANVIA", "Tram" },
                { "MUSEO", "Museum" },
                { "JARDIN", "Garden" },
                { "EDIFICIO_ABANDONADO", "Abandoned Building" },
                { "SAUNA", "Sauna" },
                { "BUROCRACIA", "Bureaucracy" },
                { "GRANJA_ECO", "Eco Farm" },
                { "BIBLIOTECA", "Library" },
                { "SIT_2", "Situation" },
                { "RED_P2P", "Peer-to-Peer Network" },
                { "SALA_CONCIERTOS", "Concert Hall" },
                { "PARQUE_INFANTIL", "Playground" },
                { "HUERTO_URBANO", "Urban Garden" },
                { "CENTRO_DETENCION", "Detention Center" },
                { "RESIDENCIA_MAYORES", "Senior Residence" },
                { "TRAGEDIA_COMUNES", "Tragedy of the Commons" },
                { "PARQUE", "Park" },
                { "COLEGIO", "School" },
                { "SIT_3", "Situation" },
                { "CENTRO_SOCIAL", "Community Center" },
                { "SKATE_PARK", "Skate Park" },
                { "PISCINA", "Public Pool" },
                { "ESTACION_CARGA", "Charging Station" },
                { "BANCO", "Private Bank" },
                { "RUTA_CICLISTA", "Cycle Route" },
                { "ASAMBLEA", "Assembly" },
                { "TIENDA_ECOLOGICA", "Eco Store" },
                { "UNIVERSIDAD", "University" },
                { "SIT_4", "Situation" },
                { "HACKLAB", "Hacklab" },
                { "SALUD_MENTAL", "Mental Health Center" },
                { "CASINO", "Casino" },
                { "CANTERA", "Former Quarry" },
                { "CROWDFUNDING", "Crowdfunding" },
                { "INFRAESTRUCTURA", "Electric Infrastructure" },
                { "COL_RIO", "River" },
                { "COL_TEATRO", "Theatre" },
                { "COL_YOGA", "Yoga Center" },
                { "COL_MERCADO", "Food Market" },
                { "COL_CITAS", "Dating Center" },
                { "COL_TREN", "Train Station" },
                { "COL_PRIMERAS_DATES", "First Dates" },
                { "COL_INTERNET", "Free Internet" },
                { "COL_CALLE", "Pedestrian Street" },
                { "COL_BANOS", "Public Toilets" },
                { "COL_RESERVA", "Nature Reserve" },
                { "COL_POLI", "Sports Center" },
                { "COL_GRIFO", "Tap Water" },
                { "COL_TAP_WATER", "Drinking Water" },
                { "COL_MARKET", "Market" },
                { "COL_CASINO", "Casino Ring" },
                { "AGORA_CENTRAL", "CENTRAL AGORA" }
            };

        public static string Name(BoardTile tile)
        {
            if (tile == null) return string.Empty;
            string english;
            var fallback = CommonspolyLocalization.CurrentLocale.StartsWith("en", System.StringComparison.OrdinalIgnoreCase) &&
                           EnglishNames.TryGetValue(tile.Code ?? string.Empty, out english)
                ? english : tile.DisplayName;
            return CommonspolyLocalization.Get("board." + tile.Code + ".name", fallback);
        }
    }
}
