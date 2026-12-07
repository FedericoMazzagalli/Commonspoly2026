using System.Linq;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    public sealed class GameEndResolution
    {
        public GameState State;
        public bool IsGameOver;
        public GameResult Result;
        public int PrivateGoods;
        public int PublicGoods;
        public int CommonGoods;
    }

    /// <summary>Exact victory and round-20 end conditions from checkEndGameConditions.</summary>
    public static class GameEndRules
    {
        public static GameEndResolution Evaluate(GameState source, int roundToEvaluate)
        {
            if (source == null) return new GameEndResolution { State = null, IsGameOver = false };
            var resources = source.Tiles.Where(t =>
                t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry).ToList();
            var privateCount = resources.Count(t => t.State == GoodState.Private);
            var publicCount = resources.Count(t => t.State == GoodState.Public);
            var commonCount = resources.Count(t => t.State == GoodState.Common);

            if (privateCount == 0 && publicCount == 0 && commonCount > 0)
                return Finish(source, GameResult.Victory,
                    "¡Victoria Comunitaria Total! Todos los bienes transformables se han convertido en Bienes Comunes.",
                    privateCount, publicCount, commonCount);

            if (roundToEvaluate > 20)
            {
                if (privateCount == 0)
                    return Finish(source, GameResult.Draw,
                        "¡Empate social! No quedan bienes privados, aunque aún conviven bienes públicos y comunes.",
                        privateCount, publicCount, commonCount);

                return Finish(source, GameResult.Defeat,
                    "Fin de las 20 rondas. Quedan " + privateCount +
                    " bienes en manos privadas. Los Especuladores han frenado la transformación radical.",
                    privateCount, publicCount, commonCount);
            }

            return new GameEndResolution
            {
                State = source,
                IsGameOver = false,
                Result = GameResult.None,
                PrivateGoods = privateCount,
                PublicGoods = publicCount,
                CommonGoods = commonCount
            };
        }

        private static GameEndResolution Finish(GameState source, GameResult result, string details,
            int privateCount, int publicCount, int commonCount)
        {
            var next = source.DeepClone();
            next.Phase = GamePhase.GameOver;
            next.Result = result;
            next.ResultDetails = details;
            return new GameEndResolution
            {
                State = next,
                IsGameOver = true,
                Result = result,
                PrivateGoods = privateCount,
                PublicGoods = publicCount,
                CommonGoods = commonCount
            };
        }
    }
}
