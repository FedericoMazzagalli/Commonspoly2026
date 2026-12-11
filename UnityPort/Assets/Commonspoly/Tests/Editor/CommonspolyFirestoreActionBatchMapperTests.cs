using System;
using System.Collections.Generic;
using Commonspoly.Core.Networking;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyFirestoreActionBatchMapperTests
    {
        private static IDictionary<string, object> Fields(
            string uid, string actionType, int round, bool processed, long timestamp)
        {
            return new Dictionary<string, object>
            {
                { "uid", uid },
                { "hostUid", "host" },
                { "displayAlias", uid == "guest" ? "Guest" : "Host" },
                { "actionType", actionType },
                { "payloadText", string.Empty },
                { "targetRound", round },
                { "processed", processed },
                { "createdAt", DateTimeOffset.FromUnixTimeMilliseconds(timestamp) },
                { "resultStatus", processed ? "ACCEPTED" : "PENDING" },
                { "resultCode", processed ? "OK" : string.Empty }
            };
        }

        [Test]
        public void PendingActions_AreSortedByTimestampAndStableId()
        {
            var docs = new List<KeyValuePair<string, IDictionary<string, object>>>
            {
                new KeyValuePair<string, IDictionary<string, object>>(
                    "act_b", Fields("guest", "ROLL_DICE", 2, false, 3000)),
                new KeyValuePair<string, IDictionary<string, object>>(
                    "act_c", Fields("guest", "CHAT", 2, false, 2000)),
                new KeyValuePair<string, IDictionary<string, object>>(
                    "act_a", Fields("guest", "STAY_AGORA", 2, false, 2000))
            };

            IList<NetworkRoomAction> actions;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreActionBatchMapper.TryMapPending(
                docs, out actions, out rejection), rejection);

            CollectionAssert.AreEqual(new[] { "act_a", "act_c", "act_b" },
                new List<string> { actions[0].ActionId, actions[1].ActionId, actions[2].ActionId });
        }

        [Test]
        public void PendingActions_AcceptsLegacyEightFieldWebActionDocuments()
        {
            var legacyFields = Fields("guest", "ROLL_DICE", 2, false, 1000);
            legacyFields.Remove("resultStatus");
            legacyFields.Remove("resultCode");

            var docs = new List<KeyValuePair<string, IDictionary<string, object>>>
            {
                new KeyValuePair<string, IDictionary<string, object>>("act_legacy", legacyFields)
            };

            IList<NetworkRoomAction> actions;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreActionBatchMapper.TryMapPending(
                docs, out actions, out rejection), rejection);
            Assert.AreEqual(1, actions.Count);
            Assert.AreEqual(NetworkActionKind.RollDice, actions[0].Kind);
            Assert.AreEqual(NetworkActionResultStatus.Pending, actions[0].ResultStatus);
            Assert.AreEqual(string.Empty, actions[0].ResultCode);
        }

        [Test]
        public void PendingActions_FiltersAlreadyProcessedDocuments()
        {
            var docs = new List<KeyValuePair<string, IDictionary<string, object>>>
            {
                new KeyValuePair<string, IDictionary<string, object>>(
                    "act_done", Fields("guest", "ROLL_DICE", 2, true, 1000)),
                new KeyValuePair<string, IDictionary<string, object>>(
                    "act_pending", Fields("guest", "CHAT", 2, false, 2000))
            };

            IList<NetworkRoomAction> actions;
            string rejection;
            Assert.IsTrue(CommonspolyFirestoreActionBatchMapper.TryMapPending(
                docs, out actions, out rejection), rejection);
            Assert.AreEqual(1, actions.Count);
            Assert.AreEqual("act_pending", actions[0].ActionId);
        }

        [Test]
        public void PendingActions_RejectsOversizedBatchAndMalformedDocuments()
        {
            var docs = new List<KeyValuePair<string, IDictionary<string, object>>>();
            for (int i = 0; i <= CommonspolyRoomLifecycleRules.MaximumPendingActions; i++)
                docs.Add(new KeyValuePair<string, IDictionary<string, object>>(
                    "act_" + i, Fields("guest", "CHAT", 2, false, 1000 + i)));

            IList<NetworkRoomAction> actions;
            string rejection;
            Assert.IsFalse(CommonspolyFirestoreActionBatchMapper.TryMapPending(
                docs, out actions, out rejection));
            Assert.AreEqual("PENDING_ACTION_QUERY_LIMIT_EXCEEDED", rejection);

            docs = new List<KeyValuePair<string, IDictionary<string, object>>>
            {
                new KeyValuePair<string, IDictionary<string, object>>(
                    "act_bad", new Dictionary<string, object> { { "processed", false } })
            };
            Assert.IsFalse(CommonspolyFirestoreActionBatchMapper.TryMapPending(
                docs, out actions, out rejection));
            Assert.AreEqual("INVALID_PENDING_ACTION_SCHEMA", rejection);
        }

        [Test]
        public void PendingActions_RejectsUnprocessedDocumentWithPrematureOutcome()
        {
            var docs = new List<KeyValuePair<string, IDictionary<string, object>>>
            {
                new KeyValuePair<string, IDictionary<string, object>>(
                    "act_bad_receipt", Fields("guest", "ROLL_DICE", 2, false, 1000))
            };
            docs[0].Value["resultStatus"] = "ACCEPTED";

            IList<NetworkRoomAction> actions;
            string rejection;
            Assert.IsFalse(CommonspolyFirestoreActionBatchMapper.TryMapPending(
                docs, out actions, out rejection));
            Assert.AreEqual("INVALID_PENDING_ACTION_VALUE", rejection);
        }

        [Test]
        public void PendingActions_RejectsUnknownTypesAndInvalidIdentifiers()
        {
            var docs = new List<KeyValuePair<string, IDictionary<string, object>>>
            {
                new KeyValuePair<string, IDictionary<string, object>>(
                    "act_good", Fields("guest", "NOT_A_REAL_ACTION", 2, false, 1000))
            };

            IList<NetworkRoomAction> actions;
            string rejection;
            Assert.IsFalse(CommonspolyFirestoreActionBatchMapper.TryMapPending(
                docs, out actions, out rejection));
            Assert.AreEqual("INVALID_PENDING_ACTION_FIELDS", rejection);

            docs[0] = new KeyValuePair<string, IDictionary<string, object>>(
                "bad id", Fields("guest", "CHAT", 2, false, 1000));
            Assert.IsFalse(CommonspolyFirestoreActionBatchMapper.TryMapPending(
                docs, out actions, out rejection));
            Assert.AreEqual("INVALID_PENDING_ACTION_DOCUMENT", rejection);
        }
    }
}
