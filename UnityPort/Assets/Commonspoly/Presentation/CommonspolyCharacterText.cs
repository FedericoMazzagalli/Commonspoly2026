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
            public BonusCopy(string title, string shortLabel) { Title = title; ShortLabel = shortLabel; }
        }

        private static readonly Dictionary<string, BonusCopy> EnglishBonuses =
            new Dictionary<string, BonusCopy>(StringComparer.OrdinalIgnoreCase)
            {
                { "carolina", new BonusCopy("Mutual Care Network", "-1 Health cost · +1 Wellbeing when rescuing") },
                { "chelsea", new BonusCopy("Open Digital Culture", "-1 Knowledge cost · +1 Legitimacy on public Knowledge") },
                { "matsuko", new BonusCopy("Cultural Agitation", "+1 extra Legitimacy when commoning any good") },
                { "moha", new BonusCopy("Right to the City", "-1 Urban cost · +1 Wellbeing when passing Start") },
                { "prafulla", new BonusCopy("Solidarity Street Kitchen", "-1 Urban cost · +1 Wellbeing on Public Goods") },
                { "temple", new BonusCopy("Systematic Observation", "-1 extra cost against active Crises on any good") },
                { "whina", new BonusCopy("Ancestral Wisdom", "-1 Environment cost · +1 Legitimacy on Health/Environment") },
                { "yayo", new BonusCopy("Ecofeminist Economy", "-1 Environment cost · +1 Wellbeing when commoning environment") }
            };

        public static string BonusTitle(PlayerState player)
        {
            return Resolve(player, "title");
        }

        public static string BonusShortLabel(PlayerState player)
        {
            return Resolve(player, "short");
        }

        private static string Resolve(PlayerState player, string field)
        {
            if (player == null || string.IsNullOrWhiteSpace(player.Id))
                return string.Empty;

            var source = field == "title" ? player.UniqueBonusTitle : player.UniqueBonusShortLabel;
            var key = "character." + player.Id + ".bonus." + field;
            var fallback = source ?? string.Empty;
            if (CommonspolyLocalization.CurrentLocale.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            {
                BonusCopy copy;
                if (EnglishBonuses.TryGetValue(player.Id, out copy))
                    fallback = field == "title" ? copy.Title : copy.ShortLabel;
            }
            return CommonspolyLocalization.Get(key, fallback);
        }

        public static int EnglishBonusCount { get { return EnglishBonuses.Count; } }
    }
}
