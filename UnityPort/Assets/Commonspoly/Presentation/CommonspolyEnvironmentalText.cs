using System;
using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;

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
            return CrisisTitle(value.Id, value.Title);
        }

        public static string CrisisTitle(string id, string spanishTitle)
        {
            if (string.IsNullOrWhiteSpace(id)) return spanishTitle ?? string.Empty;
            return Resolve("crisis." + id + ".title", spanishTitle, CrisisEnglishTitle(id));
        }

        public static string CrisisDescription(UnexpectedCrisisEvent value)
        {
            if (value == null) return string.Empty;
            return Resolve("crisis." + value.Id + ".description", value.Description, CrisisEnglishDescription(value.Id));
        }

        public static string WeatherTitle(DynamicWeatherEvent value)
        {
            if (value == null) return string.Empty;
            return WeatherTitle(value.Kind, value.Title);
        }

        public static string WeatherTitle(DynamicWeatherEventKind kind, string spanishTitle)
        {
            var key = "weather." + kind.ToString().ToLowerInvariant();
            return Resolve(key + ".title", spanishTitle, WeatherEnglishTitle(kind));
        }

        public static string WeatherDescription(DynamicWeatherEvent value)
        {
            if (value == null) return string.Empty;
            var key = "weather." + value.Kind.ToString().ToLowerInvariant();
            return Resolve(key + ".description", value.Description, WeatherEnglishDescription(value.Kind));
        }

        public static string WeatherConditionTitle(WeatherType type)
        {
            var key = "weather.condition." + type.ToString().ToLowerInvariant() + ".title";
            return Resolve(key, WeatherConditionSpanishTitle(type), WeatherConditionEnglishTitle(type));
        }

        public static string WeatherConditionDescription(WeatherType type)
        {
            var key = "weather.condition." + type.ToString().ToLowerInvariant() + ".description";
            return Resolve(key, WeatherConditionSpanishDescription(type), WeatherConditionEnglishDescription(type));
        }

        public static string WeatherConditionSummary(WeatherConditionData value)
        {
            if (value == null) return string.Empty;
            var balance = UiFormat(
                "environment.weather.balance_summary",
                "Equilibrio ecológico del tablero: {0} bienes medioambientales comunes de {1}.",
                "Board ecological balance: {0} environmental commons out of {1}.",
                value.EnvironmentCommonCount, value.TotalEnvironmentTiles);
            var description = WeatherConditionDescription(value.Type);
            return string.IsNullOrWhiteSpace(description) ? balance : balance + " " + description;
        }

        public static string GoodTypeName(GoodType type)
        {
            var key = "good.type." + type;
            return CommonspolyLocalization.Get(key, type.ToString());
        }

        public static string WeatherAffectedTiles(DynamicWeatherEvent value)
        {
            if (value == null) return string.Empty;
            var names = new List<string>();
            if (value.AffectedTileIds != null && value.AffectedTileIds.Count > 0)
            {
                var seen = new HashSet<int>();
                foreach (var id in value.AffectedTileIds)
                {
                    if (!seen.Add(id)) continue;
                    names.Add(CommonspolyBoardText.NameById(id));
                }
            }
            else if (value.AffectedTileNames != null)
            {
                names.AddRange(value.AffectedTileNames.Where(name => !string.IsNullOrWhiteSpace(name)));
            }
            return string.Join(", ", names.ToArray());
        }

        public static string WeatherAffectedGoods(DynamicWeatherEvent value)
        {
            if (value == null || value.AffectedGoodTypes == null) return string.Empty;
            var goods = new List<string>();
            foreach (var good in value.AffectedGoodTypes)
            {
                var localized = GoodTypeName(good);
                if (!goods.Contains(localized)) goods.Add(localized);
            }
            return string.Join(", ", goods.ToArray());
        }

        private static string WeatherConditionSpanishTitle(WeatherType type)
        {
            switch (type)
            {
                case WeatherType.Rain: return "Lluvia";
                case WeatherType.Snow: return "Nieve";
                case WeatherType.Sunny: return "Día soleado";
                case WeatherType.Drought: return "Sequía";
                case WeatherType.Temperate: return "Brisa templada";
                default: return "Clima templado";
            }
        }

        private static string WeatherConditionEnglishTitle(WeatherType type)
        {
            switch (type)
            {
                case WeatherType.Rain: return "Rain";
                case WeatherType.Snow: return "Snow";
                case WeatherType.Sunny: return "Sunny day";
                case WeatherType.Drought: return "Drought";
                case WeatherType.Temperate: return "Mild breeze";
                default: return "Temperate weather";
            }
        }

        private static string WeatherConditionSpanishDescription(WeatherType type)
        {
            switch (type)
            {
                case WeatherType.Rain: return "Las lluvias nutren el territorio.";
                case WeatherType.Snow: return "La nieve ralentiza las actividades al aire libre.";
                case WeatherType.Sunny: return "La luz solar favorece los espacios comunes.";
                case WeatherType.Drought: return "La sequía tensiona los recursos ambientales.";
                case WeatherType.Temperate: return "Una brisa moderada acompaña la actividad comunitaria.";
                default: return string.Empty;
            }
        }

        private static string WeatherConditionEnglishDescription(WeatherType type)
        {
            switch (type)
            {
                case WeatherType.Rain: return "Rainfall nourishes the land.";
                case WeatherType.Snow: return "Snow slows outdoor activity.";
                case WeatherType.Sunny: return "Sunlight supports shared spaces.";
                case WeatherType.Drought: return "Drought puts pressure on environmental resources.";
                case WeatherType.Temperate: return "A mild breeze accompanies community activity.";
                default: return string.Empty;
            }
        }

        public static string WeatherAlert(DynamicWeatherEvent value)
        {
            if (value == null) return string.Empty;
            var affected = WeatherAffectedTiles(value);
            if (string.IsNullOrWhiteSpace(affected))
                affected = WeatherAffectedGoods(value);
            if (string.IsNullOrWhiteSpace(affected))
                affected = Ui("environment.tiles.none", "sin casillas asignadas", "no tiles assigned");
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

    /// <summary>
    /// Semantic HUD history entry. Environmental entries retain stable event identifiers and
    /// localization templates so the full history can be re-rendered after a locale change.
    /// </summary>
    public sealed class CommonspolyHistoryEntry
    {
        private readonly int _round;
        private readonly string _literalHeading;
        private readonly string _literalDetails;
        private readonly string _headingKey;
        private readonly string _headingSpanish;
        private readonly string _headingEnglish;
        private readonly string _detailKey;
        private readonly string _detailSpanish;
        private readonly string _detailEnglish;
        private readonly bool _isEnvironmental;
        private readonly bool _isWeather;
        private readonly bool _ended;
        private readonly string _eventId;
        private readonly DynamicWeatherEventKind _weatherKind;
        private readonly string _eventTitleSpanish;
        private readonly int _turnsRemaining;

        private CommonspolyHistoryEntry(
            int round,
            string literalHeading,
            string literalDetails,
            string headingKey,
            string headingSpanish,
            string headingEnglish,
            string detailKey,
            string detailSpanish,
            string detailEnglish,
            bool isEnvironmental,
            bool isWeather,
            bool ended,
            string eventId,
            DynamicWeatherEventKind weatherKind,
            string eventTitleSpanish,
            int turnsRemaining)
        {
            _round = Math.Max(1, round);
            _literalHeading = literalHeading;
            _literalDetails = literalDetails;
            _headingKey = headingKey;
            _headingSpanish = headingSpanish;
            _headingEnglish = headingEnglish;
            _detailKey = detailKey;
            _detailSpanish = detailSpanish;
            _detailEnglish = detailEnglish;
            _isEnvironmental = isEnvironmental;
            _isWeather = isWeather;
            _ended = ended;
            _eventId = eventId;
            _weatherKind = weatherKind;
            _eventTitleSpanish = eventTitleSpanish;
            _turnsRemaining = turnsRemaining;
        }

        public static CommonspolyHistoryEntry Literal(int round, string heading, string details)
        {
            return new CommonspolyHistoryEntry(
                round, heading ?? string.Empty, details ?? string.Empty,
                null, null, null, null, null, null,
                false, false, false, null, DynamicWeatherEventKind.Drought, null, 0);
        }

        public static CommonspolyHistoryEntry Environmental(
            int round,
            string headingKey,
            string headingSpanish,
            string headingEnglish,
            string detailKey,
            string detailSpanish,
            string detailEnglish,
            bool isWeather,
            string eventId,
            DynamicWeatherEventKind weatherKind,
            string eventTitleSpanish,
            int turnsRemaining,
            bool ended)
        {
            if (string.IsNullOrWhiteSpace(headingKey))
                throw new ArgumentException("An environmental history heading key is required.", nameof(headingKey));
            if (string.IsNullOrWhiteSpace(detailKey))
                throw new ArgumentException("An environmental history detail key is required.", nameof(detailKey));
            if (string.IsNullOrWhiteSpace(eventTitleSpanish))
                throw new ArgumentException("An environmental event title fallback is required.", nameof(eventTitleSpanish));

            return new CommonspolyHistoryEntry(
                round, null, null, headingKey, headingSpanish, headingEnglish,
                detailKey, detailSpanish, detailEnglish, true, isWeather, ended,
                eventId, weatherKind, eventTitleSpanish, turnsRemaining);
        }

        public string Render()
        {
            var roundLabel = CommonspolyLocalization.Format("history.entry.round", "Ronda {0}", _round);
            if (!_isEnvironmental)
                return roundLabel + " · " + _literalHeading + "\n" + _literalDetails;

            var heading = CommonspolyEnvironmentalText.Ui(_headingKey, _headingSpanish, _headingEnglish);
            var eventTitle = _isWeather
                ? CommonspolyEnvironmentalText.WeatherTitle(_weatherKind, _eventTitleSpanish)
                : CommonspolyEnvironmentalText.CrisisTitle(_eventId, _eventTitleSpanish);
            var details = _ended
                ? CommonspolyEnvironmentalText.UiFormat(
                    _detailKey, _detailSpanish, _detailEnglish, eventTitle)
                : CommonspolyEnvironmentalText.UiFormat(
                    _detailKey, _detailSpanish, _detailEnglish, eventTitle, _turnsRemaining);

            return roundLabel + " · " + heading + "\n" + details;
        }
    }
}
