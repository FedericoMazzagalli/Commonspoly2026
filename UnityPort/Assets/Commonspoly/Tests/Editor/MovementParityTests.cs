using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using Commonspoly.Presentation;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class MovementParityTests
    {
        private static GameState CreateState()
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
        public void PerimeterMove_PassesStartAndAwardsOneWellness()
        {
            var state = CreateState();
            var player = state.ActivePlayer;
            player.Position = 38;
            var before = player.Wellness;

            var result = MovementRules.TryRollAndMove(state, 4);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(2, result.State.ActivePlayer.Position);
            Assert.IsTrue(result.Movement.PassedStart);
            Assert.AreEqual(before + 1, result.State.ActivePlayer.Wellness);
            Assert.AreEqual(GamePhase.TileActionDecision, result.State.Phase);
            Assert.AreEqual(38, state.ActivePlayer.Position, "The source state must remain immutable.");
            Assert.AreEqual(before, state.ActivePlayer.Wellness);
        }

        [Test]
        public void MovementOutcome_UsesStableKeyAndLocalizedDiceSummary()
        {
            var state = CreateState();
            state.ActivePlayer.Position = 38;

            var result = MovementRules.TryRollAndMove(state, 4);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual("game.movement.roll.resolved", result.MessageKey);
            CollectionAssert.AreEqual(new[] { "4", "2" }, result.MessageArguments);

            CommonspolyLocalization.SetLocale("en", false);
            Assert.AreEqual(
                "Movement resolved; the tile effect and turn advancement are still pending. Die: 4 · destination: 2.",
                CommonspolySessionStatusText.Localize(result.MessageKey, result.MessageArguments, result.Message));
        }

        [Test]
        public void PerimeterMove_ExactArrivalAtStartDoesNotAwardPassBonus()
        {
            var state = CreateState();
            state.ActivePlayer.Position = 36;
            var before = state.ActivePlayer.Wellness;

            var result = MovementRules.TryRollAndMove(state, 4);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(0, result.State.ActivePlayer.Position);
            Assert.IsFalse(result.Movement.PassedStart);
            Assert.AreEqual(before, result.State.ActivePlayer.Wellness);
        }

        [Test]
        public void AgoraColumn_EntersCenterWhenCollectiveLegitimacyThresholdIsMet()
        {
            var state = CreateState();
            state.ActivePlayer.Position = 5;
            foreach (var player in state.Players) player.Legitimacy = 10;

            var result = MovementRules.TryRollAndMove(state, 4);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.IsTrue(result.Movement.EnteredAgora);
            Assert.AreEqual(100, result.State.ActivePlayer.Position);
            Assert.IsTrue(result.State.ActivePlayer.InAgora);
            Assert.AreEqual(GamePhase.AgoraCouncil, result.State.Phase);
            CollectionAssert.AreEqual(new[] { 41, 42, 43, 100 }, result.Movement.PathTileIds);
        }

        [Test]
        public void Movement_RejectsInvalidDieWithoutMutatingState()
        {
            var state = CreateState();
            var result = MovementRules.TryRollAndMove(state, 0);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("INVALID_DIE", result.ErrorCode);
            Assert.AreEqual(0, state.ActivePlayer.Position);
            Assert.AreEqual(GamePhase.PlayerTurnReady, state.Phase);
        }

        [Test]
        public void Movement_RejectsWrongPhase()
        {
            var state = CreateState();
            state.Phase = GamePhase.Setup;

            var result = MovementRules.TryRollAndMove(state, 3);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("INVALID_PHASE", result.ErrorCode);
            Assert.AreEqual(GamePhase.Setup, result.State.Phase);
        }
    }
}
