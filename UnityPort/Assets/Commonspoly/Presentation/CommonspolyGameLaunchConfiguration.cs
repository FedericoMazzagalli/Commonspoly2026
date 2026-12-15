using System;
using Commonspoly.Core.Domain;

namespace Commonspoly.Presentation
{
    /// <summary>A one-shot local-game setup passed from the main menu to gameplay.</summary>
    public sealed class CommonspolyGameLaunchOptions
    {
        public GameMode Mode { get; private set; }
        public int PlayerCount { get; private set; }
        public int HumanPlayerCount { get; private set; }
        public DifficultyLevel Difficulty { get; private set; }

        internal CommonspolyGameLaunchOptions(
            GameMode mode, int playerCount, int humanPlayerCount, DifficultyLevel difficulty)
        {
            Mode = mode;
            PlayerCount = playerCount;
            HumanPlayerCount = humanPlayerCount;
            Difficulty = difficulty;
        }
    }

    /// <summary>Transfers a validated setup across SceneManager.LoadScene; consumed once by the game session.</summary>
    public static class CommonspolyGameLaunchConfiguration
    {
        private static CommonspolyGameLaunchOptions _pending;
        public static bool HasPendingLaunch => _pending != null;

        public static bool TryQueue(
            GameMode mode, int playerCount, int humanPlayerCount,
            DifficultyLevel difficulty, out string rejection)
        {
            rejection = null;
            if (mode != GameMode.Solo && mode != GameMode.LocalMultiplayer)
                return Reject("LOCAL_LAUNCH_MODE_UNSUPPORTED", out rejection);
            if (playerCount < 2 || playerCount > 8)
                return Reject("PLAYER_COUNT_OUT_OF_RANGE", out rejection);
            if (!Enum.IsDefined(typeof(DifficultyLevel), difficulty))
                return Reject("DIFFICULTY_INVALID", out rejection);
            if (humanPlayerCount < 1 || humanPlayerCount > playerCount)
                return Reject("HUMAN_PLAYER_COUNT_OUT_OF_RANGE", out rejection);
            if (mode == GameMode.Solo && humanPlayerCount != 1)
                return Reject("SOLO_REQUIRES_ONE_HUMAN", out rejection);
            if (mode == GameMode.LocalMultiplayer && humanPlayerCount != playerCount)
                return Reject("LOCAL_MULTIPLAYER_REQUIRES_ALL_PLAYERS_HUMAN", out rejection);

            _pending = new CommonspolyGameLaunchOptions(
                mode, playerCount, humanPlayerCount, difficulty);
            return true;
        }

        public static bool TryConsume(out CommonspolyGameLaunchOptions options)
        {
            options = _pending;
            _pending = null;
            return options != null;
        }

        public static void Clear() { _pending = null; }

        private static bool Reject(string reason, out string rejection)
        {
            rejection = reason;
            return false;
        }
    }
}
