using System;
using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Randomness;

namespace Commonspoly.Core.Rules
{
    public sealed class WeatherConditionData
    {
        public WeatherType Type;
        public WeatherMode Mode;
        public double Intensity;
        public string Label;
        public string Description;
        public int EnvironmentCommonCount;
        public int EnvironmentPublicCount;
        public int EnvironmentPrivateCount;
        public int TotalEnvironmentTiles;
        public bool IsFavorableForSituationCards =>
            Type == WeatherType.Rain || Type == WeatherType.Sunny || Type == WeatherType.Temperate;
    }

    public static class WeatherRules
    {
        private static readonly WeatherType[] WeatherCycle =
        {
            WeatherType.Sunny, WeatherType.Rain, WeatherType.Snow,
            WeatherType.Drought, WeatherType.Temperate
        };

        public static WeatherConditionData ResolveWeather(
            GameState state, int? roundOverride = null, int? playerIndexOverride = null)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var tiles = state.Tiles ?? new System.Collections.Generic.List<BoardTile>();
            var environment = tiles.Where(t => t.GoodType == GoodType.Environment).ToList();
            var common = environment.Count(t => t.State == GoodState.Common);
            var publicCount = environment.Count(t => t.State == GoodState.Public);
            var privateCount = environment.Count(t => t.State == GoodState.Private);
            var total = environment.Count == 0 ? 1 : environment.Count;

            var round = roundOverride ?? state.Round;
            var playerIndex = playerIndexOverride ?? state.ActivePlayerIndex;
            var mode = state.WeatherMode;
            var intensity = Math.Max(0.2, Math.Min(1.0, state.WeatherIntensity));
            var resolvedType = WeatherType.Sunny;

            if (mode != WeatherMode.Auto)
            {
                resolvedType = ManualModeToType(mode);
            }
            else if (state.ActiveWeatherEvent != null)
            {
                resolvedType = state.ActiveWeatherEvent.WeatherType;
                intensity = Math.Max(0.84, intensity);
            }
            else
            {
                var cycleIndex = (int)Math.Floor((round * 2.0 + playerIndex) / 2.0) % WeatherCycle.Length;
                var cycled = WeatherCycle[cycleIndex];
                var commonRatio = (double)common / total;
                var privateRatio = (double)privateCount / total;

                if (common >= 3)
                {
                    resolvedType = round % 2 == 0 ? WeatherType.Rain : WeatherType.Sunny;
                    intensity = 0.6 + commonRatio * 0.4;
                }
                else if (privateCount >= 4)
                {
                    resolvedType = round % 2 == 0 ? WeatherType.Drought : WeatherType.Snow;
                    intensity = 0.6 + privateRatio * 0.4;
                }
                else
                {
                    resolvedType = cycled;
                    intensity = 0.52 + (round % 4) * 0.12;
                }
                intensity = Math.Max(0.25, Math.Min(1.0, intensity));
            }

            var label = WeatherLabel(resolvedType);
            var description = "Equilibrio ecológico del tablero: " + common +
                              " bienes medioambientales comunes de " + total + ".";
            if (mode == WeatherMode.Auto && state.ActiveWeatherEvent != null)
            {
                label = state.ActiveWeatherEvent.Title;
                description = state.ActiveWeatherEvent.Description;
            }
            else
            {
                description += " " + WeatherDescription(resolvedType);
            }

            return new WeatherConditionData
            {
                Type = resolvedType,
                Mode = mode,
                Intensity = intensity,
                Label = label,
                Description = description,
                EnvironmentCommonCount = common,
                EnvironmentPublicCount = publicCount,
                EnvironmentPrivateCount = privateCount,
                TotalEnvironmentTiles = total
            };
        }

        public static bool ApplySituationCardClimateModifier(
            GameState state, PlayerState player, int previousWellness, int previousLegitimacy,
            CardEffectResult effect, DeterministicRandom random)
        {
            if (state == null || player == null || effect == null || random == null)
                return false;
            if (state.Ruleset == RulesetMode.Official) return false;

            var weather = ResolveWeather(state);
            var successRoll = random.NextDouble();
            var wellnessDelta = player.Wellness - previousWellness;
            var legitimacyDelta = player.Legitimacy - previousLegitimacy;

            if (weather.IsFavorableForSituationCards)
            {
                if (wellnessDelta > 0) player.Wellness += 1;
                if (legitimacyDelta > 0) player.Legitimacy += 1;
                effect.Message += " [Clima óptimo (" + weather.Label + "): ¡Bonus de éxito +1 recurso!].";
                effect.AdditionalMessages.Add(CreateSituationWeatherNotice(
                    state, weather, "game.weather.situation.favorable"));
            }
            else
            {
                var successThreshold = 0.32;
                if (successRoll < successThreshold)
                {
                    effect.Message += " [Clima adverso (" + weather.Label + "): Superado con resiliencia vecinal].";
                    effect.AdditionalMessages.Add(CreateSituationWeatherNotice(
                        state, weather, "game.weather.situation.adverse.resilience"));
                }
                else
                {
                    effect.Message += " [Clima adverso (" + weather.Label + "): Desafío superado con mitigación parcial].";
                    effect.AdditionalMessages.Add(CreateSituationWeatherNotice(
                        state, weather, "game.weather.situation.adverse.mitigated"));
                    if (player.Wellness > previousWellness)
                        player.Wellness = Math.Max(previousWellness, player.Wellness - 1);
                }
            }
            return true;
        }

        private static RuleMessage CreateSituationWeatherNotice(
            GameState state, WeatherConditionData weather, string messageKey)
        {
            if (state.WeatherMode == WeatherMode.Auto && state.ActiveWeatherEvent != null)
            {
                return new RuleMessage(
                    messageKey,
                    "event",
                    state.ActiveWeatherEvent.Kind.ToString(),
                    state.ActiveWeatherEvent.Title);
            }

            return new RuleMessage(
                messageKey,
                "condition",
                weather.Type.ToString(),
                weather.Label);
        }

        private static WeatherType ManualModeToType(WeatherMode mode)
        {
            switch (mode)
            {
                case WeatherMode.Rain: return WeatherType.Rain;
                case WeatherMode.Snow: return WeatherType.Snow;
                case WeatherMode.Sunny: return WeatherType.Sunny;
                case WeatherMode.Drought: return WeatherType.Drought;
                case WeatherMode.Temperate: return WeatherType.Temperate;
                default: return WeatherType.Sunny;
            }
        }

        private static string WeatherLabel(WeatherType type)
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

        private static string WeatherDescription(WeatherType type)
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
    }
}
