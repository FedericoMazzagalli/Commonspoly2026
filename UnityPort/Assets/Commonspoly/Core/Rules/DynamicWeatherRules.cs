using System;
using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Randomness;

namespace Commonspoly.Core.Rules
{
    public sealed class WeatherTurnResult
    {
        public DynamicWeatherEvent Next;
        public DynamicWeatherEvent Triggered;
        public DynamicWeatherEvent Expired;
        public int TurnsSinceLast;
        public DynamicWeatherEventKind? LastKind;
        public string MessageKey;
        public string[] MessageArguments;
    }

    public static class DynamicWeatherRules
    {
        public const int DefaultMinimumTurnsBetweenEvents = 2;

        private sealed class Template
        {
            public DynamicWeatherEventKind Kind;
            public WeatherType WeatherType;
            public string Title;
            public string Description;
            public GoodType[] PreferredGoods;
            public int TileCountMin;
            public int TileCountMax;
            public int UnlockCostDelta;
            public int ResourceYieldDelta;
            public int TotalTurns;
            public DynamicWeatherSeverity Severity;
        }

        private static readonly Template[] Templates =
        {
            new Template
            {
                Kind = DynamicWeatherEventKind.Drought, WeatherType = WeatherType.Drought,
                Title = "Sequía Prolongada",
                Description = "La falta de lluvias reseca acuíferos y cultivos: las casillas afectadas encarecen +2 su desbloqueo y reducen -1 su rendimiento.",
                PreferredGoods = new[] { GoodType.Environment, GoodType.Health },
                TileCountMin = 3, TileCountMax = 5, UnlockCostDelta = 2, ResourceYieldDelta = -1,
                TotalTurns = 4, Severity = DynamicWeatherSeverity.Hazard
            },
            new Template
            {
                Kind = DynamicWeatherEventKind.TorrentialRain, WeatherType = WeatherType.Rain,
                Title = "Lluvia Torrencial",
                Description = "Fuertes trombas de agua anegan accesos y suministros: +2 al coste de desbloqueo y -1 al rendimiento temporal en las casillas anegadas.",
                PreferredGoods = new[] { GoodType.Urban, GoodType.Knowledge },
                TileCountMin = 3, TileCountMax = 5, UnlockCostDelta = 2, ResourceYieldDelta = -1,
                TotalTurns = 4, Severity = DynamicWeatherSeverity.Warning
            },
            new Template
            {
                Kind = DynamicWeatherEventKind.Heatwave, WeatherType = WeatherType.Drought,
                Title = "Ola de Calor Urbano",
                Description = "Temperaturas extremas saturan los nodos afectados: +2 al coste de transformación y -1 al retorno de Bienestar/Legitimidad.",
                PreferredGoods = new[] { GoodType.Urban, GoodType.Health },
                TileCountMin = 3, TileCountMax = 4, UnlockCostDelta = 2, ResourceYieldDelta = -1,
                TotalTurns = 3, Severity = DynamicWeatherSeverity.Hazard
            },
            new Template
            {
                Kind = DynamicWeatherEventKind.FrostWave, WeatherType = WeatherType.Snow,
                Title = "Temporal de Nieve y Helada",
                Description = "Las heladas dificultan el mantenimiento comunitario: +1 al coste de desbloqueo y -1 al rendimiento en las casillas afectadas.",
                PreferredGoods = new[] { GoodType.Environment, GoodType.Urban },
                TileCountMin = 3, TileCountMax = 4, UnlockCostDelta = 1, ResourceYieldDelta = -1,
                TotalTurns = 3, Severity = DynamicWeatherSeverity.Warning
            },
            new Template
            {
                Kind = DynamicWeatherEventKind.SolarBloom, WeatherType = WeatherType.Sunny,
                Title = "Solsticio Regenerativo",
                Description = "Clima benévolo y luz abundante revitalizan el barrio: -2 al coste de desbloqueo y +1 recurso adicional al visitar las casillas favorecidas.",
                PreferredGoods = new[] { GoodType.Environment, GoodType.Health, GoodType.Knowledge },
                TileCountMin = 3, TileCountMax = 5, UnlockCostDelta = -2, ResourceYieldDelta = 1,
                TotalTurns = 4, Severity = DynamicWeatherSeverity.Beneficial
            }
        };

        public static bool AffectsTile(BoardTile tile, DynamicWeatherEvent weather)
        {
            return tile != null && weather != null && weather.AffectedTileIds != null &&
                   weather.AffectedTileIds.Contains(tile.Id);
        }

        public static WeatherTurnResult EvaluateTurn(
            DynamicWeatherEvent current,
            int turnsSinceLast,
            IReadOnlyList<BoardTile> tiles,
            int round,
            DynamicWeatherEventKind? lastKind,
            WeatherAdvancedConfig config,
            DeterministicRandom random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            config = config ?? new WeatherAdvancedConfig();

            if (current != null)
            {
                var remaining = current.TurnsRemaining - 1;
                if (remaining <= 0)
                    return new WeatherTurnResult
                    {
                        Next = null, Expired = current, TurnsSinceLast = 0, LastKind = lastKind,
                        MessageKey = "game.weather.ended",
                        MessageArguments = new[]
                        {
                            current.Kind.ToString(), current.Title
                        }
                    };
                var continuing = current.Clone();
                continuing.TurnsRemaining = remaining;
                return new WeatherTurnResult
                {
                    Next = continuing, TurnsSinceLast = 0, LastKind = lastKind
                };
            }

            var frequency = Math.Max(0.0, Math.Min(2.0, config.EventFrequencyMultiplier));
            var minCooldown = Math.Max(1, Math.Min(6, (int)Math.Floor(config.MinCooldownTurns + 0.5)));
            var nextCooldown = Math.Max(0, turnsSinceLast) + 1;
            if (frequency <= 0.0 || nextCooldown < minCooldown)
                return new WeatherTurnResult
                {
                    Next = null, TurnsSinceLast = nextCooldown, LastKind = lastKind
                };

            var baseProbability = Math.Min(0.46, 0.28 + (nextCooldown - minCooldown) * 0.045);
            var triggerProbability = Math.Min(0.92, baseProbability * frequency);
            if (random.NextDouble() >= triggerProbability)
                return new WeatherTurnResult
                {
                    Next = null, TurnsSinceLast = nextCooldown, LastKind = lastKind
                };

            var pool = Templates.Where(t => !lastKind.HasValue || t.Kind != lastKind.Value).ToArray();
            if (pool.Length == 0) pool = Templates;
            var chosen = pool[random.NextInt(0, pool.Length)];
            var candidates = (tiles ?? new List<BoardTile>())
                .Where(t => t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry)
                .ToList();
            var affected = PickAffectedTiles(candidates, chosen, random);
            var affectedIds = affected.Select(t => t.Id).ToList();
            var affectedNames = affected.Select(t => t.DisplayName).ToList();
            var affectedGoods = new List<GoodType>();
            foreach (var tile in affected)
                if (tile.GoodType.HasValue && !affectedGoods.Contains(tile.GoodType.Value))
                    affectedGoods.Add(tile.GoodType.Value);

            var costLabel = chosen.UnlockCostDelta > 0 ? "+" + chosen.UnlockCostDelta : chosen.UnlockCostDelta.ToString();
            var yieldLabel = chosen.ResourceYieldDelta > 0 ? "+" + chosen.ResourceYieldDelta : chosen.ResourceYieldDelta.ToString();
            var impact = costLabel + " coste, " + yieldLabel + " retorno";
            var eventId = "weather_" + chosen.Kind.ToString().ToLowerInvariant() + "_" +
                          round + "_" + random.NextInt(0, 1000);
            var weather = new DynamicWeatherEvent
            {
                Id = eventId,
                Kind = chosen.Kind,
                WeatherType = chosen.WeatherType,
                Title = chosen.Title,
                Description = chosen.Description,
                AlertMessage = chosen.Title + " (" + impact + ") en " + string.Join(", ", affectedNames) + ".",
                AffectedTileIds = affectedIds,
                AffectedTileNames = affectedNames,
                AffectedGoodTypes = affectedGoods,
                UnlockCostDelta = chosen.UnlockCostDelta,
                ResourceYieldDelta = chosen.ResourceYieldDelta,
                TurnsRemaining = chosen.TotalTurns,
                TotalTurns = chosen.TotalTurns,
                Severity = chosen.Severity,
                TriggeredAtRound = round
            };
            return new WeatherTurnResult
            {
                Next = weather,
                Triggered = weather,
                TurnsSinceLast = 0,
                LastKind = chosen.Kind,
                MessageKey = "game.weather.started",
                MessageArguments = new[]
                {
                    chosen.Kind.ToString(),
                    chosen.Title,
                    string.Join(",", affectedIds.Select(id =>
                        id.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray()),
                    weather.TurnsRemaining.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    (chosen.UnlockCostDelta > 0 ? "+" : string.Empty) +
                        chosen.UnlockCostDelta.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    (chosen.ResourceYieldDelta > 0 ? "+" : string.Empty) +
                        chosen.ResourceYieldDelta.ToString(System.Globalization.CultureInfo.InvariantCulture)
                }
            };
        }

        private static List<BoardTile> PickAffectedTiles(
            List<BoardTile> candidates, Template template, DeterministicRandom random)
        {
            if (candidates.Count == 0) return new List<BoardTile>();
            var range = template.TileCountMax - template.TileCountMin + 1;
            var targetCount = Math.Min(
                candidates.Count,
                template.TileCountMin + (int)Math.Floor(random.NextDouble() * range));

            var preferred = Shuffle(
                candidates.Where(t => t.GoodType.HasValue && template.PreferredGoods.Contains(t.GoodType.Value)).ToList(),
                random);
            var other = Shuffle(
                candidates.Where(t => !t.GoodType.HasValue || !template.PreferredGoods.Contains(t.GoodType.Value)).ToList(),
                random);

            var selected = new List<BoardTile>();
            var preferredTake = Math.Min(preferred.Count, Math.Max(1, targetCount - 1));
            selected.AddRange(preferred.Take(preferredTake));
            var remaining = targetCount - selected.Count;
            var fallback = Shuffle(
                preferred.Skip(preferredTake).Concat(other).ToList(), random);
            selected.AddRange(fallback.Take(remaining));
            return selected;
        }

        private static List<BoardTile> Shuffle(List<BoardTile> items, DeterministicRandom random)
        {
            var result = new List<BoardTile>(items);
            for (var i = result.Count - 1; i > 0; i--)
            {
                var j = random.NextInt(0, i + 1);
                var temp = result[i];
                result[i] = result[j];
                result[j] = temp;
            }
            return result;
        }
    }
}
