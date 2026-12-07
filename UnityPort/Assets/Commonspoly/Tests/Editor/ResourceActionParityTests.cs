using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    /// <summary>
    /// Regression coverage for the private -> public -> common economy
    /// implemented by ResourceActionRules and mirrored from gameEngine.ts.
    /// </summary>
    public sealed class ResourceActionParityTests
    {
        private static GameState StateAt(int tileId, GoodState tileState, RulesetMode ruleset = RulesetMode.Official)
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 20261207u,
                PlayerCount = 4,
                SpeculatorCount = 0,
                Mode = GameMode.Solo,
                Ruleset = ruleset
            });

            var tile = state.Tiles.Single(t => t.Id == tileId);
            tile.State = tileState;
            tile.HasExplicitState = true;
            state.ActivePlayer.Position = tileId;
            state.Phase = GamePhase.TileActionDecision;
            return state;
        }

        [Test]
        public void UnlockPrivateHealthGood_UsesHealthSkillAndCreatesPublicGood()
        {
            var state = StateAt(2, GoodState.Private);
            var player = state.ActivePlayer;
            player.Care = 3;
            player.Wellness = 12;
            var beforeReputation = player.NeighborhoodReputation;

            var result = ResourceActionRules.UnlockCurrentTile(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(GoodState.Public, result.NewTileState);
            Assert.AreEqual(7, result.WellnessCost);
            Assert.AreEqual(5, result.State.ActivePlayer.Wellness);
            Assert.AreEqual(beforeReputation + 2, result.State.ActivePlayer.NeighborhoodReputation);
            Assert.AreEqual(player.Id, result.State.Tiles.Single(t => t.Id == 2).TransformedById);
            Assert.AreEqual(GoodState.Private, state.Tiles.Single(t => t.Id == 2).State,
                "The source state must remain unchanged.");
            Assert.AreEqual(12, state.ActivePlayer.Wellness);
        }

        [Test]
        public void UnlockPublicGood_CommunalizesItAndAwardsThreeReputation()
        {
            var state = StateAt(2, GoodState.Public);
            var player = state.ActivePlayer;
            player.Care = 4;
            player.Wellness = 10;
            var beforeLegitimacy = player.Legitimacy;

            var result = ResourceActionRules.UnlockCurrentTile(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(GoodState.Common, result.NewTileState);
            Assert.AreEqual(6, result.WellnessCost);
            Assert.AreEqual(4, result.State.ActivePlayer.Wellness);
            Assert.AreEqual(3, result.ReputationDelta);
            Assert.AreEqual(3, result.State.ActivePlayer.NeighborhoodReputation);
            Assert.AreEqual(beforeLegitimacy, result.State.ActivePlayer.Legitimacy);
            Assert.AreEqual(GoodState.Public, state.Tiles.Single(t => t.Id == 2).State);
        }

        [TestCase("matsuko", 2, 1, 0)]
        [TestCase("whina", 2, 1, 0)]
        [TestCase("yayo", 1, 0, 1)]
        public void Communalization_AppliesCharacterSpecificBonus(
            string characterId, int tileId, int expectedLegitimacyBonus, int expectedWellnessBonus)
        {
            var state = StateAt(tileId, GoodState.Public);
            var player = state.ActivePlayer;
            player.Id = characterId;
            player.Care = 0;
            player.Regenerate = 0;
            player.Wellness = 20;
            var beforeWellness = player.Wellness;
            var beforeLegitimacy = player.Legitimacy;

            var result = ResourceActionRules.UnlockCurrentTile(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(GoodState.Common, result.NewTileState);
            Assert.AreEqual(beforeWellness - result.WellnessCost + expectedWellnessBonus,
                result.State.ActivePlayer.Wellness);
            Assert.AreEqual(beforeLegitimacy + expectedLegitimacyBonus,
                result.State.ActivePlayer.Legitimacy);
        }

        [Test]
        public void ExpandedUnlockCost_CombinesSkillReputationAndCharacterSpecialty()
        {
            var state = StateAt(2, GoodState.Private, RulesetMode.Expanded);
            var player = state.ActivePlayer;
            player.Id = "carolina";
            player.Care = 2;
            player.NeighborhoodReputation = 10;

            var cost = ResourceActionRules.GetEffectiveUnlockCost(
                state.Tiles.Single(t => t.Id == 2), player, state);

            Assert.AreEqual(2, cost.SkillPoints);
            Assert.AreEqual(8, cost.BaseCost);
            Assert.AreEqual(-2, cost.ReputationDelta);
            Assert.AreEqual(-1, cost.CharacterBonusDelta);
            Assert.AreEqual(5, cost.EffectiveCost);
        }

        [Test]
        public void SkillMapping_UsesTheMatchingSkillForEachGoodCategory()
        {
            var player = new PlayerState
            {
                Care = 6,
                Occupy = 5,
                Share = 4,
                Regenerate = 3
            };

            Assert.AreEqual(6, ResourceActionRules.GetSkill(player, GoodType.Health));
            Assert.AreEqual(5, ResourceActionRules.GetSkill(player, GoodType.Urban));
            Assert.AreEqual(4, ResourceActionRules.GetSkill(player, GoodType.Knowledge));
            Assert.AreEqual(3, ResourceActionRules.GetSkill(player, GoodType.Environment));
        }

        [Test]
        public void UnlockWithInsufficientWellness_FailsWithoutChangingAnything()
        {
            var state = StateAt(2, GoodState.Private);
            state.ActivePlayer.Care = 0;
            state.ActivePlayer.Wellness = 6;

            var result = ResourceActionRules.UnlockCurrentTile(state);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("INSUFFICIENT_WELLNESS", result.ErrorCode);
            Assert.AreEqual(GoodState.Private, state.Tiles.Single(t => t.Id == 2).State);
            Assert.AreEqual(6, state.ActivePlayer.Wellness);
            Assert.AreEqual(0, state.ActivePlayer.NeighborhoodReputation);
        }

        [Test]
        public void UnlockRejectsNonTransformableAndAlreadyCommonTiles()
        {
            var special = StateAt(30, GoodState.Private);
            var invalidTarget = ResourceActionRules.UnlockCurrentTile(special);
            Assert.IsFalse(invalidTarget.Success);
            Assert.AreEqual("NOT_TRANSFORMABLE", invalidTarget.ErrorCode);

            var common = StateAt(2, GoodState.Common);
            var alreadyCommon = ResourceActionRules.UnlockCurrentTile(common);
            Assert.IsFalse(alreadyCommon.Success);
            Assert.AreEqual("ALREADY_COMMON", alreadyCommon.ErrorCode);
        }

        [Test]
        public void UnlockRejectsCallsOutsideTileDecisionPhase()
        {
            var state = StateAt(2, GoodState.Private);
            state.Phase = GamePhase.PlayerTurnReady;

            var result = ResourceActionRules.UnlockCurrentTile(state);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("INVALID_PHASE", result.ErrorCode);
            Assert.AreEqual(GoodState.Private, state.Tiles.Single(t => t.Id == 2).State);
        }

        [Test]
        public void PassingPrivateGoodWithEnoughWellnessReducesReputation()
        {
            var state = StateAt(2, GoodState.Private);
            state.ActivePlayer.Care = 0;
            state.ActivePlayer.Wellness = 10;

            var result = ResourceActionRules.PassCurrentTile(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(-1, result.ReputationDelta);
            Assert.AreEqual(-1, result.State.ActivePlayer.NeighborhoodReputation);
            Assert.AreEqual(GoodState.Private, result.State.Tiles.Single(t => t.Id == 2).State);
            Assert.AreEqual(0, state.ActivePlayer.NeighborhoodReputation);
        }

        [Test]
        public void PassingPublicGood_ProvidesBasicBenefitAndPenalizesIndividualRent()
        {
            var state = StateAt(2, GoodState.Public);
            state.ActivePlayer.Care = 0;
            state.ActivePlayer.Wellness = 20;
            var beforeLegitimacy = state.ActivePlayer.Legitimacy;

            var result = ResourceActionRules.PassCurrentTile(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(1, result.WellnessReward);
            Assert.AreEqual(1, result.LegitimacyReward);
            Assert.AreEqual(-2, result.ReputationDelta);
            Assert.AreEqual(21, result.State.ActivePlayer.Wellness);
            Assert.AreEqual(beforeLegitimacy + 1, result.State.ActivePlayer.Legitimacy);
            Assert.AreEqual(-2, result.State.ActivePlayer.NeighborhoodReputation);
        }
    }
}