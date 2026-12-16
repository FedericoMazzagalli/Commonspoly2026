using System;
using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Randomness;

namespace Commonspoly.Core.Rules
{
    public sealed class CrisisTurnResult
    {
        public UnexpectedCrisisEvent Next;
        public UnexpectedCrisisEvent Triggered;
        public UnexpectedCrisisEvent Expired;
        public int TurnsSinceLast;
        public string LastCrisisId;
        public string MessageKey;
        public string[] MessageArguments;
    }

    public static class CrisisRules
    {
        public const int MinimumTurnsBetweenCrises = 3;

        private sealed class Template
        {
            public string Id;
            public string Title;
            public string Description;
            public GoodType? GoodType;
            public bool AllGoods;
            public int UnlockCostDelta;
            public int CommonYieldDelta;
            public int TotalTurns;
            public CrisisSeverity Severity;
        }

        private static readonly Template[] Templates =
        {
            new Template
            {
                Id = "crisis_urban_bubble",
                Title = "Burbuja Especulativa Urbana",
                Description = "La presión inmobiliaria encarece en +3 Bienestar desbloquear casillas Urbanas y merma -1 su retorno.",
                GoodType = GoodType.Urban, UnlockCostDelta = 3, CommonYieldDelta = -1, TotalTurns = 5,
                Severity = CrisisSeverity.Critical
            },
            new Template
            {
                Id = "crisis_health_supply",
                Title = "Escasez de Suministros Sanitarios",
                Description = "Fallos logísticos elevan +3 Bienestar el coste de recuperar nodos de Salud y reducen -1 su beneficio.",
                GoodType = GoodType.Health, UnlockCostDelta = 3, CommonYieldDelta = -1, TotalTurns = 5,
                Severity = CrisisSeverity.Critical
            },
            new Template
            {
                Id = "crisis_knowledge_paywall",
                Title = "Cerco de Patentes Digitales",
                Description = "Nuevas restricciones encarecen +2 Bienestar el desbloqueo en Conocimiento y restan -1 a su rendimiento.",
                GoodType = GoodType.Knowledge, UnlockCostDelta = 2, CommonYieldDelta = -1, TotalTurns = 4,
                Severity = CrisisSeverity.Warning
            },
            new Template
            {
                Id = "crisis_water_stress",
                Title = "Estrés Hídrico Repentino",
                Description = "Sequía local inesperada aumenta +3 Bienestar el coste de regeneración Medioambiental y reduce -1 su retorno.",
                GoodType = GoodType.Environment, UnlockCostDelta = 3, CommonYieldDelta = -1, TotalTurns = 5,
                Severity = CrisisSeverity.Critical
            },
            new Template
            {
                Id = "crisis_market_inflation",
                Title = "Inflación General de Suministros",
                Description = "Tensión económica transversal: todos los recursos del tablero cuestan +2 Bienestar extra al desbloquearse.",
                AllGoods = true, UnlockCostDelta = 2, CommonYieldDelta = -1, TotalTurns = 4,
                Severity = CrisisSeverity.Critical
            },
            new Template
            {
                Id = "crisis_civic_surge",
                Title = "Fondo Vecinal de Emergencia",
                Description = "Solidaridad imprevista en el barrio: abarata -2 Bienestar desbloquear cualquier recurso y aporta +1 al rendimiento.",
                AllGoods = true, UnlockCostDelta = -2, CommonYieldDelta = 1, TotalTurns = 4,
                Severity = CrisisSeverity.Opportunity
            }
        };

        /// <summary>
        /// Rebuilds the immutable crisis template referenced by the compact multiplayer
        /// snapshot. The snapshot carries the crisis ID and remaining turns, not its prose.
        /// </summary>
        public static UnexpectedCrisisEvent RecreateForSnapshot(string crisisId, int turnsRemaining, int currentRound)
        {
            if (string.IsNullOrWhiteSpace(crisisId) || turnsRemaining <= 0 || turnsRemaining > 20)
                return null;

            var template = Templates.FirstOrDefault(t => t.Id == crisisId);
            if (template == null) return null;

            return new UnexpectedCrisisEvent
            {
                Id = template.Id,
                Title = template.Title,
                Description = template.Description,
                AffectedGoodType = template.GoodType,
                AffectsAllGoods = template.AllGoods,
                UnlockCostDelta = template.UnlockCostDelta,
                CommonYieldDelta = template.CommonYieldDelta,
                TurnsRemaining = Math.Min(turnsRemaining, template.TotalTurns),
                TotalTurns = template.TotalTurns,
                Severity = template.Severity,
                TriggeredAtRound = Math.Max(1, currentRound - (template.TotalTurns - Math.Min(turnsRemaining, template.TotalTurns)))
            };
        }

        public static bool AffectsTile(BoardTile tile, UnexpectedCrisisEvent crisis)
        {
            if (tile == null || crisis == null) return false;
            if (tile.Category != TileCategory.Resource && tile.Category != TileCategory.AgoraEntry)
                return false;
            return crisis.AffectsAllGoods || (crisis.AffectedGoodType.HasValue && tile.GoodType == crisis.AffectedGoodType);
        }

        public static CrisisTurnResult EvaluateTurn(
            UnexpectedCrisisEvent current,
            int turnsSinceLast,
            int round,
            string lastCrisisId,
            DeterministicRandom random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (current != null)
            {
                var remaining = current.TurnsRemaining - 1;
                if (remaining <= 0)
                    return new CrisisTurnResult
                    {
                        Next = null, Expired = current, TurnsSinceLast = 0, LastCrisisId = lastCrisisId,
                        MessageKey = "game.crisis.ended",
                        MessageArguments = new[] { current.Id, current.Title }
                    };

                var continuing = current.Clone();
                continuing.TurnsRemaining = remaining;
                return new CrisisTurnResult
                {
                    Next = continuing, TurnsSinceLast = 0, LastCrisisId = lastCrisisId
                };
            }

            var nextCooldown = Math.Max(0, turnsSinceLast) + 1;
            if (nextCooldown < MinimumTurnsBetweenCrises)
                return new CrisisTurnResult
                {
                    Next = null, TurnsSinceLast = nextCooldown, LastCrisisId = lastCrisisId
                };

            var triggerProbability = Math.Min(0.28, 0.16 + (nextCooldown - MinimumTurnsBetweenCrises) * 0.03);
            if (random.NextDouble() >= triggerProbability)
                return new CrisisTurnResult
                {
                    Next = null, TurnsSinceLast = nextCooldown, LastCrisisId = lastCrisisId
                };

            var candidates = Templates.Where(t => t.Id != lastCrisisId).ToArray();
            if (candidates.Length == 0) candidates = Templates;
            var chosen = candidates[random.NextInt(0, candidates.Length)];
            var crisis = new UnexpectedCrisisEvent
            {
                Id = chosen.Id,
                Title = chosen.Title,
                Description = chosen.Description,
                AffectedGoodType = chosen.GoodType,
                AffectsAllGoods = chosen.AllGoods,
                UnlockCostDelta = chosen.UnlockCostDelta,
                CommonYieldDelta = chosen.CommonYieldDelta,
                TurnsRemaining = chosen.TotalTurns,
                TotalTurns = chosen.TotalTurns,
                Severity = chosen.Severity,
                TriggeredAtRound = round
            };
            return new CrisisTurnResult
            {
                Next = crisis,
                Triggered = crisis,
                TurnsSinceLast = 0,
                LastCrisisId = crisis.Id,
                MessageKey = "game.crisis.started",
                MessageArguments = new[]
                {
                    crisis.Id,
                    crisis.Title,
                    crisis.TurnsRemaining.ToString(System.Globalization.CultureInfo.InvariantCulture)
                }
            };
        }
    }
}
