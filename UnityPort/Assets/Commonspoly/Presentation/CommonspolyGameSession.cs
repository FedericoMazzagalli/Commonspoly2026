using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using Commonspoly.Presentation.Board;
using UnityEngine;

namespace Commonspoly.Presentation
{
    /// <summary>Minimal scene bootstrap for the procedural 3D board prototype.</summary>
    [DisallowMultipleComponent]
    public sealed class CommonspolyGameSession : MonoBehaviour
    {
        [SerializeField, Range(2, 8)] private int playerCount = 4;
        [SerializeField, Range(0, 3)] private int speculatorCount = 2;
        [SerializeField] private uint randomSeed = 20261207;
        [SerializeField] private GameMode gameMode = GameMode.Solo;

        public GameState State { get; private set; }

        private void Start()
        {
            var config = new NewGameConfig
            {
                Seed = randomSeed,
                Mode = gameMode,
                PlayerCount = playerCount,
                SpeculatorCount = speculatorCount,
                Difficulty = DifficultyLevel.InTransition,
                Ruleset = RulesetMode.Official
            };

            State = new BasicGameRules().CreateNewGame(config);
            var board = GetComponent<CommonspolyBoardView3D>();
            if (board == null) board = gameObject.AddComponent<CommonspolyBoardView3D>();
            board.Render(State);
        }
    }
}
