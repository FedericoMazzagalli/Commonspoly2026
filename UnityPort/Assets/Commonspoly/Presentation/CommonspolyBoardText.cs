using System.Collections.Generic;
using Commonspoly.Core.Data;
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


        private static readonly Dictionary<string, string> EnglishDescriptions =
            new Dictionary<string, string>
            {
                { "SALIDA", "Starting point for all Characters and Speculators." },
                { "COSTA", "Shared coastal space for free enjoyment and protection of marine biodiversity." },
                { "HOSPITAL", "Hospital infrastructure and comprehensive community healthcare." },
                { "SIT_1", "Draw a Situation Card and resolve its immediate impact." },
                { "COOPERATIVA", "Inalienable Common Good. Grants +2 Wellbeing and +2 Legitimacy when visited." },
                { "TRANVIA", "Accessible, decarbonized public collective transport." },
                { "MUSEO", "Shared cultural heritage, living archive and open historical memory." },
                { "JARDIN", "Urban green lung and nearby climate refuge." },
                { "EDIFICIO_ABANDONADO", "Vacant property that may be occupied by neighbors or targeted for real-estate speculation." },
                { "SAUNA", "Social thermal space for self-care and preventive health." },
                { "BUROCRACIA", "Special tile: You may pay 6 Wellbeing to turn 1 Private Good into a Public Good." },
                { "GRANJA_ECO", "Peasant agroecology and food sovereignty without agrochemicals." },
                { "BIBLIOTECA", "Universal access to knowledge, book lending and shared tools." },
                { "SIT_2", "Draw a Situation Card and resolve its immediate impact." },
                { "RED_P2P", "Inalienable Common Good. Decentralized infrastructure: +2 Wellbeing and +2 Legitimacy." },
                { "SALA_CONCIERTOS", "Self-managed performance venue for community culture." },
                { "PARQUE_INFANTIL", "Community play area for collective childcare and free play." },
                { "HUERTO_URBANO", "Inalienable Common Good. Solidarity neighborhood growing: +2 Wellbeing and +2 Legitimacy." },
                { "CENTRO_DETENCION", "Repressive administrative detention. Solidarity rescue is required to get free." },
                { "RESIDENCIA_MAYORES", "Dignified intergenerational care in the face of market abandonment." },
                { "TRAGEDIA_COMUNES", "Alert! Immediately forces the privatization of 3 Common Goods (inalienable goods are exempt)." },
                { "PARQUE", "Large metropolitan park open to everyone." },
                { "COLEGIO", "Inclusive, secular public school focused on critical thinking." },
                { "SIT_3", "Draw a Situation Card and resolve its immediate impact." },
                { "CENTRO_SOCIAL", "Inalienable Common Good. Liberated meeting space: +2 Wellbeing and +2 Legitimacy." },
                { "SKATE_PARK", "Youth-led self-managed facilities and community use of public space." },
                { "PISCINA", "Public swimming facilities for recreation and community physical therapy." },
                { "ESTACION_CARGA", "Community renewable energy and clean charging points." },
                { "BANCO", "Financial trap! If you land here, you lose 6 Wellbeing points." },
                { "RUTA_CICLISTA", "Protected cycle route connecting outlying neighborhoods with the city center." },
                { "ASAMBLEA", "Direct democracy: Lose 2 Wellbeing points but gain 2 Legitimacy." },
                { "TIENDA_ECOLOGICA", "Inalienable Common Good. Fair cooperative trade: +2 Wellbeing and +2 Legitimacy." },
                { "UNIVERSIDAD", "Free public university and scientific outreach without abusive patents." },
                { "SIT_4", "Draw a Situation Card and resolve its immediate impact." },
                { "HACKLAB", "Inalienable Common Good. Code laboratory and technological sovereignty: +2 Wellbeing and +2 Legitimacy." },
                { "SALUD_MENTAL", "Collective psychosocial support in the face of loneliness and uncertainty." },
                { "CASINO", "Speculative trap! If you land here, you lose 6 Legitimacy points." },
                { "CANTERA", "Degraded area undergoing community ecological restoration." },
                { "CROWDFUNDING", "Solidarity fund: Every 1 Wellbeing you donate to another player grants you 2 Legitimacy." },
                { "INFRAESTRUCTURA", "Community distributed solar self-consumption network." },
                { "COL_RIO", "Living urban river channel. Access route to the Central Agora." },
                { "COL_TEATRO", "Theatre of the Oppressed. Eastern access to the Central Agora." },
                { "COL_YOGA", "Somatic health and collective breathing. Path to the Agora." },
                { "COL_MERCADO", "Neighborhood proximity trade. Roll the exact number to enter the Central Agora!" },
                { "COL_CITAS", "Space for free affection and relationships. Second step toward the Agora." },
                { "COL_TREN", "Local rail hub. Roll the exact number to enter the Central Agora!" },
                { "COL_PRIMERAS_DATES", "Community care and meeting center." },
                { "COL_INTERNET", "Community network without commercial censorship. Path to the Agora." },
                { "COL_CALLE", "Car-free route. Roll the exact number to enter the Central Agora!" },
                { "COL_BANOS", "Dignified hygiene and free water. Northern access to the Agora." },
                { "COL_RESERVA", "Native flora sanctuary. Roll the exact number to enter the Central Agora!" },
                { "COL_POLI", "Non-competitive grassroots sports. Western access to the Agora." },
                { "COL_GRIFO", "The human right to universal drinking water. Path to the Agora." },
                { "COL_TAP_WATER", "Public and community management of water." },
                { "COL_MARKET", "Local cooperative food market." },
                { "COL_CASINO", "Space for debate and economic resistance." },
                { "AGORA_CENTRAL", "The assembly heart of Commonspoly. Bring together 3 characters with enough collective Legitimacy to de-privatize an entire category of goods!" }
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

        public static string NameById(int tileId)
        {
            var tile = BoardTileCatalog.CreateInitialTiles().Find(candidate => candidate.Id == tileId);
            return tile == null
                ? tileId.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : Name(tile);
        }

        public static string Description(BoardTile tile)
        {
            if (tile == null) return string.Empty;
            string english;
            var fallback = CommonspolyLocalization.CurrentLocale.StartsWith("en", System.StringComparison.OrdinalIgnoreCase) &&
                           EnglishDescriptions.TryGetValue(tile.Code ?? string.Empty, out english)
                ? english : tile.Description;
            return CommonspolyLocalization.Get("board." + tile.Code + ".description", fallback);
        }
    }
}
