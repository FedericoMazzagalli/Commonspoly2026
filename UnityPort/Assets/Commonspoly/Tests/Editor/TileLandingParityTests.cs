using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class TileLandingParityTests
    {
        private static GameState StateAt(int tileId)
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 20261207u,
                PlayerCount = 4,
                SpeculatorCount = 2,
                Mode = GameMode.Solo
            });
            state.ActivePlayer.Position = tileId;
            state.Phase = GamePhase.TileActionDecision;
            return state;
        }

        [Test]
        public void AssemblyLanding_TradesTwoWellnessForTwoLegitimacy()
        {
            var state = StateAt(30);
            var wellness = state.ActivePlayer.Wellness;
            var legitimacy = state.ActivePlayer.Legitimacy;

            var result = TileLandingRules.Resolve(state);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(LandingResolutionKind.TurnCanAdvance, result.Kind);
            Assert.AreEqual(wellness - 2, result.State.ActivePlayer.Wellness);
            Assert.AreEqual(legitimacy + 2, result.State.ActivePlayer.Legitimacy);
        }

        [Test]
        public void BankLanding_ReducesWellnessButNeverBelowOne()
        {
            var state = StateAt(28);
            state.ActivePlayer.Wellness = 3;

            var result = TileLandingRules.Resolve(state);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(1, result.State.ActivePlayer.Wellness);
        }

        [Test]
        public void CasinoLanding_ReducesLegitimacyButNeverBelowZero()
        {
            var state = StateAt(36);
            state.ActivePlayer.Legitimacy = 4;

            var result = TileLandingRules.Resolve(state);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(0, result.State.ActivePlayer.Legitimacy);
        }

        [Test]
        public void DetentionLanding_RecordsOneRoundOfDetention()
        {
            var state = StateAt(18);

            var result = TileLandingRules.Resolve(state);

            Assert.IsTrue(result.Success);
            Assert.IsTrue(result.State.ActivePlayer.IsDetained);
            Assert.AreEqual(1, result.State.ActivePlayer.DetentionRoundsLeft);
        }

        [Test]
        public void InalienableCommonLanding_GrantsWellnessAndLegitimacy()
        {
            var state = StateAt(4);
            var wellness = state.ActivePlayer.Wellness;
            var legitimacy = state.ActivePlayer.Legitimacy;

            var result = TileLandingRules.Resolve(state);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(wellness + 2, result.State.ActivePlayer.Wellness);
            Assert.AreEqual(legitimacy + 2, result.State.ActivePlayer.Legitimacy);
        }

        [Test]
        public void LandingRejectsCallsOutsideTileDecisionPhase()
        {
            var state = StateAt(30);
            state.Phase = GamePhase.PlayerTurnReady;

            var result = TileLandingRules.Resolve(state);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("INVALID_PHASE", result.ErrorCode);
            Assert.AreEqual(GamePhase.PlayerTurnReady, state.Phase);
        }
    }
}