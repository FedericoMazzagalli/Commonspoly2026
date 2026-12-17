using System;
using System.Collections.Generic;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    public sealed class ReputationProfileData
    {
        public int Score;
        public string TierId;
        public int TransactionCostDelta;
        public double VoteWeight;
        public int TrustPercent;
    }

    public sealed class ReputationChangeResult
    {
        public int PreviousScore;
        public int NextScore;
        public bool TierChanged;
        public string PreviousTier;
        public string NextTier;
    }

    public static class ReputationRules
    {
        public const int MinimumReputation = -20;
        public const int MaximumReputation = 20;

        public static int Clamp(int value) => Math.Max(MinimumReputation, Math.Min(MaximumReputation, value));

        public static ReputationProfileData GetProfile(PlayerState player)
        {
            var score = Clamp(player == null ? 0 : player.NeighborhoodReputation);
            if (score >= 10) return new ReputationProfileData { Score = score, TierId = "EXEMPLARY", TransactionCostDelta = -2, VoteWeight = 2.0, TrustPercent = 95 };
            if (score >= 4) return new ReputationProfileData { Score = score, TierId = "TRUSTED", TransactionCostDelta = -1, VoteWeight = 1.5, TrustPercent = 82 };
            if (score >= -3) return new ReputationProfileData { Score = score, TierId = "NEUTRAL", TransactionCostDelta = 0, VoteWeight = 1.0, TrustPercent = 65 };
            if (score >= -9) return new ReputationProfileData { Score = score, TierId = "SUSPECT", TransactionCostDelta = 1, VoteWeight = 0.75, TrustPercent = 42 };
            return new ReputationProfileData { Score = score, TierId = "DISTRUSTED", TransactionCostDelta = 2, VoteWeight = 0.5, TrustPercent = 20 };
        }

        public static ReputationChangeResult ApplyDelta(PlayerState player, int delta, string reason, int round)
        {
            return ApplyDelta(player, delta, reason, round, string.Empty, new string[0]);
        }

        public static ReputationChangeResult ApplyDelta(
            PlayerState player, int delta, string reason, int round,
            string reasonKey, string[] reasonArguments)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            var previous = GetProfile(player);
            var nextScore = Clamp(previous.Score + delta);
            var next = GetProfileForScore(nextScore);
            if (delta != 0)
            {
                player.NeighborhoodReputation = nextScore;
                var history = player.ReputationHistory == null
                    ? new List<ReputationEvent>()
                    : new List<ReputationEvent>(player.ReputationHistory);
                history.Insert(0, new ReputationEvent
                {
                    Id = "rep_" + round + "_" + player.Id + "_" + history.Count,
                    Round = round,
                    Delta = delta,
                    Reason = reason ?? string.Empty,
                    ReasonKey = reasonKey ?? string.Empty,
                    ReasonArguments = reasonArguments == null
                        ? new string[0]
                        : (string[])reasonArguments.Clone(),
                    Positive = delta > 0
                });
                if (history.Count > 12) history.RemoveRange(12, history.Count - 12);
                player.ReputationHistory = history;
            }
            return new ReputationChangeResult
            {
                PreviousScore = previous.Score,
                NextScore = nextScore,
                PreviousTier = previous.TierId,
                NextTier = next.TierId,
                TierChanged = previous.TierId != next.TierId
            };
        }

        private static ReputationProfileData GetProfileForScore(int score)
        {
            var shadow = new PlayerState { NeighborhoodReputation = score };
            return GetProfile(shadow);
        }

        public static int GetEffectiveBureaucracyCost(PlayerState player, RulesetMode ruleset)
        {
            const int baseCost = 6;
            if (ruleset == RulesetMode.Official) return baseCost;
            var delta = GetProfile(player).TransactionCostDelta;
            return Math.Max(4, Math.Min(8, baseCost + delta));
        }

        public static int GetEffectiveBailCostPerRound(PlayerState victim, PlayerState rescuer, RulesetMode ruleset)
        {
            var baseCost = ruleset == RulesetMode.Official
                ? 2
                : victim != null && victim.HasCitizenship && victim.SocialClass != "BAJA" ? 1 : 2;
            if (rescuer == null || ruleset == RulesetMode.Official) return baseCost;
            var delta = GetProfile(rescuer).TransactionCostDelta;
            delta = delta < 0 ? -1 : delta > 0 ? 1 : 0;
            return Math.Max(1, baseCost + delta);
        }
    }
}
