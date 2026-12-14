using System;

namespace Commonspoly.Core.Networking
{
    [Serializable]
    public sealed class NetworkAuthIdentity
    {
        public string Uid;
        public string Email;
        public bool EmailVerified;
        public string IdToken;
        public long TokenExpiresAtUnixMilliseconds;
    }

    /// <summary>Platform-specific authentication bridge. Implementations must never expose passwords.</summary>
    public interface ICommonspolyAuthProvider
    {
        void SignIn(Action<NetworkAuthIdentity, string> completed);
        void SignOut();
    }

    /// <summary>Optional credential-based sign-in capability for interactive login screens.</summary>
    public interface ICommonspolyCredentialAuthProvider : ICommonspolyAuthProvider
    {
        void SignInWithCredentials(string email, string password,
            Action<NetworkAuthIdentity, string> completed);
    }

    /// <summary>
    /// Low-level room gateway implemented by Firebase SDK adapters (mobile),
    /// a JavaScript bridge (WebGL), or an authenticated backend client (desktop).
    /// Every write must still be enforced by backend security rules.
    /// </summary>
    public interface ICommonspolyRoomGateway
    {
        event Action<NetworkGameSnapshot> SnapshotReceived;
        event Action<NetworkRoomDescriptor> RoomJoined;
        event Action<NetworkConnectionState> ConnectionStateChanged;
        void Connect(NetworkAuthIdentity identity);
        void CreateRoom(NetworkRoomDescriptor room);
        void PublishSnapshot(NetworkGameSnapshot snapshot);
        void JoinRoom(string roomId);
        void JoinRoomByCode(string roomCode);
        void UpdateMemberSelection(string uid, string characterId, bool ready);
        void SendAction(NetworkActionEnvelope action);
        void SendHostHeartbeat(string roomId, string hostUid);
        void ClaimHost(string roomId, string candidateUid);
        void FetchPublicWaitingRooms(int maxRows, Action<System.Collections.Generic.IList<NetworkRoomDescriptor>> completed);
        void SubscribeToPendingActions(string roomId, Action<System.Collections.Generic.IList<NetworkRoomAction>> onActions);
        void MarkActionProcessed(string roomId, string actionId);
        void UpdateDisconnectedMembers(string roomId, System.Collections.Generic.IList<string> disconnectedUids);
        void LeaveRoom();
        void Disconnect();
    }

    /// <summary>
    /// Authenticated transport adapter. It refuses unverified identities and
    /// binds every guest action to the authenticated UID before reaching a gateway.
    /// The gateway is injected so no Firebase SDK leaks into the game domain.
    /// </summary>
    public sealed class CommonspolyAuthenticatedRoomTransport :
        ICommonspolyRoomTransport, ICommonspolyRoomLaunchTransport,
        ICommonspolyActionResultTransport, ICommonspolyActionCompletionTransport,
        ICommonspolyActionCommitTransport, ICommonspolyMemberPresenceTransport,
        ICommonspolyPresenceReconciliationTransport, IDisposable
    {
        private readonly ICommonspolyAuthProvider _auth;
        private readonly ICommonspolyRoomGateway _gateway;
        private NetworkAuthIdentity _identity;
        private string _activeRoomId;
        private string _pendingRoomId;
        private string _pendingRoomCode;
        private string _expectedRoomCode;
        private bool _authenticationPending;
        private bool _disposed;

        public event Action<NetworkGameSnapshot> SnapshotReceived;
        public event Action<NetworkConnectionState> ConnectionStateChanged;
        public event Action<NetworkRoomDescriptor> RoomDescriptorReceived;
        public event Action<NetworkActionResult> ActionResultReceived;
        public event Action<System.Collections.Generic.IList<NetworkMemberPresence>> MemberPresenceReceived;

        public NetworkAuthIdentity Identity { get { return _identity; } }
        public string ExpectedUid { get; set; }
        public string LastError { get; private set; }
        public bool IsAuthenticated { get { return _identity != null && !string.IsNullOrEmpty(_identity.Uid) && _identity.EmailVerified; } }

        public CommonspolyAuthenticatedRoomTransport(ICommonspolyAuthProvider auth, ICommonspolyRoomGateway gateway)
        {
            _auth = auth ?? throw new ArgumentNullException(nameof(auth));
            _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
            _gateway.SnapshotReceived += ForwardSnapshot;
            _gateway.RoomJoined += ForwardRoomJoined;
            _gateway.ConnectionStateChanged += ForwardConnectionState;
            var resultGateway = _gateway as ICommonspolyActionResultGateway;
            if (resultGateway != null)
                resultGateway.ActionResultReceived += ForwardActionResult;
            var presenceGateway = _gateway as ICommonspolyMemberPresenceGateway;
            if (presenceGateway != null)
                presenceGateway.MemberPresenceReceived += ForwardMemberPresence;
        }

        public void Connect()
        {
            ThrowIfDisposed();
            LastError = null;
            _authenticationPending = true;
            ConnectionStateChanged?.Invoke(NetworkConnectionState.Connecting);
            _auth.SignIn((identity, error) =>
            {
                if (_disposed) return;
                if (!string.IsNullOrEmpty(error))
                {
                    _authenticationPending = false;
                    Fail(error);
                    return;
                }
                if (identity == null || string.IsNullOrWhiteSpace(identity.Uid))
                {
                    _authenticationPending = false;
                    Fail("AUTH_IDENTITY_MISSING");
                    return;
                }
                if (!string.IsNullOrEmpty(ExpectedUid) && identity.Uid != ExpectedUid)
                {
                    _authenticationPending = false;
                    _auth.SignOut();
                    Fail("AUTH_UID_MISMATCH");
                    return;
                }
                if (!identity.EmailVerified)
                {
                    _authenticationPending = false;
                    _auth.SignOut();
                    Fail("EMAIL_NOT_VERIFIED");
                    return;
                }
                if (string.IsNullOrWhiteSpace(identity.IdToken))
                {
                    _authenticationPending = false;
                    Fail("AUTH_ID_TOKEN_MISSING");
                    return;
                }

                _identity = identity;
                _authenticationPending = false;
                _gateway.Connect(identity);
                if (!string.IsNullOrEmpty(_pendingRoomId))
                {
                    string roomId = _pendingRoomId;
                    _pendingRoomId = null;
                    JoinRoom(roomId);
                }
                else if (!string.IsNullOrEmpty(_pendingRoomCode))
                {
                    string roomCode = _pendingRoomCode;
                    _pendingRoomCode = null;
                    JoinRoomByCode(roomCode);
                }
            });
        }

        public void ConnectWithCredentials(string email, string password)
        {
            ThrowIfDisposed();
            var credentialProvider = _auth as ICommonspolyCredentialAuthProvider;
            if (credentialProvider == null)
            {
                Fail("CREDENTIAL_SIGN_IN_NOT_SUPPORTED_BY_AUTH_PROVIDER");
                return;
            }
            LastError = null;
            _authenticationPending = true;
            ConnectionStateChanged?.Invoke(NetworkConnectionState.Connecting);
            credentialProvider.SignInWithCredentials(email, password, (identity, error) =>
            {
                if (_disposed) return;
                if (!string.IsNullOrEmpty(error))
                {
                    _authenticationPending = false;
                    Fail(error);
                    return;
                }
                if (identity == null || string.IsNullOrWhiteSpace(identity.Uid) ||
                    !identity.EmailVerified || string.IsNullOrWhiteSpace(identity.IdToken))
                {
                    _authenticationPending = false;
                    Fail(identity != null && !identity.EmailVerified
                        ? "EMAIL_NOT_VERIFIED" : "AUTH_IDENTITY_INVALID");
                    return;
                }
                if (!string.IsNullOrEmpty(ExpectedUid) && identity.Uid != ExpectedUid)
                {
                    _authenticationPending = false;
                    _auth.SignOut();
                    Fail("AUTH_UID_MISMATCH");
                    return;
                }
                _identity = identity;
                _authenticationPending = false;
                _gateway.Connect(identity);
                if (!string.IsNullOrEmpty(_pendingRoomId))
                {
                    string roomId = _pendingRoomId;
                    _pendingRoomId = null;
                    JoinRoom(roomId);
                }
                else if (!string.IsNullOrEmpty(_pendingRoomCode))
                {
                    string roomCode = _pendingRoomCode;
                    _pendingRoomCode = null;
                    JoinRoomByCode(roomCode);
                }
                else ConnectionStateChanged?.Invoke(NetworkConnectionState.Connected);
            });
        }

        public void CreateRoom(NetworkRoomDescriptor room)
        {
            RequireAuthenticated();
            if (room == null) throw new ArgumentNullException(nameof(room));
            if (room.HostUid != _identity.Uid) throw new InvalidOperationException("ROOM_HOST_MUST_MATCH_AUTH_UID");
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(room.RoomId)) throw new ArgumentException("INVALID_ROOM_ID", nameof(room));
            if (room.MemberUids == null || room.MemberUids.Count != 1 || room.MemberUids[0] != _identity.Uid)
                throw new InvalidOperationException("NEW_ROOM_MUST_START_WITH_CREATOR_ONLY");
            _activeRoomId = room.RoomId;
            _gateway.CreateRoom(room);
        }

        public void PublishSnapshot(NetworkGameSnapshot snapshot)
        {
            RequireRoom();
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (snapshot.RoomId != _activeRoomId)
                throw new InvalidOperationException("SNAPSHOT_ROOM_MISMATCH");
            if (snapshot.HostUid != _identity.Uid)
                throw new InvalidOperationException("SNAPSHOT_HOST_MUST_MATCH_AUTH_UID");
            if (snapshot.StateVersion < 1 || snapshot.StateVersion > 999999)
                throw new ArgumentOutOfRangeException(nameof(snapshot.StateVersion));
            if (snapshot.TileStates == null || snapshot.TileStates.Count != CommonspolySnapshotMapper.TileStateCount)
                throw new InvalidOperationException("INVALID_SNAPSHOT_TILE_STATES");
            _gateway.PublishSnapshot(snapshot);
        }

        public void JoinRoom(string roomId)
        {
            ThrowIfDisposed();
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(roomId)) throw new ArgumentException("INVALID_ROOM_ID", nameof(roomId));
            if (_authenticationPending && !IsAuthenticated) { _pendingRoomId = roomId; _pendingRoomCode = null; return; }
            RequireAuthenticated();
            _activeRoomId = roomId;
            _gateway.JoinRoom(roomId);
        }

        public void JoinRoomByCode(string roomCode)
        {
            ThrowIfDisposed();
            string normalized = CommonspolyRoomLifecycleRules.NormalizeRoomCode(roomCode);
            if (!CommonspolyRoomLifecycleRules.IsValidRoomCode(normalized)) throw new ArgumentException("INVALID_ROOM_CODE", nameof(roomCode));
            if (_authenticationPending && !IsAuthenticated) { _pendingRoomCode = normalized; _pendingRoomId = null; return; }
            RequireAuthenticated();
            _activeRoomId = null;
            _expectedRoomCode = normalized;
            _gateway.JoinRoomByCode(normalized);
        }

        public void UpdateMemberSelection(string characterId, bool ready)
        {
            RequireRoom();
            if (string.IsNullOrWhiteSpace(characterId) || characterId.Length > 40)
                throw new ArgumentException("INVALID_CHARACTER_ID", nameof(characterId));
            _gateway.UpdateMemberSelection(_identity.Uid, characterId, ready);
        }

        public void SendAction(NetworkActionEnvelope action)
        {
            RequireRoom();
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (action.Uid != _identity.Uid) throw new InvalidOperationException("ACTION_UID_MUST_MATCH_AUTH_UID");
            if (action.RoomId != _activeRoomId) throw new InvalidOperationException("ACTION_ROOM_MISMATCH");
            if (action.PayloadJson != null && action.PayloadJson.Length > 180)
                throw new ArgumentException("ACTION_PAYLOAD_TOO_LARGE", nameof(action));
            _gateway.SendAction(action);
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

            var launchGateway = _gateway as ICommonspolyRoomLaunchGateway;
            if (launchGateway == null)
                throw new NotSupportedException("ROOM_LAUNCH_NOT_SUPPORTED_BY_GATEWAY");

            launchGateway.LaunchRoom(initialSnapshot, completed);
        }

        public void SendHostHeartbeat()
        {
            RequireRoom();
            _gateway.SendHostHeartbeat(_activeRoomId, _identity.Uid);
        }

        public void ClaimHost(string newHostUid)
        {
            RequireRoom();
            if (newHostUid != _identity.Uid) throw new InvalidOperationException("HOST_CLAIM_UID_MUST_MATCH_AUTH_UID");
            _gateway.ClaimHost(_activeRoomId, _identity.Uid);
        }

        public void FetchPublicWaitingRooms(int maxRows, Action<System.Collections.Generic.IList<NetworkRoomDescriptor>> completed)
        {
            RequireAuthenticated();
            if (maxRows < 1 || maxRows > 25) throw new ArgumentOutOfRangeException(nameof(maxRows));
            _gateway.FetchPublicWaitingRooms(maxRows, completed);
        }

        public void SubscribeToPendingActions(Action<System.Collections.Generic.IList<NetworkRoomAction>> onActions)
        {
            RequireRoom();
            _gateway.SubscribeToPendingActions(_activeRoomId, onActions);
        }

        public void MarkActionProcessed(string actionId)
        {
            MarkActionProcessed(actionId, NetworkActionResultStatus.Accepted, "OK");
        }

        public void MarkActionProcessed(
            string actionId, NetworkActionResultStatus resultStatus, string resultCode,
            Action<bool, string> completed)
        {
            RequireRoom();
            if (string.IsNullOrWhiteSpace(actionId))
                throw new ArgumentException("ACTION_ID_REQUIRED", nameof(actionId));
            var completionGateway = _gateway as ICommonspolyActionCompletionGateway;
            if (completionGateway != null)
            {
                completionGateway.MarkActionProcessed(
                    _activeRoomId, actionId, resultStatus, resultCode, completed);
            }
            else
            {
                try
                {
                    _gateway.MarkActionProcessed(_activeRoomId, actionId);
                    completed?.Invoke(true, null);
                }
                catch (Exception exception)
                {
                    completed?.Invoke(false, exception.Message);
                    throw;
                }
            }
        }

        public void CommitAction(
            string actionId,
            NetworkActionResultStatus resultStatus,
            string resultCode,
            NetworkGameSnapshot snapshot,
            System.Collections.Generic.IList<string> disconnectedUids,
            Action<bool, string> completed)
        {
            RequireRoom();
            if (string.IsNullOrWhiteSpace(actionId))
                throw new ArgumentException("ACTION_ID_REQUIRED", nameof(actionId));

            var commitGateway = _gateway as ICommonspolyActionCommitGateway;
            if (commitGateway != null)
            {
                commitGateway.CommitAction(
                    _activeRoomId, actionId, resultStatus, resultCode,
                    snapshot, disconnectedUids, completed);
                return;
            }

            // Receipt-only legacy transports remain usable for non-state actions.
            if (snapshot != null || disconnectedUids != null)
            {
                completed?.Invoke(false, "ATOMIC_ACTION_COMMIT_NOT_SUPPORTED");
                return;
            }
            MarkActionProcessed(actionId, resultStatus, resultCode, completed);
        }

        public void PublishMemberPresence(
            bool connected, Action<bool, string> completed)
        {
            RequireRoom();
            var presenceGateway = _gateway as ICommonspolyMemberPresenceGateway;
            if (presenceGateway == null)
            {
                completed?.Invoke(false, "MEMBER_PRESENCE_NOT_SUPPORTED");
                return;
            }
            presenceGateway.PublishMemberPresence(
                _activeRoomId, _identity.Uid, connected, completed);
        }

        public void SubscribeToMemberPresence()
        {
            RequireRoom();
            var presenceGateway = _gateway as ICommonspolyMemberPresenceGateway;
            if (presenceGateway == null)
                throw new InvalidOperationException("MEMBER_PRESENCE_NOT_SUPPORTED");
            presenceGateway.SubscribeToMemberPresence(_activeRoomId);
        }

        public void ReconcileMemberPresence(
            NetworkGameSnapshot snapshot,
            System.Collections.Generic.IList<string> disconnectedUids,
            Action<bool, string> completed)
        {
            RequireRoom();
            var presenceGateway = _gateway as ICommonspolyPresenceReconciliationGateway;
            if (presenceGateway == null)
            {
                completed?.Invoke(false, "PRESENCE_RECONCILIATION_NOT_SUPPORTED");
                return;
            }
            presenceGateway.ReconcileMemberPresence(
                _activeRoomId, _identity.Uid, snapshot, disconnectedUids, completed);
        }

        public void UpdateDisconnectedMembers(System.Collections.Generic.IList<string> disconnectedUids)
        {
            RequireRoom();
            _gateway.UpdateDisconnectedMembers(_activeRoomId, disconnectedUids);
        }

        public void LeaveRoom()
        {
            ThrowIfDisposed();
            _gateway.LeaveRoom();
            _activeRoomId = null;
        }

        public void Disconnect()
        {
            if (_disposed) return;
            _gateway.Disconnect();
            _auth.SignOut();
            _identity = null;
            _authenticationPending = false;
            _pendingRoomId = null;
            _pendingRoomCode = null;
            _expectedRoomCode = null;
            _activeRoomId = null;
            ConnectionStateChanged?.Invoke(NetworkConnectionState.Disconnected);
        }

        private void ForwardMemberPresence(
            System.Collections.Generic.IList<NetworkMemberPresence> presences)
        {
            if (!IsAuthenticated || string.IsNullOrEmpty(_activeRoomId) || presences == null)
                return;
            MemberPresenceReceived?.Invoke(presences);
        }

        private void ForwardActionResult(NetworkActionResult result)
        {
            if (result == null || !IsAuthenticated || result.Uid != _identity.Uid ||
                result.RoomId != _activeRoomId)
                return;
            ActionResultReceived?.Invoke(result);
        }

        private void ForwardRoomJoined(NetworkRoomDescriptor room)
        {
            if (!IsValidJoinedRoom(room))
            {
                LastError = "ROOM_JOIN_REJECTED";
                return;
            }

            _activeRoomId = room.RoomId;
            _expectedRoomCode = null;
            LastError = null;
            RoomDescriptorReceived?.Invoke(room);
        }

        private bool IsValidJoinedRoom(NetworkRoomDescriptor room)
        {
            if (room == null || !IsAuthenticated ||
                !CommonspolyRoomLifecycleRules.IsValidRoomId(room.RoomId) ||
                !CommonspolyRoomLifecycleRules.IsValidRoomCode(room.RoomCode) ||
                room.RoomCode != room.RoomId.Substring(5) ||
                !CommonspolyRoomLifecycleRules.IsValidMemberUid(room.HostUid) ||
                (room.Status != NetworkRoomStatus.Waiting &&
                 room.Status != NetworkRoomStatus.Playing &&
                 room.Status != NetworkRoomStatus.Finished) ||
                room.StateVersion < 1 || room.StateVersion > 999999 ||
                room.Round < 1 || room.Round > 20 ||
                room.ActivePlayerIndex < 0 || room.ActivePlayerIndex > 7 ||
                room.MaxPlayers < 2 || room.MaxPlayers > CommonspolyRoomLifecycleRules.MaximumMembers ||
                room.MemberUids == null || room.MemberUids.Count < 1 ||
                room.MemberUids.Count > room.MaxPlayers ||
                room.Members == null || room.Members.Count != room.MemberUids.Count ||
                !room.MemberUids.Contains(_identity.Uid) ||
                !room.MemberUids.Contains(room.HostUid))
                return false;

            if (!string.IsNullOrEmpty(_expectedRoomCode) &&
                CommonspolyRoomLifecycleRules.NormalizeRoomCode(room.RoomCode) != _expectedRoomCode)
                return false;

            var uniqueUids = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < room.MemberUids.Count; i++)
            {
                string uid = room.MemberUids[i];
                if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(uid) ||
                    !uniqueUids.Add(uid) || room.Members[i] == null ||
                    room.Members[i].Uid != uid)
                    return false;
            }
            return true;
        }

        private void ForwardSnapshot(NetworkGameSnapshot snapshot)
        {
            if (snapshot == null || snapshot.RoomId != _activeRoomId || !IsAuthenticated) return;
            SnapshotReceived?.Invoke(snapshot);
        }

        private void ForwardConnectionState(NetworkConnectionState state)
        {
            ConnectionStateChanged?.Invoke(state);
        }

        private void Fail(string error)
        {
            LastError = error;
            ConnectionStateChanged?.Invoke(NetworkConnectionState.Failed);
        }

        private void RequireAuthenticated()
        {
            ThrowIfDisposed();
            if (!IsAuthenticated) throw new InvalidOperationException("AUTHENTICATION_REQUIRED");
        }

        private void RequireRoom()
        {
            RequireAuthenticated();
            if (string.IsNullOrEmpty(_activeRoomId)) throw new InvalidOperationException("NO_ACTIVE_ROOM");
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(CommonspolyAuthenticatedRoomTransport));
        }

        public void Dispose()
        {
            if (_disposed) return;
            Disconnect();
            _gateway.SnapshotReceived -= ForwardSnapshot;
            _gateway.RoomJoined -= ForwardRoomJoined;
            _gateway.ConnectionStateChanged -= ForwardConnectionState;
            var resultGateway = _gateway as ICommonspolyActionResultGateway;
            if (resultGateway != null)
                resultGateway.ActionResultReceived -= ForwardActionResult;
            var presenceGateway = _gateway as ICommonspolyMemberPresenceGateway;
            if (presenceGateway != null)
                presenceGateway.MemberPresenceReceived -= ForwardMemberPresence;
            _disposed = true;
        }
    }
}
