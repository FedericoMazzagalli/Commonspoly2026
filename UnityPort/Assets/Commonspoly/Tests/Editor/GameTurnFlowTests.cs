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

        [TestCase(-1)]
        [TestCase(4)]
        public void AdvancePlayer_RejectsOutOfRangeActivePlayerIndexWithoutMutatingState(int invalidIndex)
        {
            var state = NewState();
            state.ActivePlayerIndex = invalidIndex;
            var originalPhase = state.Phase;
            var originalRound = state.Round;
            var originalRandomState = state.RandomState;

            var result = TurnCycleRules.AdvancePlayer(state);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("INVALID_ACTIVE_PLAYER", result.ErrorCode);
            Assert.AreSame(state, result.State);
            Assert.AreEqual(invalidIndex, state.ActivePlayerIndex);
            Assert.AreEqual(originalPhase, state.Phase);
            Assert.AreEqual(originalRound, state.Round);
            Assert.AreEqual(originalRandomState, state.RandomState);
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
        public void StayInAgora_ConsumesOneWellnessAddsReputationAndAdvances()
        {
            IGameRules rules = new BasicGameRules();
            var state = NewState();
            var active = state.ActivePlayer;
            active.Position = 100;
            active.InAgora = true;
            active.RoundsInAgora = 1;
            active.Wellness = 1;
            active.NeighborhoodReputation = 0;

            var result = rules.StayInAgora(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.AreEqual(1, result.State.Players[0].Wellness,
                "Wellness cannot fall below one.");
            Assert.AreEqual(2, result.State.Players[0].RoundsInAgora);
            Assert.AreEqual(1, result.State.Players[0].NeighborhoodReputation);
            Assert.AreEqual(1, state.Players[0].Wellness,
                "The source state must remain unchanged.");
            Assert.AreEqual(1, state.Players[0].RoundsInAgora);
        }

        [Test]
        public void StayInAgora_RejectsParticipantsOutsideAgoraAndWrongPhase()
        {
            IGameRules rules = new BasicGameRules();
            var state = NewState();

            var notInside = rules.StayInAgora(state);
            Assert.IsFalse(notInside.Success);
            Assert.AreEqual("ACTIVE_PLAYER_NOT_IN_AGORA", notInside.ErrorCode);

            state.ActivePlayer.Position = 100;
            state.ActivePlayer.InAgora = true;
            state.Phase = GamePhase.TileActionDecision;
            var wrongPhase = rules.StayInAgora(state);
            Assert.IsFalse(wrongPhase.Success);
            Assert.AreEqual("INVALID_PHASE", wrongPhase.ErrorCode);
        }

        [Test]
        public void StayInAgora_LastParticipantMovesGameIntoRoundTransition()
        {
            IGameRules rules = new BasicGameRules();
            var state = NewState();
            state.Speculators.Clear();
            state.ActivePlayerIndex = state.Players.Count - 1;
            state.ActivePlayer.Position = 100;
            state.ActivePlayer.InAgora = true;
            state.ActivePlayer.RoundsInAgora = 2;

            var result = rules.StayInAgora(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.RoundTransition, result.Stage);
            Assert.AreEqual(GamePhase.RoundTransition, result.State.Phase);
            Assert.AreEqual(3, result.State.Players[result.State.Players.Count - 1].RoundsInAgora);
        }

        [Test]
        public void ResolvePlayerLanding_CommonGoodAppliesBenefitAndAdvances()
        {
            IGameRules rules = new BasicGameRules();
            var state = NewState();
            state.ActivePlayer.Position = 4;
            state.ActivePlayer.Wellness = 5;
            state.ActivePlayer.Legitimacy = 5;
            state.Phase = GamePhase.TileActionDecision;
            state.Tiles.Single(t => t.Id == 4).State = GoodState.Common;

            var result = rules.ResolvePlayerLanding(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.AreEqual(7, result.State.Players[0].Wellness);
            Assert.AreEqual(7, result.State.Players[0].Legitimacy);
        }

        [Test]
        public void ResolvePlayerLanding_PrivateGoodKeepsDecisionForHuman()
        {
            IGameRules rules = new BasicGameRules();
            var state = NewState();
            state.ActivePlayer.Position = 2;
            state.ActivePlayer.Care = 0;
            state.Phase = GamePhase.TileActionDecision;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Private;

            var result = rules.ResolvePlayerLanding(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.AwaitingResourceDecision, result.Stage);
            Assert.AreEqual(0, result.State.ActivePlayerIndex);
            Assert.AreEqual(GamePhase.TileActionDecision, result.State.Phase);
        }

        [Test]
        public void ResolveAgoraArrival_SingleArrivalCompletesTurnAndMovesToNextPlayer()
        {
            IGameRules rules = new BasicGameRules();
            var state = NewState();
            foreach (var player in state.Players) player.Legitimacy = 10;
            state.Players[0].Position = 100;
            state.Players[0].InAgora = true;
            state.Players[0].RoundsInAgora = 1;
            state.Phase = GamePhase.AgoraCouncil;

            var result = rules.ResolveAgoraArrival(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.IsTrue(result.State.Players[0].InAgora);
            Assert.IsFalse(result.State.PendingAgoraVote);
        }

        [Test]
        public void ResolveAgoraArrival_ThreeArrivalsHoldTheTableForCollectiveVote()
        {
            IGameRules rules = new BasicGameRules();
            var state = NewState();
            foreach (var player in state.Players) player.Legitimacy = 10;
            for (var i = 0; i < 3; i++)
            {
                state.Players[i].Position = 100;
                state.Players[i].InAgora = true;
                state.Players[i].RoundsInAgora = 1;
            }
            state.Phase = GamePhase.AgoraCouncil;

            var result = rules.ResolveAgoraArrival(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.AwaitingAgoraCouncil, result.Stage);
            Assert.AreEqual(GamePhase.AgoraCouncil, result.State.Phase);
            Assert.IsTrue(result.State.PendingAgoraVote);
            Assert.AreEqual(0, result.State.ActivePlayerIndex);
            Assert.IsTrue(result.State.Players.Take(3).All(p => p.InAgora));
        }

        [Test]
        public void RollMoveAndResolve_TragedyLandingWaitsForCollectiveVote()
        {
            var state = NewState();
            state.ActivePlayer.Position = 18;
            foreach (var tile in state.Tiles.Where(t =>
                t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry))
                tile.State = GoodState.Private;
            foreach (var id in new[] { 1, 2, 5 })
                state.Tiles.Single(t => t.Id == id).State = GoodState.Common;

            var result = GameTurnCoordinator.RollMoveAndResolve(state, 2);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.AwaitingTragedyVote, result.Stage);
            Assert.AreEqual(LandingResolutionKind.NeedsTragedyDecision, result.Landing.Kind);
            Assert.AreEqual(0, result.State.ActivePlayerIndex);
        }

        [Test]
        public void RollMoveAndResolve_AgoraEntryWithoutThreePlayersAdvancesTurn()
        {
            var state = NewState();
            state.ActivePlayer.Position = 5;
            foreach (var player in state.Players) player.Legitimacy = 10;

            var result = GameTurnCoordinator.RollMoveAndResolve(state, 4);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.IsTrue(result.State.Players[0].InAgora);
            Assert.IsFalse(result.State.PendingAgoraVote);
        }

        [Test]
        public void RollMoveAndResolve_AgoraEntryWithThreePlayersOpensCollectiveVote()
        {
            var state = NewState();
            state.ActivePlayer.Position = 5;
            foreach (var player in state.Players) player.Legitimacy = 10;
            state.Players[1].Position = 100;
            state.Players[1].InAgora = true;
            state.Players[2].Position = 100;
            state.Players[2].InAgora = true;

            var result = GameTurnCoordinator.RollMoveAndResolve(state, 4);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.AwaitingAgoraCouncil, result.Stage);
            Assert.AreEqual(GamePhase.AgoraCouncil, result.State.Phase);
            Assert.IsTrue(result.State.PendingAgoraVote);
            Assert.AreEqual(0, result.State.ActivePlayerIndex);
            Assert.IsTrue(result.State.Players.All(p => p.InAgora));
        }

        [Test]
        public void SkipDetentionRescue_ClosesRescueAndEnablesRoundTransition()
        {
            var state = NewState();
            state.Phase = GamePhase.SpeculatorTurn;
            state.PendingDetentionRescue = true;

            var result = GameTurnCoordinator.SkipDetentionRescue(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.RoundTransition, result.Stage);
            Assert.AreEqual(GamePhase.RoundTransition, result.State.Phase);
            Assert.IsFalse(result.State.PendingDetentionRescue);
            Assert.AreEqual(GamePhase.SpeculatorTurn, state.Phase,
                "The source state must remain unchanged.");
        }

        [Test]
        public void LastPlayerDecision_EndsWithSpeculatorRoundTransition()
        {
            var state = NewState();
            state.ActivePlayerIndex = state.Players.Count - 1;
            state.ActivePlayer.Position = 2;
            state.ActivePlayer.Wellness = 5;
            state.ActivePlayer.Care = 0;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Private;
            state.Phase = GamePhase.TileActionDecision;

            var result = GameTurnCoordinator.ResolveResourceDecision(state, false);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.RoundTransition, result.Stage);
            Assert.AreEqual(GamePhase.RoundTransition, result.State.Phase);
            Assert.AreEqual(1, result.State.Round);
        }

        [Test]
        public void FinishRound_DrawsGlobalCardAndEntersGlobalCardStage()
        {
            IGameRules rules = new BasicGameRules();
            var state = NewState();
            foreach (var tile in state.Tiles.Where(t =>
                t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry))
                tile.State = GoodState.Private;
            state.Phase = GamePhase.RoundTransition;

            var result = rules.FinishRoundAndDrawGlobalCard(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.AwaitingGlobalCard, result.Stage);
            Assert.AreEqual(GamePhase.GlobalCard, result.State.Phase);
            Assert.AreEqual(2, result.State.Round);
            Assert.IsNotEmpty(result.State.CurrentGlobalCardId);
            Assert.AreEqual(GamePhase.RoundTransition, state.Phase,
                "The source round state must remain unchanged.");
        }

        [Test]
        public void AcknowledgeGlobalCard_AppliesItAndStartsPlayerTurn()
        {
            var state = NewState();
            foreach (var tile in state.Tiles.Where(t =>
                t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry))
                tile.State = GoodState.Private;
            state.Phase = GamePhase.RoundTransition;
            var pending = GameTurnCoordinator.FinishRoundAndDrawGlobalCard(state);
            Assert.IsTrue(pending.Success, pending.ErrorCode);

            var acknowledged = GameTurnCoordinator.AcknowledgeGlobalCard(pending.State);

            Assert.IsTrue(acknowledged.Success, acknowledged.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, acknowledged.Stage);
            Assert.AreEqual(GamePhase.PlayerTurnReady, acknowledged.State.Phase);
            Assert.AreEqual(2, acknowledged.State.Round);
            Assert.IsNull(acknowledged.State.CurrentGlobalCardId);
        }

        [Test]
        public void ResolveDetentionRescue_ReleasesVictimAndCompletesRoundRescuePhase()
        {
            var state = NewState();
            state.Phase = GamePhase.SpeculatorTurn;
            state.PendingDetentionRescue = true;
            var victim = state.Players[1];
            victim.IsDetained = true;
            victim.DetentionRoundsLeft = 2;
            state.Players[0].Wellness = 10;

            var result = GameTurnCoordinator.ResolveDetentionRescue(
                state, state.Players[0].Id, victim.Id);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.RoundTransition, result.Stage);
            Assert.AreEqual(GamePhase.RoundTransition, result.State.Phase);
            Assert.IsFalse(result.State.PendingDetentionRescue);
            Assert.IsFalse(result.State.Players[1].IsDetained);
            Assert.AreEqual(7, result.State.Players[0].Wellness,
                "Carolina recupera 1 punto al rescatar.");
            Assert.AreEqual(4, result.State.Players[0].NeighborhoodReputation);
        }

        [Test]
        public void ResolveInTurnRescue_KeepsRescuersTurnActive()
        {
            var state = NewState();
            state.Phase = GamePhase.PlayerTurnReady;
            var rescuer = state.ActivePlayer;
            rescuer.Wellness = 10;
            var victim = state.Players[1];
            victim.IsDetained = true;
            victim.DetentionRoundsLeft = 1;

            var result = GameTurnCoordinator.ResolveInTurnRescue(state, rescuer.Id, victim.Id);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(TurnFlowStage.PlayerTurnReady, result.Stage);
            Assert.AreEqual(0, result.State.ActivePlayerIndex);
            Assert.IsFalse(result.State.Players[1].IsDetained);
            Assert.AreEqual(9, result.State.Players[0].Wellness,
                "Carolina recupera 1 punto al rescatar.");
            Assert.AreEqual(0, state.Players[0].NeighborhoodReputation,
                "The source state must remain unchanged.");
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