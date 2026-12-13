using System;
using System.Collections.Generic;

namespace Commonspoly.Core.Networking
{
    /// <summary>
    /// Platform runner contract. CreateAction must transactionally read the room,
    /// verify that the action document does not exist, build the payload and create
    /// it. MarkActionProcessed must read room and action together and update only
    /// the completion fields: processed, resultStatus, and resultCode. Translate
    /// server timestamp markers to the SDK's FieldValue.ServerTimestamp. Firestore
    /// rules are the final authorization gate.
    /// </summary>
    public interface ICommonspolyFirestoreActionTransactionRunner
    {
        void CreateAction(
            string roomId,
            string actionId,
            TryBuildFirestoreActionCreate buildCreate,
            Action<bool, string> completed);

        void MarkActionProcessed(
            string roomId,
            string actionId,
            NetworkActionResultStatus resultStatus,
            string resultCode,
            TryBuildFirestoreActionCompletion buildCompletion,
            Action<bool, string> completed);

        void CommitAction(
            string roomId,
            string actionId,
            NetworkActionResultStatus resultStatus,
            string resultCode,
            NetworkGameSnapshot snapshot,
            IList<string> disconnectedUids,
            TryBuildFirestoreActionCommit buildCommit,
            Action<bool, string> completed);
    }

    /// <summary>
    /// Transaction coordinator for the host-authoritative Firestore action queue.
    /// The actual Firebase SDK adapter remains platform-specific.
    /// </summary>
    public sealed class CommonspolyFirestoreActionQueueService
    {
        private readonly ICommonspolyFirestoreActionTransactionRunner _runner;

        public CommonspolyFirestoreActionQueueService(
            ICommonspolyFirestoreActionTransactionRunner runner)
        {
            _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        }

        public void Submit(
            string roomId,
            string authenticatedUid,
            NetworkActionEnvelope action,
            Action<bool, string> completed)
        {
            if (!IsValidRequest(roomId, action?.ActionId, completed))
                return;

            try
            {
                _runner.CreateAction(roomId, action.ActionId,
                    (IDictionary<string, object> currentRoom, bool alreadyExists,
                        out IDictionary<string, object> createFields, out string rejection) =>
                    {
                        createFields = null;
                        NetworkRoomDescriptor room;
                        if (!TryReadRoom(roomId, currentRoom, out room, out rejection))
                            return false;

                        Dictionary<string, object> built;
                        if (!CommonspolyFirestoreActionMutations.TryBuildCreate(
                            room, action, authenticatedUid, alreadyExists, out built, out rejection))
                            return false;

                        createFields = built;
                        return true;
                    },
                    (success, error) => completed?.Invoke(success,
                        success ? null : (error ?? "ACTION_CREATE_REJECTED")));
            }
            catch (Exception exception)
            {
                completed(false, "FIRESTORE_ACTION_CREATE_FAILED: " + exception.Message);
            }
        }

        public void MarkProcessed(
            string roomId,
            string actionId,
            string authenticatedUid,
            NetworkActionResultStatus resultStatus,
            string resultCode,
            Action<bool, string> completed)
        {
            if (!IsValidRequest(roomId, actionId, completed))
                return;

            try
            {
                _runner.MarkActionProcessed(roomId, actionId, resultStatus, resultCode,
                    snapshot, disconnectedUids,
                    (IDictionary<string, object> currentRoom,
                        IDictionary<string, object> currentAction,
                        NetworkActionResultStatus completionStatus,
                        string completionCode,
                        out IDictionary<string, object> updateFields, out string rejection) =>
                    {
                        updateFields = null;
                        NetworkRoomDescriptor room;
                        if (!TryReadRoom(roomId, currentRoom, out room, out rejection))
                            return false;

                        Dictionary<string, object> built;
                        if (!CommonspolyFirestoreActionMutations.TryBuildMarkProcessed(
                            room, actionId, currentAction, authenticatedUid,
                            completionStatus, completionCode, out built, out rejection))
                            return false;

                        updateFields = built;
                        return true;
                    },
                    (success, error) => completed?.Invoke(success,
                        success ? null : (error ?? "ACTION_ACKNOWLEDGEMENT_REJECTED")));
            }
            catch (Exception exception)
            {
                completed(false, "FIRESTORE_ACTION_ACKNOWLEDGEMENT_FAILED: " + exception.Message);
            }
        }

        public void CommitProcessed(
            string roomId,
            string actionId,
            string authenticatedUid,
            NetworkActionResultStatus resultStatus,
            string resultCode,
            NetworkGameSnapshot snapshot,
            IList<string> disconnectedUids,
            Action<bool, string> completed)
        {
            if (!IsValidRequest(roomId, actionId, completed))
                return;

            try
            {
                _runner.CommitAction(roomId, actionId, resultStatus, resultCode,
                    snapshot, disconnectedUids,
                    (IDictionary<string, object> currentRoom,
                        IDictionary<string, object> currentAction,
                        NetworkActionResultStatus completionStatus,
                        string completionCode,
                        NetworkGameSnapshot committedSnapshot,
                        IList<string> nextDisconnectedUids,
                        out IDictionary<string, object> roomUpdateFields,
                        out IDictionary<string, object> actionUpdateFields,
                        out string rejection) =>
                    {
                        roomUpdateFields = null;
                        actionUpdateFields = null;
                        NetworkRoomDescriptor room;
                        if (!TryReadRoom(roomId, currentRoom, out room, out rejection))
                            return false;

                        Dictionary<string, object> receipt;
                        if (!CommonspolyFirestoreActionMutations.TryBuildMarkProcessed(
                            room, actionId, currentAction, authenticatedUid,
                            completionStatus, completionCode, out receipt, out rejection))
                            return false;

                        Dictionary<string, object> roomPatch = null;
                        if (committedSnapshot != null)
                        {
                            // A matching receipt plus the target version means a previous
                            // atomic commit succeeded but its client response was lost.
                            // If the receipt exists but the snapshot is still one version
                            // behind, this transaction repairs the legacy split-write gap.
                            if (receipt.Count == 0 &&
                                committedSnapshot.StateVersion == room.StateVersion)
                            {
                                roomPatch = new Dictionary<string, object>();
                            }
                            else if (!CommonspolyFirestoreRoomMutations.TryBuildSnapshotUpdate(
                                room, committedSnapshot, authenticatedUid,
                                out roomPatch, out rejection))
                            {
                                return false;
                            }
                        }

                        if (nextDisconnectedUids != null)
                        {
                            var unique = new HashSet<string>();
                            var safeDisconnected = new List<string>();
                            for (int i = 0; i < nextDisconnectedUids.Count; i++)
                            {
                                string uid = nextDisconnectedUids[i];
                                if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(uid) ||
                                    room.MemberUids == null || !room.MemberUids.Contains(uid) ||
                                    !unique.Add(uid))
                                {
                                    rejection = "INVALID_DISCONNECTED_MEMBER";
                                    return false;
                                }
                                safeDisconnected.Add(uid);
                            }
                            if (roomPatch == null)
                                roomPatch = new Dictionary<string, object>();
                            roomPatch["disconnectedUids"] = safeDisconnected;
                        }

                        actionUpdateFields = receipt;
                        roomUpdateFields = roomPatch;
                        return true;
                    },
                    (success, error) => completed?.Invoke(success,
                        success ? null : (error ?? "ACTION_COMMIT_REJECTED")));
            }
            catch (Exception exception)
            {
                completed(false, "FIRESTORE_ACTION_COMMIT_FAILED: " + exception.Message);
            }
        }

        private static bool IsValidRequest(
            string roomId,
            string actionId,
            Action<bool, string> completed)
        {
            if (completed == null) return false;
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(roomId))
            {
                completed(false, "INVALID_ROOM_ID");
                return false;
            }
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(actionId))
            {
                completed(false, "INVALID_ACTION_ID");
                return false;
            }
            return true;
        }

        private static bool TryReadRoom(
            string roomId,
            IDictionary<string, object> fields,
            out NetworkRoomDescriptor room,
            out string rejection)
        {
            room = null;
            rejection = null;
            if (fields == null)
            {
                rejection = "ROOM_DOCUMENT_MISSING";
                return false;
            }

            try
            {
                room = CommonspolyFirestoreWireMapper.FromRoomDescriptorFields(roomId, fields);
                if (room.MemberUids == null || room.Members == null ||
                    room.MemberUids.Count == 0 || room.MemberUids.Count != room.Members.Count ||
                    !room.MemberUids.Contains(room.HostUid))
                {
                    room = null;
                    rejection = "INVALID_ROOM_MEMBERSHIP";
                    return false;
                }
                return true;
            }
            catch (Exception exception)
            {
                room = null;
                rejection = "ROOM_DOCUMENT_INVALID: " + exception.Message;
                return false;
            }
        }
    }
}
