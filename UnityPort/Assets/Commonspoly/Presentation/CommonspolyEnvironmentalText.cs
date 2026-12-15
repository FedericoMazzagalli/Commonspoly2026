using System;
using Commonspoly.Core.Domain;

namespace Commonspoly.Presentation
{
    /// <summary>Presentation-only translations for dynamic crisis and weather events.</summary>
    public static class CommonspolyEnvironmentalText
    {
        /// <summary>Localizes short presentation labels while preserving catalog overrides.</summary>
        public static string Ui(string key, string spanish, string english)
        {
            var localized = CommonspolyLocalization.Get(key, null);
            if (!string.IsNullOrEmpty(localized) && localized != key) return localized;
            return CommonspolyLocalization.CurrentLocale.StartsWith("en", StringComparison.OrdinalIgnoreCase)
                ? english ?? spanish ?? string.Empty : spanish ?? string.Empty;
        }

        /// <summary>Formats a localized presentation template with the active locale culture.</summary>
        public static string UiFormat(string key, string spanish, string english, params object[] values)
        {
            var template = Ui(key, spanish, english);
            return string.Format(CommonspolyLocalization.CultureInfoForCurrentLocale(), template, values);
        }

        public static string CrisisTitle(UnexpectedCrisisEvent value)
        {
            if (value == null) return string.Empty;
            return Resolve("crisis." + value.Id + ".title", value.Title, CrisisEnglishTitle(value.Id));
        }

        public static string CrisisDescription(UnexpectedCrisisEvent value)
        {
            if (value == null) return string.Empty;
            return Resolve("crisis." + value.Id + ".description", value.Description, CrisisEnglishDescription(value.Id));
        }

        public static string WeatherTitle(DynamicWeatherEvent value)
        {
            if (value == null) return string.Empty;
            var key = "weather." + value.Kind.ToString().ToLowerInvariant();
            return Resolve(key + ".title", value.Title, WeatherEnglishTitle(value.Kind));
        }

        public static string WeatherDescription(DynamicWeatherEvent value)
        {
            if (value == null) return string.Empty;
            var key = "weather." + value.Kind.ToString().ToLowerInvariant();
            return Resolve(key + ".description", value.Description, WeatherEnglishDescription(value.Kind));
        }

        public static string WeatherAlert(DynamicWeatherEvent value)
        {
            if (value == null) return string.Empty;
            var affected = value.AffectedTileNames != null && value.AffectedTileNames.Count > 0
                ? string.Join(", ", value.AffectedTileNames.ToArray())
                : value.AffectedGoodTypes != null && value.AffectedGoodTypes.Count > 0
                    ? string.Join(", ", value.AffectedGoodTypes.ToArray()) : string.Empty;
            var fallback = CommonspolyLocalization.CurrentLocale.StartsWith("en", StringComparison.OrdinalIgnoreCase)
                ? "{0} ({1}) in {2}." : "{0} ({1}) en {2}.";
            var template = CommonspolyLocalization.Get("weather.alert", fallback);
            if (template == "weather.alert") template = fallback;
            return string.Format(CommonspolyLocalization.CultureInfoForCurrentLocale(),
                template, WeatherTitle(value), WeatherImpact(value), affected);
        }

        public static string WeatherImpact(DynamicWeatherEvent value)
        {
            if (value == null) return string.Empty;
            var key = "weather.impact." + value.Kind.ToString().ToLowerInvariant();
            var english = CommonspolyLocalization.CurrentLocale.StartsWith("en", StringComparison.OrdinalIgnoreCase);
            var fallback = value.Kind == DynamicWeatherEventKind.SolarBloom
                ? (english ? "favorable conditions" : "condiciones favorables")
                : (english ? "environmental disruption" : "alteración ambiental");
            return CommonspolyLocalization.Get(key, fallback);
        }

        private static string Resolve(string key, string spanish, string english)
        {
            var localized = CommonspolyLocalization.Get(key, null);
            if (!string.IsNullOrEmpty(localized) && localized != key) return localized;
            return CommonspolyLocalization.CurrentLocale.StartsWith("en", StringComparison.OrdinalIgnoreCase)
                ? english ?? spanish ?? string.Empty : spanish ?? string.Empty;
        }

        private static string CrisisEnglishTitle(string id)
        {
            switch (id)
            {
                case "crisis_urban_bubble": return "Urban Speculative Bubble";
                case "crisis_health_supply": return "Medical Supply Shortage";
                case "crisis_knowledge_paywall": return "Digital Patent Enclosure";
                case "crisis_water_stress": return "Sudden Water Stress";
                case "crisis_market_inflation": return "General Supply Inflation";
                case "crisis_civic_surge": return "Neighborhood Emergency Fund";
                default: return null;
            }
        }

        private static string CrisisEnglishDescription(string id)
        {
            switch (id)
            {
                case "crisis_urban_bubble": return "Real-estate pressure adds +3 Wellbeing to the cost of unlocking Urban tiles and reduces their yield by -1.";
                case "crisis_health_supply": return "Logistical failures add +3 Wellbeing to the cost of restoring Health nodes and reduce their benefit by -1.";
                case "crisis_knowledge_paywall": return "New restrictions add +2 Wellbeing to the cost of unlocking Knowledge tiles and reduce their yield by -1.";
                case "crisis_water_stress": return "An unexpected local drought adds +3 Wellbeing to the cost of regenerating Environmental goods and reduces their yield by -1.";
                case "crisis_market_inflation": return "Economy-wide pressure adds +2 Wellbeing to the unlock cost of every resource on the board.";
                case "crisis_civic_surge": return "Unexpected neighborhood solidarity reduces the unlock cost of any resource by -2 Wellbeing and adds +1 to its yield.";
                default: return null;
            }
        }

        private static string WeatherEnglishTitle(DynamicWeatherEventKind kind)
        {
            switch (kind)
            {
                case DynamicWeatherEventKind.Drought: return "Prolonged Drought";
                case DynamicWeatherEventKind.TorrentialRain: return "Torrential Rain";
                case DynamicWeatherEventKind.Heatwave: return "Urban Heatwave";
                case DynamicWeatherEventKind.FrostWave: return "Snowstorm and Frost";
                case DynamicWeatherEventKind.SolarBloom: return "Regenerative Solstice";
                default: return null;
            }
        }

        private static string WeatherEnglishDescription(DynamicWeatherEventKind kind)
        {
            switch (kind)
            {
                case DynamicWeatherEventKind.Drought: return "Lack of rain dries up aquifers and crops: affected tiles cost +2 more to unlock and yield -1 less.";
                case DynamicWeatherEventKind.TorrentialRain: return "Heavy downpours flood access routes and supplies: flooded tiles cost +2 to unlock and temporarily yield -1 less.";
                case DynamicWeatherEventKind.Heatwave: return "Extreme temperatures strain affected nodes: transformation costs +2 and Wellbeing/Legitimacy returns fall by -1.";
                case DynamicWeatherEventKind.FrostWave: return "Frost makes community maintenance harder: affected tiles cost +1 to unlock and yield -1 less.";
                case DynamicWeatherEventKind.SolarBloom: return "Kind weather and abundant sunlight revitalize the neighborhood: unlock costs fall by -2 and favored tiles provide +1 additional resource when visited.";
                default: return null;
            }
        }
    }
}
