using System;
using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Randomness;

namespace Commonspoly.Core.Rules
{
    public sealed class SpeculatorTurnResult
    {
        public bool Success;
        public string ErrorCode;
        public string Message;
        public string MessageKey;
        public string[] MessageArguments;
        public GameState State;
        public bool RequiresDetentionRescue;
        public List<SpeculatorActionRecord> Actions = new List<SpeculatorActionRecord>();
    }

    /// <summary>
    /// Standard speculator turn ported from runSpeculatorsTurn.
    /// Uses the match RNG state and does not use probability-sandbox overrides.
    /// </summary>
    public static class SpeculatorTurnRules
    {
        public static SpeculatorTurnResult Execute(GameState source)
        {
            if (source == null) return Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Speculators == null || source.Players == null || source.Tiles == null)
                return Fail("STATE_INCOMPLETE", "Faltan jugadores, especuladores o tablero.", source);
            if (source.Phase != GamePhase.PlayerTurnReady && source.Phase != GamePhase.TileActionDecision)
                return Fail("INVALID_PHASE", "No corresponde ejecutar el turno de especuladores.", source);

            var next = source.DeepClone();
            var random = new DeterministicRandom(next.RandomState);
            var actions = new List<SpeculatorActionRecord>();
            var attackTriggered = false;
            var detentionOpened = false;

            foreach (var speculator in next.Speculators)
            {
                var previousPosition = speculator.Position;
                var roll = random.RollDie();
                var targetPosition = (previousPosition + roll) % 40;
                var landedTile = next.Tiles.FirstOrDefault(t => t.Id == targetPosition);
                var landedTileName = landedTile == null ? "Casilla " + targetPosition : landedTile.DisplayName;
                var victims = next.Players.Where(p => p.Position == targetPosition && !p.InAgora).ToList();
                var recordedAction = false;

                if (victims.Count >= 2)
                {
                    actions.Insert(0, CreateAction(next, speculator, SpeculatorActionKind.Blocked,
                        previousPosition, targetPosition, landedTileName, roll,
                        string.Join(" y ", victims.Select(v => v.Name)),
                        null, null, null, null,
                        "Ataque bloqueado por Protección Mutua en " + landedTileName + "."));
                    recordedAction = true;
                }
                else if (victims.Count == 1 && !attackTriggered)
                {
                    var victim = victims[0];
                    attackTriggered = true;
                    var actionDice = random.RollDie();
                    var detentionChance = GetDetentionChance(next.Difficulty);
                    var willDetain = random.NextDouble() < detentionChance;

                    if (willDetain)
                    {
                        var rounds = Math.Min(3, (int)Math.Ceiling(actionDice / 2.0));
                        victim.IsDetained = true;
                        victim.DetentionRoundsLeft = rounds;
                        victim.Position = 18;
                        detentionOpened = true;
                        actions.Insert(0, CreateAction(next, speculator, SpeculatorActionKind.DetainPlayer,
                            previousPosition, targetPosition, landedTileName, roll,
                            victim.Name, null, null, null, rounds,
                            "Detuvo a " + victim.Name + " en " + landedTileName + " por " + rounds + " rondas."));
                    }
                    else
                    {
                        var maxSteal = Math.Min(4, Math.Max(1, (int)Math.Ceiling(actionDice * 0.7)));
                        var stealWellness = random.NextDouble() > 0.5;
                        if (stealWellness)
                        {
                            var stolen = Math.Min(victim.Wellness - 1, maxSteal);
                            victim.Wellness = Math.Max(1, victim.Wellness - stolen);
                            actions.Insert(0, CreateAction(next, speculator, SpeculatorActionKind.AttackPlayer,
                                previousPosition, targetPosition, landedTileName, roll,
                                victim.Name, stolen, null, null, null,
                                "Explotó a " + victim.Name + ": -" + stolen + " Bienestar."));
                        }
                        else
                        {
                            var stolen = Math.Min(victim.Legitimacy, maxSteal);
                            victim.Legitimacy = Math.Max(0, victim.Legitimacy - stolen);
                            actions.Insert(0, CreateAction(next, speculator, SpeculatorActionKind.AttackPlayer,
                                previousPosition, targetPosition, landedTileName, roll,
                                victim.Name, stolen, null, null, null,
                                "Desprestigió a " + victim.Name + ": -" + stolen + " Legitimidad."));
                        }
                    }
                    recordedAction = true;
                }

                if (!recordedAction && victims.Count == 0 && landedTile != null &&
                    (landedTile.Category == TileCategory.Resource || landedTile.Category == TileCategory.AgoraEntry) &&
                    (landedTile.State == GoodState.Common || landedTile.State == GoodState.Public))
                {
                    var pressureChance = GetTilePressureChance(next.Difficulty);
                    if (random.NextDouble() < pressureChance)
                    {
                        var previousState = landedTile.State;
                        var nextState = previousState == GoodState.Public ? GoodState.Private : GoodState.Public;
                        landedTile.State = nextState;
                        landedTile.HasExplicitState = true;
                        landedTile.TransformedById = "speculator_" + speculator.Id;
                        landedTile.TransformedByName = speculator.Name;
                        landedTile.TransformedAtRound = next.Round;

                        var kind = previousState == GoodState.Public
                            ? SpeculatorActionKind.BuyTile
                            : SpeculatorActionKind.VandalizeTile;
                        var text = previousState == GoodState.Public
                            ? "Compró y privatizó " + landedTileName + " (Público → Privado)."
                            : "Vandalizó " + landedTileName + " (Común → Público).";
                        actions.Insert(0, CreateAction(next, speculator, kind,
                            previousPosition, targetPosition, landedTileName, roll,
                            null, null, previousState, nextState, null, text));
                        recordedAction = true;
                    }
                }

                if (!recordedAction)
                {
                    actions.Insert(0, CreateAction(next, speculator, SpeculatorActionKind.Move,
                        previousPosition, targetPosition, landedTileName, roll,
                        null, null, landedTile == null ? (GoodState?)null : landedTile.State,
                        null, null, "Avanzó +" + roll + " hasta " + landedTileName + " sin compra ni vandalismo."));
                }

                speculator.Position = targetPosition;
            }

            next.RandomState = random.State;
            next.PendingDetentionRescue = detentionOpened;
            next.Phase = detentionOpened ? GamePhase.SpeculatorTurn : GamePhase.RoundTransition;
            next.SpeculatorActionLogs.InsertRange(0, actions);
            if (next.SpeculatorActionLogs.Count > 120)
                next.SpeculatorActionLogs.RemoveRange(120, next.SpeculatorActionLogs.Count - 120);

            return new SpeculatorTurnResult
            {
                Success = true,
                State = next,
                RequiresDetentionRescue = detentionOpened,
                Actions = actions,
                Message = detentionOpened
                    ? "Turno de especuladores finalizado; se requiere decidir si rescatar a la persona detenida."
                    : "Turno de especuladores finalizado; la ronda puede avanzar.",
                MessageKey = detentionOpened
                    ? "game.speculators.turn.rescue_pending" : "game.speculators.turn.round_ready",
                MessageArguments = new[]
                {
                    actions.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
                }
            };
        }

        private static double GetDetentionChance(DifficultyLevel difficulty)
        {
            switch (difficulty)
            {
                case DifficultyLevel.MadMax: return 0.25;
                case DifficultyLevel.Comunlandia: return 0.38;
                default: return 0.32;
            }
        }

        private static double GetTilePressureChance(DifficultyLevel difficulty)
        {
            switch (difficulty)
            {
                case DifficultyLevel.MadMax: return 0.32;
                case DifficultyLevel.Comunlandia: return 0.14;
                default: return 0.22;
            }
        }

        private static SpeculatorActionRecord CreateAction(
            GameState state, SpeculatorState speculator, SpeculatorActionKind kind,
            int from, int to, string tileName, int diceRoll,
            string targetPlayer, int? deltaPoints, GoodState? previousState,
            GoodState? nextState, int? detentionRounds, string details)
        {
            return new SpeculatorActionRecord
            {
                Id = "spec_" + state.Round + "_" + speculator.Id + "_" + state.SpeculatorActionLogs.Count,
                Round = state.Round,
                SpeculatorId = speculator.Id,
                SpeculatorName = speculator.Name,
                SpeculatorColor = speculator.Color,
                Kind = kind,
                FromTileId = from,
                ToTileId = to,
                TileName = tileName,
                DiceRoll = diceRoll,
                TargetPlayerName = targetPlayer,
                DeltaPoints = deltaPoints,
                PreviousTileState = previousState,
                NextTileState = nextState,
                DetentionRounds = detentionRounds,
                Details = details
            };
        }

        private static SpeculatorTurnResult Fail(string code, string message, GameState state)
        {
            return new SpeculatorTurnResult { Success = false, ErrorCode = code, Message = message, State = state };
        }
    }
}
