using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class GameEndParityTests
    {
        private static GameState NewState()
        {
            return new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 20261207u,
                PlayerCount = 4,
                SpeculatorCount = 2,
                Mode = GameMode.Solo
            });
        }

        private static void SetTransformableGoods(GameState state, GoodState value)
        {
            foreach (var tile in state.Tiles.Where(t =>
                t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry))
                tile.State = value;
        }

        [Test]
        public void AllTransformableGoodsCommon_ProducesCommunityVictory()
        {
            var state = NewState();
            SetTransformableGoods(state, GoodState.Common);

            var result = GameEndRules.Evaluate(state, 8);

            Assert.IsTrue(result.IsGameOver);
            Assert.AreEqual(GameResult.Victory, result.Result);
            Assert.AreEqual(GamePhase.GameOver, result.State.Phase);
            Assert.AreEqual(0, result.PrivateGoods);
            Assert.Greater(result.CommonGoods, 0);
            Assert.AreEqual(GamePhase.PlayerTurnReady, state.Phase, "Evaluation must not mutate the source state.");
        }

        [Test]
        public void RoundTwentyOneWithNoPrivateGoodsButSomePublicGoods_IsDraw()
        {
            var state = NewState();
            SetTransformableGoods(state, GoodState.Common);
            var publicTile = state.Tiles.First(t => t.Category == TileCategory.Resource);
            publicTile.State = GoodState.Public;

            var result = GameEndRules.Evaluate(state, 21);

            Assert.IsTrue(result.IsGameOver);
            Assert.AreEqual(GameResult.Draw, result.Result);
            Assert.AreEqual(0, result.PrivateGoods);
            Assert.Greater(result.PublicGoods, 0);
        }

        [Test]
        public void RoundTwentyOneWithPrivateGoods_RemainsDefeat()
        {
            var state = NewState();
            SetTransformableGoods(state, GoodState.Common);
            var privateTile = state.Tiles.First(t => t.Category == TileCategory.Resource);
            privateTile.State = GoodState.Private;

            var result = GameEndRules.Evaluate(state, 21);

            Assert.IsTrue(result.IsGameOver);
            Assert.AreEqual(GameResult.Defeat, result.Result);
            Assert.AreEqual(1, result.PrivateGoods);
        }

        [Test]
        public void RoundTwentyDoesNotEndGameOnlyBecauseTimeLimitIsNear()
        {
            var state = NewState();

            var result = GameEndRules.Evaluate(state, 20);

            Assert.IsFalse(result.IsGameOver);
            Assert.AreEqual(GameResult.None, result.Result);
            Assert.AreEqual(GamePhase.PlayerTurnReady, result.State.Phase);
        }
    }
}