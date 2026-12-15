using System;
using System.Collections.Generic;

namespace Commonspoly.Presentation
{
    /// <summary>Reviewed English presentation copy for the 44 base cards. Gameplay data remains in CardCatalog.</summary>
    public static class CommonspolyCardText
    {
        private static readonly Dictionary<string, string[]> English =
            new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                { "g_clima", new[] { "Extreme Heatwave and Climate Shelters", "An unprecedented heatwave strikes the metropolis. Common environmental goods protect the population; every character gains +1 Wellbeing Point if at least 3 environmental goods are Common." } },
                { "g_huelga_cuidados", new[] { "General Care Strike", "Domestic workers and feminist collectives occupy public squares. The community reflects on the reproductive value of life. All characters gain +2 Legitimacy Points." } },
                { "g_fondos_buitre", new[] { "Vulture Fund Real-Estate Offensive", "International speculative pressure hits the rental market. Each character with fewer than 4 Wellbeing Points loses 1 Wellbeing Point as the cost of living rises." } },
                { "g_ciencia_abierta", new[] { "Open Science and Free Vaccines Pact", "Rebel scientists release crucial medical patents. If at least 2 knowledge goods have become Common, all characters recover +1 Wellbeing Point." } },
                { "g_asamblea_barrial", new[] { "Decentralized Popular Assembly", "Neighborhoods self-organize to coordinate solidarity pantries and mutual-aid networks. All characters gain +1 Legitimacy Point and +1 Wellbeing Point." } },
                { "g_inflacion", new[] { "Energy Crisis and Speculative Inflation", "Power corporations raise their rates. All characters lose 1 Wellbeing Point unless they are on a Common Good tile." } },
                { "g_red_solidaridad", new[] { "Federal Food Sovereignty Network", "Agroecological farmers distribute fresh food baskets at fair prices through social centers. Every character in the game gains +1 Wellbeing Point." } },
                { "g_auditoria_deuda", new[] { "Citizen Audit of Illegitimate Debt", "A neighborhood platform audits abusive public contracts. If there are at least 6 Public or Common goods, each character gains +2 Legitimacy." } },
                { "g_agua_comun", new[] { "Remunicipalization and Community Water Management", "Neighborhood councils reclaim the water cycle. Characters with fewer than 5 Wellbeing Points recover +2 Wellbeing Points." } },
                { "g_soberania_tecnologica", new[] { "Free Software and Mesh Networks Summit", "Hacklabs and libraries deploy free networks without corporate tracking. Characters with Sharing skill ≥ 4 gain +2 Legitimacy." } },
                { "g_derecho_ciudad", new[] { "Tenants' Unions in Action", "Organized buildings stop abusive rent increases. If at least 2 Urban goods are Common, all characters gain +1 Wellbeing and +1 Legitimacy." } },
                { "g_semillas_libres", new[] { "Open Native Seed Bank", "Urban gardens and farms exchange free seed varieties. All characters with Regeneration ≥ 3 gain +2 Wellbeing." } },
                { "g_turismo_depredador", new[] { "Tourism Platform Pressure", "Speculators move closer to the urban core. If there are more Private than Common Urban goods, each character loses 1 Legitimacy." } },
                { "g_transicion_energetica", new[] { "Community Solar Energy", "Cooperative rooftops feed clean energy into the neighborhood. All characters gain +1 Wellbeing Point." } },
                { "g_renta_basica", new[] { "Universal Basic Income Pilot", "Unconditional support reduces precarity. All characters with fewer than 6 Wellbeing gain +2 Wellbeing Points." } },
                { "g_banco_tiempo", new[] { "Metropolitan Time-Banking Network", "Solidarity-based exchange of knowledge and care brings people onto equal footing. Everyone at the table gains +1 Wellbeing and +1 Legitimacy." } },
                { "g_patentes_salud", new[] { "Cuts and Co-payments in Marketized Healthcare", "Private clinics raise their fees. Characters with Care < 4 lose 1 Wellbeing unless they are on a Common or Inalienable tile." } },
                { "g_educacion_popular", new[] { "Popular Universities in the Squares", "Open workshops explore critical thinking and political ecology. All characters gain +2 Legitimacy Points." } },
                { "g_movilidad_sostenible", new[] { "Car-Free Day and Free Public Transport", "Bike lanes and free trams connect every district. All characters who are not detained gain +1 Wellbeing." } },
                { "g_fondo_resiliencia", new[] { "Common Fund Against Speculative Harassment", "If any player is detained or has Wellbeing ≤ 2, the others donate 1 virtual Legitimacy to generate an immediate +2 Wellbeing rescue." } },
                { "sit_taller_reparacion", new[] { "Community Repair Workshop", "You meet a collective that teaches people to repair bicycles and household appliances.", "You gain +2 Wellbeing Points and +1 Legitimacy Point." } },
                { "sit_redada", new[] { "Police Check and Racial Profiling", "Officers carry out random identity checks on public transport.", "If you do not have citizenship, you lose 2 Wellbeing Points due to harassment; if you do, you gain +1 Legitimacy for intervening." } },
                { "sit_caja_resistencia", new[] { "Contribution to the Strike Fund", "A neighborhood strike needs financial support to hold its ground.", "You choose to donate 1 Wellbeing Point to the collective fund and gain +2 Legitimacy Points." } },
                { "sit_desalojo_frenado", new[] { "Stop Evictions in the Neighborhood", "Hundreds of people sit in a building entrance to prevent a working family from being evicted.", "You gain +3 Legitimacy Points thanks to this popular victory." } },
                { "sit_agotamiento", new[] { "Activist Burnout Syndrome", "Too many meetings and an excessive workload take their toll.", "You must rest: lose 2 Wellbeing Points, but gain the empathy of your comrades." } },
                { "sit_server_comunitario", new[] { "Autonomous Community Server Node", "You configure a node in a neighborhood mesh network to share free knowledge.", "You gain +2 Legitimacy Points." } },
                { "sit_asamblea_inquilinas", new[] { "Tenants' Assembly and Rent Strike", "You organize your neighbors to negotiate collectively with the large property owner.", "You gain +2 Legitimacy and +1 Wellbeing thanks to housing security." } },
                { "sit_huerta_escolar", new[] { "Agroecological Beds in the Schoolyard", "You help plant the community's autumn garden with teachers and families.", "You gain +2 Wellbeing Points." } },
                { "sit_multa_protesta", new[] { "Administrative Fine for Peaceful Protest", "A gag law targets a visible action defending a green space.", "You lose 1 Wellbeing Point on legal expenses, but gain +2 Legitimacy." } },
                { "sit_radio_libre", new[] { "Night Show on the Neighborhood Free Radio", "You broadcast campaigns to reclaim the commons on community FM radio.", "You gain +2 Legitimacy Points and +1 Wellbeing Point." } },
                { "sit_cuidados_compartidos", new[] { "Shared Parenting and Rotating Care", "Several families share afternoons of mutual care to free up time for living.", "You recover +3 Wellbeing Points." } },
                { "sit_especulacion_alquiler", new[] { "Sudden Increase in Utilities and Housing Costs", "The landlord demands an abusive rent adjustment when the contract ends.", "If you are working class, you lose 2 Wellbeing; otherwise, you lose 1 Wellbeing." } },
                { "sit_comedor_popular", new[] { "Community Kitchen", "We prepare communal meals using surplus food from local markets.", "You gain +2 Wellbeing and +1 Legitimacy." } },
                { "sit_bici_taller", new[] { "Critical Mass Ride and Mobility Workshops", "You cycle in a mass ride demanding safe lanes on the avenues.", "You gain +1 Wellbeing and +2 Legitimacy." } },
                { "sit_brecha_digital", new[] { "Proprietary Licenses and the Digital Divide", "An educational platform imposes mandatory subscriptions and blocks free access.", "You lose 1 Legitimacy Point if Sharing < 4; otherwise, you gain +1 Legitimacy by freeing up study materials." } },
                { "sit_apoyo_mutuo", new[] { "Emergency Solidarity Pantry", "You distribute baskets of basic goods to households hit by unemployment.", "You gain +2 Legitimacy for strengthening community bonds." } },
                { "sit_reconversion_solar", new[] { "Neighborhood Solar Panel Installation", "You help build a small photovoltaic grid on the roof of the social center.", "You gain +2 Wellbeing and +1 Legitimacy." } },
                { "sit_guarderia_comunitaria", new[] { "Self-Managed Popular Nursery", "Neighbors and educators open a free, multilingual space for children.", "You gain +2 Wellbeing and +2 Legitimacy." } },
                { "sit_corte_suministro", new[] { "Electricity Cut Due to Energy Poverty", "An energy supplier cuts off power without warning during a cold spell.", "You lose 2 Wellbeing Points while dealing with the emergency." } },
                { "sit_archivo_memoria", new[] { "Digitizing the Neighborhood's Living Archive", "You collect photographs, minutes and testimonies of local historical struggles.", "You gain +2 Legitimacy by preserving shared memory." } },
                { "sit_banco_herramientas", new[] { "Library of Things and Tool Bank", "Instead of buying individual drills, the neighborhood shares a common inventory.", "You gain +2 Wellbeing and +1 Legitimacy." } },
                { "sit_defensa_costa", new[] { "Community Cleanup of Coastline and Wetlands", "Environmental volunteers remove plastic and restore dunes threatened by a private resort.", "You gain +1 Wellbeing and +2 Legitimacy." } },
                { "sit_medicina_integrativa", new[] { "Community Mental Health and Care Clinic", "Mutual listening groups ease everyday anxiety without commercial medicalization.", "You recover +3 Wellbeing Points." } },
                { "sit_consulta_ciudadana", new[] { "Popular Consultation on Participatory Budgets", "You mobilize hundreds of neighbors to vote on direct investment in public goods.", "You gain +3 Legitimacy Points." } }
            };

        public static string Get(string cardId, string field, string sourceText, bool english)
        {
            if (!english || string.IsNullOrEmpty(cardId) || string.IsNullOrEmpty(field))
                return sourceText ?? string.Empty;
            string[] values;
            if (!English.TryGetValue(cardId, out values)) return sourceText ?? string.Empty;
            int index = field == "title" ? 0 : field == "description" ? 1 : field == "impact" ? 2 : -1;
            return index >= 0 && index < values.Length ? values[index] : sourceText ?? string.Empty;
        }

        /// <summary>Returns whether a card field has reviewed English presentation copy.</summary>
        public static bool HasEnglishTranslation(string cardId, string field)
        {
            if (string.IsNullOrEmpty(cardId) || string.IsNullOrEmpty(field))
                return false;
            string[] values;
            if (!English.TryGetValue(cardId, out values))
                return false;
            int index = field == "title" ? 0 : field == "description" ? 1 : field == "impact" ? 2 : -1;
            return index >= 0 && index < values.Length && !string.IsNullOrWhiteSpace(values[index]);
        }

        /// <summary>Returns the number of reviewed English fields for a card.</summary>
        public static int EnglishFieldCount(string cardId)
        {
            string[] values;
            if (string.IsNullOrEmpty(cardId) || !English.TryGetValue(cardId, out values))
                return 0;
            return values.Length;
        }

        public static int TranslationCount { get { return English.Count; } }
    }
}
