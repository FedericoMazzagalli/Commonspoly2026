#if COMMONSPOLY_FIREBASE_UNITY
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Extensions;
using Firebase.Firestore;
using Commonspoly.Core.Data;
using Commonspoly.Core.Networking;

namespace Commonspoly.Platforms.Firebase
{
    /// <summary>
    /// Concrete Firebase Unity implementation of the room gateway. It joins the
    /// provider-neutral room/session contracts to Auth, Firestore transactions,
    /// and realtime listeners while leaving game rules in the core assembly.
    ///
    /// Create this only after FirebaseUnityBootstrap.CheckDependencies succeeds.
    /// </summary>
    public sealed class FirebaseFirestoreRoomGateway :
        ICommonspolyRoomGateway, ICommonspolyRoomLaunchGateway,
        ICommonspolyActionResultGateway, ICommonspolyActionCompletionGateway,
        ICommonspolyActionCommitGateway, ICommonspolyMemberPresenceGateway,
        ICommonspolyPresenceReconciliationGateway, IDisposable
    {
        private delegate bool TryBuildRoomPatch(
            NetworkRoomDescriptor room,
            out Dictionary<string, object> patch,
            out string rejection);

        private readonly FirebaseAuth _auth;
        private readonly FirebaseFirestore _firestore;
        private readonly CommonspolyFirestoreRoomTransactionService _roomTransactions;
        private readonly CommonspolyFirestoreActionQueueService _actionQueue;

        private NetworkAuthIdentity _identity;
        private string _activeRoomId;
        private NetworkRoomDescriptor _currentRoom;
        private FirebaseFirestoreRoomSubscription _roomSubscription;
        private FirebaseFirestorePendingActionsSubscription _pendingActionsSubscription;
        private FirebaseFirestoreMemberPresenceSubscription _memberPresenceSubscription;
        private string _memberPresenceRoomId;
        private string _presenceSubscriptionRoomId;
        private string _presenceSubscriptionMemberKey;
        private Action<IList<NetworkRoomAction>> _pendingActionsCallback;
        private string _pendingActionsHostUid;
        private readonly Dictionary<string, FirebaseFirestoreActionResultSubscription>
            _actionResultSubscriptions =
                new Dictionary<string, FirebaseFirestoreActionResultSubscription>();
        private int _roomOperationVersion;
        private int _lastDeliveredSnapshotVersion;
        private NetworkConnectionState _connectionState = NetworkConnectionState.Disconnected;
        private bool _disposed;

        public event Action<NetworkGameSnapshot> SnapshotReceived;
        public event Action<NetworkRoomDescriptor> RoomJoined;
        public event Action<NetworkConnectionState> ConnectionStateChanged;
        public event Action<NetworkActionResult> ActionResultReceived;
        public event Action<IList<NetworkMemberPresence>> MemberPresenceReceived;

        public string LastError { get; private set; }

        /// <summary>
        /// Optional lobby defaults. A caller may set these before JoinRoom;
        /// UpdateMemberSelection can replace the provisional character later.
        /// </summary>
        public string DefaultDisplayAlias { get; set; }
        public string PreferredCharacterId { get; set; } = "carolina";

        public FirebaseFirestoreRoomGateway(
            FirebaseAuth auth = null,
            FirebaseFirestore firestore = null)
        {
            _auth = auth ?? FirebaseAuth.DefaultInstance;
            _firestore = firestore ?? FirebaseFirestore.DefaultInstance;

            var roomRunner = new FirebaseFirestoreRoomTransactionRunner(_firestore);
            var actionRunner = new FirebaseFirestoreActionTransactionRunner(_firestore);
            _roomTransactions = new CommonspolyFirestoreRoomTransactionService(roomRunner);
            _actionQueue = new CommonspolyFirestoreActionQueueService(actionRunner);
        }

        public void Connect(NetworkAuthIdentity identity)
        {
            ThrowIfDisposed();
            LastError = null;
            SetConnectionState(NetworkConnectionState.Connecting);

            FirebaseUser user = _auth.CurrentUser;
            if (identity == null || user == null ||
                user.UserId != identity.Uid || !user.IsEmailVerified ||
                !identity.EmailVerified || string.IsNullOrWhiteSpace(identity.IdToken))
            {
                Fail("FIREBASE_AUTH_IDENTITY_MISMATCH");
                return;
            }

            _identity = identity;
            SetConnectionState(NetworkConnectionState.Connected);
        }

        public void CreateRoom(NetworkRoomDescriptor room)
        {
            RequireAuthenticated();
            if (room == null) throw new ArgumentNullException(nameof(room));
            if (room.HostUid != _identity.Uid)
                throw new InvalidOperationException("ROOM_HOST_MUST_MATCH_AUTH_UID");
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(room.RoomId))
                throw new ArgumentException("INVALID_ROOM_ID", nameof(room));

            Dictionary<string, object> fields;
            string rejection;
            if (!CommonspolyFirestoreRoomProvisioning.TryBuildWaitingRoomDocument(
                room, CreateDeterministicSeed(room.RoomId), out fields, out rejection))
            {
                LastError = rejection;
                throw new InvalidOperationException(rejection);
            }

            StopRoomListeners();
            _activeRoomId = room.RoomId;
            int operation = ++_roomOperationVersion;
            DocumentReference roomRef = RoomReference(room.RoomId);

            try
            {
                Dictionary<string, object> firestoreFields =
                    FirebaseFirestoreValueConverter.ToFirestoreFields(fields);
                Task<bool> write = _firestore.RunTransactionAsync(async transaction =>
                {
                    DocumentSnapshot existing = await transaction.GetSnapshotAsync(roomRef);
                    if (existing.Exists)
                        throw new InvalidOperationException("ROOM_ALREADY_EXISTS");

                    transaction.Set(roomRef, firestoreFields, null);
                    return true;
                });
                write.ContinueWithOnMainThread(task =>
                {
                    if (_disposed || operation != _roomOperationVersion) return;
                    if (!CompleteOperation(task, "FIRESTORE_CREATE_ROOM_FAILED"))
                    {
                        _activeRoomId = null;
                        _currentRoom = null;
                        return;
                    }
                    StartRoomSubscription(room.RoomId);
                });
            }
            catch (Exception exception)
            {
                _activeRoomId = null;
                _currentRoom = null;
                Fail("FIRESTORE_CREATE_ROOM_FAILED: " + exception.Message);
            }
        }

        public void JoinRoom(string roomId)
        {
            RequireAuthenticated();
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(roomId))
                throw new ArgumentException("INVALID_ROOM_ID", nameof(roomId));

            StopRoomListeners();
            _activeRoomId = roomId;
            int operation = ++_roomOperationVersion;
            DocumentReference roomRef = RoomReference(roomId);

            try
            {
                Task<bool> task = _firestore.RunTransactionAsync(async transaction =>
                {
                    DocumentSnapshot snapshot = await transaction.GetSnapshotAsync(roomRef);
                    if (!snapshot.Exists)
                        throw new InvalidOperationException("ROOM_NOT_FOUND");

                    IDictionary<string, object> raw =
                        FirebaseFirestoreValueConverter.FromFirestoreFields(snapshot.ToDictionary());
                    NetworkRoomDescriptor room = ReadValidRoom(roomId, raw);

                    // A reconnecting member does not add a duplicate membership entry.
                    if (room.MemberUids.Contains(_identity.Uid))
                        return true;

                    string characterId = ChooseFreeCharacter(room,
                        PreferredCharacterId);
                    Dictionary<string, object> patch;
                    string rejection;
                    if (!CommonspolyFirestoreRoomMutations.TryBuildJoinUpdate(
                        room, _identity.Uid, ResolveDisplayAlias(), characterId,
                        out patch, out rejection))
                        throw new InvalidOperationException(rejection ?? "ROOM_JOIN_REJECTED");

                    transaction.Update(roomRef,
                        FirebaseFirestoreValueConverter.ToFirestoreFields(patch));
                    return true;
                });

                task.ContinueWithOnMainThread(completed =>
                {
                    if (_disposed || operation != _roomOperationVersion) return;
                    if (!CompleteOperation(completed, "FIRESTORE_JOIN_ROOM_FAILED"))
                    {
                        _activeRoomId = null;
                        _currentRoom = null;
                        return;
                    }
                    StartRoomSubscription(roomId);
                });
            }
            catch (Exception exception)
            {
                _activeRoomId = null;
                _currentRoom = null;
                Fail("FIRESTORE_JOIN_ROOM_FAILED: " + exception.Message);
            }
        }

        public void JoinRoomByCode(string roomCode)
        {
            RequireAuthenticated();
            string normalized = CommonspolyRoomLifecycleRules.NormalizeRoomCode(roomCode);
            if (!CommonspolyRoomLifecycleRules.IsValidRoomCode(normalized))
                throw new ArgumentException("INVALID_ROOM_CODE", nameof(roomCode));
            JoinRoom("room_" + normalized);
        }

        public void UpdateMemberSelection(string uid, string characterId, bool ready)
        {
            RequireRoom();
            if (uid != _identity.Uid)
                throw new InvalidOperationException("MEMBER_SELECTION_UID_MUST_MATCH_AUTH_UID");

            TransactRoom(_activeRoomId,
                (NetworkRoomDescriptor room, out Dictionary<string, object> patch, out string rejection) =>
                    CommonspolyFirestoreRoomMutations.TryBuildMemberSelectionUpdate(
                        room, uid, characterId, ready, out patch, out rejection),
                "FIRESTORE_MEMBER_SELECTION_FAILED");
        }

        public void LaunchRoom(
            NetworkGameSnapshot initialSnapshot,
            Action<bool, string> completed)
        {
            RequireRoom();
            if (initialSnapshot == null)
                throw new ArgumentNullException(nameof(initialSnapshot));
            if (initialSnapshot.RoomId != _activeRoomId ||
                initialSnapshot.HostUid != _identity.Uid ||
                initialSnapshot.Status != NetworkRoomStatus.Playing)
                throw new InvalidOperationException("INVALID_ROOM_LAUNCH_SNAPSHOT");

            _roomTransactions.LaunchRoom(
                _activeRoomId,
                _identity.Uid,
                initialSnapshot,
                (success, error) =>
                {
                    RecordOperation(success, error, "FIRESTORE_ROOM_LAUNCH_FAILED");
                    completed?.Invoke(success, success ? null : LastError);
                });
        }

        public void PublishSnapshot(NetworkGameSnapshot snapshot)
        {
            RequireRoom();
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            _roomTransactions.PublishSnapshot(_activeRoomId, _identity.Uid, snapshot,
                (success, error) => RecordOperation(success, error, "FIRESTORE_SNAPSHOT_PUBLISH_FAILED"));
        }

        public void SendAction(NetworkActionEnvelope action)
        {
            RequireRoom();
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (action.RoomId != _activeRoomId || action.Uid != _identity.Uid)
                throw new InvalidOperationException("ACTION_AUTHORITY_MISMATCH");

            string roomId = _activeRoomId;
            _actionQueue.Submit(roomId, _identity.Uid, action,
                (success, error) =>
                {
                    RecordOperation(success, error, "FIRESTORE_ACTION_SUBMIT_FAILED");
                    if (!success)
                    {
                        PublishActionResult(new NetworkActionResult
                        {
                            RoomId = action.RoomId,
                            ActionId = action.ActionId,
                            Uid = action.Uid,
                            Status = NetworkActionResultStatus.Rejected,
                            Code = NormalizeActionResultError(error)
                        });
                        return;
                    }

                    // The transactional create has committed and the action now
                    // exists. Start the owner-only listener after that point, not
                    // before, so Firestore never has to authorize a read of a
                    // missing action document.
                    if (!_disposed && _activeRoomId == roomId &&
                        _identity != null && _identity.Uid == action.Uid)
                    {
                        WatchOwnActionResult(roomId, action.ActionId, _identity.Uid);
                    }
                });
        }

        public void SendHostHeartbeat(string roomId, string hostUid)
        {
            RequireRoom();
            if (roomId != _activeRoomId || hostUid != _identity.Uid)
                throw new InvalidOperationException("HEARTBEAT_AUTHORITY_MISMATCH");

            _roomTransactions.SendHeartbeat(roomId, _identity.Uid,
                (success, error) => RecordOperation(success, error, "FIRESTORE_HEARTBEAT_FAILED"));
        }

        public void ClaimHost(string roomId, string candidateUid)
        {
            RequireRoom();
            if (roomId != _activeRoomId || candidateUid != _identity.Uid)
                throw new InvalidOperationException("HOST_CLAIM_AUTHORITY_MISMATCH");

            _roomTransactions.ClaimHost(roomId, _identity.Uid,
                (success, error) => RecordOperation(success, error, "FIRESTORE_HOST_CLAIM_FAILED"));
        }

        public void FetchPublicWaitingRooms(
            int maxRows,
            Action<IList<NetworkRoomDescriptor>> completed)
        {
            RequireAuthenticated();
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            if (maxRows < 1 || maxRows > 25)
                throw new ArgumentOutOfRangeException(nameof(maxRows));

            try
            {
                Query query = _firestore.Collection(CommonspolyFirestoreWireMapper.RoomsCollection)
                    .WhereEqualTo("isPublic", true)
                    .WhereEqualTo("status", "WAITING")
                    .Limit(maxRows);

                query.GetSnapshotAsync().ContinueWithOnMainThread(task =>
                {
                    if (task.IsCanceled)
                    {
                        LastError = "FIRESTORE_WAITING_ROOMS_CANCELLED";
                        completed(new List<NetworkRoomDescriptor>());
                        return;
                    }
                    if (task.IsFaulted)
                    {
                        LastError = "FIRESTORE_WAITING_ROOMS_FAILED: " +
                            task.Exception?.GetBaseException().Message;
                        completed(new List<NetworkRoomDescriptor>());
                        return;
                    }

                    try
                    {
                        var rooms = new List<NetworkRoomDescriptor>();
                        foreach (DocumentSnapshot document in task.Result.Documents)
                        {
                            if (!document.Exists) continue;
                            var fields = FirebaseFirestoreValueConverter
                                .FromFirestoreFields(document.ToDictionary());
                            NetworkRoomDescriptor room =
                                ReadValidRoom(document.Id, fields);
                            if (room.IsPublic && room.Status == NetworkRoomStatus.Waiting)
                                rooms.Add(room);
                        }

                        rooms.Sort((left, right) =>
                            right.UpdatedAtUnixMilliseconds.CompareTo(left.UpdatedAtUnixMilliseconds));
                        LastError = null;
                        completed(rooms);
                    }
                    catch (Exception exception)
                    {
                        LastError = "WAITING_ROOM_MAPPING_FAILED: " + exception.Message;
                        completed(new List<NetworkRoomDescriptor>());
                    }
                });
            }
            catch (Exception exception)
            {
                LastError = "FIRESTORE_WAITING_ROOMS_FAILED: " + exception.Message;
                completed(new List<NetworkRoomDescriptor>());
            }
        }

        public void SubscribeToPendingActions(
            Action<IList<NetworkRoomAction>> onActions)
        {
            RequireRoom();
            _pendingActionsCallback = onActions ??
                throw new ArgumentNullException(nameof(onActions));
            RefreshPendingActionsSubscription();
        }

        public void MarkActionProcessed(string roomId, string actionId)
        {
            MarkActionProcessed(
                roomId, actionId, NetworkActionResultStatus.Accepted, "OK");
        }

        public void MarkActionProcessed(
            string roomId, string actionId,
            NetworkActionResultStatus resultStatus, string resultCode,
            Action<bool, string> completed)
        {
            RequireRoom();
            if (roomId != _activeRoomId)
                throw new InvalidOperationException("ACTION_RESULT_ROOM_MISMATCH");
            _actionQueue.MarkProcessed(_activeRoomId, actionId, _identity.Uid,
                resultStatus, resultCode,
                (success, error) =>
                {
                    string normalizedError = success ? null :
                        (string.IsNullOrWhiteSpace(error) ? "FIRESTORE_ACTION_ACK_FAILED" : error);
                    RecordOperation(success, normalizedError, "FIRESTORE_ACTION_ACK_FAILED");
                    completed?.Invoke(success, normalizedError);
                });
        }

        public void CommitAction(
            string roomId,
            string actionId,
            NetworkActionResultStatus resultStatus,
            string resultCode,
            NetworkGameSnapshot snapshot,
            IList<string> disconnectedUids,
            Action<bool, string> completed)
        {
            RequireRoom();
            if (roomId != _activeRoomId)
                throw new InvalidOperationException("ACTION_RESULT_ROOM_MISMATCH");

            _actionQueue.CommitProcessed(
                _activeRoomId, actionId, _identity.Uid,
                resultStatus, resultCode, snapshot, disconnectedUids,
                (success, error) =>
                {
                    string normalizedError = success ? null :
                        (string.IsNullOrWhiteSpace(error) ? "FIRESTORE_ACTION_COMMIT_FAILED" : error);
                    RecordOperation(success, normalizedError, "FIRESTORE_ACTION_COMMIT_FAILED");
                    completed?.Invoke(success, normalizedError);
                });
        }

        public void WatchOwnActionResult(
            string roomId, string actionId, string authenticatedUid)
        {
            RequireRoom();
            if (roomId != _activeRoomId || authenticatedUid != _identity.Uid)
                throw new InvalidOperationException("ACTION_RESULT_SUBSCRIPTION_AUTHORITY_MISMATCH");
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(actionId))
                throw new ArgumentException("INVALID_ACTION_ID", nameof(actionId));

            FirebaseFirestoreActionResultSubscription existing;
            if (_actionResultSubscriptions.TryGetValue(actionId, out existing))
            {
                existing.Dispose();
                _actionResultSubscriptions.Remove(actionId);
            }

            var subscription = new FirebaseFirestoreActionResultSubscription(
                _firestore,
                roomId,
                actionId,
                authenticatedUid,
                PublishActionResult,
                error =>
                {
                    if (_disposed) return;
                    LastError = error;
                    PublishActionResult(new NetworkActionResult
                    {
                        RoomId = roomId,
                        ActionId = actionId,
                        Uid = authenticatedUid,
                        Status = NetworkActionResultStatus.Failed,
                        Code = "ACTION_RECEIPT_LISTENER_FAILED"
                    });
                });
            _actionResultSubscriptions[actionId] = subscription;
        }

        public void PublishMemberPresence(
            string roomId,
            string authenticatedUid,
            bool connected,
            Action<bool, string> completed)
        {
            RequireRoom();
            if (roomId != _activeRoomId || _identity == null ||
                authenticatedUid != _identity.Uid)
            {
                completed?.Invoke(false, "PRESENCE_IDENTITY_MISMATCH");
                return;
            }

            DocumentReference presenceRef = RoomReference(roomId)
                .Collection(CommonspolyFirestoreWireMapper.PresenceSubcollection)
                .Document(authenticatedUid);
            var fields = new Dictionary<string, object>
            {
                { "uid", authenticatedUid },
                { "connected", connected },
                { "lastSeenAt", FieldValue.ServerTimestamp }
            };

            try
            {
                presenceRef.SetAsync(fields).ContinueWithOnMainThread(task =>
                {
                    bool success = task.Status == TaskStatus.RanToCompletion;
                    string error = task.IsCanceled ? "PRESENCE_WRITE_CANCELLED" :
                        task.IsFaulted ? "PRESENCE_WRITE_FAILED: " +
                            task.Exception?.GetBaseException().Message : null;
                    if (success)
                        _memberPresenceRoomId = connected ? roomId : null;
                    else
                    {
                        if (connected && _memberPresenceRoomId == roomId)
                            _memberPresenceRoomId = null;
                        LastError = error;
                    }
                    completed?.Invoke(success, error);
                });
            }
            catch (Exception exception)
            {
                LastError = "PRESENCE_WRITE_FAILED: " + exception.Message;
                completed?.Invoke(false, LastError);
            }
        }

        public void SubscribeToMemberPresence(string roomId)
        {
            RequireRoom();
            if (roomId != _activeRoomId || _currentRoom == null ||
                _currentRoom.HostUid != _identity.Uid)
            {
                StopMemberPresenceSubscription();
                return;
            }
            string memberKey = string.Join("|", _currentRoom.MemberUids);
            if (_memberPresenceSubscription != null &&
                _presenceSubscriptionRoomId == roomId &&
                _presenceSubscriptionMemberKey == memberKey)
                return;

            StopMemberPresenceSubscription();
            try
            {
                _presenceSubscriptionRoomId = roomId;
                _presenceSubscriptionMemberKey = memberKey;
                _memberPresenceSubscription = new FirebaseFirestoreMemberPresenceSubscription(
                    _firestore, roomId, _currentRoom.MemberUids,
                    presences => MemberPresenceReceived?.Invoke(presences),
                    error =>
                    {
                        if (_disposed || roomId != _activeRoomId) return;
                        StopMemberPresenceSubscription();
                        LastError = error;
                        SetConnectionState(NetworkConnectionState.Reconnecting);
                    });
            }
            catch (Exception exception)
            {
                _presenceSubscriptionRoomId = null;
                LastError = "PRESENCE_LISTENER_START_FAILED: " + exception.Message;
            }
        }

        public void ReconcileMemberPresence(
            string roomId,
            string authenticatedUid,
            NetworkGameSnapshot snapshot,
            IList<string> disconnectedUids,
            Action<bool, string> completed)
        {
            RequireRoom();
            if (roomId != _activeRoomId || authenticatedUid != _identity.Uid)
            {
                completed?.Invoke(false, "PRESENCE_RECONCILIATION_IDENTITY_MISMATCH");
                return;
            }

            _roomTransactions.ReconcileMemberPresence(
                roomId, authenticatedUid, snapshot, disconnectedUids,
                (success, error) =>
                {
                    RecordOperation(success, error, "FIRESTORE_PRESENCE_RECONCILIATION_FAILED");
                    completed?.Invoke(success, error);
                });
        }

        public void UpdateDisconnectedMembers(IList<string> disconnectedUids)
        {
            RequireRoom();
            IList<string> copy = disconnectedUids == null
                ? null : new List<string>(disconnectedUids);
            TransactRoom(_activeRoomId,
                (NetworkRoomDescriptor room, out Dictionary<string, object> patch, out string rejection) =>
                    CommonspolyFirestoreRoomMutations.TryBuildDisconnectedMembersUpdate(
                        room, _identity.Uid, copy, out patch, out rejection),
                "FIRESTORE_DISCONNECTED_MEMBERS_FAILED");
        }

        public void LeaveRoom()
        {
            ThrowIfDisposed();
            if (string.IsNullOrEmpty(_activeRoomId))
            {
                StopRoomListeners();
                return;
            }

            string roomId = _activeRoomId;
            int operation = ++_roomOperationVersion;
            _memberPresenceRoomId = null;
            TransactRoom(roomId,
                (NetworkRoomDescriptor room, out Dictionary<string, object> patch, out string rejection) =>
                    CommonspolyFirestoreRoomMutations.TryBuildLeaveUpdate(
                        room, _identity.Uid, out patch, out rejection),
                "FIRESTORE_LEAVE_ROOM_FAILED",
                (success, error) =>
                {
                    // A later create/join operation owns the gateway now. Do not
                    // let this stale leave callback tear down its fresh listeners.
                    if (_disposed || operation != _roomOperationVersion)
                        return;

                    StopRoomListeners();
                    _activeRoomId = null;
                    _currentRoom = null;
                    _lastDeliveredSnapshotVersion = 0;
                    if (!success)
                        LastError = error ?? "FIRESTORE_LEAVE_ROOM_FAILED";
                });
        }

        public void Disconnect()
        {
            if (_disposed) return;
            if (!string.IsNullOrEmpty(_activeRoomId) && _identity != null)
                PublishMemberPresence(_activeRoomId, _identity.Uid, false, null);
            _roomOperationVersion++;
            StopRoomListeners();
            _activeRoomId = null;
            _currentRoom = null;
            _identity = null;
            _memberPresenceRoomId = null;
            _lastDeliveredSnapshotVersion = 0;
            SetConnectionState(NetworkConnectionState.Disconnected);
        }

        private void StartRoomSubscription(string roomId)
        {
            if (_disposed || roomId != _activeRoomId) return;
            StopRoomSubscription();
            _currentRoom = null;
            _lastDeliveredSnapshotVersion = 0;

            try
            {
                _roomSubscription = new FirebaseFirestoreRoomSubscription(
                    _firestore,
                    roomId,
                    OnRoomDescriptorReceived,
                    OnGameSnapshotReceived,
                    error =>
                    {
                        if (_disposed || roomId != _activeRoomId) return;
                        LastError = error;
                        SetConnectionState(NetworkConnectionState.Reconnecting);
                    });
            }
            catch (Exception exception)
            {
                Fail("FIRESTORE_ROOM_LISTENER_START_FAILED: " + exception.Message);
            }
        }

        private void OnRoomDescriptorReceived(NetworkRoomDescriptor room)
        {
            if (_disposed || room == null || room.RoomId != _activeRoomId) return;
            if (_identity == null || room.MemberUids == null ||
                !room.MemberUids.Contains(_identity.Uid))
            {
                Fail("ROOM_MEMBERSHIP_LOST");
                return;
            }

            _currentRoom = room;
            LastError = null;
            RoomJoined?.Invoke(room);
            SetConnectionState(NetworkConnectionState.Connected);
            if (room.HostUid == _identity.Uid && room.Status != NetworkRoomStatus.Finished)
                SubscribeToMemberPresence(room.RoomId);
            else
                StopMemberPresenceSubscription();

            // Seed this member's presence document once on room entry. The online
            // bridge refreshes it every ten seconds while the match is running.
            if (_memberPresenceRoomId != room.RoomId)
            {
                _memberPresenceRoomId = "pending:" + room.RoomId;
                PublishMemberPresence(room.RoomId, _identity.Uid, true, null);
            }

            RefreshPendingActionsSubscription();
        }

        private void OnGameSnapshotReceived(NetworkGameSnapshot snapshot)
        {
            if (_disposed || snapshot == null || _currentRoom == null ||
                snapshot.RoomId != _activeRoomId ||
                snapshot.Status == NetworkRoomStatus.Waiting ||
                snapshot.StateVersion < 1 ||
                snapshot.StateVersion == _lastDeliveredSnapshotVersion)
                return;

            _lastDeliveredSnapshotVersion = snapshot.StateVersion;
            SnapshotReceived?.Invoke(snapshot);
        }

        private void RefreshPendingActionsSubscription()
        {
            if (_disposed || _pendingActionsCallback == null ||
                _currentRoom == null ||
                _currentRoom.Status != NetworkRoomStatus.Playing ||
                _identity == null ||
                _currentRoom.HostUid != _identity.Uid)
            {
                StopPendingActionsSubscription();
                return;
            }

            if (_pendingActionsSubscription != null &&
                _pendingActionsHostUid == _currentRoom.HostUid)
                return;

            StopPendingActionsSubscription();
            try
            {
                _pendingActionsHostUid = _currentRoom.HostUid;
                _pendingActionsSubscription = new FirebaseFirestorePendingActionsSubscription(
                    _firestore,
                    _activeRoomId,
                    actions => _pendingActionsCallback?.Invoke(actions),
                    error =>
                    {
                        if (_disposed) return;
                        LastError = error;
                        SetConnectionState(NetworkConnectionState.Reconnecting);
                    });
            }
            catch (Exception exception)
            {
                LastError = "FIRESTORE_ACTION_LISTENER_START_FAILED: " + exception.Message;
            }
        }

        private void TransactRoom(
            string roomId,
            TryBuildRoomPatch buildPatch,
            string errorCode,
            Action<bool, string> completed = null)
        {
            RequireAuthenticated();
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(roomId))
            {
                CompleteMutation(false, "INVALID_ROOM_ID", errorCode, completed);
                return;
            }

            DocumentReference roomRef = RoomReference(roomId);
            try
            {
                Task<bool> task = _firestore.RunTransactionAsync(async transaction =>
                {
                    DocumentSnapshot snapshot = await transaction.GetSnapshotAsync(roomRef);
                    if (!snapshot.Exists)
                        throw new InvalidOperationException("ROOM_DOCUMENT_MISSING");

                    IDictionary<string, object> raw =
                        FirebaseFirestoreValueConverter.FromFirestoreFields(snapshot.ToDictionary());
                    NetworkRoomDescriptor room = ReadValidRoom(roomId, raw);

                    Dictionary<string, object> patch;
                    string rejection;
                    if (!buildPatch(room, out patch, out rejection))
                        throw new InvalidOperationException(rejection ?? "ROOM_MUTATION_REJECTED");

                    // Idempotent operations such as rejoining an existing member
                    // can legitimately succeed without staging a Firestore write.
                    if (patch != null && patch.Count > 0)
                        transaction.Update(roomRef,
                            FirebaseFirestoreValueConverter.ToFirestoreFields(patch));
                    return true;
                });

                task.ContinueWithOnMainThread(taskResult =>
                {
                    bool success = taskResult.Status == TaskStatus.RanToCompletion &&
                        taskResult.Result;
                    string error = null;
                    if (taskResult.IsCanceled)
                        error = errorCode + ": CANCELLED";
                    else if (taskResult.IsFaulted)
                        error = errorCode + ": " +
                            taskResult.Exception?.GetBaseException().Message;

                    CompleteMutation(success, error, errorCode, completed);
                });
            }
            catch (Exception exception)
            {
                CompleteMutation(false, exception.Message, errorCode, completed);
            }
        }

        private NetworkRoomDescriptor ReadValidRoom(
            string roomId, IDictionary<string, object> fields)
        {
            NetworkRoomDescriptor room =
                CommonspolyFirestoreWireMapper.FromRoomDescriptorFields(roomId, fields);
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(room.RoomId) ||
                room.RoomCode != room.RoomId.Substring(5) ||
                !CommonspolyRoomLifecycleRules.IsValidMemberUid(room.HostUid) ||
                room.MemberUids == null || room.Members == null ||
                room.MemberUids.Count < 1 ||
                room.MemberUids.Count > CommonspolyRoomLifecycleRules.MaximumMembers ||
                room.MemberUids.Count != room.Members.Count ||
                !room.MemberUids.Contains(room.HostUid))
                throw new InvalidOperationException("INVALID_ROOM_MEMBERSHIP");

            var unique = new HashSet<string>();
            for (int i = 0; i < room.MemberUids.Count; i++)
            {
                if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(room.MemberUids[i]) ||
                    !unique.Add(room.MemberUids[i]) ||
                    room.Members[i] == null ||
                    room.Members[i].Uid != room.MemberUids[i])
                    throw new InvalidOperationException("ROOM_MEMBER_ORDER_MISMATCH");
            }
            return room;
        }

        private string ResolveDisplayAlias()
        {
            string alias = DefaultDisplayAlias;
            if (string.IsNullOrWhiteSpace(alias) && _identity != null &&
                !string.IsNullOrWhiteSpace(_identity.Email))
            {
                int separator = _identity.Email.IndexOf('@');
                alias = separator > 0 ? _identity.Email.Substring(0, separator) : _identity.Email;
            }

            if (string.IsNullOrWhiteSpace(alias))
                alias = "Activista";
            alias = alias.Trim();
            return alias.Length > 32 ? alias.Substring(0, 32) : alias;
        }

        private static string ChooseFreeCharacter(
            NetworkRoomDescriptor room, string preferred)
        {
            var available = OfficialCharacterCatalog.CreateCharacters();
            if (!string.IsNullOrWhiteSpace(preferred) &&
                available.Exists(character => character.Id == preferred) &&
                !room.Members.Exists(member => member.CharacterId == preferred))
                return preferred;

            for (int i = 0; i < available.Count; i++)
                if (!room.Members.Exists(member => member.CharacterId == available[i].Id))
                    return available[i].Id;

            throw new InvalidOperationException("NO_FREE_OFFICIAL_CHARACTERS");
        }

        private static uint CreateDeterministicSeed(string roomId)
        {
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < roomId.Length; i++)
                {
                    hash ^= roomId[i];
                    hash *= 16777619u;
                }
                return hash == 0 ? 1u : hash;
            }
        }

        private DocumentReference RoomReference(string roomId)
        {
            return _firestore.Collection(CommonspolyFirestoreWireMapper.RoomsCollection)
                .Document(roomId);
        }

        private void CompleteMutation(
            bool success,
            string error,
            string fallback,
            Action<bool, string> completed)
        {
            RecordOperation(success, error, fallback);
            completed?.Invoke(success, success ? null : LastError);
        }

        private void RecordOperation(bool success, string error, string fallback)
        {
            LastError = success ? null :
                (string.IsNullOrWhiteSpace(error) ? fallback : error);
        }

        private bool CompleteOperation(Task task, string fallback)
        {
            if (task.IsCanceled)
            {
                Fail(fallback + ": CANCELLED");
                return false;
            }
            if (task.IsFaulted)
            {
                Fail(fallback + ": " + task.Exception?.GetBaseException().Message);
                return false;
            }
            LastError = null;
            return true;
        }

        private void PublishActionResult(NetworkActionResult result)
        {
            if (result == null) return;
            FirebaseFirestoreActionResultSubscription subscription;
            if (_actionResultSubscriptions.TryGetValue(result.ActionId, out subscription))
            {
                subscription.Dispose();
                _actionResultSubscriptions.Remove(result.ActionId);
            }
            ActionResultReceived?.Invoke(result);
        }

        private static string NormalizeActionResultError(string error)
        {
            string token = string.IsNullOrWhiteSpace(error)
                ? "ACTION_SUBMISSION_FAILED"
                : error.Split(':')[0].Trim().ToUpperInvariant();
            if (token.Length == 0) token = "ACTION_SUBMISSION_FAILED";
            char[] safe = token.ToCharArray();
            int length = Math.Min(safe.Length, 80);
            for (int i = 0; i < length; i++)
            {
                char ch = safe[i];
                if (!((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') ||
                    ch == '_' || ch == '-'))
                    safe[i] = '_';
            }
            return new string(safe, 0, length);
        }

        private void StopRoomListeners()
        {
            StopRoomSubscription();
            StopPendingActionsSubscription();
            StopActionResultSubscriptions();
            StopMemberPresenceSubscription();
            _pendingActionsCallback = null;
        }

        private void StopActionResultSubscriptions()
        {
            foreach (var subscription in _actionResultSubscriptions.Values)
                subscription?.Dispose();
            _actionResultSubscriptions.Clear();
        }

        private void StopRoomSubscription()
        {
            if (_roomSubscription == null) return;
            _roomSubscription.Dispose();
            _roomSubscription = null;
        }

        private void StopPendingActionsSubscription()
        {
            if (_pendingActionsSubscription != null)
            {
                _pendingActionsSubscription.Dispose();
                _pendingActionsSubscription = null;
            }
            _pendingActionsHostUid = null;
        }

        private void StopMemberPresenceSubscription()
        {
            if (_memberPresenceSubscription != null)
            {
                _memberPresenceSubscription.Dispose();
                _memberPresenceSubscription = null;
            }
            _presenceSubscriptionRoomId = null;
            _presenceSubscriptionMemberKey = null;
        }

        private void RequireAuthenticated()
        {
            ThrowIfDisposed();
            FirebaseUser user = _auth.CurrentUser;
            if (_identity == null || user == null ||
                user.UserId != _identity.Uid || !user.IsEmailVerified)
                throw new InvalidOperationException("FIREBASE_AUTHENTICATION_REQUIRED");
        }

        private void RequireRoom()
        {
            RequireAuthenticated();
            if (string.IsNullOrWhiteSpace(_activeRoomId))
                throw new InvalidOperationException("NO_ACTIVE_ROOM");
        }

        private void Fail(string error)
        {
            LastError = error;
            SetConnectionState(NetworkConnectionState.Failed);
        }

        private void SetConnectionState(NetworkConnectionState next)
        {
            if (_connectionState == next)
                return;
            _connectionState = next;
            ConnectionStateChanged?.Invoke(next);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(FirebaseFirestoreRoomGateway));
        }

        public void Dispose()
        {
            if (_disposed) return;
            Disconnect();
            _disposed = true;
        }
    }
}
#endif
