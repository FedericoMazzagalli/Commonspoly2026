#if COMMONSPOLY_FIREBASE_UNITY
using System;
using System.Collections.Generic;
using Firebase.Extensions;
using Firebase.Firestore;
using Commonspoly.Core.Networking;

namespace Commonspoly.Platforms.Firebase
{
    /// <summary>
    /// Owns one room-document listener. Every update emits the descriptor first
    /// and the gameplay snapshot second, preserving the session's room-before-
    /// snapshot invariant. Dispose the returned object when leaving the room.
    /// Firebase Unity Listen callbacks are delivered on the Unity main thread.
    /// </summary>
    public sealed class FirebaseFirestoreRoomSubscription : IDisposable
    {
        private readonly ListenerRegistration _listener;
        private readonly Action<NetworkRoomDescriptor> _roomReceived;
        private readonly Action<NetworkGameSnapshot> _snapshotReceived;
        private readonly Action<string> _error;
        private bool _disposed;

        public FirebaseFirestoreRoomSubscription(
            FirebaseFirestore firestore,
            string roomId,
            Action<NetworkRoomDescriptor> roomReceived,
            Action<NetworkGameSnapshot> snapshotReceived,
            Action<string> error)
        {
            if (firestore == null) throw new ArgumentNullException(nameof(firestore));
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(roomId))
                throw new ArgumentException("INVALID_ROOM_ID", nameof(roomId));
            _roomReceived = roomReceived ?? throw new ArgumentNullException(nameof(roomReceived));
            _snapshotReceived = snapshotReceived ?? throw new ArgumentNullException(nameof(snapshotReceived));
            _error = error;

            DocumentReference roomRef = firestore
                .Collection(CommonspolyFirestoreWireMapper.RoomsCollection)
                .Document(roomId);

            _listener = roomRef.Listen(snapshot =>
            {
                if (_disposed) return;
                if (snapshot == null || !snapshot.Exists)
                {
                    _error?.Invoke("ROOM_DOCUMENT_MISSING");
                    return;
                }

                try
                {
                    IDictionary<string, object> fields = FirebaseFirestoreValueConverter.FromFirestoreFields(snapshot.ToDictionary());
                    NetworkRoomDescriptor room =
                        CommonspolyFirestoreWireMapper.FromRoomDescriptorFields(roomId, fields);

                    // The authenticated transport validates membership and room ID
                    // before CommonspolyNetworkSession is allowed to apply snapshots.
                    _roomReceived(room);

                    if (!HasCompleteGameplaySnapshot(fields))
                        return;

                    NetworkGameSnapshot game =
                        CommonspolyFirestoreWireMapper.FromRoomSnapshotFields(roomId, fields);
                    if (game.StateVersion < 1 ||
                        game.TileStates == null ||
                        game.TileStates.Count != CommonspolySnapshotMapper.TileStateCount)
                    {
                        _error?.Invoke("INVALID_REALTIME_GAME_SNAPSHOT");
                        return;
                    }

                    _snapshotReceived(game);
                }
                catch (Exception exception)
                {
                    _error?.Invoke("ROOM_SNAPSHOT_MAPPING_FAILED: " + exception.Message);
                }
            });

            _listener.ListenerTask.ContinueWithOnMainThread(task =>
            {
                if (!_disposed && task.IsFaulted)
                    _error?.Invoke("ROOM_LISTENER_FAILED: " +
                        task.Exception?.GetBaseException().Message);
            });
        }

        private static bool HasCompleteGameplaySnapshot(IDictionary<string, object> fields)
        {
            return fields.ContainsKey("tileStates") &&
                   fields.ContainsKey("playersSummary") &&
                   fields.ContainsKey("speculatorsSummary") &&
                   fields.ContainsKey("stateVersion") &&
                   fields.ContainsKey("hostUid");
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _listener.Stop();
        }
    }

    /// <summary>
    /// Real-time listener matching the original web query: current host UID,
    /// processed == false, maximum 25 documents. The provider-neutral mapper
    /// validates and orders the received batch deterministically.
    /// </summary>
    public sealed class FirebaseFirestorePendingActionsSubscription : IDisposable
    {
        private readonly ListenerRegistration _listener;
        private readonly Action<IList<NetworkRoomAction>> _actionsReceived;
        private readonly Action<string> _error;
        private bool _disposed;

        public FirebaseFirestorePendingActionsSubscription(
            FirebaseFirestore firestore,
            string roomId,
            string currentHostUid,
            Action<IList<NetworkRoomAction>> actionsReceived,
            Action<string> error)
        {
            if (firestore == null) throw new ArgumentNullException(nameof(firestore));
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(roomId))
                throw new ArgumentException("INVALID_ROOM_ID", nameof(roomId));
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(currentHostUid))
                throw new ArgumentException("INVALID_HOST_UID", nameof(currentHostUid));
            _actionsReceived = actionsReceived ?? throw new ArgumentNullException(nameof(actionsReceived));
            _error = error;

            Query pending = firestore
                .Collection(CommonspolyFirestoreWireMapper.RoomsCollection)
                .Document(roomId)
                .Collection(CommonspolyFirestoreWireMapper.ActionsSubcollection)
                .WhereEqualTo("hostUid", currentHostUid)
                .WhereEqualTo("processed", false)
                .Limit(CommonspolyRoomLifecycleRules.MaximumPendingActions);

            _listener = pending.Listen(snapshot =>
            {
                if (_disposed) return;

                try
                {
                    var documents = new List<KeyValuePair<string, IDictionary<string, object>>>();
                    foreach (DocumentSnapshot document in snapshot.Documents)
                        documents.Add(new KeyValuePair<string, IDictionary<string, object>>(
                            document.Id, FirebaseFirestoreValueConverter.FromFirestoreFields(document.ToDictionary())));

                    IList<NetworkRoomAction> actions;
                    string rejection;
                    if (!CommonspolyFirestoreActionBatchMapper.TryMapPending(
                        documents, out actions, out rejection))
                    {
                        _error?.Invoke(rejection ?? "PENDING_ACTION_BATCH_INVALID");
                        return;
                    }

                    _actionsReceived(actions);
                }
                catch (Exception exception)
                {
                    _error?.Invoke("PENDING_ACTION_LISTENER_MAPPING_FAILED: " + exception.Message);
                }
            });

            _listener.ListenerTask.ContinueWithOnMainThread(task =>
            {
                if (!_disposed && task.IsFaulted)
                    _error?.Invoke("PENDING_ACTION_LISTENER_FAILED: " +
                        task.Exception?.GetBaseException().Message);
            });
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _listener.Stop();
        }
    }
}
#endif
