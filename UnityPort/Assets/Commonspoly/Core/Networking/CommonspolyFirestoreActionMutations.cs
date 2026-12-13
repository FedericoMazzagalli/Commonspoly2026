using System;
using System.Collections.Generic;

namespace Commonspoly.Core.Networking
{
    public delegate bool TryBuildFirestoreActionCreate(
        IDictionary<string, object> currentRoomFields,
        bool actionDocumentAlreadyExists,
        out IDictionary<string, object> createFields,
        out string rejection);

    public delegate bool TryBuildFirestoreActionCompletion(
        IDictionary<string, object> currentRoomFields,
        IDictionary<string, object> currentActionFields,
        NetworkActionResultStatus resultStatus,
        string resultCode,
        out IDictionary<string, object> updateFields,
        out string rejection);

    public delegate bool TryBuildFirestoreActionCommit(
        IDictionary<string, object> currentRoomFields,
        IDictionary<string, object> currentActionFields,
        NetworkActionResultStatus resultStatus,
        string resultCode,
        NetworkGameSnapshot snapshot,
        IList<string> disconnectedUids,
        out IDictionary<string, object> roomUpdateFields,
        out IDictionary<string, object> actionUpdateFields,
        out string rejection);

    /// <summary>
    /// Builds the exact allowlisted mutations used by Firestore's action
    /// subcollection. The concrete runner must enforce document existence and
    /// apply completion patches transactionally against fresh room/action data;
    /// the original action payload remains immutable.
    /// </summary>
    public static class CommonspolyFirestoreActionMutations
    {
        public static bool TryBuildCreate(
            NetworkRoomDescriptor room,
            NetworkActionEnvelope action,
            string authenticatedUid,
            bool actionDocumentAlreadyExists,
            out Dictionary<string, object> fields,
            out string rejection)
        {
            fields = null;
            rejection = null;

            if (actionDocumentAlreadyExists)
                return Reject("ACTION_ALREADY_EXISTS", out rejection);
            if (room == null)
                return Reject("ROOM_DESCRIPTOR_MISSING", out rejection);
            if (room.Status != NetworkRoomStatus.Playing)
                return Reject("ROOM_NOT_PLAYING", out rejection);
            if (!ValidateMembership(room, out rejection))
                return false;
            if (action == null)
                return Reject("ACTION_MISSING", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(authenticatedUid) ||
                authenticatedUid != action.Uid ||
                !room.MemberUids.Contains(authenticatedUid))
                return Reject("ACTION_UID_MUST_BE_ROOM_MEMBER", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(action.ActionId))
                return Reject("INVALID_ACTION_ID", out rejection);
            if (action.RoomId != room.RoomId)
                return Reject("ACTION_ROOM_MISMATCH", out rejection);
            if (action.HostUid != room.HostUid)
                return Reject("ACTION_HOST_EPOCH_MISMATCH", out rejection);
            if (action.TargetRound != room.Round)
                return Reject("ACTION_ROUND_MISMATCH", out rejection);
            if (!Enum.IsDefined(typeof(NetworkActionKind), action.Kind))
                return Reject("INVALID_ACTION_TYPE", out rejection);
            if (string.IsNullOrWhiteSpace(action.DisplayAlias) || action.DisplayAlias.Length > 32 ||
                action.PayloadJson == null ||
                action.PayloadJson.Length > CommonspolyFirestoreWireMapper.MaximumActionPayloadLength)
                return Reject("INVALID_ACTION_PAYLOAD", out rejection);

            NetworkMemberInfo sender = null;
            for (int i = 0; i < room.Members.Count; i++)
            {
                if (room.Members[i].Uid == authenticatedUid)
                {
                    sender = room.Members[i];
                    break;
                }
            }
            if (sender == null || sender.DisplayAlias != action.DisplayAlias)
                return Reject("DISPLAY_ALIAS_MISMATCH", out rejection);

            try
            {
                fields = CommonspolyFirestoreWireMapper.ToActionFields(action);
                fields["createdAt"] = CommonspolyFirestoreServerTimestamp.Value;
                return true;
            }
            catch (Exception exception)
            {
                fields = null;
                return Reject("ACTION_MAPPING_FAILED: " + exception.Message, out rejection);
            }
        }

        public static bool TryBuildMarkProcessed(
            NetworkRoomDescriptor room,
            string actionId,
            IDictionary<string, object> actionFields,
            string authenticatedUid,
            NetworkActionResultStatus resultStatus,
            string resultCode,
            out Dictionary<string, object> fields,
            out string rejection)
        {
            fields = null;
            rejection = null;

            if (room == null)
                return Reject("ROOM_DESCRIPTOR_MISSING", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(authenticatedUid) ||
                room.HostUid != authenticatedUid)
                return Reject("HOST_ONLY", out rejection);
            if (!ValidateMembership(room, out rejection))
                return false;
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(actionId))
                return Reject("INVALID_ACTION_ID", out rejection);
            if (actionFields == null)
                return Reject("ACTION_DOCUMENT_MISSING", out rejection);
            if (!HasExactActionSchema(actionFields))
                return Reject("INVALID_ACTION_DOCUMENT_SCHEMA", out rejection);

            string uid = actionFields["uid"] as string;
            string hostUid = actionFields["hostUid"] as string;
            string displayAlias = actionFields["displayAlias"] as string;
            string actionType = actionFields["actionType"] as string;
            string payloadText = actionFields["payloadText"] as string;
            object rawRound = actionFields["targetRound"];
            object rawProcessed = actionFields["processed"];
            string currentResultStatus = actionFields.ContainsKey("resultStatus")
                ? actionFields["resultStatus"] as string : "PENDING";
            string currentResultCode = actionFields.ContainsKey("resultCode")
                ? actionFields["resultCode"] as string : string.Empty;

            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(uid) ||
                !CommonspolyRoomLifecycleRules.IsValidMemberUid(hostUid) ||
                string.IsNullOrWhiteSpace(displayAlias) || displayAlias.Length > 32 ||
                !IsKnownActionType(actionType) || payloadText == null ||
                payloadText.Length > CommonspolyFirestoreWireMapper.MaximumActionPayloadLength ||
                !(rawRound is int) || (int)rawRound < 1 || (int)rawRound > 20 ||
                !(rawProcessed is bool))
                return Reject("INVALID_ACTION_DOCUMENT", out rejection);
            if (resultStatus != NetworkActionResultStatus.Accepted &&
                resultStatus != NetworkActionResultStatus.Rejected)
                return Reject("INVALID_ACTION_RESULT_STATUS", out rejection);

            string safeResultCode = NormalizeActionResultCode(resultCode, resultStatus);
            string expectedResultStatus =
                CommonspolyFirestoreWireMapper.ActionResultStatusToWire(resultStatus);
            if ((bool)rawProcessed)
            {
                // Firestore may commit the write even when the client loses the
                // transaction response. Treat an identical persisted receipt as
                // successful replay; a conflicting receipt remains terminally rejected.
                if (currentResultStatus == expectedResultStatus &&
                    currentResultCode == safeResultCode)
                {
                    fields = new Dictionary<string, object>();
                    return true;
                }
                return Reject("ACTION_ALREADY_PROCESSED", out rejection);
            }

            if (currentResultStatus != "PENDING" || currentResultCode != string.Empty)
                return Reject("INVALID_ACTION_DOCUMENT", out rejection);

            // The current host may acknowledge an old-epoch or old-round intent
            // to drain a queue after migration/turn advancement. The result is
            // visible only to the authenticated action owner via a document listener.
            fields = new Dictionary<string, object>
            {
                { "processed", true },
                { "resultStatus", CommonspolyFirestoreWireMapper.ActionResultStatusToWire(resultStatus) },
                { "resultCode", safeResultCode }
            };
            return true;
        }

        private static bool HasExactActionSchema(IDictionary<string, object> fields)
        {
            bool legacySchema = fields.Count == 8;
            bool receiptSchema = fields.Count == 10 &&
                fields.ContainsKey("resultStatus") &&
                fields.ContainsKey("resultCode");
            if (!legacySchema && !receiptSchema)
                return false;

            return fields.ContainsKey("uid") &&
                   fields.ContainsKey("hostUid") &&
                   fields.ContainsKey("displayAlias") &&
                   fields.ContainsKey("actionType") &&
                   fields.ContainsKey("payloadText") &&
                   fields.ContainsKey("targetRound") &&
                   fields.ContainsKey("processed") &&
                   fields.ContainsKey("createdAt");
        }

        private static string NormalizeActionResultCode(
            string value, NetworkActionResultStatus status)
        {
            string token = string.IsNullOrWhiteSpace(value)
                ? (status == NetworkActionResultStatus.Accepted ? "OK" : "ACTION_REJECTED")
                : value.Split(':')[0].Trim().ToUpperInvariant();
            if (token.Length == 0)
                token = status == NetworkActionResultStatus.Accepted ? "OK" : "ACTION_REJECTED";

            char[] safe = token.ToCharArray();
            int length = Math.Min(safe.Length, 80);
            for (int i = 0; i < length; i++)
            {
                char ch = safe[i];
                if (!((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') ||
                    ch == '_' || ch == '-' ))
                    safe[i] = '_';
            }
            return new string(safe, 0, length);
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

        private static bool ValidateMembership(NetworkRoomDescriptor room, out string rejection)
        {
            rejection = null;
            if (room.MemberUids == null || room.Members == null ||
                room.MemberUids.Count < 1 ||
                room.MemberUids.Count > CommonspolyRoomLifecycleRules.MaximumMembers ||
                room.MemberUids.Count != room.Members.Count ||
                !room.MemberUids.Contains(room.HostUid))
                return Reject("INVALID_ROOM_MEMBERSHIP", out rejection);

            var unique = new HashSet<string>();
            for (int i = 0; i < room.MemberUids.Count; i++)
            {
                var uid = room.MemberUids[i];
                var member = room.Members[i];
                if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(uid) ||
                    !unique.Add(uid) || member == null || member.Uid != uid)
                    return Reject("ROOM_MEMBER_ORDER_MISMATCH", out rejection);
            }
            return true;
        }

        private static bool Reject(string reason, out string rejection)
        {
            rejection = reason;
            return false;
        }
    }
}
