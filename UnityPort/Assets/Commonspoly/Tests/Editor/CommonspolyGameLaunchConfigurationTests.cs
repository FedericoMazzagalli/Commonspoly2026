#if UNITY_EDITOR
using Commonspoly.Core.Domain;
using Commonspoly.Presentation;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyGameLaunchConfigurationTests
    {
        [SetUp]
        public void SetUp()
        {
            CommonspolyGameLaunchConfiguration.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            CommonspolyGameLaunchConfiguration.Clear();
        }

        [Test]
        public void TryQueue_SoloUsesOneHumanAndBotCoPlayers()
        {
            string rejection;
            Assert.IsTrue(CommonspolyGameLaunchConfiguration.TryQueue(
                GameMode.Solo, 4, 1, DifficultyLevel.InTransition, out rejection));
            Assert.IsNull(rejection);

            CommonspolyGameLaunchOptions options;
            Assert.IsTrue(CommonspolyGameLaunchConfiguration.TryConsume(out options));
            Assert.AreEqual(GameMode.Solo, options.Mode);
            Assert.AreEqual(4, options.PlayerCount);
            Assert.AreEqual(1, options.HumanPlayerCount);
        }

        [Test]
        public void TryQueue_LocalMultiplayerUsesEverySelectedPlayerAsHuman()
        {
            string rejection;
            Assert.IsTrue(CommonspolyGameLaunchConfiguration.TryQueue(
                GameMode.LocalMultiplayer, 3, 3, DifficultyLevel.Comunlandia, out rejection));
            Assert.IsNull(rejection);

            CommonspolyGameLaunchOptions options;
            Assert.IsTrue(CommonspolyGameLaunchConfiguration.TryConsume(out options));
            Assert.AreEqual(GameMode.LocalMultiplayer, options.Mode);
            Assert.AreEqual(3, options.PlayerCount);
            Assert.AreEqual(3, options.HumanPlayerCount);
            Assert.AreEqual(DifficultyLevel.Comunlandia, options.Difficulty);
        }

        [Test]
        public void TryQueue_RejectsOnlineModeBecauseItUsesTheRoomLobby()
        {
            string rejection;
            Assert.IsFalse(CommonspolyGameLaunchConfiguration.TryQueue(
                GameMode.OnlineMultiplayer, 4, 4, DifficultyLevel.InTransition, out rejection));
            Assert.AreEqual("LOCAL_LAUNCH_MODE_UNSUPPORTED", rejection);
        }

        [TestCase(1)]
        [TestCase(9)]
        public void TryQueue_RejectsPlayerCountOutsideOfficialRoster(int count)
        {
            string rejection;
            Assert.IsFalse(CommonspolyGameLaunchConfiguration.TryQueue(
                GameMode.LocalMultiplayer, count, count, DifficultyLevel.InTransition, out rejection));
            Assert.AreEqual("PLAYER_COUNT_OUT_OF_RANGE", rejection);
        }

        [Test]
        public void TryQueue_SoloRejectsMoreThanOneHuman()
        {
            string rejection;
            Assert.IsFalse(CommonspolyGameLaunchConfiguration.TryQueue(
                GameMode.Solo, 4, 2, DifficultyLevel.InTransition, out rejection));
            Assert.AreEqual("SOLO_REQUIRES_ONE_HUMAN", rejection);
        }

        [Test]
        public void TryQueue_LocalModeRequiresEverySelectedPlayerHuman()
        {
            string rejection;
            Assert.IsFalse(CommonspolyGameLaunchConfiguration.TryQueue(
                GameMode.LocalMultiplayer, 4, 3, DifficultyLevel.InTransition, out rejection));
            Assert.AreEqual("LOCAL_MULTIPLAYER_REQUIRES_ALL_PLAYERS_HUMAN", rejection);
        }

        [Test]
        public void TryQueue_RejectsInvalidDifficulty()
        {
            string rejection;
            Assert.IsFalse(CommonspolyGameLaunchConfiguration.TryQueue(
                GameMode.Solo, 4, 1, (DifficultyLevel)999, out rejection));
            Assert.AreEqual("DIFFICULTY_INVALID", rejection);
        }

        [Test]
        public void TryConsume_ClearsLaunchRequestAfterFirstRead()
        {
            string rejection;
            CommonspolyGameLaunchConfiguration.TryQueue(
                GameMode.Solo, 4, 1, DifficultyLevel.MadMax, out rejection);

            CommonspolyGameLaunchOptions first;
            CommonspolyGameLaunchOptions second;
            Assert.IsTrue(CommonspolyGameLaunchConfiguration.TryConsume(out first));
            Assert.IsFalse(CommonspolyGameLaunchConfiguration.TryConsume(out second));
            Assert.IsNull(second);
            Assert.IsFalse(CommonspolyGameLaunchConfiguration.HasPendingLaunch);
        }

        [Test]
        public void MainMenu_RejectsScenePathNotRegisteredInBuildSettings()
        {
            int buildIndex;
            Assert.IsFalse(CommonspolyMainMenuView.TryResolveBuildIndex(
                "Assets/Scenes/NotRegistered.unity", out buildIndex));
            Assert.AreEqual(-1, buildIndex);
        }

        [Test]
        public void MainMenu_RejectsUnknownGameModeSceneRoute()
        {
            Assert.IsNull(CommonspolyMainMenuView.ResolveScenePath((GameMode)999));
        }

        [Test]
        public void MainMenu_MapsSoloAndLocalToGameplayAndOnlineToLobby()
        {
            Assert.AreEqual(
                CommonspolyMainMenuView.GameplayScenePath,
                CommonspolyMainMenuView.ResolveScenePath(GameMode.Solo));
            Assert.AreEqual(
                CommonspolyMainMenuView.GameplayScenePath,
                CommonspolyMainMenuView.ResolveScenePath(GameMode.LocalMultiplayer));
            Assert.AreEqual(
                CommonspolyMainMenuView.OnlineScenePath,
                CommonspolyMainMenuView.ResolveScenePath(GameMode.OnlineMultiplayer));
        }
    }
}
#endif