using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class GameTurnFlowTests
    {
        private static GameState NewState()
        {
            return new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 20261207u,
                PlayerCount = 4,
                SpeculatorCount = 0,
                Mode = GameMode.Solo
            });
        }

        [Test]
        public void RollMoveAndResolve_AutomaticCommonLandingAdvancesToNextPlayer()
        {
            var state = NewState();
            state.Players[0].Position = 2;
            state.Tiles.Single(t => t.Id == 4).State = GoodState.Common;
            var wellness = state.Players[0].Wellness;
            var legitimacy = state.Players[0].Legitimacy;

            var result = GameTurnCoordinator.RollMoveAndResolve(state, 2);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(GamePhase.PlayerTurnReady, result.State.Phase);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.AreEqual(4, result.Movement.ToPosition);
            Assert.AreEqual(wellness + 2, result.State.Players[0].Wellness);
            Assert.AreEqual(legitimacy + 2, result.State.Players[0].Legitimacy);
            Assert.AreEqual(GamePhase.PlayerTurnReady, state.Phase,
                "The original state must not be mutated.");
            Assert.AreEqual(0, state.ActivePlayerIndex);
        }

        [Test]
        public void RollMoveAndResolve_PrivateGoodStopsForResourceDecision()
        {
            var state = NewState();
            state.Players[0].Position = 0;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Private;

            var result = GameTurnCoordinator.RollMoveAndResolve(state, 2);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.AwaitingResourceDecision, result.Stage);
            Assert.AreEqual(LandingResolutionKind.NeedsResourceDecision, result.Landing.Kind);
            Assert.AreEqual(GamePhase.TileActionDecision, result.State.Phase);
            Assert.AreEqual(0, result.State.ActivePlayerIndex);
            Assert.IsNull(result.State.CurrentSituationCardId);
        }

        [Test]
        public void RollMoveAndResolve_SituationTileStopsWithDrawnCardPending()
        {
            var state = NewState();
            state.Players[0].Position = 1;

            var result = GameTurnCoordinator.RollMoveAndResolve(state, 2);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.AwaitingSituationCard, result.Stage);
            Assert.AreEqual(LandingResolutionKind.NeedsSituationCard, result.Landing.Kind);
            Assert.IsNotEmpty(result.State.CurrentSituationCardId);
            Assert.AreEqual(0, result.State.ActivePlayerIndex);
        }

        [Test]
        public void ResolveSituationCard_AppliesCardAndAdvancesExactlyOnce()
        {
            var state = NewState();
            state.Players[0].Position = 3;
            state.Phase = GamePhase.TileActionDecision;
            var draw = CardRuntimeRules.DrawSituationCard(state);
            Assert.IsTrue(draw.Success, draw.ErrorCode);

            var result = GameTurnCoordinator.ResolveSituationCard(draw.State);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.IsNull(result.State.CurrentSituationCardId);
            Assert.AreEqual(GamePhase.PlayerTurnReady, result.State.Phase);
            Assert.AreEqual(0, state.ActivePlayerIndex);
        }

        [Test]
        public void ResolveResourceDecision_UnlocksCurrentGoodAndAdvances()
        {
            var state = NewState();
            state.ActivePlayer.Position = 2;
            state.ActivePlayer.Wellness = 20;
            state.ActivePlayer.Care = 0;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Private;
            state.Phase = GamePhase.TileActionDecision;

            var result = GameTurnCoordinator.ResolveResourceDecision(state, true);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.AreEqual(GamePhase.PlayerTurnReady, result.State.Phase);
            Assert.AreEqual(GoodState.Public, result.State.Tiles.Single(t => t.Id == 2).State);
        }

        [Test]
        public void ResolveResourceDecision_PassingCurrentGoodAdvancesWithoutChangingItsState()
        {
            var state = NewState();
            state.ActivePlayer.Position = 2;
            state.ActivePlayer.Wellness = 5;
            state.ActivePlayer.Care = 0;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Private;
            state.Phase = GamePhase.TileActionDecision;

            var result = GameTurnCoordinator.ResolveResourceDecision(state, false);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.AreEqual(GoodState.Private, result.State.Tiles.Single(t => t.Id == 2).State);
        }

        [Test]
        public void RollMoveAndResolve_BureaucracyLandingWaitsForTargetDecision()
        {
            var state = NewState();
            state.ActivePlayer.Position = 8;

            var result = GameTurnCoordinator.RollMoveAndResolve(state, 2);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.AwaitingBureaucracyDecision, result.Stage);
            Assert.AreEqual(LandingResolutionKind.NeedsBureaucracyDecision, result.Landing.Kind);
            Assert.AreEqual(0, result.State.ActivePlayerIndex);
        }

        [Test]
        public void RollMoveAndResolve_CrowdfundingLandingWaitsForDonationDecision()
        {
            var state = NewState();
            state.ActivePlayer.Position = 36;

            var result = GameTurnCoordinator.RollMoveAndResolve(state, 2);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.AwaitingCrowdfundingDecision, result.Stage);
            Assert.AreEqual(LandingResolutionKind.NeedsCrowdfundingDecision, result.Landing.Kind);
            Assert.AreEqual(0, result.State.ActivePlayerIndex);
        }


        [Test]
        public void ResolveBureaucracy_WhenSuccessful_ConvertsAndAdvances()
        {
            var state = NewState();
            state.ActivePlayer.Position = 10;
            state.ActivePlayer.Wellness = 8;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Private;
            state.Phase = GamePhase.TileActionDecision;

            var result = GameTurnCoordinator.ResolveBureaucracy(state, 2);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.AreEqual(GoodState.Public, result.State.Tiles.Single(t => t.Id == 2).State);
        }

        [Test]
        public void ResolveCrowdfunding_WhenSuccessful_TransfersAndAdvances()
        {
            var state = NewState();
            state.ActivePlayer.Position = 38;
            state.ActivePlayer.Wellness = 10;
            state.ActivePlayer.Legitimacy = 5;
            state.Players[1].Wellness = 5;
            state.Phase = GamePhase.TileActionDecision;

            var result = GameTurnCoordinator.ResolveCrowdfunding(state, state.Players[1].Id, 1);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.AreEqual(9, result.State.Players[0].Wellness);
            Assert.AreEqual(6, result.State.Players[1].Wellness);
            Assert.AreEqual(7, result.State.Players[0].Legitimacy);
        }

        [Test]
        public void ResolveTragedyVote_WhenSuccessful_PrivatizesSelectionAndAdvances()
        {
            var state = NewState();
            state.ActivePlayer.Position = 20;
            state.Phase = GamePhase.TileActionDecision;
            foreach (var tile in state.Tiles.Where(t =>
                t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry))
                tile.State = GoodState.Private;
            foreach (var id in new[] { 1, 2, 5 })
                state.Tiles.Single(t => t.Id == id).State = GoodState.Common;

            var result = GameTurnCoordinator.ResolveTragedyVote(state, new[] { 1, 2, 5 });

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            foreach (var id in new[] { 1, 2, 5 })
                Assert.AreEqual(GoodState.Private, result.State.Tiles.Single(t => t.Id == id).State);
        }

        [Test]
        public void ResolveAgoraVote_WhenCollectiveDecisionSucceeds_AdvancesOnce()
        {
            var state = NewState();
            state.Phase = GamePhase.AgoraCouncil;
            state.PendingAgoraVote = true;
            foreach (var player in state.Players)
            {
                player.Position = 100;
                player.InAgora = true;
                player.RoundsInAgora = 1;
            }
            foreach (var tile in state.Tiles.Where(t => t.GoodType == GoodType.Health))
                tile.State = GoodState.Public;

            var result = GameTurnCoordinator.ResolveAgoraVote(state, GoodType.Health);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.IsFalse(result.State.PendingAgoraVote);
            Assert.IsTrue(result.State.Tiles
                .Where(t => t.GoodType == GoodType.Health)
                .All(t => t.State == GoodState.Common));
            Assert.AreEqual(GamePhase.PlayerTurnReady, state.Phase,
                "The source state must remain unchanged.");
        }

        [Test]
        public void BasicGameRulesFacade_ExposesTheCoordinatedTurnFlow()
        {
            IGameRules rules = new BasicGameRules();
            var state = NewState();
            state.Players[0].Position = 2;

            var result = rules.TryRollMoveAndResolve(state, 2);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
        }

        [Test]
        public void ResolveBureaucracy_WhenPlayerCannotPay_SkipsAndAdvances()
        {
            var state = NewState();
            state.ActivePlayer.Position = 10;
            state.ActivePlayer.Wellness = 6;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Private;
            state.Phase = GamePhase.TileActionDecision;

            var result = GameTurnCoordinator.ResolveBureaucracy(state, 2);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.AreEqual(GoodState.Private, result.State.Tiles.Single(t => t.Id == 2).State);
            Assert.AreEqual(6, state.ActivePlayer.Wellness);
        }

        [Test]
        public void ResolveCrowdfunding_WhenDonorCannotPay_SkipsAndAdvances()
        {
            var state = NewState();
            state.ActivePlayer.Position = 38;
            state.ActivePlayer.Wellness = 1;
            state.Phase = GamePhase.TileActionDecision;

            var result = GameTurnCoordinator.ResolveCrowdfunding(state, state.Players[1].Id, 1);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.AreEqual(1, result.State.Players[0].Wellness);
            Assert.AreEqual(5, result.State.Players[1].Wellness);
        }

        [Test]
        public void ResolveCrowdfunding_WithInvalidRecipient_SkipsAndAdvances()
        {
            var state = NewState();
            state.ActivePlayer.Position = 38;
            state.ActivePlayer.Wellness = 10;
            state.Phase = GamePhase.TileActionDecision;

            var result = GameTurnCoordinator.ResolveCrowdfunding(state, "missing-player", 1);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.AreEqual(10, result.State.Players[0].Wellness);
        }
    }
}