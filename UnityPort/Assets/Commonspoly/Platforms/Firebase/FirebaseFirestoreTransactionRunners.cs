#if COMMONSPOLY_FIREBASE_UNITY
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Extensions;
using Firebase.Firestore;
using Commonspoly.Core.Networking;

namespace Commonspoly.Platforms.Firebase
{
    /// <summary>
    /// Converts provider-neutral timestamp markers and nested dictionaries/lists
    /// into values accepted by the Firebase Unity Firestore serializer.
    /// </summary>
    internal static class FirebaseFirestoreValueConverter
    {
        public static Dictionary<string, object> ToFirestoreFields(
            IDictionary<string, object> fields)
        {
            if (fields == null) throw new ArgumentNullException(nameof(fields));
            var result = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> pair in fields)
                result.Add(pair.Key, ConvertValue(pair.Value));
            return result;
        }

        public static Dictionary<string, object> FromFirestoreFields(
            IDictionary<string, object> fields)
        {
            if (fields == null) throw new ArgumentNullException(nameof(fields));
            var result = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> pair in fields)
                result.Add(pair.Key, NormalizeReadValue(pair.Value));
            return result;
        }

        private static object ConvertValue(object value)
        {
            if (ReferenceEquals(value, CommonspolyFirestoreServerTimestamp.Value))
                return FieldValue.ServerTimestamp;

            var dictionary = value as IDictionary<string, object>;
            if (dictionary != null)
                return ToFirestoreFields(dictionary);

            var list = value as IList;
            if (list != null)
            {
                var converted = new List<object>(list.Count);
                for (int i = 0; i < list.Count; i++)
                    converted.Add(ConvertValue(list[i]));
                return converted;
            }

            return value;
        }

        private static object NormalizeReadValue(object value)
        {
            if (value is Timestamp)
                return ((Timestamp)value).ToDateTimeOffset();

            var dictionary = value as IDictionary<string, object>;
            if (dictionary != null)
                return FromFirestoreFields(dictionary);

            var list = value as IList;
            if (list != null)
            {
                var converted = new List<object>(list.Count);
                for (int i = 0; i < list.Count; i++)
                    converted.Add(NormalizeReadValue(list[i]));
                return converted;
            }

            return value;
        }
    }

    /// <summary>
    /// Firebase SDK implementation of the provider-neutral room transaction
    /// contract. The document is read inside RunTransactionAsync immediately
    /// before the builder creates an allowlisted patch.
    /// </summary>
    public sealed class FirebaseFirestoreRoomTransactionRunner :
        ICommonspolyFirestoreRoomTransactionRunner
    {
        private readonly FirebaseFirestore _firestore;

        public FirebaseFirestoreRoomTransactionRunner(FirebaseFirestore firestore = null)
        {
            _firestore = firestore ?? FirebaseFirestore.DefaultInstance;
        }

        public void RunRoomTransaction(
            string roomId,
            TryBuildFirestoreRoomUpdate buildUpdate,
            Action<bool, string> completed)
        {
            if (buildUpdate == null) throw new ArgumentNullException(nameof(buildUpdate));
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(roomId))
            {
                completed(false, "INVALID_ROOM_ID");
                return;
            }

            DocumentReference roomRef = _firestore
                .Collection(CommonspolyFirestoreWireMapper.RoomsCollection)
                .Document(roomId);

            Task task = _firestore.RunTransactionAsync(async transaction =>
            {
                DocumentSnapshot current = await transaction.GetSnapshotAsync(roomRef);
                IDictionary<string, object> currentFields =
                    current.Exists ? FirebaseFirestoreValueConverter.FromFirestoreFields(current.ToDictionary()) : null;

                IDictionary<string, object> patch;
                string rejection;
                if (!buildUpdate(currentFields, out patch, out rejection))
                    throw new InvalidOperationException(rejection ?? "ROOM_TRANSACTION_REJECTED");
                if (patch == null || patch.Count == 0)
                    throw new InvalidOperationException("EMPTY_ROOM_TRANSACTION_PATCH");

                transaction.Update(roomRef,
                    FirebaseFirestoreValueConverter.ToFirestoreFields(patch));
            });

            Complete(task, completed, "FIRESTORE_ROOM_TRANSACTION_FAILED");
        }

        private static void Complete(
            Task task, Action<bool, string> completed, string fallback)
        {
            task.ContinueWithOnMainThread(result =>
            {
                if (result.IsCanceled)
                    completed(false, fallback + ": CANCELLED");
                else if (result.IsFaulted)
                    completed(false, fallback + ": " +
                        result.Exception?.GetBaseException().Message);
                else
                    completed(true, null);
            });
        }
    }

    /// <summary>
    /// Firebase SDK implementation for action creation, receipt completion and
    /// atomic gameplay commits. Room/action documents are read before writes are
    /// staged; CommitAction updates the room snapshot and action receipt in the
    /// same Firestore transaction. Transaction retries re-run builders against
    /// fresh document data.
    /// </summary>
    public sealed class FirebaseFirestoreActionTransactionRunner :
        ICommonspolyFirestoreActionTransactionRunner
    {
        private readonly FirebaseFirestore _firestore;

        public FirebaseFirestoreActionTransactionRunner(FirebaseFirestore firestore = null)
        {
            _firestore = firestore ?? FirebaseFirestore.DefaultInstance;
        }

        public void CreateAction(
            string roomId,
            string actionId,
            TryBuildFirestoreActionCreate buildCreate,
            Action<bool, string> completed)
        {
            if (buildCreate == null) throw new ArgumentNullException(nameof(buildCreate));
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            DocumentReference roomRef;
            DocumentReference actionRef;
            if (!TryGetReferences(roomId, actionId, completed, out roomRef, out actionRef))
                return;

            Task task = _firestore.RunTransactionAsync(async transaction =>
            {
                DocumentSnapshot roomSnapshot = await transaction.GetSnapshotAsync(roomRef);
                DocumentSnapshot actionSnapshot = await transaction.GetSnapshotAsync(actionRef);

                IDictionary<string, object> roomFields =
                    roomSnapshot.Exists ? FirebaseFirestoreValueConverter.FromFirestoreFields(roomSnapshot.ToDictionary()) : null;
                IDictionary<string, object> createFields;
                string rejection;
                if (!buildCreate(roomFields, actionSnapshot.Exists,
                    out createFields, out rejection))
                    throw new InvalidOperationException(rejection ?? "ACTION_CREATE_REJECTED");
                if (createFields == null || createFields.Count == 0)
                    throw new InvalidOperationException("EMPTY_ACTION_CREATE");

                transaction.Set(actionRef,
                    FirebaseFirestoreValueConverter.ToFirestoreFields(createFields),
                    null);
            });

            Complete(task, completed, "FIRESTORE_ACTION_CREATE_FAILED");
        }

        public void MarkActionProcessed(
            string roomId,
            string actionId,
            NetworkActionResultStatus resultStatus,
            string resultCode,
            TryBuildFirestoreActionCompletion buildCompletion,
            Action<bool, string> completed)
        {
            if (buildCompletion == null) throw new ArgumentNullException(nameof(buildCompletion));
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            DocumentReference roomRef;
            DocumentReference actionRef;
            if (!TryGetReferences(roomId, actionId, completed, out roomRef, out actionRef))
                return;

            Task task = _firestore.RunTransactionAsync(async transaction =>
            {
                DocumentSnapshot roomSnapshot = await transaction.GetSnapshotAsync(roomRef);
                DocumentSnapshot actionSnapshot = await transaction.GetSnapshotAsync(actionRef);

                IDictionary<string, object> roomFields =
                    roomSnapshot.Exists ? FirebaseFirestoreValueConverter.FromFirestoreFields(roomSnapshot.ToDictionary()) : null;
                IDictionary<string, object> actionFields =
                    actionSnapshot.Exists ? FirebaseFirestoreValueConverter.FromFirestoreFields(actionSnapshot.ToDictionary()) : null;

                IDictionary<string, object> updateFields;
                string rejection;
                if (!buildCompletion(roomFields, actionFields, resultStatus, resultCode,
                    out updateFields, out rejection))
                    throw new InvalidOperationException(rejection ?? "ACTION_ACKNOWLEDGEMENT_REJECTED");
                // An empty patch means the exact requested receipt was already
                // committed by a previous transaction whose response was lost.
                // The fresh transactional read makes this an idempotent success.
                if (updateFields != null && updateFields.Count > 0)
                    transaction.Update(actionRef,
                        FirebaseFirestoreValueConverter.ToFirestoreFields(updateFields));
            });

            Complete(task, completed, "FIRESTORE_ACTION_ACKNOWLEDGEMENT_FAILED");
        }

        public void CommitAction(
            string roomId,
            string actionId,
            NetworkActionResultStatus resultStatus,
            string resultCode,
            NetworkGameSnapshot snapshot,
            IList<string> disconnectedUids,
            TryBuildFirestoreActionCommit buildCommit,
            Action<bool, string> completed)
        {
            if (buildCommit == null) throw new ArgumentNullException(nameof(buildCommit));
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            DocumentReference roomRef;
            DocumentReference actionRef;
            if (!TryGetReferences(roomId, actionId, completed, out roomRef, out actionRef))
                return;

            Task task = _firestore.RunTransactionAsync(async transaction =>
            {
                // Firestore requires all transactional reads to finish before the first write.
                DocumentSnapshot roomSnapshot = await transaction.GetSnapshotAsync(roomRef);
                DocumentSnapshot actionSnapshot = await transaction.GetSnapshotAsync(actionRef);

                IDictionary<string, object> roomFields =
                    roomSnapshot.Exists ? FirebaseFirestoreValueConverter.FromFirestoreFields(roomSnapshot.ToDictionary()) : null;
                IDictionary<string, object> actionFields =
                    actionSnapshot.Exists ? FirebaseFirestoreValueConverter.FromFirestoreFields(actionSnapshot.ToDictionary()) : null;

                IDictionary<string, object> roomUpdateFields;
                IDictionary<string, object> actionUpdateFields;
                string rejection;
                if (!buildCommit(roomFields, actionFields, resultStatus, resultCode,
                    snapshot, disconnectedUids,
                    out roomUpdateFields, out actionUpdateFields, out rejection))
                    throw new InvalidOperationException(rejection ?? "ACTION_COMMIT_REJECTED");

                if (roomUpdateFields != null && roomUpdateFields.Count > 0)
                    transaction.Update(roomRef,
                        FirebaseFirestoreValueConverter.ToFirestoreFields(roomUpdateFields));
                if (actionUpdateFields != null && actionUpdateFields.Count > 0)
                    transaction.Update(actionRef,
                        FirebaseFirestoreValueConverter.ToFirestoreFields(actionUpdateFields));
            });

            Complete(task, completed, "FIRESTORE_ACTION_COMMIT_FAILED");
        }

        private bool TryGetReferences(
            string roomId,
            string actionId,
            Action<bool, string> completed,
            out DocumentReference roomRef,
            out DocumentReference actionRef)
        {
            roomRef = null;
            actionRef = null;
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

            roomRef = _firestore.Collection(CommonspolyFirestoreWireMapper.RoomsCollection)
                .Document(roomId);
            actionRef = roomRef.Collection(CommonspolyFirestoreWireMapper.ActionsSubcollection)
                .Document(actionId);
            return true;
        }

        private static void Complete(
            Task task, Action<bool, string> completed, string fallback)
        {
            task.ContinueWithOnMainThread(result =>
            {
                if (result.IsCanceled)
                    completed(false, fallback + ": CANCELLED");
                else if (result.IsFaulted)
                    completed(false, fallback + ": " +
                        result.Exception?.GetBaseException().Message);
                else
                    completed(true, null);
            });
        }
    }
}
#endif
