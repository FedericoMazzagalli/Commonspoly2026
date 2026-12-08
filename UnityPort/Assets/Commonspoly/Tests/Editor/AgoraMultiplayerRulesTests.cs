using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class AgoraMultiplayerRulesTests
    {
        private static GameState CreateReadyState()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 42u,
                PlayerCount = 4,
                SpeculatorCount = 0,
                Mode = GameMode.OnlineMultiplayer,
                Ruleset = RulesetMode.Expanded
            });
            state.Phase = GamePhase.PlayerTurnReady;
            state.Round = 4;
            foreach (var player in state.Players) player.Legitimacy = 10;
            return state;
        }

        [Test]
        public void TryEnterAgora_RejectsInsufficientCollectiveLegitimacy()
        {
            var state = CreateReadyState();
            foreach (var player in state.Players) player.Legitimacy = 4;

            var result = AgoraRules.TryEnterAgora(state);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("INSUFFICIENT_COLLECTIVE_LEGITIMACY", result.ErrorCode);
            Assert.AreEqual(GamePhase.PlayerTurnReady, state.Phase);
            Assert.IsFalse(state.ActivePlayer.InAgora);
        }

        [Test]
        public void TryEnterAgora_EntersAgoraAndAdvancesTurnWhenAssemblyThresholdIsNotReached()
        {
            var state = CreateReadyState();
            var result = AgoraRules.TryEnterAgora(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.IsTrue(result.State.Players[0].InAgora);
            Assert.AreEqual(100, result.State.Players[0].Position);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.IsFalse(result.State.PendingAgoraVote);
            Assert.AreEqual(0, state.ActivePlayer.Position, "The source state must remain immutable.");
        }

        [Test]
        public void TryEnterAgora_StartsCollectiveVoteWhenThirdParticipantArrives()
        {
            var state = CreateReadyState();
            state.Players[1].InAgora = true;
            state.Players[1].Position = 100;
            state.Players[2].InAgora = true;
            state.Players[2].Position = 100;

            var result = AgoraRules.TryEnterAgora(state);

            Assert.IsTrue(result.Success, result.ErrorCode);
            Assert.AreEqual(GamePhase.AgoraCouncil, result.State.Phase);
            Assert.IsTrue(result.State.PendingAgoraVote);
            Assert.IsTrue(result.State.Players.All(p => p.InAgora && p.Position == 100));
            Assert.AreEqual(0, result.State.ActivePlayerIndex);
        }

        [Test]
        public void TryEnterAgora_OfficialRulesRequireAnAgoraAccessColumn()
        {
            var state = CreateReadyState();
            state.Ruleset = RulesetMode.Official;
            state.ActivePlayer.Position = 2;

            var result = AgoraRules.TryEnterAgora(state);

            Assert.IsFalse(result.Success);
            Assert.AreEqual("NOT_AGORA_ACCESS_TILE", result.ErrorCode);
        }
    }
}
