using System;
using System.Collections.Generic;

namespace Commonspoly.Core.Networking
{
    /// <summary>
    /// Builds one allowlisted patch from the fresh document read inside a
    /// Firestore transaction. Returning false must abort the transaction.
    /// </summary>
    public delegate bool TryBuildFirestoreRoomUpdate(
        IDictionary<string, object> currentRoomFields,
        out IDictionary<string, object> updateFields,
        out string rejection);

    /// <summary>
    /// Implement this with the platform Firestore SDK. The implementation must:
    /// 1) read rooms/{roomId} inside a transaction;
    /// 2) invoke the patch builder with those fresh fields;
    /// 3) abort without writing when the builder returns false;
    /// 4) recursively replace CommonspolyFirestoreServerTimestamp.Value with
    ///    the SDK's FieldValue.ServerTimestamp transform;
    /// 5) update only the returned keys in the same transaction, retrying on
    ///    contention according to the SDK's transaction semantics.
    /// The deployed firestore.rules remain the final authorization boundary.
    /// </summary>
    public interface ICommonspolyFirestoreRoomTransactionRunner
    {
        void RunRoomTransaction(
            string roomId,
            TryBuildFirestoreRoomUpdate buildUpdate,
            Action<bool, string> completed);
    }

    /// <summary>
    /// Orchestrates provider-neutral Firestore room transactions. This class
    /// deliberately does not include Firebase SDK code or privileged credentials.
    /// </summary>
    public sealed class CommonspolyFirestoreRoomTransactionService
    {
        private readonly ICommonspolyFirestoreRoomTransactionRunner _runner;

        public CommonspolyFirestoreRoomTransactionService(
            ICommonspolyFirestoreRoomTransactionRunner runner)
        {
            _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        }

        public void PublishSnapshot(
            string roomId,
            string authenticatedUid,
            NetworkGameSnapshot snapshot,
            Action<bool, string> completed)
        {
            Run(roomId, completed, (IDictionary<string, object> current, out IDictionary<string, object> patch, out string rejection) =>
            {
                NetworkRoomDescriptor room;
                if (!TryReadRoom(roomId, current, out room, out rejection))
                {
                    patch = null;
                    return false;
                }

                Dictionary<string, object> fields;
                if (!CommonspolyFirestoreRoomMutations.TryBuildSnapshotUpdate(
                    room, snapshot, authenticatedUid, out fields, out rejection))
                {
                    patch = null;
                    return false;
                }

                patch = fields;
                return true;
            });
        }

        public void ReconcileMemberPresence(
            string roomId,
            string authenticatedUid,
            NetworkGameSnapshot snapshot,
            IList<string> disconnectedUids,
            Action<bool, string> completed)
        {
            Run(roomId, completed, (IDictionary<string, object> current, out IDictionary<string, object> patch, out string rejection) =>
            {
                NetworkRoomDescriptor room;
                if (!TryReadRoom(roomId, current, out room, out rejection))
                {
                    patch = null;
                    return false;
                }

                Dictionary<string, object> fields;
                if (!CommonspolyFirestoreRoomMutations.TryBuildSnapshotUpdate(
                    room, snapshot, authenticatedUid, disconnectedUids,
                    out fields, out rejection))
                {
                    patch = null;
                    return false;
                }

                patch = fields;
                return true;
            });
        }

        public void LaunchRoom(
            string roomId,
            string authenticatedUid,
            NetworkGameSnapshot initialSnapshot,
            Action<bool, string> completed)
        {
            Run(roomId, completed, (IDictionary<string, object> current, out IDictionary<string, object> patch, out string rejection) =>
            {
                NetworkRoomDescriptor room;
                if (!TryReadRoom(roomId, current, out room, out rejection))
                {
                    patch = null;
                    return false;
                }

                Dictionary<string, object> fields;
                if (!CommonspolyFirestoreRoomMutations.TryBuildLaunchRoomUpdate(
                    room, initialSnapshot, authenticatedUid, out fields, out rejection))
                {
                    patch = null;
                    return false;
                }

                patch = fields;
                return true;
            });
        }

        public void SendHeartbeat(
            string roomId,
            string authenticatedUid,
            Action<bool, string> completed)
        {
            Run(roomId, completed, (IDictionary<string, object> current, out IDictionary<string, object> patch, out string rejection) =>
            {
                NetworkRoomDescriptor room;
                if (!TryReadRoom(roomId, current, out room, out rejection))
                {
                    patch = null;
                    return false;
                }

                Dictionary<string, object> fields;
                if (!CommonspolyFirestoreRoomMutations.TryBuildHeartbeatUpdate(
                    room, authenticatedUid, out fields, out rejection))
                {
                    patch = null;
                    return false;
                }

                patch = fields;
                return true;
            });
        }

        public void ClaimHost(
            string roomId,
            string authenticatedUid,
            Action<bool, string> completed)
        {
            Run(roomId, completed, (IDictionary<string, object> current, out IDictionary<string, object> patch, out string rejection) =>
            {
                NetworkRoomDescriptor room;
                if (!TryReadRoom(roomId, current, out room, out rejection))
                {
                    patch = null;
                    return false;
                }

                NetworkGameSnapshot snapshot;
                try
                {
                    snapshot = CommonspolyFirestoreWireMapper.FromRoomSnapshotFields(roomId, current);
                }
                catch (Exception exception)
                {
                    patch = null;
                    rejection = "ROOM_SNAPSHOT_INVALID: " + exception.Message;
                    return false;
                }

                Dictionary<string, object> fields;
                if (!CommonspolyFirestoreRoomMutations.TryBuildHostTakeoverUpdate(
                    room, snapshot, authenticatedUid, out fields, out rejection))
                {
                    patch = null;
                    return false;
                }

                // The candidate and snapshot were both derived from the same fresh
                // transaction read; the Firestore rules still decide heartbeat expiry.
                patch = fields;
                return true;
            });
        }

        private void Run(
            string roomId,
            Action<bool, string> completed,
            TryBuildFirestoreRoomUpdate buildUpdate)
        {
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(roomId))
            {
                completed?.Invoke(false, "INVALID_ROOM_ID");
                return;
            }

            try
            {
                _runner.RunRoomTransaction(roomId, buildUpdate, (success, error) =>
                {
                    completed?.Invoke(success, success ? null : (error ?? "FIRESTORE_TRANSACTION_REJECTED"));
                });
            }
            catch (Exception exception)
            {
                completed?.Invoke(false, "FIRESTORE_TRANSACTION_FAILED: " + exception.Message);
            }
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
