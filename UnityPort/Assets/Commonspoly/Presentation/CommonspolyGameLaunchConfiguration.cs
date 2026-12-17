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
        public bool ForceResumeSavedGame { get; private set; }

        internal CommonspolyGameLaunchOptions(
            GameMode mode, int playerCount, int humanPlayerCount, DifficultyLevel difficulty,
            bool forceResumeSavedGame)
        {
            Mode = mode;
            PlayerCount = playerCount;
            HumanPlayerCount = humanPlayerCount;
            Difficulty = difficulty;
            ForceResumeSavedGame = forceResumeSavedGame;
        }
    }

    /// <summary>Transfers a validated setup across SceneManager.LoadScene; consumed once by the game session.</summary>
    public static class CommonspolyGameLaunchConfiguration
    {
        private static CommonspolyGameLaunchOptions _pending;
        public static bool HasPendingLaunch => _pending != null;

        public static bool TryQueue(
            GameMode mode, int playerCount, int humanPlayerCount,
            DifficultyLevel difficulty, out string rejection,
            bool forceResumeSavedGame = false)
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
                mode, playerCount, humanPlayerCount, difficulty, forceResumeSavedGame);
            return true;
        }

        /// <summary>Checks whether a validated local save can be resumed from the menu.</summary>
        public static bool CanResumeSavedGame(GameState savedState, out string rejection)
        {
            rejection = null;
            if (savedState == null)
                return Reject("RESUME_SAVE_MISSING", out rejection);
            if (savedState.Mode != GameMode.Solo && savedState.Mode != GameMode.LocalMultiplayer)
                return Reject("RESUME_MODE_UNSUPPORTED", out rejection);
            if (savedState.Phase == GamePhase.Title || savedState.Phase == GamePhase.Setup ||
                savedState.Phase == GamePhase.GameOver ||
                !Enum.IsDefined(typeof(GamePhase), savedState.Phase))
                return Reject("RESUME_PHASE_UNSUPPORTED", out rejection);
            if (!Enum.IsDefined(typeof(DifficultyLevel), savedState.Difficulty))
                return Reject("RESUME_DIFFICULTY_INVALID", out rejection);
            if (savedState.Players == null || savedState.Players.Count < 2 ||
                savedState.Players.Count > 8)
                return Reject("RESUME_PLAYER_COUNT_INVALID", out rejection);

            int humanCount = 0;
            for (int i = 0; i < savedState.Players.Count; i++)
            {
                if (savedState.Players[i] == null)
                    return Reject("RESUME_PLAYER_MISSING", out rejection);
                if (savedState.Players[i].Controller == ControllerType.Human)
                    humanCount++;
            }

            if (savedState.Mode == GameMode.Solo && humanCount != 1)
                return Reject("RESUME_SOLO_ROSTER_INVALID", out rejection);
            if (savedState.Mode == GameMode.LocalMultiplayer &&
                humanCount != savedState.Players.Count)
                return Reject("RESUME_LOCAL_ROSTER_INVALID", out rejection);
            return true;
        }

        /// <summary>
        /// Queues a validated saved match and marks the load as an explicit user request.
        /// This intentionally permits a manual resume even when automatic resume on reload is off.
        /// </summary>
        public static bool TryQueueResume(GameState savedState, out string rejection)
        {
            if (!CanResumeSavedGame(savedState, out rejection))
                return false;

            int humanCount = 0;
            for (int i = 0; i < savedState.Players.Count; i++)
                if (savedState.Players[i].Controller == ControllerType.Human)
                    humanCount++;

            return TryQueue(
                savedState.Mode, savedState.Players.Count, humanCount,
                savedState.Difficulty, out rejection, true);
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
