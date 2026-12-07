using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    /// <summary>
    /// Bootstrap implementation only. Full official/expanded rules are intentionally
    /// not approximated here; port each transition from the TypeScript engine with parity tests.
    /// </summary>
    public sealed class BasicGameRules : IGameRules
    {
        public GameState CreateNewGame(NewGameConfig config)
        {
            if (config == null) throw new System.ArgumentNullException(nameof(config));
            if (config.PlayerCount < 2 || config.PlayerCount > 8)
                throw new System.ArgumentOutOfRangeException(nameof(config.PlayerCount), "Commonspoly supports 2–8 players.");

            return new GameState
            {
                Phase = GamePhase.Setup,
                Round = 1,
                Difficulty = config.Difficulty,
                Ruleset = config.Ruleset,
                RandomSeed = config.Seed
            };
        }

        public RuleResult TryRollAndMove(GameState state, int diceValue)
        {
            if (state == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            if (state.Phase != GamePhase.PlayerTurnReady)
                return RuleResult.Fail("INVALID_PHASE", "La partida no está esperando una tirada.", state);
            if (diceValue < 1 || diceValue > 6)
                return RuleResult.Fail("INVALID_DIE", "La tirada debe estar entre 1 y 6.", state);
            return RuleResult.Fail("NOT_IMPLEMENTED", "La transición de movimiento debe portarse desde el motor original.", state);
        }

        public RuleResult TryAdvanceTurn(GameState state)
        {
            if (state == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            return RuleResult.Fail("NOT_IMPLEMENTED", "El ciclo completo de turnos todavía no fue portado.", state);
        }

        public RuleResult ValidateState(GameState state)
        {
            if (state == null) return RuleResult.Fail("STATE_NULL", "Estado nulo.", null);
            if (state.Round < 1 || state.Round > 20)
                return RuleResult.Fail("ROUND_OUT_OF_RANGE", "La ronda debe estar entre 1 y 20.", state);
            if (state.Players == null || state.Players.Count < 2 || state.Players.Count > 8)
                return RuleResult.Fail("PLAYER_COUNT_INVALID", "La partida debe tener entre 2 y 8 participantes.", state);
            if (state.ActivePlayerIndex < 0 || state.ActivePlayerIndex >= state.Players.Count)
                return RuleResult.Fail("ACTIVE_PLAYER_INVALID", "Índice de jugador activo inválido.", state);
            return RuleResult.Ok("Estado estructural válido.", state);
        }
    }
}
