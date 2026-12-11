using System;
using System.Collections.Generic;

namespace Commonspoly.Core.Networking
{
    /// <summary>
    /// Converts the result of the Firestore pending-action query into a stable,
    /// bounded host queue. The SDK adapter should query processed == false,
    /// apply limit 25 before calling this mapper. The mapper sorts the received batch
    /// </summary>
    public static class CommonspolyFirestoreActionBatchMapper
    {
        public static bool TryMapPending(
            IList<KeyValuePair<string, IDictionary<string, object>>> documents,
            out IList<NetworkRoomAction> actions,
            out string rejection)
        {
            actions = new List<NetworkRoomAction>();
            rejection = null;
            if (documents == null)
                return true;
            if (documents.Count > CommonspolyRoomLifecycleRules.MaximumPendingActions)
                return Reject("PENDING_ACTION_QUERY_LIMIT_EXCEEDED", out rejection);

            var seen = new HashSet<string>();
            for (int i = 0; i < documents.Count; i++)
            {
                var document = documents[i];
                if (document.Value == null ||
                    !CommonspolyRoomLifecycleRules.IsValidMemberUid(document.Key) ||
                    !seen.Add(document.Key))
                    return Reject("INVALID_PENDING_ACTION_DOCUMENT", out rejection);

                var fields = document.Value;
                if (!HasExactSchema(fields))
                    return Reject("INVALID_PENDING_ACTION_SCHEMA", out rejection);
                if (!(fields["processed"] is bool) ||
                    !(fields["targetRound"] is int) ||
                    !IsKnownActionType(fields["actionType"] as string) ||
                    (fields.ContainsKey("resultStatus") && !(fields["resultStatus"] is string)) ||
                    (fields.ContainsKey("resultCode") && !(fields["resultCode"] is string)))
                    return Reject("INVALID_PENDING_ACTION_FIELDS", out rejection);

                NetworkRoomAction action;
                try
                {
                    action = CommonspolyFirestoreWireMapper.FromActionFields(document.Key, fields);
                }
                catch (Exception exception)
                {
                    return Reject("PENDING_ACTION_MAPPING_FAILED: " + exception.Message, out rejection);
                }

                if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(action.ActionId) ||
                    !CommonspolyRoomLifecycleRules.IsValidMemberUid(action.Uid) ||
                    !CommonspolyRoomLifecycleRules.IsValidMemberUid(action.HostUid) ||
                    string.IsNullOrWhiteSpace(action.DisplayAlias) || action.DisplayAlias.Length > 32 ||
                    action.PayloadText == null ||
                    action.PayloadText.Length > CommonspolyFirestoreWireMapper.MaximumActionPayloadLength ||
                    !Enum.IsDefined(typeof(NetworkActionKind), action.Kind) ||
                    action.TargetRound < 1 || action.TargetRound > 20 ||
                    action.CreatedAtUnixMilliseconds <= 0 ||
                    (!action.Processed &&
                        (action.ResultStatus != NetworkActionResultStatus.Pending ||
                         !string.IsNullOrEmpty(action.ResultCode))) ||
                    (action.Processed &&
                        action.ResultStatus != NetworkActionResultStatus.Accepted &&
                        action.ResultStatus != NetworkActionResultStatus.Rejected))
                    return Reject("INVALID_PENDING_ACTION_VALUE", out rejection);

                if (!action.Processed)
                    actions.Add(action);
            }

            actions.Sort((left, right) =>
            {
                int byCreatedAt = left.CreatedAtUnixMilliseconds.CompareTo(right.CreatedAtUnixMilliseconds);
                return byCreatedAt != 0
                    ? byCreatedAt
                    : string.CompareOrdinal(left.ActionId, right.ActionId);
            });
            return true;
        }

        private static bool HasExactSchema(IDictionary<string, object> fields)
        {
            bool legacySchema = fields.Count == 8;
            bool receiptSchema = fields.Count == 10 &&
                fields.ContainsKey("resultStatus") &&
                fields.ContainsKey("resultCode");
            if (!legacySchema && !receiptSchema) return false;

            return fields.ContainsKey("uid") &&
                fields.ContainsKey("hostUid") &&
                fields.ContainsKey("displayAlias") &&
                fields.ContainsKey("actionType") &&
                fields.ContainsKey("payloadText") &&
                fields.ContainsKey("targetRound") &&
                fields.ContainsKey("processed") &&
                fields.ContainsKey("createdAt");
        }

        private static bool IsKnownActionType(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            Array values = Enum.GetValues(typeof(NetworkActionKind));
            for (int i = 0; i < values.Length; i++)
            {
                var kind = (NetworkActionKind)values.GetValue(i);
                if (CommonspolyFirestoreWireMapper.ActionKindToWire(kind) == value)
                    return true;
            }
            return false;
        }

        private static bool Reject(string reason, out string rejection)
        {
            rejection = reason;
            return false;
        }
    }
}
