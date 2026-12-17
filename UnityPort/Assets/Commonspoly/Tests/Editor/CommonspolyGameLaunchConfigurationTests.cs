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
        public void CanResumeSavedGame_AcceptsSoloRosterWithOneHumanAndBots()
        {
            var saved = new Commonspoly.Core.Domain.GameState
            {
                Phase = GamePhase.PlayerTurnReady,
                Mode = GameMode.Solo,
                Difficulty = DifficultyLevel.MadMax
            };
            saved.Players.Add(new PlayerState { Controller = ControllerType.Human });
            saved.Players.Add(new PlayerState { Controller = ControllerType.Bot });
            saved.Players.Add(new PlayerState { Controller = ControllerType.Bot });

            string rejection;
            Assert.IsTrue(CommonspolyGameLaunchConfiguration.CanResumeSavedGame(saved, out rejection));
            Assert.IsNull(rejection);
        }

        [Test]
        public void TryQueueResume_QueuesSavedModeRosterAndExplicitForceFlag()
        {
            var saved = new Commonspoly.Core.Domain.GameState
            {
                Phase = GamePhase.TileActionDecision,
                Mode = GameMode.LocalMultiplayer,
                Difficulty = DifficultyLevel.Comunlandia
            };
            saved.Players.Add(new PlayerState { Controller = ControllerType.Human });
            saved.Players.Add(new PlayerState { Controller = ControllerType.Human });
            saved.Players.Add(new PlayerState { Controller = ControllerType.Human });

            string rejection;
            Assert.IsTrue(CommonspolyGameLaunchConfiguration.TryQueueResume(saved, out rejection), rejection);
            Assert.IsNull(rejection);

            CommonspolyGameLaunchOptions options;
            Assert.IsTrue(CommonspolyGameLaunchConfiguration.TryConsume(out options));
            Assert.AreEqual(GameMode.LocalMultiplayer, options.Mode);
            Assert.AreEqual(3, options.PlayerCount);
            Assert.AreEqual(3, options.HumanPlayerCount);
            Assert.AreEqual(DifficultyLevel.Comunlandia, options.Difficulty);
            Assert.IsTrue(options.ForceResumeSavedGame);
        }

        [TestCase(GamePhase.Title)]
        [TestCase(GamePhase.Setup)]
        [TestCase(GamePhase.GameOver)]
        public void CanResumeSavedGame_RejectsNonResumablePhases(GamePhase phase)
        {
            var saved = CreateResumeState(GameMode.Solo);
            saved.Phase = phase;

            string rejection;
            Assert.IsFalse(CommonspolyGameLaunchConfiguration.CanResumeSavedGame(saved, out rejection));
            Assert.IsNotNull(rejection);
        }

        [Test]
        public void CanResumeSavedGame_RejectsOnlineModeAndInvalidSoloRoster()
        {
            string rejection;
            var online = CreateResumeState(GameMode.OnlineMultiplayer);
            Assert.IsFalse(CommonspolyGameLaunchConfiguration.CanResumeSavedGame(online, out rejection));
            Assert.AreEqual("RESUME_MODE_UNSUPPORTED", rejection);

            var invalidSolo = CreateResumeState(GameMode.Solo);
            invalidSolo.Players[0].Controller = ControllerType.Bot;
            Assert.IsFalse(CommonspolyGameLaunchConfiguration.CanResumeSavedGame(invalidSolo, out rejection));
            Assert.AreEqual("RESUME_SOLO_ROSTER_INVALID", rejection);
        }

        private static Commonspoly.Core.Domain.GameState CreateResumeState(GameMode mode)
        {
            var saved = new Commonspoly.Core.Domain.GameState
            {
                Phase = GamePhase.PlayerTurnReady,
                Mode = mode,
                Difficulty = DifficultyLevel.InTransition
            };
            saved.Players.Add(new PlayerState { Controller = ControllerType.Human });
            saved.Players.Add(new PlayerState { Controller = mode == GameMode.Solo
                ? ControllerType.Bot : ControllerType.Human });
            return saved;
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