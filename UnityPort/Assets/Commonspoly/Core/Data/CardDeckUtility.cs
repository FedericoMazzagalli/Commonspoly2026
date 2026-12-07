using System;
using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Randomness;

namespace Commonspoly.Core.Data
{
    public sealed class DrawnCard
    {
        public CardDefinition Card;
        public List<string> NextQueueIds;
        public int NextCursor;
    }

    /// <summary>Deterministic deck ordering equivalent to createShuffledCardIds/drawCardFromQueue.</summary>
    public static class CardDeckUtility
    {
        public static List<string> CreateShuffledIds(IReadOnlyList<CardDefinition> cards, DeterministicRandom random)
        {
            if (cards == null) throw new ArgumentNullException(nameof(cards));
            if (random == null) throw new ArgumentNullException(nameof(random));
            var ids = cards.Select(c => c.Id).ToList();
            for (var i = ids.Count - 1; i > 0; i--)
            {
                var j = (int)Math.Floor(random.NextDouble() * (i + 1));
                var temp = ids[i];
                ids[i] = ids[j];
                ids[j] = temp;
            }
            return ids;
        }

        public static DrawnCard Draw(
            IReadOnlyList<CardDefinition> cards,
            IReadOnlyList<string> queueIds,
            int cursor,
            DeterministicRandom random)
        {
            if (cards == null || cards.Count == 0) throw new ArgumentException("Card list cannot be empty.", nameof(cards));
            if (random == null) throw new ArgumentNullException(nameof(random));
            var validIds = new HashSet<string>(cards.Select(c => c.Id));
            var validQueue = queueIds != null && queueIds.Count == cards.Count &&
                             queueIds.All(id => validIds.Contains(id)) &&
                             queueIds.Distinct().Count() == cards.Count;
            var activeQueue = validQueue ? new List<string>(queueIds) : CreateShuffledIds(cards, random);
            var activeCursor = cursor >= 0 ? cursor : 0;
            if (activeCursor >= activeQueue.Count)
            {
                activeQueue = CreateShuffledIds(cards, random);
                activeCursor = 0;
            }
            var pickedId = activeQueue[activeCursor];
            var card = cards.FirstOrDefault(c => c.Id == pickedId) ?? cards[0];
            return new DrawnCard
            {
                Card = card,
                NextQueueIds = activeQueue,
                NextCursor = activeCursor + 1
            };
        }
    }
}
