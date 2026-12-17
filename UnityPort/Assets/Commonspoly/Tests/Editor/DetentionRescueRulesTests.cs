using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class DetentionRescueRulesTests
    {
        private static GameState NewState(GamePhase phase, RulesetMode ruleset)
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 8128u,
                PlayerCount = 4,
                SpeculatorCount = 0,
                Mode = GameMode.Solo
            });
            state.Phase = phase;
            state.Ruleset = ruleset;
            state.PendingDetentionRescue = phase == GamePhase.SpeculatorTurn;
            state.ActivePlayerIndex = 1;

            var victim = state.Players[0];
            victim.IsDetained = true;
            victim.DetentionRoundsLeft = 2;
            victim.Position = 18;
            victim.HasCitizenship = true;
            victim.SocialClass = "MEDIA";

            var rescuer = state.Players[1];
            rescuer.Id = "carolina";
            rescuer.Wellness = 8;
            rescuer.IsDetained = false;
            return state;
        }

        [Test]
        public void ResolveDetentionRescue_ChargesOfficialRateAndAppliesSolidarityRewardAndCareRefund()
        {
            var state = NewState(GamePhase.SpeculatorTurn, RulesetMode.Official);
            var result = TurnCycleRules.ResolveDetentionRescue(state, "carolina", state.Players[0].Id);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(5, result.State.Players[1].Wellness,
                "Official bail is 2 Wellness per remaining round; Carolina receives the 1-point care refund.");
            Assert.AreEqual(4, result.State.Players[1].NeighborhoodReputation);
            Assert.AreEqual(1, result.State.Players[1].ReputationHistory.Count);
            Assert.IsFalse(result.State.Players[0].IsDetained);
            Assert.AreEqual(0, result.State.Players[0].DetentionRoundsLeft);
            Assert.IsFalse(result.State.PendingDetentionRescue);
            Assert.AreEqual(GamePhase.RoundTransition, result.State.Phase);
            Assert.IsTrue(state.Players[0].IsDetained, "The source state must remain unchanged.");
            Assert.AreEqual(8, state.Players[1].Wellness);
        }

        [Test]
        public void ResolveInTurnRescue_UsesExpandedBailAndKeepsRescuersTurnActive()
        {
            var state = NewState(GamePhase.PlayerTurnReady, RulesetMode.Expanded);
            state.Players[1].NeighborhoodReputation = 4;
            var result = TurnCycleRules.ResolveInTurnRescue(state, "carolina", state.Players[0].Id);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(7, result.State.Players[1].Wellness,
                "Expanded bail is 1 per round for this victim and trusted reputation reduces it by one; Carolina gets the care refund.");
            Assert.AreEqual(8, result.State.Players[1].NeighborhoodReputation);
            Assert.IsFalse(result.State.Players[0].IsDetained);
            Assert.AreEqual(GamePhase.PlayerTurnReady, result.State.Phase);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.IsFalse(result.State.PendingDetentionRescue);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Rescue_RejectsDetainedRescuerWithoutMutatingState(bool duringSpeculatorPhase)
        {
            var phase = duringSpeculatorPhase ? GamePhase.SpeculatorTurn : GamePhase.PlayerTurnReady;
            var state = NewState(phase, RulesetMode.Official);
            state.Players[1].IsDetained = true;
            var originalWellness = state.Players[1].Wellness;
            var result = duringSpeculatorPhase
                ? TurnCycleRules.ResolveDetentionRescue(state, "carolina", state.Players[0].Id)
                : TurnCycleRules.ResolveInTurnRescue(state, "carolina", state.Players[0].Id);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("INVALID_RESCUE_TARGET", result.ErrorCode);
            Assert.IsTrue(state.Players[0].IsDetained);
            Assert.IsTrue(state.Players[1].IsDetained);
            Assert.AreEqual(originalWellness, state.Players[1].Wellness);
        }


        [Test]
        public void TryRollAndMove_DetainedPlayerLosesTurnAndNoticeUsesTheirOwnRemainingRounds()
        {
            var state = NewState(GamePhase.PlayerTurnReady, RulesetMode.Official);
            state.ActivePlayerIndex = 1;
            state.Players[1].IsDetained = true;
            state.Players[1].DetentionRoundsLeft = 2;
            state.Players[2].DetentionRoundsLeft = 3;

            var result = MovementRules.TryRollAndMove(state, 4);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.IsNull(result.Movement);
            Assert.AreEqual(1, result.State.Players[1].DetentionRoundsLeft);
            Assert.AreEqual(2, result.State.ActivePlayerIndex);
            StringAssert.Contains("1 ronda restante", result.Message);
            StringAssert.DoesNotContain("3 rondas restantes", result.Message);
            Assert.AreEqual(2, state.Players[1].DetentionRoundsLeft,
                "The source state must remain unchanged.");
        }

        [Test]
        public void TryRollAndMove_ReleasesPlayerWhenFinalDetentionRoundHasElapsed()
        {
            var state = NewState(GamePhase.PlayerTurnReady, RulesetMode.Official);
            state.ActivePlayerIndex = 1;
            state.Players[1].IsDetained = true;
            state.Players[1].DetentionRoundsLeft = 1;
            state.Players[1].Position = 18;

            var result = MovementRules.TryRollAndMove(state, 2);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.IsNotNull(result.Movement);
            Assert.IsFalse(result.State.Players[1].IsDetained);
            Assert.AreEqual(0, result.State.Players[1].DetentionRoundsLeft);
            Assert.AreEqual(20, result.State.Players[1].Position);
            Assert.AreEqual(GamePhase.TileActionDecision, result.State.Phase);
            Assert.IsTrue(state.Players[1].IsDetained,
                "The source state must remain unchanged.");
        }

        [Test]
        public void Rescue_RejectsDetentionWithoutRemainingRounds()
        {
            var state = NewState(GamePhase.SpeculatorTurn, RulesetMode.Official);
            state.Players[0].DetentionRoundsLeft = 0;

            var result = TurnCycleRules.ResolveDetentionRescue(state, "carolina", state.Players[0].Id);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("INVALID_RESCUE_TARGET", result.ErrorCode);
            Assert.IsTrue(state.PendingDetentionRescue);
            Assert.IsTrue(state.Players[0].IsDetained);
        }
    }
}
