using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class RoundTransitionParityTests
    {
        private static GameState NewState()
        {
            return new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 20261217u,
                PlayerCount = 4,
                SpeculatorCount = 0,
                Mode = GameMode.Solo
            });
        }

        [Test]
        public void LastPlayerWithNoSpeculators_EntersRoundTransitionWithoutChangingRound()
        {
            var state = NewState();
            state.ActivePlayerIndex = state.Players.Count - 1;
            state.Phase = GamePhase.TileActionDecision;
            var originalRound = state.Round;
            var originalRandomState = state.RandomState;

            var result = TurnCycleRules.AdvancePlayer(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(GamePhase.RoundTransition, result.State.Phase);
            Assert.AreEqual(TurnFlowStage.RoundTransition, GameTurnCoordinator.StageFor(result.State));
            Assert.AreEqual(originalRound, result.State.Round);
            Assert.AreEqual(0, result.State.ActivePlayerIndex);
            Assert.AreEqual(originalRandomState, result.State.RandomState,
                "With no speculators and the Official ruleset, this transition consumes no random values.");
            Assert.AreEqual(GamePhase.TileActionDecision, state.Phase,
                "The source state must remain unchanged.");
        }

        [TestCase("detention")]
        [TestCase("agora")]
        [TestCase("situation")]
        [TestCase("global")]
        public void FinishRound_RejectsEveryUnresolvedDecisionWithoutMutation(string pending)
        {
            var state = NewState();
            state.Phase = GamePhase.RoundTransition;
            switch (pending)
            {
                case "detention":
                    state.PendingDetentionRescue = true;
                    break;
                case "agora":
                    state.PendingAgoraVote = true;
                    break;
                case "situation":
                    state.CurrentSituationCardId = "sit_taller_reparacion";
                    break;
                case "global":
                    state.CurrentGlobalCardId = "g_clima";
                    break;
            }

            var originalRound = state.Round;
            var originalCursor = state.GlobalDeckCursor;
            var result = TurnCycleRules.FinishSpeculatorTurnAndStartNextRound(state);

            Assert.IsFalse(result.Success);
            Assert.AreEqual(pending == "detention" ? "ROUND_NOT_READY" : "ROUND_PENDING_DECISION",
                result.ErrorCode);
            Assert.AreEqual(originalRound, state.Round);
            Assert.AreEqual(originalCursor, state.GlobalDeckCursor);
            Assert.AreEqual(GamePhase.RoundTransition, state.Phase);
        }

        [Test]
        public void FinishRound_DrawsExactlyOneGlobalCardAndResetsTurnForPlayerZero()
        {
            var state = NewState();
            state.Phase = GamePhase.RoundTransition;
            var originalDeckCursor = state.GlobalDeckCursor;
            var originalRound = state.Round;

            var result = TurnCycleRules.FinishSpeculatorTurnAndStartNextRound(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(originalRound + 1, result.State.Round);
            Assert.AreEqual(0, result.State.ActivePlayerIndex);
            Assert.IsNull(result.State.CurrentDiceRoll);
            Assert.AreEqual(GamePhase.GlobalCard, result.State.Phase);
            Assert.IsNotEmpty(result.State.CurrentGlobalCardId);
            Assert.AreEqual(originalDeckCursor + 1, result.State.GlobalDeckCursor);
            Assert.AreEqual(GamePhase.RoundTransition, state.Phase);
            Assert.AreEqual(originalRound, state.Round);
            Assert.AreEqual(originalDeckCursor, state.GlobalDeckCursor);
        }

        [Test]
        public void AcknowledgeGlobalCard_ClearsPendingCardAndCannotApplyItTwice()
        {
            var state = NewState();
            state.Phase = GamePhase.RoundTransition;
            var round = TurnCycleRules.FinishSpeculatorTurnAndStartNextRound(state);
            Assert.IsTrue(round.Success, round.ErrorCode);

            var acknowledged = CardRuntimeRules.AcknowledgeGlobalCard(round.State);

            Assert.IsTrue(acknowledged.Success, acknowledged.ErrorCode);
            Assert.AreEqual(GamePhase.PlayerTurnReady, acknowledged.State.Phase);
            Assert.IsNull(acknowledged.State.CurrentGlobalCardId);

            var duplicate = CardRuntimeRules.AcknowledgeGlobalCard(acknowledged.State);

            Assert.IsFalse(duplicate.Success);
            Assert.AreEqual("NO_GLOBAL_CARD", duplicate.ErrorCode);
            Assert.IsNull(acknowledged.State.CurrentGlobalCardId);
        }
    }
}
