using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class SpecialResourceDecisionParityTests
    {
        private static GameState StateAt(int tileId, RulesetMode ruleset = RulesetMode.Official)
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 20261207u,
                PlayerCount = 4,
                SpeculatorCount = 0,
                Mode = GameMode.Solo,
                Ruleset = ruleset
            });
            state.ActivePlayer.Position = tileId;
            state.Phase = GamePhase.TileActionDecision;
            return state;
        }

        [Test]
        public void Bureaucracy_ConvertsPrivateResourceToPublicAndChargesSixWellness()
        {
            var state = StateAt(10);
            state.ActivePlayer.Wellness = 8;
            var target = state.Tiles.Single(t => t.Id == 2);
            target.State = GoodState.Private;

            var result = TileLandingRules.ResolveBureaucracy(state, 2);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(GoodState.Public, result.State.Tiles.Single(t => t.Id == 2).State);
            Assert.AreEqual(6, result.WellnessCost);
            Assert.AreEqual(2, result.State.ActivePlayer.Wellness);
            Assert.AreEqual(2, result.ReputationDelta);
            Assert.AreEqual(2, result.State.ActivePlayer.NeighborhoodReputation);
            Assert.AreEqual(GoodState.Private, target.State, "The source state must remain unchanged.");
        }

        [Test]
        public void Bureaucracy_RequiresMoreWellnessThanItsCost()
        {
            var state = StateAt(10);
            state.ActivePlayer.Wellness = 6;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Private;

            var result = TileLandingRules.ResolveBureaucracy(state, 2);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("INSUFFICIENT_WELLNESS", result.ErrorCode);
            Assert.AreEqual(GoodState.Private, state.Tiles.Single(t => t.Id == 2).State);
            Assert.AreEqual(6, state.ActivePlayer.Wellness);
        }

        [Test]
        public void Bureaucracy_UsesExpandedReputationDiscount()
        {
            var state = StateAt(10, RulesetMode.Expanded);
            state.ActivePlayer.Wellness = 6;
            state.ActivePlayer.NeighborhoodReputation = 10;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Private;

            var result = TileLandingRules.ResolveBureaucracy(state, 2);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(4, result.WellnessCost);
            Assert.AreEqual(2, result.State.ActivePlayer.Wellness);
            Assert.AreEqual(12, result.State.ActivePlayer.NeighborhoodReputation);
        }

        [Test]
        public void Bureaucracy_RejectsNonPrivateOrNonResourceTargets()
        {
            var state = StateAt(10);
            state.ActivePlayer.Wellness = 20;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Public;

            var publicTarget = TileLandingRules.ResolveBureaucracy(state, 2);
            Assert.IsFalse(publicTarget.Success);
            Assert.AreEqual("INVALID_BUREAUCRACY_TARGET", publicTarget.ErrorCode);

            var situationTarget = TileLandingRules.ResolveBureaucracy(state, 3);
            Assert.IsFalse(situationTarget.Success);
            Assert.AreEqual("INVALID_BUREAUCRACY_TARGET", situationTarget.ErrorCode);
        }

        [Test]
        public void Bureaucracy_RequiresTheCorrectDecisionTileAndPhase()
        {
            var state = StateAt(2);
            state.ActivePlayer.Wellness = 20;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Private;

            var wrongTile = TileLandingRules.ResolveBureaucracy(state, 2);
            Assert.IsFalse(wrongTile.Success);
            Assert.AreEqual("INVALID_BUREAUCRACY_CONTEXT", wrongTile.ErrorCode);

            state.ActivePlayer.Position = 10;
            state.Phase = GamePhase.PlayerTurnReady;
            var wrongPhase = TileLandingRules.ResolveBureaucracy(state, 2);
            Assert.IsFalse(wrongPhase.Success);
            Assert.AreEqual("INVALID_PHASE", wrongPhase.ErrorCode);
        }

        [TestCase(1, 9, 7)]
        [TestCase(3, 7, 11)]
        public void Crowdfunding_DonatesOneToThreePointsAndRewardsTheDonor(
            int amount, int expectedDonorWellness, int expectedDonorLegitimacy)
        {
            var state = StateAt(38);
            var donor = state.ActivePlayer;
            var recipient = state.Players[1];
            donor.Wellness = 10;
            donor.Legitimacy = 5;
            recipient.Wellness = 5;

            var result = TileLandingRules.ResolveCrowdfunding(state, recipient.Id, amount);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(amount, result.WellnessCost);
            Assert.AreEqual(amount, result.WellnessReward);
            Assert.AreEqual(amount * 2, result.LegitimacyReward);
            Assert.AreEqual(amount + 1, result.ReputationDelta);
            Assert.AreEqual(expectedDonorWellness, result.State.ActivePlayer.Wellness);
            Assert.AreEqual(expectedDonorLegitimacy, result.State.ActivePlayer.Legitimacy);
            Assert.AreEqual(5 + amount, result.State.Players[1].Wellness);
            Assert.AreEqual(0, state.ActivePlayer.NeighborhoodReputation,
                "The source state must remain unchanged.");
        }

        [TestCase(0)]
        [TestCase(4)]
        public void Crowdfunding_RejectsAmountsOutsideOneToThree(int amount)
        {
            var state = StateAt(38);
            state.ActivePlayer.Wellness = 10;

            var result = TileLandingRules.ResolveCrowdfunding(state, state.Players[1].Id, amount);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("INVALID_AMOUNT", result.ErrorCode);
        }

        [Test]
        public void Crowdfunding_RequiresDonorToKeepAtLeastOneWellness()
        {
            var state = StateAt(38);
            state.ActivePlayer.Wellness = 3;

            var result = TileLandingRules.ResolveCrowdfunding(state, state.Players[1].Id, 3);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("INSUFFICIENT_WELLNESS", result.ErrorCode);
            Assert.AreEqual(3, state.ActivePlayer.Wellness);
            Assert.AreEqual(5, state.Players[1].Wellness);
        }

        [Test]
        public void Crowdfunding_RejectsSelfAndUnknownRecipients()
        {
            var state = StateAt(38);
            state.ActivePlayer.Wellness = 10;

            var self = TileLandingRules.ResolveCrowdfunding(state, state.ActivePlayer.Id, 1);
            Assert.IsFalse(self.Success);
            Assert.AreEqual("INVALID_RECIPIENT", self.ErrorCode);

            var missing = TileLandingRules.ResolveCrowdfunding(state, "missing-player", 1);
            Assert.IsFalse(missing.Success);
            Assert.AreEqual("INVALID_RECIPIENT", missing.ErrorCode);
        }

        [Test]
        public void Crowdfunding_RequiresTheCorrectDecisionTileAndPhase()
        {
            var state = StateAt(2);
            state.ActivePlayer.Wellness = 10;

            var wrongTile = TileLandingRules.ResolveCrowdfunding(state, state.Players[1].Id, 1);
            Assert.IsFalse(wrongTile.Success);
            Assert.AreEqual("INVALID_CROWDFUNDING_CONTEXT", wrongTile.ErrorCode);

            state.ActivePlayer.Position = 38;
            state.Phase = GamePhase.PlayerTurnReady;
            var wrongPhase = TileLandingRules.ResolveCrowdfunding(state, state.Players[1].Id, 1);
            Assert.IsFalse(wrongPhase.Success);
            Assert.AreEqual("INVALID_PHASE", wrongPhase.ErrorCode);
        }
    }
}