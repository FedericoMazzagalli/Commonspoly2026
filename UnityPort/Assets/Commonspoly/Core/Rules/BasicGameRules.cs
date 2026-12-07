using System;
using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Data;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Randomness;

namespace Commonspoly.Core.Rules
{
    /// <summary>
    /// Initial setup and structural validation. Turn transitions are added only when
    /// their source behavior is ported and parity-tested.
    /// </summary>
    public sealed class BasicGameRules : IGameRules
    {
        private static readonly string[] SpeculatorNames =
        {
            "Fondo Buitre Inmobiliario",
            "Corporación Farmacéutica",
            "Monopolio Tecnológico"
        };

        public GameState CreateNewGame(NewGameConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (config.PlayerCount < 2 || config.PlayerCount > 8)
                throw new ArgumentOutOfRangeException(nameof(config.PlayerCount), "Commonspoly supports 2–8 players.");
            if (config.SpeculatorCount < 0 || config.SpeculatorCount > 3)
                throw new ArgumentOutOfRangeException(nameof(config.SpeculatorCount), "The setup supports 0–3 speculators.");
            if (config.SetupRolls == null) throw new ArgumentNullException(nameof(config.SetupRolls));
            config.SetupRolls.Validate();

            var roster = OfficialCharacterCatalog.CreateCharacters(ControllerType.Bot);
            var selected = SelectCharacters(roster, config);
            var humanCount = ResolveHumanCount(config);
            for (var i = 0; i < selected.Count; i++)
                selected[i].Controller = i < humanCount ? ControllerType.Human : ControllerType.Bot;

            var matchRandom = new DeterministicRandom(config.Seed);
            var globalDeckIds = CardDeckUtility.CreateShuffledIds(CardCatalog.GlobalCards, matchRandom);
            var situationDeckIds = CardDeckUtility.CreateShuffledIds(CardCatalog.SituationCards, matchRandom);

            var speculators = new List<SpeculatorState>();
            for (var i = 0; i < config.SpeculatorCount; i++)
                speculators.Add(new SpeculatorState
                {
                    Id = i + 1,
                    Position = 0,
                    Name = i < SpeculatorNames.Length ? SpeculatorNames[i] : "Especulador " + (i + 1),
                    Color = "#FFFFFF"
                });

            var state = new GameState
            {
                Phase = GamePhase.PlayerTurnReady,
                Mode = config.Mode,
                Round = 1,
                ActivePlayerIndex = 0,
                Difficulty = config.Difficulty,
                Ruleset = config.Ruleset,
                SetupRolls = config.SetupRolls.Clone(),
                Players = selected,
                Speculators = speculators,
                Tiles = BoardInitializationRules.CreateDifficultyBoard(config.SetupRolls),
                RandomSeed = config.Seed,
                RandomState = matchRandom.State,
                GlobalDeckIds = globalDeckIds,
                GlobalDeckCursor = 0,
                SituationDeckIds = situationDeckIds,
                SituationDeckCursor = 0,
                Result = GameResult.None
            };

            var validation = ValidateState(state);
            if (!validation.Success)
                throw new InvalidOperationException("Generated invalid match state: " + validation.ErrorCode);
            return state;
        }

        private static int ResolveHumanCount(NewGameConfig config)
        {
            if (config.HumanPlayerCount >= 0)
                return Math.Max(1, Math.Min(config.PlayerCount, config.HumanPlayerCount));
            switch (config.Mode)
            {
                case GameMode.Solo: return 1;
                case GameMode.LocalMultiplayer:
                case GameMode.OnlineMultiplayer: return config.PlayerCount;
                default: return 1;
            }
        }

        private static List<PlayerState> SelectCharacters(List<PlayerState> roster, NewGameConfig config)
        {
            var result = new List<PlayerState>();
            var ids = config.SelectedCharacterIds ?? new List<string>();
            if (ids.Count > 0 && ids.Count != config.PlayerCount)
                throw new ArgumentException("SelectedCharacterIds must contain one unique character ID per player.");
            for (var i = 0; i < config.PlayerCount; i++)
            {
                var candidate = ids.Count > 0
                    ? roster.Find(p => p.Id == ids[i])
                    : roster[i];
                if (candidate == null)
                    throw new ArgumentException("Unknown official character ID: " + (ids.Count > 0 ? ids[i] : i.ToString()));
                if (result.Exists(p => p.Id == candidate.Id))
                    throw new ArgumentException("A character cannot be selected twice: " + candidate.Id);
                result.Add(candidate.Clone());
            }
            return result;
        }

        public RuleResult TryRollAndMove(GameState state)
        {
            if (state == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            var next = state.DeepClone();
            var random = new DeterministicRandom(next.RandomState);
            var diceValue = random.RollDie();
            next.RandomState = random.State;
            return MovementRules.TryRollAndMove(next, diceValue);
        }

        public RuleResult TryRollAndMove(GameState state, int diceValue)
        {
            return MovementRules.TryRollAndMove(state, diceValue);
        }

        public RuleResult TryAdvanceTurn(GameState state)
        {
            return TurnCycleRules.AdvancePlayer(state);
        }

        public TurnFlowResult TryRollMoveAndResolve(GameState state, int diceValue)
        {
            return GameTurnCoordinator.RollMoveAndResolve(state, diceValue);
        }

        public TurnFlowResult ResolvePlayerLanding(GameState state)
        {
            return GameTurnCoordinator.ResolvePlayerLanding(state);
        }

        public TurnFlowResult ResolveAgoraArrival(GameState state)
        {
            return GameTurnCoordinator.ResolveAgoraArrival(state);
        }

        public TurnFlowResult StayInAgora(GameState state)
        {
            return GameTurnCoordinator.StayInAgora(state);
        }

        public TurnFlowResult ResolveResourceDecision(GameState state, bool unlock)
        {
            return GameTurnCoordinator.ResolveResourceDecision(state, unlock);
        }

        public TurnFlowResult ResolveBureaucracy(GameState state, int targetTileId)
        {
            return GameTurnCoordinator.ResolveBureaucracy(state, targetTileId);
        }

        public TurnFlowResult ResolveCrowdfunding(GameState state, string recipientId, int amount)
        {
            return GameTurnCoordinator.ResolveCrowdfunding(state, recipientId, amount);
        }

        public TurnFlowResult ResolveTragedyVote(GameState state, IReadOnlyCollection<int> selectedTileIds)
        {
            return GameTurnCoordinator.ResolveTragedyVote(state, selectedTileIds);
        }

        public TurnFlowResult ResolveSituationCard(GameState state)
        {
            return GameTurnCoordinator.ResolveSituationCard(state);
        }

        public TurnFlowResult ResolveAgoraVote(GameState state, GoodType category)
        {
            return GameTurnCoordinator.ResolveAgoraVote(state, category);
        }

        public TurnFlowResult ResolveInTurnRescue(GameState state, string rescuerId, string victimId)
        {
            return GameTurnCoordinator.ResolveInTurnRescue(state, rescuerId, victimId);
        }

        public TurnFlowResult ResolveDetentionRescue(GameState state, string rescuerId, string victimId)
        {
            return GameTurnCoordinator.ResolveDetentionRescue(state, rescuerId, victimId);
        }

        public TurnFlowResult SkipDetentionRescue(GameState state)
        {
            return GameTurnCoordinator.SkipDetentionRescue(state);
        }

        public TurnFlowResult FinishRoundAndDrawGlobalCard(GameState state)
        {
            return GameTurnCoordinator.FinishRoundAndDrawGlobalCard(state);
        }

        public TurnFlowResult AcknowledgeGlobalCard(GameState state)
        {
            return GameTurnCoordinator.AcknowledgeGlobalCard(state);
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
            if (!BoardTileCatalog.ValidateCatalog(state.Tiles))
                return RuleResult.Fail("BOARD_INVALID", "El tablero debe contener los 57 nodos originales sin IDs duplicados.", state);
            if (state.Players.Any(p => p == null || string.IsNullOrWhiteSpace(p.Id)))
                return RuleResult.Fail("PLAYER_INVALID", "Todos los participantes deben tener ID.", state);
            if (state.Players.Select(p => p.Id).Distinct().Count() != state.Players.Count)
                return RuleResult.Fail("PLAYER_IDS_DUPLICATED", "Los IDs de participantes deben ser únicos.", state);
            return RuleResult.Ok("Estado estructural válido.", state);
        }
    }
}
