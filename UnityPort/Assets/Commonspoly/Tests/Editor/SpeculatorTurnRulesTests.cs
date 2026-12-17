using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Randomness;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class SpeculatorTurnRulesTests
    {
        private static GameState NewState(uint seed)
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = seed,
                PlayerCount = 4,
                SpeculatorCount = 0,
                Mode = GameMode.Solo
            });
            state.Phase = GamePhase.PlayerTurnReady;
            state.RandomState = seed;
            foreach (var player in state.Players)
            {
                player.Position = 30;
                player.InAgora = false;
                player.IsDetained = false;
                player.DetentionRoundsLeft = 0;
                player.Wellness = 8;
                player.Legitimacy = 8;
            }
            return state;
        }

        private static void AddSpeculator(GameState state, int id, int position)
        {
            state.Speculators.Add(new SpeculatorState
            {
                Id = id,
                Name = "Especulador " + id,
                Color = "#ff0000",
                Position = position
            });
        }

        private static uint FindSeedForTilePressure()
        {
            for (uint seed = 1; seed < 1000000; seed++)
            {
                var random = new DeterministicRandom(seed);
                if (random.RollDie() == 2 && random.NextDouble() < 0.22)
                    return seed;
            }
            Assert.Fail("No deterministic seed found for the tile-pressure scenario.");
            return 1u;
        }

        private static uint FindSeedForAttack(bool detained)
        {
            for (uint seed = 1; seed < 1000000; seed++)
            {
                var random = new DeterministicRandom(seed);
                if (random.RollDie() != 2) continue;
                random.RollDie(); // Action die.
                var detentionRoll = random.NextDouble();
                if ((detentionRoll < 0.32) != detained) continue;
                if (!detained && random.NextDouble() <= 0.5) continue;
                if (random.RollDie() != 2) continue;
                return seed;
            }
            Assert.Fail("No deterministic seed found for the speculator attack scenario.");
            return 1u;
        }

        [Test]
        public void Execute_MutualProtectionBlocksAttackAndPreservesBothPlayers()
        {
            var seed = FindSeedForAttack(false);
            var state = NewState(seed);
            AddSpeculator(state, 1, 0);
            state.Players[0].Position = 2;
            state.Players[1].Position = 2;
            var wellness = state.Players[0].Wellness;
            var legitimacy = state.Players[0].Legitimacy;

            var result = SpeculatorTurnRules.Execute(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(1, result.Actions.Count);
            Assert.AreEqual(SpeculatorActionKind.Blocked, result.Actions[0].Kind);
            Assert.AreEqual(wellness, result.State.Players[0].Wellness);
            Assert.AreEqual(legitimacy, result.State.Players[0].Legitimacy);
            Assert.AreEqual(GamePhase.RoundTransition, result.State.Phase);
            Assert.AreEqual(2, state.Players[0].Position,
                "The source state must remain unchanged.");
        }

        [Test]
        public void Execute_AttacksAtMostOneIsolatedPlayerPerWave()
        {
            var seed = FindSeedForAttack(false);
            var state = NewState(seed);
            AddSpeculator(state, 1, 0);
            AddSpeculator(state, 2, 0);
            state.Players[0].Position = 2;
            var originalWellness = state.Players[0].Wellness;

            var result = SpeculatorTurnRules.Execute(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(1, result.Actions.Count(a => a.Kind == SpeculatorActionKind.AttackPlayer));
            Assert.AreEqual(1, result.Actions.Count(a => a.Kind == SpeculatorActionKind.Move));
            Assert.Less(result.State.Players[0].Wellness, originalWellness);
            Assert.AreEqual(2, result.State.Speculators[0].Position);
            Assert.AreEqual(2, result.State.Speculators[1].Position);
            Assert.AreEqual(GamePhase.RoundTransition, result.State.Phase);
        }

        [Test]
        public void Execute_DetentionOpensRescuePhaseAndMovesVictimToDetentionCenter()
        {
            var seed = FindSeedForAttack(true);
            var state = NewState(seed);
            AddSpeculator(state, 1, 0);
            state.Players[0].Position = 2;

            var result = SpeculatorTurnRules.Execute(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.IsTrue(result.RequiresDetentionRescue);
            Assert.IsTrue(result.State.PendingDetentionRescue);
            Assert.AreEqual(GamePhase.SpeculatorTurn, result.State.Phase);
            Assert.IsTrue(result.State.Players[0].IsDetained);
            Assert.AreEqual(18, result.State.Players[0].Position);
            Assert.That(result.State.Players[0].DetentionRoundsLeft, Is.InRange(1, 3));
            Assert.AreEqual(SpeculatorActionKind.DetainPlayer, result.Actions.Single().Kind);
            Assert.IsFalse(state.Players[0].IsDetained,
                "The source state must remain unchanged.");
        }

        [Test]
        public void Execute_TransformsPublicGoodToPrivateWhenPressureSucceeds()
        {
            var seed = FindSeedForTilePressure();
            var state = NewState(seed);
            AddSpeculator(state, 1, 0);
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Public;

            var result = SpeculatorTurnRules.Execute(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(GoodState.Private, result.State.Tiles.Single(t => t.Id == 2).State);
            Assert.AreEqual(SpeculatorActionKind.BuyTile, result.Actions.Single().Kind);
            Assert.AreEqual(GoodState.Public, result.Actions.Single().PreviousTileState);
            Assert.AreEqual(GoodState.Private, result.Actions.Single().NextTileState);
        }

        [Test]
        public void Execute_TransformsCommonGoodToPublicWhenPressureSucceeds()
        {
            var seed = FindSeedForTilePressure();
            var state = NewState(seed);
            AddSpeculator(state, 1, 0);
            var tile = state.Tiles.Single(t => t.Id == 2);
            Assert.AreEqual(TileCategory.Resource, tile.Category);
            tile.State = GoodState.Common;

            var result = SpeculatorTurnRules.Execute(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(GoodState.Public, result.State.Tiles.Single(t => t.Id == 2).State);
            Assert.AreEqual(SpeculatorActionKind.VandalizeTile, result.Actions.Single().Kind);
            Assert.AreEqual("speculator_1", result.State.Tiles.Single(t => t.Id == 2).TransformedById);
            Assert.AreEqual(GoodState.Common, state.Tiles.Single(t => t.Id == 2).State,
                "The source state must remain unchanged.");
        }
    }
}
