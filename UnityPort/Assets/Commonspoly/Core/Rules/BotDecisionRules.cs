using System;
using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    /// <summary>
    /// Baseline cooperative bot heuristics, based on the original autoBotActionForTile flow.
    /// This does not replace the source game's later sandbox/probability-tuning AI.
    /// </summary>
    public static class BotDecisionRules
    {
        public static bool ShouldWaitInAgora(PlayerState player)
        {
            return player != null && player.InAgora &&
                   player.RoundsInAgora < 3 && player.Wellness > 2;
        }

        public static GameState WaitInAgora(GameState source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var next = source.DeepClone();
            var player = next.ActivePlayer;
            if (!ShouldWaitInAgora(player))
                throw new InvalidOperationException("The active bot is not in the Agora waiting condition.");

            player.Wellness = Math.Max(1, player.Wellness - 1);
            player.RoundsInAgora += 1;
            ReputationRules.ApplyDelta(player, 1, "Sostuvo el Ágora esperando refuerzos", next.Round);
            return next;
        }

        public static bool ShouldUnlockCurrentResource(GameState state)
        {
            if (state == null || state.ActivePlayer == null) return false;
            var player = state.ActivePlayer;
            var tile = state.Tiles.FirstOrDefault(t => t.Id == player.Position);
            if (tile == null ||
                (tile.Category != TileCategory.Resource && tile.Category != TileCategory.AgoraEntry) ||
                (tile.State != GoodState.Private && tile.State != GoodState.Public))
                return false;

            var cost = ResourceActionRules.GetEffectiveUnlockCost(tile, player, state.Ruleset);
            // The original BOT path uses a strict comparison: it must retain at least one point.
            return player.Wellness > cost.EffectiveCost;
        }

        public static int? ChooseBureaucracyTarget(GameState state)
        {
            if (state == null) return null;
            var target = state.Tiles.FirstOrDefault(t =>
                (t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry) &&
                t.State == GoodState.Private);
            return target == null ? (int?)null : target.Id;
        }

        public static string ChooseCrowdfundingRecipient(GameState state)
        {
            if (state == null || state.ActivePlayer == null) return null;
            var activeId = state.ActivePlayer.Id;
            return state.Players
                .Where(p => p.Id != activeId)
                .OrderBy(p => p.Wellness)
                .ThenBy(p => p.Legitimacy)
                .Select(p => p.Id)
                .FirstOrDefault();
        }

        public static List<int> ChooseTragedyTargets(GameState state, IReadOnlyCollection<int> candidates)
        {
            if (state == null || candidates == null) return new List<int>();
            return candidates
                .Distinct()
                .Where(id => state.Tiles.Any(t =>
                    t.Id == id && t.State == GoodState.Common && t.Category != TileCategory.InalienableCommon))
                .OrderBy(id => id)
                .Take(3)
                .ToList();
        }

        public static GoodType ChooseAgoraCategory(GameState state)
        {
            return AgoraRules.ChooseBestCategory(state);
        }

        public static int? ChooseDetainedVictim(GameState state)
        {
            if (state == null) return null;
            var victim = state.Players.FirstOrDefault(p => p.IsDetained);
            return victim == null ? (int?)null : state.Players.IndexOf(victim);
        }
    }
}
