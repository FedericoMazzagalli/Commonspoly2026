using System;
using System.Collections.Generic;
using Commonspoly.Core.Domain;

namespace Commonspoly.Presentation
{
    /// <summary>Localized presentation copy for the canonical playable-character roster.</summary>
    public static class CommonspolyCharacterText
    {
        private sealed class BonusCopy
        {
            public readonly string Title;
            public readonly string ShortLabel;
            public readonly string Description;
            public readonly string Biography;
            public BonusCopy(string title, string shortLabel, string description, string biography)
            {
                Title = title; ShortLabel = shortLabel; Description = description; Biography = biography;
            }
        }

        private static readonly Dictionary<string, BonusCopy> EnglishBonuses =
            new Dictionary<string, BonusCopy>(StringComparer.OrdinalIgnoreCase)
            {
                { "carolina", new BonusCopy("Mutual Care Network", "-1 Health cost · +1 Wellbeing when rescuing",
                    "Reduces the additional Wellbeing cost of transforming Health goods by 1. When she rescues a detained teammate, she also recovers 1 Wellbeing.",
                    "I am a Salvadoran domestic worker who fights for the labor rights of migrant women.") },
                { "chelsea", new BonusCopy("Open Digital Culture", "-1 Knowledge cost · +1 Legitimacy on public Knowledge",
                    "Reduces the additional cost of transforming Knowledge goods by 1 and gains 1 extra Legitimacy when passing or landing on Knowledge spaces.",
                    "I am a trans woman, a digital security expert and an LGBTQ+ activist.") },
                { "matsuko", new BonusCopy("Cultural Agitation", "+1 extra Legitimacy when commoning any good",
                    "Their public presence inspires the assembly: whenever they turn a resource into a Common Good, they gain 1 additional point of collective Legitimacy.",
                    "I am an actor and an activist for cross-dressing and the gay community.") },
                { "moha", new BonusCopy("Right to the City", "-1 Urban cost · +1 Wellbeing when passing Start",
                    "Reduces the additional cost of transforming Urban goods by 1 and gains 1 extra Wellbeing whenever passing or landing on Start.",
                    "I am an anti-racist activist interested in narratives for the right to a diverse and inclusive city.") },
                { "prafulla", new BonusCopy("Solidarity Street Kitchen", "-1 Urban cost · +1 Wellbeing on Public Goods",
                    "Reduces the additional cost of Urban goods by 1 and gains 1 additional Wellbeing when passing or resting on any Public Good.",
                    "I am a cook at a mobile solidarity restaurant serving ecological Indian food.") },
                { "temple", new BonusCopy("Systematic Observation", "-1 extra cost against active Crises on any good",
                    "Their careful analysis eases bottlenecks: reduces by 1 the additional cost imposed by any active Unexpected Crisis.",
                    "I am a veterinarian and zoologist. I am proud to speak openly about my autism.") },
                { "whina", new BonusCopy("Ancestral Wisdom", "-1 Environment cost · +1 Legitimacy on Health/Environment",
                    "Reduces the additional cost of Environmental goods by 1 and gains 1 extra Legitimacy when commoning Health or Environmental goods.",
                    "I am a teacher at a public school and a researcher into Indigenous causes.") },
                { "yayo", new BonusCopy("Ecofeminist Economy", "-1 Environment cost · +1 Wellbeing when commoning environment",
                    "Reduces the additional cost of Environmental goods by 1 and recovers 1 Wellbeing when turning any environmental space into a Common Good.",
                    "I am a university professor. I write and speak publicly about ecofeminism.") }
            };

        public static string BonusTitle(PlayerState player)
        {
            return Resolve(player, "title");
        }

        public static string BonusShortLabel(PlayerState player)
        {
            return Resolve(player, "short");
        }

        public static string BonusDescription(PlayerState player)
        {
            return Resolve(player, "description");
        }

        public static string Biography(PlayerState player)
        {
            return Resolve(player, "biography");
        }

        private static string Resolve(PlayerState player, string field)
        {
            if (player == null || string.IsNullOrWhiteSpace(player.Id))
                return string.Empty;

            var source = field == "title" ? player.UniqueBonusTitle :
                field == "short" ? player.UniqueBonusShortLabel :
                field == "description" ? player.UniqueBonusDescription : player.Bio;
            var key = field == "biography"
                ? "character." + player.Id + ".biography"
                : "character." + player.Id + ".bonus." + field;
            var fallback = source ?? string.Empty;
            if (CommonspolyLocalization.CurrentLocale.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            {
                BonusCopy copy;
                if (EnglishBonuses.TryGetValue(player.Id, out copy))
                    fallback = field == "title" ? copy.Title :
                        field == "short" ? copy.ShortLabel :
                        field == "description" ? copy.Description : copy.Biography;
            }
            return CommonspolyLocalization.Get(key, fallback);
        }

        public static int EnglishBonusCount { get { return EnglishBonuses.Count; } }
        public static int EnglishBiographyCount { get { return EnglishBonuses.Count; } }
        public static int EnglishBonusDescriptionCount { get { return EnglishBonuses.Count; } }
    }
}
