using Commonspoly.Core.Domain;
using Commonspoly.Core.Randomness;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CoreBootstrapTests
    {
        [Test]
        public void RandomGenerator_IsReproducibleForSameSeed()
        {
            var a = new DeterministicRandom(123456u);
            var b = new DeterministicRandom(123456u);
            for (var i = 0; i < 100; i++)
                Assert.AreEqual(a.NextUInt(), b.NextUInt());
        }

        [Test]
        public void RandomGenerator_RespectsExclusiveUpperBound()
        {
            var rng = new DeterministicRandom(42u);
            for (var i = 0; i < 1000; i++)
            {
                var value = rng.NextInt(1, 7);
                Assert.That(value, Is.InRange(1, 6));
            }
        }

        [Test]
        public void StateValidator_RejectsRoundAboveTwenty()
        {
            var state = new GameState { Round = 21 };
            state.Players.Add(new PlayerState { Id = "p1" });
            state.Players.Add(new PlayerState { Id = "p2" });
            var result = new BasicGameRules().ValidateState(state);
            Assert.IsFalse(result.Success);
            Assert.AreEqual("ROUND_OUT_OF_RANGE", result.ErrorCode);
        }

        [Test]
        public void StateValidator_AcceptsStructurallyValidRound()
        {
            var state = new GameState { Round = 1, ActivePlayerIndex = 0 };
            state.Players.Add(new PlayerState { Id = "p1" });
            state.Players.Add(new PlayerState { Id = "p2" });
            var result = new BasicGameRules().ValidateState(state);
            Assert.IsTrue(result.Success);
        }
    }
}
