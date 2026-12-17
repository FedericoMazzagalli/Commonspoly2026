using System;
using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    /// <summary>
    /// Ports the player-piece movement branch from executePlayerMove in src/store/gameEngine.ts.
    /// Tile landing consequences, detention lifecycle, turn advancement and assembly resolution
    /// remain separate rules and are not silently simulated here.
    /// </summary>
    public static class MovementRules
    {
        private static readonly int[] AgoraExitTiles = { 5, 15, 25, 35 };

        public static RuleResult TryRollAndMove(GameState source, int diceValue)
        {
            if (source == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.PlayerTurnReady)
                return RuleResult.Fail("INVALID_PHASE", "La partida no está esperando una tirada.", source);
            if (diceValue < 1 || diceValue > 6)
                return RuleResult.Fail("INVALID_DIE", "La tirada debe estar entre 1 y 6.", source);

            var active = source.ActivePlayer;
            if (active == null)
                return RuleResult.Fail("ACTIVE_PLAYER_INVALID", "No hay participante activo.", source);
            if (active.IsDetained && active.DetentionRoundsLeft > 1)
            {
                var waiting = source.DeepClone();
                var detainedPlayer = waiting.ActivePlayer;
                detainedPlayer.DetentionRoundsLeft -= 1;
                var remainingRounds = detainedPlayer.DetentionRoundsLeft;
                var skipped = TurnCycleRules.AdvancePlayer(waiting);
                if (skipped.Success)
                {
                    var roundLabel = remainingRounds == 1 ? "ronda" : "rondas";
                    skipped.Message = active.Name + " continúa detenido (" + remainingRounds + " " + roundLabel +
                        " restantes); pierde este turno. " + skipped.Message;
                }
                return skipped;
            }

            var state = source.DeepClone();
            var player = state.ActivePlayer;
            if (player.IsDetained)
            {
                player.IsDetained = false;
                player.DetentionRoundsLeft = 0;
            }
            var currentPosition = player.Position;
            var wasInAgora = player.InAgora;
            var passedStart = false;
            var isRebound = false;
            var enteredAgora = false;
            var exitedAgora = false;
            var path = new List<int>();
            var targetPosition = currentPosition;

            var totalLegitimacy = state.Players.Sum(p => p.Legitimacy);
            var collectiveLegitimacyMet = totalLegitimacy >= state.Players.Count * 10;

            if (wasInAgora)
            {
                targetPosition = AgoraExitTiles[diceValue % 4];
                player.InAgora = false;
                player.RoundsInAgora = 0;
                exitedAgora = true;
                path.Add(100);
                path.Add(targetPosition);
            }
            else
            {
                var agoraMove = BoardInitializationRules.ComputeAgoraColumnMove(
                    currentPosition, diceValue, collectiveLegitimacyMet);

                if (agoraMove != null)
                {
                    for (var i = 1; i < agoraMove.PathTileIds.Count; i++)
                        path.Add(agoraMove.PathTileIds[i]);

                    if (agoraMove.EnteredAgora)
                    {
                        targetPosition = 100;
                        enteredAgora = true;
                    }
                    else
                    {
                        var occupants = state.Players.Count(p => p.Id != player.Id && p.Position == agoraMove.TargetPosition)
                                       + state.Speculators.Count(s => s.Position == agoraMove.TargetPosition);
                        if (occupants >= 2 && agoraMove.PathTileIds.Count >= 2)
                        {
                            isRebound = true;
                            targetPosition = agoraMove.PathTileIds[agoraMove.PathTileIds.Count - 2];
                        }
                        else
                        {
                            targetPosition = agoraMove.TargetPosition;
                            isRebound = agoraMove.ReboundedInColumn;
                        }
                    }
                }
                else
                {
                    if (currentPosition < 0 || currentPosition > 39)
                        return RuleResult.Fail("INVALID_POSITION", "La posición actual no pertenece al perímetro ni a una columna radial válida.", source);

                    var rawSum = currentPosition + diceValue;
                    passedStart = rawSum >= 40;
                    var rawTarget = rawSum % 40;
                    var occupants = state.Players.Count(p => p.Id != player.Id && p.Position == rawTarget)
                                    + state.Speculators.Count(s => s.Position == rawTarget);

                    if (occupants >= 2)
                    {
                        isRebound = true;
                        targetPosition = (currentPosition + diceValue - 2 + 40) % 40;
                    }
                    else targetPosition = rawTarget;

                    for (var step = 1; step <= diceValue; step++)
                        path.Add((currentPosition + step) % 40);
                    if (isRebound) path.Add(targetPosition);
                }
            }

            var startBonus = 0;
            if (passedStart && targetPosition != 0)
            {
                startBonus = state.Ruleset != RulesetMode.Official && player.Id == "moha" ? 2 : 1;
                player.Wellness += startBonus;
            }

            player.Position = targetPosition;
            if (enteredAgora)
            {
                player.InAgora = true;
                player.RoundsInAgora = 1;
                state.Phase = GamePhase.AgoraCouncil;
            }
            else state.Phase = GamePhase.TileActionDecision;

            state.CurrentDiceRoll = diceValue;

            var move = new MovementResolution
            {
                PlayerId = player.Id,
                FromPosition = currentPosition,
                ToPosition = targetPosition,
                DiceValue = diceValue,
                PassedStart = passedStart && targetPosition != 0,
                Rebounded = isRebound,
                EnteredAgora = enteredAgora,
                ExitedAgora = exitedAgora,
                StartWellnessBonus = startBonus,
                PathTileIds = path
            };

            return new RuleResult
            {
                Success = true,
                Message = enteredAgora
                    ? "El participante entró al Ágora Central; falta resolver la asamblea."
                    : "Movimiento resuelto; falta aplicar el efecto de la casilla y avanzar el turno.",
                MessageKey = enteredAgora
                    ? "game.movement.roll.entered_agora"
                    : "game.movement.roll.resolved",
                MessageArguments = new[]
                {
                    diceValue.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    targetPosition.ToString(System.Globalization.CultureInfo.InvariantCulture)
                },
                State = state,
                Movement = move
            };
        }
    }
}
