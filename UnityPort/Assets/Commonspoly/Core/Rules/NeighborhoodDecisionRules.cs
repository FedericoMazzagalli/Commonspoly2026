using System;
using System.Linq;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    public sealed class NeighborhoodVoteResult
    {
        public bool Success;
        public string ErrorCode;
        public string Message;
        public string MessageKey;
        public string[] MessageArguments;
        public GameState State;
        public double VoteWeight;
        public int TrustPercent;
        public double TrustAccumulated;
        public double RequiredTrust;
        public bool QuorumReached;
        public int? NewlyCommonTileId;
        public GameResult GameResult;
    }

    /// <summary>In-situ neighborhood referendum weighted by the current reputation tier.</summary>
    public static class NeighborhoodDecisionRules
    {
        public const double DefaultRequiredTrust = 2.0;
        private static readonly int[] PollingStations = { 4, 14, 24, 31 };

        public static GameState Create(GameState source, string decisionId = null)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var next = source.DeepClone();
            if (next.NeighborhoodDecision != null) return next;
            next.NeighborhoodDecision = new NeighborhoodDecisionState
            {
                Id = string.IsNullOrWhiteSpace(decisionId) ? "nd_" + next.Round + "_" + next.ActivePlayerIndex : decisionId,
                I18nKey = "nd_referendum",
                Title = "Referéndum de Asignación de Espacios Vecinales",
                Description = "El vecindario convoca una votación in-situ para decidir el destino de los solares y locales comunes. Desplázate a las casillas de Urna habilitadas (Cooperativa [4], Red P2P [14], Centro Social [24], Tienda Ecológica [31]) para emitir tu voto. La confianza vecinal determina el peso de cada voto.",
                TargetTileIds = PollingStations.ToList(),
                VotesCast = new System.Collections.Generic.List<string>(),
                TrustAccumulated = 0,
                RequiredTrust = DefaultRequiredTrust,
                RewardSummary = "+2 Legitimidad, +2 Bienestar y conversión automática de 1 bien a Común."
            };
            return next;
        }

        public static bool IsAtPollingStation(GameState state, PlayerState player)
        {
            if (state == null || player == null || state.NeighborhoodDecision == null) return false;
            var tile = state.Tiles.FirstOrDefault(t => t.Id == player.Position);
            return tile != null && state.NeighborhoodDecision.TargetTileIds.Contains(tile.Id);
        }

        public static NeighborhoodVoteResult CastCurrentPlayerVote(GameState source)
        {
            if (source == null) return Fail("STATE_NULL", "No hay partida cargada.", null);
            var decision = source.NeighborhoodDecision;
            var player = source.ActivePlayer;
            if (decision == null)
                return Fail("NO_DECISION", "No hay un referéndum vecinal convocado.", source);
            if (player == null)
                return Fail("ACTIVE_PLAYER_INVALID", "No hay participante activo.", source);
            if (!IsAtPollingStation(source, player))
                return Fail("NOT_AT_POLLING_STATION", "Para votar debes estar en una casilla de urna habilitada (4, 14, 24 o 31).", source);
            if (decision.VotesCast.Contains(player.Id))
                return Fail("ALREADY_VOTED", "Este participante ya emitió su voto en el referéndum.", source);

            var profile = ReputationRules.GetProfile(player);
            var requiredTrust = decision.RequiredTrust > 0 ? decision.RequiredTrust : DefaultRequiredTrust;
            var nextTrust = Math.Round(
                decision.TrustAccumulated + profile.VoteWeight,
                2,
                MidpointRounding.AwayFromZero);
            var quorum = nextTrust >= requiredTrust;
            var legitimacyEarned = profile.VoteWeight >= 1.5 ? 3 : 2;

            var next = source.DeepClone();
            var voter = next.ActivePlayer;
            voter.Wellness = Math.Min(10, voter.Wellness + 2);
            voter.Legitimacy += legitimacyEarned;
            ReputationRules.ApplyDelta(voter, 2, "Participación en referéndum barrial", next.Round,
                "reputation.reason.neighborhood_vote", new string[0]);

            int? newlyCommonTileId = null;
            if (quorum)
            {
                var target = next.Tiles.FirstOrDefault(t =>
                    (t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry) &&
                    t.State != GoodState.Common);
                if (target != null)
                {
                    target.State = GoodState.Common;
                    target.HasExplicitState = true;
                    target.TransformedById = "neighborhood_referendum";
                    target.TransformedByName = "Referéndum Vecinal";
                    target.TransformedAtRound = next.Round;
                    newlyCommonTileId = target.Id;
                }
                next.NeighborhoodDecision = null;
            }
            else
            {
                next.NeighborhoodDecision.TrustAccumulated = nextTrust;
                next.NeighborhoodDecision.RequiredTrust = requiredTrust;
                next.NeighborhoodDecision.VotesCast.Add(voter.Id);
            }

            var ending = GameEndRules.Evaluate(next, next.Round);
            if (ending.IsGameOver) next = ending.State;

            return new NeighborhoodVoteResult
            {
                Success = true,
                Message = voter.Name + " (" + profile.TierId + " · confianza " + profile.TrustPercent +
                    "%, peso " + profile.VoteWeight + "x) votó in-situ (+2 Bienestar, +" +
                    legitimacyEarned + " Legitimidad, +2 Reputación Vecinal · quórum " +
                    nextTrust.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "/" +
                    requiredTrust.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ")." +
                    (quorum ? " ¡Quórum alcanzado! Se consolidó un nuevo Bien Común." : string.Empty),
                MessageKey = quorum ? "game.neighborhood.vote.quorum" : "game.neighborhood.vote",
                MessageArguments = new[]
                {
                    voter.Name,
                    profile.TierId,
                    profile.TrustPercent.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    profile.VoteWeight.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
                    legitimacyEarned.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    nextTrust.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                    requiredTrust.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                },
                State = next,
                VoteWeight = profile.VoteWeight,
                TrustPercent = profile.TrustPercent,
                TrustAccumulated = nextTrust,
                RequiredTrust = requiredTrust,
                QuorumReached = quorum,
                NewlyCommonTileId = newlyCommonTileId,
                GameResult = ending.Result
            };
        }

        private static string MessageKeyForErrorCode(string code)
        {
            switch (code)
            {
                case "STATE_NULL": return "session.status.no_game";
                case "NO_DECISION": return "session.status.no_referendum";
                case "ACTIVE_PLAYER_INVALID": return "session.status.no_active_player";
                case "NOT_AT_POLLING_STATION": return "session.status.not_at_polling_station";
                case "ALREADY_VOTED": return "session.status.already_voted";
                default: return null;
            }
        }

        private static NeighborhoodVoteResult Fail(string code, string message, GameState state)
        {
            return new NeighborhoodVoteResult
            {
                Success = false,
                ErrorCode = code,
                Message = message,
                MessageKey = MessageKeyForErrorCode(code),
                MessageArguments = new string[0],
                State = state
            };
        }
    }
}
