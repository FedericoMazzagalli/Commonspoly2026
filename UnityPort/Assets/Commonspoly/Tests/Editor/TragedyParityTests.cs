using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using Commonspoly.Presentation;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class TragedyParityTests
    {
        private static GameState StateAtTragedy()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 20261207u,
                PlayerCount = 4,
                SpeculatorCount = 0,
                Mode = GameMode.Solo
            });
            state.ActivePlayer.Position = 20;
            state.Phase = GamePhase.TileActionDecision;
            return state;
        }

        private static void SetTransformableGoods(GameState state, GoodState value)
        {
            foreach (var tile in state.Tiles.Where(t =>
                t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry))
                tile.State = value;
        }

        [Test]
        public void LandingOnTragedy_RequestsCollectiveSelectionOfEligibleCommonGoods()
        {
            var state = StateAtTragedy();
            SetTransformableGoods(state, GoodState.Private);
            state.Tiles.Single(t => t.Id == 1).State = GoodState.Common;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Common;
            state.Tiles.Single(t => t.Id == 5).State = GoodState.Common;
            state.Tiles.Single(t => t.Id == 4).State = GoodState.Common; // inalienable

            var result = TileLandingRules.Resolve(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(LandingResolutionKind.NeedsTragedyDecision, result.Kind);
            CollectionAssert.AreEquivalent(new[] { 1, 2, 5 }, result.TragedyCandidateTileIds);
            Assert.IsFalse(result.TragedyCandidateTileIds.Contains(4));
        }

        [Test]
        public void TragedyVote_PrivatizesExactlyThreeSelectedGoodsAndLeavesOthersUntouched()
        {
            var state = StateAtTragedy();
            SetTransformableGoods(state, GoodState.Private);
            foreach (var id in new[] { 1, 2, 5, 7 })
                state.Tiles.Single(t => t.Id == id).State = GoodState.Common;

            var result = TileLandingRules.ResolveTragedy(state, new[] { 1, 2, 5 });

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(LandingResolutionKind.TurnCanAdvance, result.Kind);
            foreach (var id in new[] { 1, 2, 5 })
            {
                var tile = result.State.Tiles.Single(t => t.Id == id);
                Assert.AreEqual(GoodState.Private, tile.State);
                Assert.AreEqual("tragedy", tile.TransformedById);
                Assert.AreEqual("Tragedia de los Comunes", tile.TransformedByName);
                Assert.AreEqual(state.Round, tile.TransformedAtRound);
            }
            Assert.AreEqual(GoodState.Common, result.State.Tiles.Single(t => t.Id == 7).State);
            Assert.AreEqual(GoodState.Common, result.State.Tiles.Single(t => t.Id == 4).State,
                "Inalienable commons must never be privatized.");
            Assert.AreEqual(GoodState.Common, state.Tiles.Single(t => t.Id == 1).State,
                "The source state must remain unchanged.");
        }

        [Test]
        public void TragedyVote_ReturnsStructuredOutcomeThroughTurnCoordinator()
        {
            var state = StateAtTragedy();
            SetTransformableGoods(state, GoodState.Private);
            foreach (var id in new[] { 1, 2, 5 })
                state.Tiles.Single(t => t.Id == id).State = GoodState.Common;

            var result = GameTurnCoordinator.ResolveTragedyVote(state, new[] { 1, 2, 5 });

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual("game.tragedy.privatized", result.MessageKey);
            Assert.AreEqual("3", result.MessageArguments[0]);

            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual("The Tragedy of the Commons privatized 3 selected goods.",
                CommonspolySessionStatusText.Localize(result.MessageKey, result.MessageArguments, result.Message));
        }

        [Test]
        public void TragedyVote_RequiresAllThreeSelectionsWhenAtLeastThreeGoodsAreAvailable()
        {
            var state = StateAtTragedy();
            SetTransformableGoods(state, GoodState.Private);
            foreach (var id in new[] { 1, 2, 5, 7 })
                state.Tiles.Single(t => t.Id == id).State = GoodState.Common;

            var result = TileLandingRules.ResolveTragedy(state, new[] { 1, 2 });

            Assert.IsFalse(result.Success);
            Assert.AreEqual("INVALID_TRAGEDY_SELECTION", result.ErrorCode);
            Assert.AreEqual(GoodState.Common, state.Tiles.Single(t => t.Id == 1).State);
        }

        [Test]
        public void TragedyVote_RequiresEveryAvailableGoodWhenFewerThanThreeRemain()
        {
            var state = StateAtTragedy();
            SetTransformableGoods(state, GoodState.Private);
            state.Tiles.Single(t => t.Id == 1).State = GoodState.Common;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Common;

            var incomplete = TileLandingRules.ResolveTragedy(state, new[] { 1 });
            Assert.IsFalse(incomplete.Success);
            Assert.AreEqual("INVALID_TRAGEDY_SELECTION", incomplete.ErrorCode);

            var complete = TileLandingRules.ResolveTragedy(state, new[] { 1, 2 });
            Assert.IsTrue(complete.Success, complete.ErrorCode);
            Assert.AreEqual(GoodState.Private, complete.State.Tiles.Single(t => t.Id == 1).State);
            Assert.AreEqual(GoodState.Private, complete.State.Tiles.Single(t => t.Id == 2).State);
        }

        [Test]
        public void TragedyVote_RejectsInalienableAndNonCommonTargets()
        {
            var state = StateAtTragedy();
            SetTransformableGoods(state, GoodState.Private);
            foreach (var id in new[] { 1, 2, 5 })
                state.Tiles.Single(t => t.Id == id).State = GoodState.Common;

            var inalienable = TileLandingRules.ResolveTragedy(state, new[] { 1, 2, 4 });
            Assert.IsFalse(inalienable.Success);
            Assert.AreEqual("INVALID_TRAGEDY_TARGET", inalienable.ErrorCode);

            var nonCommon = TileLandingRules.ResolveTragedy(state, new[] { 1, 2, 7 });
            Assert.IsFalse(nonCommon.Success);
            Assert.AreEqual("INVALID_TRAGEDY_TARGET", nonCommon.ErrorCode);
        }

        [Test]
        public void TragedyVote_RejectsDuplicateIdsAndNullSelection()
        {
            var state = StateAtTragedy();
            SetTransformableGoods(state, GoodState.Private);
            foreach (var id in new[] { 1, 2, 5 })
                state.Tiles.Single(t => t.Id == id).State = GoodState.Common;

            var duplicates = TileLandingRules.ResolveTragedy(state, new[] { 1, 1, 2 });
            Assert.IsFalse(duplicates.Success);
            Assert.AreEqual("INVALID_TRAGEDY_SELECTION", duplicates.ErrorCode);

            var nullSelection = TileLandingRules.ResolveTragedy(state, null);
            Assert.IsFalse(nullSelection.Success);
            Assert.AreEqual("INVALID_TRAGEDY_SELECTION", nullSelection.ErrorCode);
        }

        [Test]
        public void TragedyVote_RequiresTheActivePlayerToBeResolvingThatTile()
        {
            var state = StateAtTragedy();
            state.ActivePlayer.Position = 2;

            var wrongTile = TileLandingRules.ResolveTragedy(state, new int[0]);
            Assert.IsFalse(wrongTile.Success);
            Assert.AreEqual("NOT_ON_TRAGEDY_TILE", wrongTile.ErrorCode);

            state.ActivePlayer.Position = 20;
            state.Phase = GamePhase.PlayerTurnReady;
            var wrongPhase = TileLandingRules.ResolveTragedy(state, new int[0]);
            Assert.IsFalse(wrongPhase.Success);
            Assert.AreEqual("INVALID_PHASE", wrongPhase.ErrorCode);
        }

        [Test]
        public void TragedyVote_IsNotOfferedWhenNoEligibleCommonsRemain()
        {
            var state = StateAtTragedy();
            SetTransformableGoods(state, GoodState.Private);

            var result = TileLandingRules.ResolveTragedy(state, new int[0]);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("NO_TRAGEDY_TARGETS", result.ErrorCode);
            Assert.AreEqual(GoodState.Private, state.Tiles.Single(t => t.Id == 1).State);
        }
    }
}