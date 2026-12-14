using System;
using System.Collections.Generic;

namespace Commonspoly.Core.Networking
{
    // Coordinador independiente del proveedor. La implementación Firestore/Relay se conecta
    // detrás de ICommonspolyTransport, sin introducir SDK de red en el núcleo de reglas.
    public sealed class CommonspolyNetworkSession : IDisposable
    {
        private const int ProcessedActionCacheLimit = 256;
        private readonly ICommonspolyTransport _transport;
        private readonly Queue<string> _processedOrder = new Queue<string>();
        private readonly HashSet<string> _processedIds = new HashSet<string>();
        private readonly Queue<string> _receivedOrder = new Queue<string>();
        private readonly HashSet<string> _receivedIds = new HashSet<string>();
        private sealed class PendingActionCompletion
        {
            public NetworkActionResultStatus Status;
            public string Code;
            public bool InFlight;
            public long RetryAtUnixMilliseconds;
            public NetworkGameSnapshot Snapshot;
            public IList<string> DisconnectedUids;
            public Action<bool, string> Completed;
        }

        private const long ActionCompletionRetryMilliseconds = 2000;
        private readonly Dictionary<string, PendingActionCompletion> _pendingCompletions =
            new Dictionary<string, PendingActionCompletion>();
        private readonly ICommonspolyRoomTransport _roomTransport;
        private readonly ICommonspolyActionResultTransport _actionResultTransport;
        private readonly ICommonspolyMemberPresenceTransport _memberPresenceTransport;
        private readonly ICommonspolyPresenceReconciliationTransport _presenceReconciliationTransport;
        private string _requestedRoomId;
        private string _requestedRoomCode;
        private bool _disposed;

        public NetworkConnectionState ConnectionState { get; private set; }
        public NetworkRoomDescriptor Room { get; private set; }
        public NetworkGameSnapshot LatestSnapshot { get; private set; }
        public string PreviousHostUid { get; private set; }
        public string LocalUid { get; private set; }
        public string LastError { get; private set; }

        public event Action<NetworkGameSnapshot> SnapshotApplied;
        public event Action<NetworkConnectionState> ConnectionChanged;
        public event Action<NetworkRoomDescriptor> RoomChanged;
        public event Action<IList<NetworkRoomAction>> PendingActionsReceived;
        public event Action<NetworkActionResult> ActionResultReceived;
        public event Action<IList<NetworkMemberPresence>> MemberPresenceChanged;

        public bool IsHost
        {
            get { return Room != null && !string.IsNullOrEmpty(LocalUid) && Room.HostUid == LocalUid; }
        }

        public CommonspolyNetworkSession(ICommonspolyTransport transport)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _roomTransport = transport as ICommonspolyRoomTransport;
            _actionResultTransport = transport as ICommonspolyActionResultTransport;
            _memberPresenceTransport = transport as ICommonspolyMemberPresenceTransport;
            _presenceReconciliationTransport = transport as ICommonspolyPresenceReconciliationTransport;
            ConnectionState = NetworkConnectionState.Disconnected;
            _transport.SnapshotReceived += OnSnapshotReceived;
            _transport.ConnectionStateChanged += OnConnectionStateChanged;
            if (_roomTransport != null)
                _roomTransport.RoomDescriptorReceived += OnRoomDescriptorReceived;
            if (_actionResultTransport != null)
                _actionResultTransport.ActionResultReceived += OnActionResultReceived;
            if (_memberPresenceTransport != null)
                _memberPresenceTransport.MemberPresenceReceived += OnMemberPresenceReceived;
        }

        public void Connect(string localUid, string roomId)
        {
            ThrowIfDisposed();
            if (string.IsNullOrWhiteSpace(localUid)) throw new ArgumentException("Local UID is required.", nameof(localUid));
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(roomId)) throw new ArgumentException("Room ID must match room_[A-Z0-9]{4,8}.", nameof(roomId));
            LocalUid = localUid;
            Room = null;
            PreviousHostUid = null;
            LatestSnapshot = null;
            ClearActionCaches();
            RoomChanged?.Invoke(null);
            _requestedRoomId = roomId;
            _requestedRoomCode = null;
            var authenticatedTransport = _transport as CommonspolyAuthenticatedRoomTransport;
            if (authenticatedTransport != null) authenticatedTransport.ExpectedUid = localUid;
            SetConnectionState(NetworkConnectionState.Connecting);
            _transport.Connect();
            _transport.JoinRoom(roomId);
        }

        /// <summary>
        /// Authenticates and opens a transport connection without joining a room.
        /// This is the entry point for a player who intends to create a new room.
        /// </summary>
        public void ConnectAuthenticated(string localUid)
        {
            ThrowIfDisposed();
            if (_roomTransport == null)
                throw new NotSupportedException("ROOM_TRANSPORT_REQUIRED");
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(localUid))
                throw new ArgumentException("INVALID_LOCAL_UID", nameof(localUid));

            LocalUid = localUid;
            Room = null;
            PreviousHostUid = null;
            LatestSnapshot = null;
            ClearActionCaches();
            RoomChanged?.Invoke(null);
            _requestedRoomId = null;
            _requestedRoomCode = null;

            var authenticatedTransport = _transport as CommonspolyAuthenticatedRoomTransport;
            if (authenticatedTransport != null)
                authenticatedTransport.ExpectedUid = localUid;

            SetConnectionState(NetworkConnectionState.Connecting);
            _transport.Connect();
        }

        /// <summary>
        /// Adopts a connection that was authenticated by an interactive UI before
        /// this session was attached. No second sign-in or network connect is issued.
        /// </summary>
        public bool AdoptAuthenticatedConnection(string localUid, out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (_roomTransport == null)
                return Reject("ROOM_TRANSPORT_REQUIRED", out rejection);
            var authenticated = _transport as CommonspolyAuthenticatedRoomTransport;
            if (authenticated == null || !authenticated.IsAuthenticated ||
                authenticated.Identity == null || authenticated.Identity.Uid != localUid)
                return Reject("AUTHENTICATED_TRANSPORT_IDENTITY_MISMATCH", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(localUid))
                return Reject("INVALID_LOCAL_UID", out rejection);

            LocalUid = localUid;
            Room = null;
            PreviousHostUid = null;
            LatestSnapshot = null;
            ClearActionCaches();
            _requestedRoomId = null;
            _requestedRoomCode = null;
            authenticated.ExpectedUid = localUid;
            RoomChanged?.Invoke(null);
            LastError = null;
            SetConnectionState(NetworkConnectionState.Connected);
            return true;
        }

        /// <summary>Joins a known room using an already authenticated transport.</summary>
        public bool JoinRoomAuthenticated(string localUid, string roomId, out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (_roomTransport == null)
                return Reject("ROOM_TRANSPORT_REQUIRED", out rejection);
            if (ConnectionState != NetworkConnectionState.Connected || LocalUid != localUid)
                return Reject("NOT_AUTHENTICATED_AS_LOCAL_UID", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(roomId))
                return Reject("INVALID_ROOM_ID", out rejection);

            Room = null;
            PreviousHostUid = null;
            LatestSnapshot = null;
            ClearActionCaches();
            _requestedRoomId = roomId;
            _requestedRoomCode = null;
            RoomChanged?.Invoke(null);
            try
            {
                _roomTransport.JoinRoom(roomId);
                LastError = null;
                return true;
            }
            catch (Exception exception)
            {
                _requestedRoomId = null;
                return Reject("ROOM_JOIN_FAILED: " + exception.Message, out rejection);
            }
        }

        /// <summary>Joins by six-character code without re-authenticating.</summary>
        public bool JoinRoomByCodeAuthenticated(
            string localUid, string roomCode, out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (_roomTransport == null)
                return Reject("ROOM_TRANSPORT_REQUIRED", out rejection);
            if (ConnectionState != NetworkConnectionState.Connected || LocalUid != localUid)
                return Reject("NOT_AUTHENTICATED_AS_LOCAL_UID", out rejection);
            string normalized = CommonspolyRoomLifecycleRules.NormalizeRoomCode(roomCode);
            if (!CommonspolyRoomLifecycleRules.IsValidRoomCode(normalized))
                return Reject("INVALID_ROOM_CODE", out rejection);

            Room = null;
            PreviousHostUid = null;
            LatestSnapshot = null;
            ClearActionCaches();
            _requestedRoomId = null;
            _requestedRoomCode = normalized;
            RoomChanged?.Invoke(null);
            try
            {
                _roomTransport.JoinRoomByCode(normalized);
                LastError = null;
                return true;
            }
            catch (Exception exception)
            {
                _requestedRoomCode = null;
                return Reject("ROOM_JOIN_FAILED: " + exception.Message, out rejection);
            }
        }

        public bool TryUpdateMemberSelection(
            string characterId, bool ready, out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (_roomTransport == null || Room == null)
                return Reject("NO_ACTIVE_ROOM", out rejection);
            if (ConnectionState != NetworkConnectionState.Connected)
                return Reject("NOT_CONNECTED", out rejection);
            if (string.IsNullOrWhiteSpace(characterId) || characterId.Length > 40)
                return Reject("INVALID_CHARACTER_ID", out rejection);
            try
            {
                _roomTransport.UpdateMemberSelection(characterId, ready);
                LastError = null;
                return true;
            }
            catch (Exception exception)
            {
                return Reject("MEMBER_SELECTION_FAILED: " + exception.Message, out rejection);
            }
        }

        public bool TryFetchPublicWaitingRooms(
            int maxRows, Action<IList<NetworkRoomDescriptor>> completed, out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (_roomTransport == null)
                return Reject("ROOM_TRANSPORT_REQUIRED", out rejection);
            if (ConnectionState != NetworkConnectionState.Connected)
                return Reject("NOT_CONNECTED", out rejection);
            if (maxRows < 1 || maxRows > 25)
                return Reject("INVALID_ROOM_LIST_LIMIT", out rejection);
            try
            {
                _roomTransport.FetchPublicWaitingRooms(maxRows, completed);
                return true;
            }
            catch (Exception exception)
            {
                return Reject("PUBLIC_ROOM_LIST_FAILED: " + exception.Message, out rejection);
            }
        }

        /// <summary>
        /// Creates a WAITING room after ConnectAuthenticated. The room descriptor
        /// is validated locally and remains pending until the gateway returns the
        /// authoritative Firestore room document through RoomDescriptorReceived.
        /// </summary>
        public bool TryCreateRoom(NetworkRoomDescriptor room, out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (_roomTransport == null)
                return Reject("ROOM_TRANSPORT_REQUIRED", out rejection);
            if (ConnectionState != NetworkConnectionState.Connected)
                return Reject("NOT_CONNECTED", out rejection);
            if (Room != null)
                return Reject("ROOM_ALREADY_ACTIVE", out rejection);
            if (room == null)
                return Reject("ROOM_DESCRIPTOR_MISSING", out rejection);
            if (room.HostUid != LocalUid)
                return Reject("ROOM_HOST_MUST_MATCH_LOCAL_UID", out rejection);
            if (room.Status != NetworkRoomStatus.Waiting ||
                room.MemberUids == null || room.MemberUids.Count != 1 ||
                room.MemberUids[0] != LocalUid ||
                room.Members == null || room.Members.Count != 1 ||
                room.Members[0] == null || room.Members[0].Uid != LocalUid ||
                !room.Members[0].IsHost || !room.Members[0].Ready)
                return Reject("NEW_ROOM_MUST_START_WITH_READY_CREATOR", out rejection);

            if (!TryValidateRoomDescriptor(room, out rejection))
                return false;

            try
            {
                _requestedRoomId = room.RoomId;
                _requestedRoomCode = null;
                _roomTransport.CreateRoom(room);
                LastError = null;
                return true;
            }
            catch (Exception exception)
            {
                _requestedRoomId = null;
                LastError = "ROOM_CREATE_FAILED: " + exception.Message;
                rejection = LastError;
                return false;
            }
        }

        /// <summary>
        /// Requests the authoritative host transition from WAITING to PLAYING.
        /// The descriptor remains WAITING until the backend commits and the room
        /// listener returns the new descriptor; no local authority is granted early.
        /// </summary>
        public bool TryLaunchRoom(
            NetworkGameSnapshot initialSnapshot,
            Action<bool, string> completed,
            out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            var launchTransport = _transport as ICommonspolyRoomLaunchTransport;
            if (launchTransport == null)
                return Reject("ROOM_LAUNCH_TRANSPORT_REQUIRED", out rejection);
            if (ConnectionState != NetworkConnectionState.Connected)
                return Reject("NOT_CONNECTED", out rejection);
            if (Room == null)
                return Reject("NO_ACTIVE_ROOM", out rejection);
            if (!IsHost)
                return Reject("HOST_ONLY_ROOM_LAUNCH", out rejection);
            if (Room.Status != NetworkRoomStatus.Waiting)
                return Reject("ROOM_NOT_WAITING", out rejection);
            if (initialSnapshot == null ||
                initialSnapshot.RoomId != Room.RoomId ||
                initialSnapshot.HostUid != LocalUid ||
                initialSnapshot.StateVersion != Room.StateVersion + 1 ||
                initialSnapshot.Status != NetworkRoomStatus.Playing ||
                initialSnapshot.Round != 1 ||
                initialSnapshot.ActivePlayerIndex != 0 ||
                initialSnapshot.Phase != "PLAYER_TURN_READY" ||
                initialSnapshot.GameResult != "NONE" ||
                initialSnapshot.TileStates == null ||
                initialSnapshot.TileStates.Count != CommonspolySnapshotMapper.TileStateCount ||
                initialSnapshot.Players == null || initialSnapshot.Players.Count != 4 ||
                initialSnapshot.Speculators == null ||
                initialSnapshot.Speculators.Count < 1 ||
                initialSnapshot.Speculators.Count > CommonspolySnapshotMapper.MaximumSpeculators)
                return Reject("INVALID_INITIAL_LAUNCH_SNAPSHOT", out rejection);

            try
            {
                LastError = null;
                launchTransport.LaunchRoom(initialSnapshot, (success, error) =>
                {
                    LastError = success ? null :
                        ("ROOM_LAUNCH_FAILED: " + (error ?? "FIRESTORE_TRANSACTION_REJECTED"));
                    completed?.Invoke(success, success ? null : LastError);
                });
                return true;
            }
            catch (Exception exception)
            {
                LastError = "ROOM_LAUNCH_FAILED: " + exception.Message;
                rejection = LastError;
                return false;
            }
        }

        public void ConnectByRoomCode(string localUid, string roomCode)
        {
            ThrowIfDisposed();
            if (_roomTransport == null)
                throw new NotSupportedException("ROOM_TRANSPORT_REQUIRED");
            if (string.IsNullOrWhiteSpace(localUid))
                throw new ArgumentException("Local UID is required.", nameof(localUid));

            string normalized = CommonspolyRoomLifecycleRules.NormalizeRoomCode(roomCode);
            if (!CommonspolyRoomLifecycleRules.IsValidRoomCode(normalized))
                throw new ArgumentException("Invalid room code.", nameof(roomCode));

            LocalUid = localUid;
            Room = null;
            PreviousHostUid = null;
            LatestSnapshot = null;
            ClearActionCaches();
            RoomChanged?.Invoke(null);
            _requestedRoomId = null;
            _requestedRoomCode = normalized;
            var authenticatedTransport = _transport as CommonspolyAuthenticatedRoomTransport;
            if (authenticatedTransport != null) authenticatedTransport.ExpectedUid = localUid;
            SetConnectionState(NetworkConnectionState.Connecting);
            _transport.Connect();
            _roomTransport.JoinRoomByCode(normalized);
        }

        public void SetRoomDescriptor(NetworkRoomDescriptor room)
        {
            ThrowIfDisposed();
            string rejection;
            if (!TryValidateRoomDescriptor(room, out rejection))
                throw new InvalidOperationException(rejection);
            NetworkRoomDescriptor previousRoom = Room;
            RememberPreviousHost(previousRoom, room);
            ResetPendingActionEpochOnHostChange(previousRoom, room);
            Room = room;
            LastError = null;
            RoomChanged?.Invoke(room);
        }

        private void OnRoomDescriptorReceived(NetworkRoomDescriptor room)
        {
            string rejection;
            if (!TryValidateRoomDescriptor(room, out rejection))
            {
                LastError = rejection;
                return;
            }
            NetworkRoomDescriptor previousRoom = Room;
            RememberPreviousHost(previousRoom, room);
            ResetPendingActionEpochOnHostChange(previousRoom, room);
            Room = room;
            LastError = null;
            RoomChanged?.Invoke(room);
        }

        private void ResetPendingActionEpochOnHostChange(
            NetworkRoomDescriptor previous,
            NetworkRoomDescriptor incoming)
        {
            if (previous == null || incoming == null ||
                previous.RoomId != incoming.RoomId ||
                string.Equals(previous.HostUid, incoming.HostUid, StringComparison.Ordinal))
                return;

            // Completion payloads are bound to the host epoch that created them.
            // Once Firestore announces a different host, a delayed callback or retry
            // from this session must never commit an old snapshot under a later lease.
            // The new host will rediscover every still-unprocessed action from Firestore.
            _receivedIds.Clear();
            _receivedOrder.Clear();
            _pendingCompletions.Clear();
        }

        private void RememberPreviousHost(NetworkRoomDescriptor current, NetworkRoomDescriptor incoming)
        {
            if (incoming == null) return;
            if (current == null || current.RoomId != incoming.RoomId)
            {
                PreviousHostUid = null;
                return;
            }

            if (!string.Equals(current.HostUid, incoming.HostUid, StringComparison.Ordinal))
                PreviousHostUid = current.HostUid;
        }

        private bool TryValidateRoomDescriptor(NetworkRoomDescriptor room, out string rejection)
        {
            rejection = null;
            if (room == null)
                return Reject("ROOM_DESCRIPTOR_MISSING", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(room.RoomId))
                return Reject("INVALID_ROOM_ID", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidRoomCode(room.RoomCode) ||
                room.RoomCode != room.RoomId.Substring(5))
                return Reject("ROOM_CODE_ID_MISMATCH", out rejection);
            if (room.Status != NetworkRoomStatus.Waiting &&
                room.Status != NetworkRoomStatus.Playing &&
                room.Status != NetworkRoomStatus.Finished)
                return Reject("INVALID_ROOM_STATUS", out rejection);
            if (!string.IsNullOrEmpty(_requestedRoomId) && room.RoomId != _requestedRoomId)
                return Reject("ROOM_ID_MISMATCH", out rejection);
            if (!string.IsNullOrEmpty(_requestedRoomCode) &&
                CommonspolyRoomLifecycleRules.NormalizeRoomCode(room.RoomCode) != _requestedRoomCode)
                return Reject("ROOM_CODE_MISMATCH", out rejection);
            if (Room != null && Room.RoomId == room.RoomId)
            {
                if (room.StateVersion < Room.StateVersion)
                    return Reject("STALE_ROOM_STATE_VERSION", out rejection);
                if (room.HostHeartbeatAtUnixMilliseconds < Room.HostHeartbeatAtUnixMilliseconds)
                    return Reject("STALE_HOST_HEARTBEAT", out rejection);
            }
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(room.HostUid))
                return Reject("INVALID_HOST_UID", out rejection);
            if (room.MaxPlayers < 2 || room.MaxPlayers > CommonspolyRoomLifecycleRules.MaximumMembers)
                return Reject("INVALID_ROOM_CAPACITY", out rejection);
            if (room.StateVersion < 1 || room.StateVersion > 999999)
                return Reject("INVALID_STATE_VERSION", out rejection);
            if (room.Round < 1 || room.Round > 20)
                return Reject("INVALID_ROOM_ROUND", out rejection);
            if (room.ActivePlayerIndex < 0 || room.ActivePlayerIndex > 7)
                return Reject("INVALID_ACTIVE_PLAYER", out rejection);
            if (room.MemberUids == null || room.MemberUids.Count < 1 ||
                room.MemberUids.Count > room.MaxPlayers || room.Members == null ||
                room.Members.Count != room.MemberUids.Count)
                return Reject("INVALID_ROOM_MEMBERSHIP", out rejection);
            if (!room.MemberUids.Contains(room.HostUid))
                return Reject("HOST_NOT_ROOM_MEMBER", out rejection);
            if (!string.IsNullOrEmpty(LocalUid) && !room.MemberUids.Contains(LocalUid))
                return Reject("LOCAL_USER_NOT_ROOM_MEMBER", out rejection);

            var uniqueUids = new HashSet<string>();
            for (int i = 0; i < room.MemberUids.Count; i++)
            {
                string uid = room.MemberUids[i];
                if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(uid) ||
                    !uniqueUids.Add(uid) || room.Members[i] == null ||
                    room.Members[i].Uid != uid)
                    return Reject("ROOM_MEMBER_ORDER_MISMATCH", out rejection);
            }
            return true;
        }

        public bool TrySubmitAction(NetworkActionEnvelope action, out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (ConnectionState != NetworkConnectionState.Connected)
                return Reject("NOT_CONNECTED", out rejection);
            if (Room == null || action == null)
                return Reject("NO_ACTIVE_ROOM", out rejection);
            if (Room.Status == NetworkRoomStatus.Finished)
                return Reject("ROOM_FINISHED", out rejection);
            if (Room.Status != NetworkRoomStatus.Playing)
                return Reject("ROOM_NOT_PLAYING", out rejection);
            if (IsHost)
                return Reject("HOST_ACTIONS_ARE_LOCAL", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(action.ActionId) ||
                !CommonspolyRoomLifecycleRules.IsValidMemberUid(action.Uid) ||
                !Enum.IsDefined(typeof(NetworkActionKind), action.Kind))
                return Reject("INVALID_ACTION_IDENTITY", out rejection);
            if (action.DisplayAlias == null || action.DisplayAlias.Length < 1 ||
                action.DisplayAlias.Length > 32 ||
                action.PayloadJson == null || action.PayloadJson.Length > CommonspolyFirestoreWireMapper.MaximumActionPayloadLength)
                return Reject("INVALID_ACTION_PAYLOAD", out rejection);
            if (action.RoomId != Room.RoomId || action.Uid != LocalUid)
                return Reject("ACTION_IDENTITY_MISMATCH", out rejection);
            if (!Room.MemberUids.Contains(LocalUid))
                return Reject("NOT_ROOM_MEMBER", out rejection);
            NetworkMemberInfo localMember = null;
            if (Room.Members != null)
            {
                for (int i = 0; i < Room.Members.Count; i++)
                {
                    if (Room.Members[i] != null && Room.Members[i].Uid == LocalUid)
                    {
                        localMember = Room.Members[i];
                        break;
                    }
                }
            }
            if (localMember == null || localMember.DisplayAlias != action.DisplayAlias)
                return Reject("DISPLAY_ALIAS_MISMATCH", out rejection);
            if (action.HostUid != Room.HostUid)
                return Reject("HOST_EPOCH_MISMATCH", out rejection);
            if (action.TargetRound != Room.Round)
                return Reject("ROUND_MISMATCH", out rejection);

            _transport.SendAction(action);
            return true;
        }

        public bool TryPublishSnapshot(NetworkGameSnapshot snapshot, out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (_roomTransport == null)
                return Reject("ROOM_TRANSPORT_REQUIRED", out rejection);
            if (ConnectionState != NetworkConnectionState.Connected)
                return Reject("NOT_CONNECTED", out rejection);
            if (Room == null || snapshot == null)
                return Reject("NO_ACTIVE_ROOM", out rejection);
            if (!IsHost)
                return Reject("HOST_ONLY_SNAPSHOT_PUBLICATION", out rejection);
            if (Room.Status == NetworkRoomStatus.Finished)
                return Reject("ROOM_FINISHED", out rejection);
            if (Room.Status != NetworkRoomStatus.Playing)
                return Reject("ROOM_NOT_PLAYING", out rejection);
            if (snapshot.RoomId != Room.RoomId || snapshot.HostUid != LocalUid || snapshot.HostUid != Room.HostUid)
                return Reject("SNAPSHOT_AUTHORITY_MISMATCH", out rejection);
            if (snapshot.StateVersion != Room.StateVersion + 1 ||
                snapshot.StateVersion < 1 || snapshot.StateVersion > 999999)
                return Reject("SNAPSHOT_VERSION_NOT_NEXT", out rejection);
            if (snapshot.Round < 1 || snapshot.Round > 20 ||
                snapshot.ActivePlayerIndex < 0 || snapshot.ActivePlayerIndex > 7)
                return Reject("INVALID_SNAPSHOT_TURN", out rejection);
            if (snapshot.TileStates == null || snapshot.TileStates.Count != CommonspolySnapshotMapper.TileStateCount)
                return Reject("INVALID_TILE_SNAPSHOT", out rejection);
            for (int i = 0; i < snapshot.TileStates.Count; i++)
            {
                string tileState = snapshot.TileStates[i];
                if (tileState != "PRIVATE" && tileState != "PUBLIC" &&
                    tileState != "COMMON" && tileState != "NONE")
                    return Reject("INVALID_TILE_STATE", out rejection);
            }
            if (snapshot.Players == null || snapshot.Players.Count < 2 ||
                snapshot.Players.Count > CommonspolySnapshotMapper.MaximumPlayers ||
                snapshot.ActivePlayerIndex >= snapshot.Players.Count ||
                !HasValidPlayerSummaries(snapshot.Players))
                return Reject("INVALID_PLAYER_SNAPSHOT", out rejection);
            if (snapshot.Speculators == null ||
                snapshot.Speculators.Count > CommonspolySnapshotMapper.MaximumSpeculators ||
                !HasValidSpeculatorSummaries(snapshot.Speculators))
                return Reject("INVALID_SPECULATOR_SNAPSHOT", out rejection);
            if (!Enum.IsDefined(typeof(NetworkRoomStatus), snapshot.Status) ||
                (snapshot.Status != NetworkRoomStatus.Playing && snapshot.Status != NetworkRoomStatus.Finished))
                return Reject("INVALID_SNAPSHOT_STATUS", out rejection);
            if (!IsKnownSnapshotPhase(snapshot.Phase) ||
                !IsKnownSnapshotModal(snapshot.ActiveModal) ||
                !IsKnownSnapshotWeather(snapshot.WeatherMode) ||
                !IsKnownSnapshotResult(snapshot.GameResult))
                return Reject("INVALID_SNAPSHOT_ENUM_VALUE", out rejection);
            if ((snapshot.Status == NetworkRoomStatus.Finished) != (snapshot.Phase == "GAME_OVER") ||
                (snapshot.Status == NetworkRoomStatus.Finished && snapshot.GameResult == "NONE") ||
                (snapshot.Status == NetworkRoomStatus.Playing && snapshot.GameResult != "NONE"))
                return Reject("SNAPSHOT_STATUS_PHASE_MISMATCH", out rejection);
            if (snapshot.CurrentDiceRoll < 0 || snapshot.CurrentDiceRoll > 6 ||
                snapshot.WeatherIntensityPercent < 20 || snapshot.WeatherIntensityPercent > 100 ||
                snapshot.ActiveCrisisTurns < 0 || snapshot.ActiveCrisisTurns > 20 ||
                snapshot.ActiveDecisionVotesCount < 0 || snapshot.ActiveDecisionVotesCount > 8 ||
                (snapshot.ActiveCrisisId ?? string.Empty).Length > 64 ||
                (snapshot.ActiveDecisionId ?? string.Empty).Length > 64 ||
                (snapshot.CurrentGlobalCardId ?? string.Empty).Length > 64 ||
                (snapshot.CurrentSituationCardId ?? string.Empty).Length > 64 ||
                (snapshot.GameResultDetails ?? string.Empty).Length > 240 ||
                (string.IsNullOrEmpty(snapshot.ActiveCrisisId) && snapshot.ActiveCrisisTurns != 0) ||
                (string.IsNullOrEmpty(snapshot.ActiveDecisionId) && snapshot.ActiveDecisionVotesCount != 0))
                return Reject("INVALID_SNAPSHOT_FIELD_RANGE", out rejection);
            if (snapshot.RecentChats == null || snapshot.RecentChats.Count > 12)
                return Reject("INVALID_RECENT_CHAT_SNAPSHOT", out rejection);
            for (int i = 0; i < snapshot.RecentChats.Count; i++)
                if (snapshot.RecentChats[i] == null || snapshot.RecentChats[i].Length > 180)
                    return Reject("INVALID_RECENT_CHAT_LINE", out rejection);

            _roomTransport.PublishSnapshot(snapshot);

            Room.StateVersion = snapshot.StateVersion;
            Room.Round = snapshot.Round;
            Room.ActivePlayerIndex = snapshot.ActivePlayerIndex;
            Room.Status = snapshot.Status;
            LatestSnapshot = snapshot;
            PreviousHostUid = null;
            RoomChanged?.Invoke(Room);
            return true;
        }

        public bool TryAcceptSnapshot(NetworkGameSnapshot snapshot, out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (snapshot == null || Room == null)
                return Reject("NO_ACTIVE_ROOM", out rejection);
            if (snapshot.RoomId != Room.RoomId)
                return Reject("ROOM_MISMATCH", out rejection);
            if (snapshot.HostUid != Room.HostUid)
                return Reject("UNAUTHORIZED_HOST", out rejection);
            if (!Enum.IsDefined(typeof(NetworkRoomStatus), snapshot.Status) ||
                (snapshot.Status != NetworkRoomStatus.Playing && snapshot.Status != NetworkRoomStatus.Finished))
                return Reject("INVALID_SNAPSHOT_STATUS", out rejection);
            if (Room.Status == NetworkRoomStatus.Finished && snapshot.Status != NetworkRoomStatus.Finished)
                return Reject("ROOM_ALREADY_FINISHED", out rejection);

            int lastAppliedVersion = LatestSnapshot == null ? 0 : LatestSnapshot.StateVersion;
            if (snapshot.StateVersion <= lastAppliedVersion || snapshot.StateVersion < Room.StateVersion)
                return Reject("STALE_OR_DUPLICATE_VERSION", out rejection);
            if (snapshot.StateVersion < 1 || snapshot.StateVersion > 999999)
                return Reject("INVALID_STATE_VERSION", out rejection);
            if (snapshot.Round < 1 || snapshot.Round > 20)
                return Reject("INVALID_ROUND", out rejection);
            if (snapshot.ActivePlayerIndex < 0 || snapshot.ActivePlayerIndex > 7)
                return Reject("INVALID_ACTIVE_PLAYER", out rejection);
            if ((snapshot.Status == NetworkRoomStatus.Finished) != (snapshot.Phase == "GAME_OVER") ||
                (snapshot.Status == NetworkRoomStatus.Finished && snapshot.GameResult == "NONE"))
                return Reject("SNAPSHOT_STATUS_PHASE_MISMATCH", out rejection);
            if (snapshot.TileStates == null || snapshot.TileStates.Count != 40)
                return Reject("INVALID_TILE_SNAPSHOT", out rejection);
            for (int i = 0; i < snapshot.TileStates.Count; i++)
            {
                string state = snapshot.TileStates[i];
                if (state != "PRIVATE" && state != "PUBLIC" && state != "COMMON" && state != "NONE")
                    return Reject("INVALID_TILE_STATE", out rejection);
            }

            LatestSnapshot = snapshot;
            Room.StateVersion = snapshot.StateVersion;
            Room.Round = snapshot.Round;
            Room.ActivePlayerIndex = snapshot.ActivePlayerIndex;
            Room.Status = snapshot.Status;
            RoomChanged?.Invoke(Room);
            SnapshotApplied?.Invoke(snapshot);
            return true;
        }

        /// <summary>
        /// Requests an atomic host takeover from the authenticated room gateway.
        /// The local authority is not changed optimistically: wait for the validated
        /// room descriptor carrying the new host UID and server heartbeat timestamp.
        /// </summary>
        /// <summary>
        /// Sends a heartbeat only for the currently authenticated host. The Firestore
        /// transaction and security rules remain authoritative for the heartbeat time.
        /// </summary>
        public bool TrySendHostHeartbeat(out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (_roomTransport == null)
                return Reject("ROOM_TRANSPORT_REQUIRED", out rejection);
            if (ConnectionState != NetworkConnectionState.Connected)
                return Reject("NOT_CONNECTED", out rejection);
            if (Room == null)
                return Reject("NO_ACTIVE_ROOM", out rejection);
            if (!IsHost)
                return Reject("HOST_ONLY_HEARTBEAT", out rejection);
            if (Room.Status == NetworkRoomStatus.Finished)
                return Reject("ROOM_FINISHED", out rejection);

            try
            {
                _roomTransport.SendHostHeartbeat();
                LastError = null;
                return true;
            }
            catch (Exception exception)
            {
                LastError = "HOST_HEARTBEAT_FAILED: " + exception.Message;
                rejection = LastError;
                return false;
            }
        }

        public bool TryClaimHost(long nowUnixMilliseconds, out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (_roomTransport == null)
                return Reject("ROOM_TRANSPORT_REQUIRED", out rejection);
            if (ConnectionState != NetworkConnectionState.Connected)
                return Reject("NOT_CONNECTED", out rejection);
            if (Room == null)
                return Reject("NO_ACTIVE_ROOM", out rejection);

            if (!CommonspolyRoomLifecycleRules.CanClaimHost(
                Room, LocalUid, Room.HostHeartbeatAtUnixMilliseconds, nowUnixMilliseconds, out rejection))
                return false;

            try
            {
                _roomTransport.ClaimHost(LocalUid);
                LastError = null;
                return true;
            }
            catch (Exception exception)
            {
                LastError = "HOST_CLAIM_FAILED: " + exception.Message;
                rejection = LastError;
                return false;
            }
        }

        public void SubscribeToPendingActions()
        {
            ThrowIfDisposed();
            if (_roomTransport == null)
                throw new NotSupportedException("ROOM_TRANSPORT_REQUIRED");
            if (Room == null || Room.Status != NetworkRoomStatus.Playing)
                throw new InvalidOperationException("ROOM_NOT_PLAYING");
            if (!IsHost)
                throw new InvalidOperationException("HOST_ONLY_ACTION_SUBSCRIPTION");
            _roomTransport.SubscribeToPendingActions(OnPendingActionsReceived);
        }

        public bool TryCompletePendingAction(string actionId)
        {
            return TryCompletePendingAction(
                actionId, NetworkActionResultStatus.Accepted, "OK");
        }

        public bool TryCompletePendingAction(
            string actionId, NetworkActionResultStatus resultStatus, string resultCode)
        {
            return TryCommitPendingAction(
                actionId, resultStatus, resultCode, null, null, null);
        }

        /// <summary>
        /// Atomically commits an action receipt with its resulting room snapshot
        /// and optional disconnected-member list. The callback is notified for
        /// each attempt; callers must remain paused after failure because the same
        /// immutable payload is retried.
        /// </summary>
        public bool TryCommitPendingAction(
            string actionId,
            NetworkActionResultStatus resultStatus,
            string resultCode,
            NetworkGameSnapshot snapshot,
            IList<string> disconnectedUids,
            Action<bool, string> completed)
        {
            ThrowIfDisposed();
            if (_roomTransport == null || !IsHost || Room == null ||
                Room.Status != NetworkRoomStatus.Playing ||
                string.IsNullOrWhiteSpace(actionId) ||
                !_receivedIds.Contains(actionId) || _processedIds.Contains(actionId) ||
                (resultStatus != NetworkActionResultStatus.Accepted &&
                 resultStatus != NetworkActionResultStatus.Rejected))
                return false;

            if ((snapshot != null || disconnectedUids != null) &&
                !(_transport is ICommonspolyActionCommitTransport))
                return false;
            if (snapshot != null &&
                (snapshot.RoomId != Room.RoomId || snapshot.HostUid != LocalUid ||
                 snapshot.StateVersion != Room.StateVersion + 1 ||
                 snapshot.StateVersion < 1 || snapshot.StateVersion > 999999))
                return false;

            PendingActionCompletion pending;
            if (_pendingCompletions.TryGetValue(actionId, out pending))
            {
                if (pending.Status != resultStatus ||
                    pending.Code != (resultCode ?? string.Empty) ||
                    (pending.Snapshot == null) != (snapshot == null) ||
                    (pending.Snapshot != null &&
                     pending.Snapshot.StateVersion != snapshot.StateVersion))
                    return false;
            }
            else
            {
                pending = new PendingActionCompletion
                {
                    Status = resultStatus,
                    Code = resultCode ?? string.Empty,
                    Snapshot = snapshot,
                    DisconnectedUids = disconnectedUids == null
                        ? null : new List<string>(disconnectedUids),
                    Completed = completed
                };
                _pendingCompletions.Add(actionId, pending);
            }

            if (completed != null)
                pending.Completed = completed;
            return TryStartPendingCompletion(actionId, pending);
        }

        /// <summary>
        /// Retries the persisted commit for an action whose game rules have already
        /// run. The stored snapshot and receipt are reused unchanged; gameplay is never
        /// replayed while a temporary Firestore commit outage is being recovered.
        /// </summary>
        public int RetryPendingActionCompletions(long nowUnixMilliseconds)
        {
            ThrowIfDisposed();
            // A pending commit may contain the final turn and therefore move
            // the room to FINISHED. Its receipt must remain retryable after that
            // transition so an unknown transaction result can be confirmed.
            if (!IsHost || Room == null ||
                (Room.Status != NetworkRoomStatus.Playing &&
                 Room.Status != NetworkRoomStatus.Finished) ||
                ConnectionState != NetworkConnectionState.Connected)
                return 0;

            var retryIds = new List<string>();
            foreach (var pair in _pendingCompletions)
                if (!pair.Value.InFlight &&
                    nowUnixMilliseconds >= pair.Value.RetryAtUnixMilliseconds)
                    retryIds.Add(pair.Key);

            int started = 0;
            for (int i = 0; i < retryIds.Count; i++)
            {
                PendingActionCompletion pending;
                if (_pendingCompletions.TryGetValue(retryIds[i], out pending) &&
                    TryStartPendingCompletion(retryIds[i], pending))
                    started++;
            }
            return started;
        }

        private bool TryStartPendingCompletion(
            string actionId, PendingActionCompletion pending)
        {
            if (pending == null || pending.InFlight || !_receivedIds.Contains(actionId))
                return false;

            pending.InFlight = true;
            var commitTransport = _transport as ICommonspolyActionCommitTransport;
            if (commitTransport != null)
            {
                try
                {
                    commitTransport.CommitAction(
                        actionId, pending.Status, pending.Code,
                        pending.Snapshot, pending.DisconnectedUids,
                        (success, error) =>
                            CompletePendingActionAcknowledgement(actionId, success, error));
                    return true;
                }
                catch (Exception exception)
                {
                    CompletePendingActionAcknowledgement(actionId, false, exception.Message);
                    return false;
                }
            }

            if (pending.Snapshot != null || pending.DisconnectedUids != null)
            {
                CompletePendingActionAcknowledgement(
                    actionId, false, "ATOMIC_ACTION_COMMIT_NOT_SUPPORTED");
                return false;
            }

            var completionTransport = _transport as ICommonspolyActionCompletionTransport;
            if (completionTransport == null)
            {
                try
                {
                    _roomTransport.MarkActionProcessed(actionId);
                    CompletePendingActionAcknowledgement(actionId, true, null);
                    return true;
                }
                catch (Exception exception)
                {
                    CompletePendingActionAcknowledgement(actionId, false, exception.Message);
                    return false;
                }
            }

            try
            {
                completionTransport.MarkActionProcessed(
                    actionId, pending.Status, pending.Code,
                    (success, error) => CompletePendingActionAcknowledgement(actionId, success, error));
                return true;
            }
            catch (Exception exception)
            {
                CompletePendingActionAcknowledgement(actionId, false, exception.Message);
                return false;
            }
        }

        private void CompletePendingActionAcknowledgement(
            string actionId, bool success, string error)
        {
            if (_disposed) return;
            PendingActionCompletion pending;
            if (!_pendingCompletions.TryGetValue(actionId, out pending))
                return;

            pending.InFlight = false;
            if (success)
            {
                TryMarkActionProcessed(actionId);
                _receivedIds.Remove(actionId);
                _pendingCompletions.Remove(actionId);

                if (pending.Snapshot != null && Room != null &&
                    pending.Snapshot.RoomId == Room.RoomId)
                {
                    if (LatestSnapshot == null ||
                        pending.Snapshot.StateVersion >= LatestSnapshot.StateVersion)
                        LatestSnapshot = pending.Snapshot;
                    if (pending.Snapshot.StateVersion >= Room.StateVersion)
                    {
                        Room.StateVersion = pending.Snapshot.StateVersion;
                        Room.Round = pending.Snapshot.Round;
                        Room.ActivePlayerIndex = pending.Snapshot.ActivePlayerIndex;
                        Room.Status = pending.Snapshot.Status;
                    }
                }
                if (pending.DisconnectedUids != null && Room != null)
                    Room.DisconnectedUids = new List<string>(pending.DisconnectedUids);
                if (pending.Snapshot != null || pending.DisconnectedUids != null)
                    RoomChanged?.Invoke(Room);

                LastError = null;
                pending.Completed?.Invoke(true, null);
                return;
            }

            pending.RetryAtUnixMilliseconds =
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + ActionCompletionRetryMilliseconds;
            LastError = "ACTION_COMMIT_RETRY_PENDING: " +
                (string.IsNullOrWhiteSpace(error) ? "UNKNOWN_ERROR" : error);
            pending.Completed?.Invoke(false, LastError);
        }

        private void OnActionResultReceived(NetworkActionResult result)
        {
            if (_disposed || result == null || Room == null ||
                result.RoomId != Room.RoomId || result.Uid != LocalUid ||
                !CommonspolyRoomLifecycleRules.IsValidMemberUid(result.ActionId) ||
                (result.Status != NetworkActionResultStatus.Accepted &&
                 result.Status != NetworkActionResultStatus.Rejected &&
                 result.Status != NetworkActionResultStatus.Failed))
                return;
            ActionResultReceived?.Invoke(result);
        }

        private void OnPendingActionsReceived(IList<NetworkRoomAction> actions)
        {
            if (_disposed || !IsHost || Room == null || Room.Status != NetworkRoomStatus.Playing ||
                actions == null || actions.Count == 0)
                return;

            var accepted = new List<NetworkRoomAction>();
            for (int i = 0; i < actions.Count; i++)
            {
                NetworkRoomAction action = actions[i];
                if (!IsValidPendingAction(action) || _processedIds.Contains(action.ActionId) ||
                    _receivedIds.Contains(action.ActionId))
                    continue;

                _receivedIds.Add(action.ActionId);
                _receivedOrder.Enqueue(action.ActionId);
                int retainedPending = 0;
                while (_receivedOrder.Count > ProcessedActionCacheLimit &&
                    retainedPending < _receivedOrder.Count)
                {
                    string expired = _receivedOrder.Dequeue();
                    if (_pendingCompletions.ContainsKey(expired))
                    {
                        _receivedOrder.Enqueue(expired);
                        retainedPending++;
                        continue;
                    }

                    _receivedIds.Remove(expired);
                    retainedPending = 0;
                }
                accepted.Add(action);
            }

            if (accepted.Count > 0)
            {
                accepted.Sort((a, b) => a.CreatedAtUnixMilliseconds.CompareTo(b.CreatedAtUnixMilliseconds));
                PendingActionsReceived?.Invoke(accepted);
            }
        }

        private bool IsValidPendingAction(NetworkRoomAction action)
        {
            if (action == null || action.Processed ||
                !CommonspolyRoomLifecycleRules.IsValidMemberUid(action.ActionId) ||
                !CommonspolyRoomLifecycleRules.IsValidMemberUid(action.Uid) ||
                !CommonspolyRoomLifecycleRules.IsValidMemberUid(action.HostUid) ||
                action.DisplayAlias == null || action.DisplayAlias.Length < 1 ||
                action.DisplayAlias.Length > 32 ||
                action.PayloadText == null || action.PayloadText.Length > CommonspolyFirestoreWireMapper.MaximumActionPayloadLength ||
                action.ResultStatus != NetworkActionResultStatus.Pending ||
                !string.IsNullOrEmpty(action.ResultCode) ||
                !Enum.IsDefined(typeof(NetworkActionKind), action.Kind))
                return false;

            NetworkMemberInfo sender = null;
            if (Room.Members != null)
            {
                for (int i = 0; i < Room.Members.Count; i++)
                {
                    if (Room.Members[i] != null && Room.Members[i].Uid == action.Uid)
                    {
                        sender = Room.Members[i];
                        break;
                    }
                }
            }
            if (sender == null)
            {
                // A member may have left the room while their intent was still queued.
                // Preserve the document so the bridge can close it with
                // ACTION_MEMBER_NOT_FOUND instead of silently stranding its owner.
                return true;
            }
            if (sender.DisplayAlias != action.DisplayAlias)
                return false;

            var envelope = new NetworkActionEnvelope
            {
                ActionId = action.ActionId,
                RoomId = Room.RoomId,
                Uid = action.Uid,
                HostUid = action.HostUid,
                DisplayAlias = action.DisplayAlias,
                TargetRound = action.TargetRound,
                Kind = action.Kind,
                PayloadJson = action.PayloadText
            };
            if (action.TargetRound < 1 || action.TargetRound > 20)
                return false;

            // Old-epoch and old-round intents stay visible to the successor so it can
            // return a terminal receipt instead of leaving the sender pending forever.
            if (action.HostUid != Room.HostUid || action.TargetRound != Room.Round)
                return true;

            string rejection;
            return CommonspolyRoomLifecycleRules.CanHostProcessAction(Room, LocalUid, envelope, out rejection);
        }

        public bool TryPublishMemberPresence(
            bool connected, Action<bool, string> completed, out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (_memberPresenceTransport == null)
                return Reject("MEMBER_PRESENCE_NOT_SUPPORTED", out rejection);
            if (Room == null || string.IsNullOrWhiteSpace(LocalUid) ||
                !Room.MemberUids.Contains(LocalUid))
                return Reject("NO_ACTIVE_ROOM_MEMBER", out rejection);
            if (connected && ConnectionState != NetworkConnectionState.Connected)
                return Reject("NOT_CONNECTED", out rejection);

            try
            {
                _memberPresenceTransport.PublishMemberPresence(connected, completed);
                return true;
            }
            catch (Exception exception)
            {
                return Reject("PRESENCE_PUBLISH_FAILED: " + exception.Message, out rejection);
            }
        }

        public bool SubscribeToMemberPresence(out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (_memberPresenceTransport == null)
                return Reject("MEMBER_PRESENCE_NOT_SUPPORTED", out rejection);
            if (!IsHost || Room == null)
                return Reject("HOST_ONLY", out rejection);
            try
            {
                _memberPresenceTransport.SubscribeToMemberPresence();
                return true;
            }
            catch (Exception exception)
            {
                return Reject("PRESENCE_SUBSCRIPTION_FAILED: " + exception.Message, out rejection);
            }
        }

        public bool TryReconcileMemberPresence(
            NetworkGameSnapshot snapshot,
            IList<string> disconnectedUids,
            Action<bool, string> completed,
            out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (_presenceReconciliationTransport == null)
                return Reject("PRESENCE_RECONCILIATION_NOT_SUPPORTED", out rejection);
            if (!IsHost || Room == null || Room.Status != NetworkRoomStatus.Playing)
                return Reject("HOST_ONLY_PLAYING_ROOM", out rejection);
            if (ConnectionState != NetworkConnectionState.Connected)
                return Reject("NOT_CONNECTED", out rejection);
            if (snapshot == null || snapshot.RoomId != Room.RoomId ||
                snapshot.HostUid != LocalUid ||
                snapshot.StateVersion != Room.StateVersion + 1)
                return Reject("PRESENCE_SNAPSHOT_NOT_NEXT", out rejection);
            if (disconnectedUids == null ||
                disconnectedUids.Count > CommonspolyRoomLifecycleRules.MaximumMembers)
                return Reject("INVALID_DISCONNECTED_MEMBER_LIST", out rejection);

            var unique = new HashSet<string>();
            for (int i = 0; i < disconnectedUids.Count; i++)
            {
                string uid = disconnectedUids[i];
                if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(uid) ||
                    uid == LocalUid || !Room.MemberUids.Contains(uid) || !unique.Add(uid))
                    return Reject("INVALID_DISCONNECTED_MEMBER", out rejection);
            }

            try
            {
                _presenceReconciliationTransport.ReconcileMemberPresence(
                    snapshot, new List<string>(disconnectedUids),
                    (success, error) =>
                    {
                        if (success && Room != null && Room.RoomId == snapshot.RoomId &&
                            Room.HostUid == snapshot.HostUid &&
                            Room.StateVersion <= snapshot.StateVersion &&
                            (LatestSnapshot == null ||
                             LatestSnapshot.StateVersion <= snapshot.StateVersion))
                        {
                            Room.StateVersion = snapshot.StateVersion;
                            Room.Round = snapshot.Round;
                            Room.ActivePlayerIndex = snapshot.ActivePlayerIndex;
                            Room.Status = snapshot.Status;
                            Room.DisconnectedUids = new List<string>(disconnectedUids);
                            LatestSnapshot = snapshot;
                            LastError = null;
                            RoomChanged?.Invoke(Room);
                        }
                        else if (!success)
                        {
                            LastError = error ?? "PRESENCE_RECONCILIATION_FAILED";
                        }
                        completed?.Invoke(success, error);
                    });
                return true;
            }
            catch (Exception exception)
            {
                return Reject("PRESENCE_RECONCILIATION_FAILED: " + exception.Message, out rejection);
            }
        }

        private void OnMemberPresenceReceived(IList<NetworkMemberPresence> presences)
        {
            if (_disposed || !IsHost || Room == null || presences == null)
                return;

            var copy = new List<NetworkMemberPresence>();
            var seen = new HashSet<string>();
            for (int i = 0; i < presences.Count; i++)
            {
                NetworkMemberPresence presence = presences[i];
                if (presence == null ||
                    !CommonspolyRoomLifecycleRules.IsValidMemberUid(presence.Uid) ||
                    !Room.MemberUids.Contains(presence.Uid) ||
                    presence.LastSeenAtUnixMilliseconds <= 0 ||
                    !seen.Add(presence.Uid))
                    continue;
                copy.Add(new NetworkMemberPresence
                {
                    Uid = presence.Uid,
                    Connected = presence.Connected,
                    LastSeenAtUnixMilliseconds = presence.LastSeenAtUnixMilliseconds
                });
            }
            MemberPresenceChanged?.Invoke(copy);
        }

        public bool TryUpdateDisconnectedMembers(IList<string> disconnectedUids, out string rejection)
        {
            ThrowIfDisposed();
            rejection = null;
            if (_roomTransport == null || Room == null)
                return Reject("ROOM_TRANSPORT_REQUIRED", out rejection);
            if (!IsHost)
                return Reject("HOST_ONLY", out rejection);
            if (disconnectedUids == null || disconnectedUids.Count > CommonspolyRoomLifecycleRules.MaximumMembers)
                return Reject("INVALID_DISCONNECTED_MEMBER_LIST", out rejection);

            var unique = new HashSet<string>();
            var next = new List<string>();
            for (int i = 0; i < disconnectedUids.Count; i++)
            {
                string uid = disconnectedUids[i];
                if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(uid) ||
                    !Room.MemberUids.Contains(uid) || !unique.Add(uid))
                    return Reject("INVALID_DISCONNECTED_MEMBER", out rejection);
                next.Add(uid);
            }

            _roomTransport.UpdateDisconnectedMembers(next);
            Room.DisconnectedUids = next;
            RoomChanged?.Invoke(Room);
            return true;
        }

        public bool TryMarkActionProcessed(string actionId)
        {
            ThrowIfDisposed();
            if (string.IsNullOrWhiteSpace(actionId) || _processedIds.Contains(actionId)) return false;
            _processedIds.Add(actionId);
            _processedOrder.Enqueue(actionId);
            while (_processedOrder.Count > ProcessedActionCacheLimit)
                _processedIds.Remove(_processedOrder.Dequeue());
            return true;
        }

        private void ClearActionCaches()
        {
            _processedIds.Clear();
            _processedOrder.Clear();
            _receivedIds.Clear();
            _receivedOrder.Clear();
            _pendingCompletions.Clear();
        }

        public void BeginReconnect()
        {
            ThrowIfDisposed();
            if (ConnectionState == NetworkConnectionState.Connected ||
                ConnectionState == NetworkConnectionState.Connecting)
                SetConnectionState(NetworkConnectionState.Reconnecting);
        }

        public void LeaveRoom()
        {
            ThrowIfDisposed();
            _transport.LeaveRoom();
            Room = null;
            PreviousHostUid = null;
            LatestSnapshot = null;
            ClearActionCaches();
            _requestedRoomId = null;
            _requestedRoomCode = null;
            RoomChanged?.Invoke(null);

            // Leaving a room must not sign the player out. The Firebase transport
            // keeps its verified identity and can immediately create or join another room.
            var authenticatedTransport = _transport as CommonspolyAuthenticatedRoomTransport;
            SetConnectionState(authenticatedTransport != null && authenticatedTransport.IsAuthenticated
                ? NetworkConnectionState.Connected
                : NetworkConnectionState.Disconnected);
        }

        private void OnSnapshotReceived(NetworkGameSnapshot snapshot)
        {
            string ignored;
            TryAcceptSnapshot(snapshot, out ignored);
        }

        private void OnConnectionStateChanged(NetworkConnectionState state)
        {
            SetConnectionState(state);
        }

        private void SetConnectionState(NetworkConnectionState state)
        {
            if (ConnectionState == state) return;
            ConnectionState = state;
            ConnectionChanged?.Invoke(state);
        }

        private static bool HasValidPlayerSummaries(IList<NetworkPlayerSummary> players)
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player == null || !CommonspolyRoomLifecycleRules.IsValidMemberUid(player.Id) ||
                    !seen.Add(player.Id) || string.IsNullOrWhiteSpace(player.Name) || player.Name.Length > 40 ||
                    string.IsNullOrWhiteSpace(player.Color) || player.Color.Length > 16 ||
                    (player.Controller != "HUMAN" && player.Controller != "BOT") ||
                    player.Care < 0 || player.Care > 6 || player.Occupy < 0 || player.Occupy > 6 ||
                    player.Share < 0 || player.Share > 6 || player.Regenerate < 0 || player.Regenerate > 6 ||
                    player.NeighborhoodReputation < -20 || player.NeighborhoodReputation > 20 ||
                    player.Wellness < 0 || player.Wellness > 99 ||
                    player.Legitimacy < 0 || player.Legitimacy > 99 ||
                    player.Position < 0 || player.Position > 100 ||
                    player.DetentionRoundsLeft < 0 || player.DetentionRoundsLeft > 10 ||
                    player.RoundsInAgora < 0 || player.RoundsInAgora > 10)
                    return false;
            }
            return true;
        }

        private static bool HasValidSpeculatorSummaries(IList<NetworkSpeculatorSummary> speculators)
        {
            var seen = new HashSet<int>();
            for (int i = 0; i < speculators.Count; i++)
            {
                var item = speculators[i];
                if (item == null || item.Id < 1 || !seen.Add(item.Id) ||
                    item.Position < 0 || item.Position > 100 ||
                    string.IsNullOrWhiteSpace(item.Name) || item.Name.Length > 40 ||
                    string.IsNullOrWhiteSpace(item.Color) || item.Color.Length > 16)
                    return false;
            }
            return true;
        }

        private static bool IsKnownSnapshotPhase(string value)
        {
            switch (value)
            {
                case "TITLE":
                case "SETUP":
                case "GLOBAL_CARD":
                case "PLAYER_TURN_READY":
                case "DICE_ROLLING":
                case "MOVE_ANIMATING":
                case "TILE_ACTION_DECISION":
                case "AGORA_COUNCIL":
                case "SPECULATOR_TURN":
                case "ROUND_TRANSITION":
                case "GAME_OVER":
                    return true;
                default: return false;
            }
        }

        private static bool IsKnownSnapshotModal(string value)
        {
            switch (value)
            {
                case "NONE":
                case "GLOBAL_CARD":
                case "SITUATION_CARD":
                case "SPECULATOR_ATTACK":
                case "AGORA_INSURRECTION":
                case "DETENTION_RESCUE":
                case "TRAGEDY_VOTE":
                case "BUREAUCRACY":
                case "CROWDFUNDING":
                case "ACHIEVEMENTS":
                case "RULES":
                case "NEIGHBORHOOD_DECISION":
                    return true;
                default: return false;
            }
        }

        private static bool IsKnownSnapshotWeather(string value)
        {
            return value == "AUTO" || value == "RAIN" || value == "SNOW" || value == "SUNNY";
        }

        private static bool IsKnownSnapshotResult(string value)
        {
            return value == "NONE" || value == "VICTORY" || value == "DRAW" || value == "DEFEAT";
        }

        private static bool Reject(string reason, out string rejection)
        {
            rejection = reason;
            return false;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(CommonspolyNetworkSession));
        }

        public void Dispose()
        {
            if (_disposed) return;
            _transport.SnapshotReceived -= OnSnapshotReceived;
            _transport.ConnectionStateChanged -= OnConnectionStateChanged;
            if (_roomTransport != null)
                _roomTransport.RoomDescriptorReceived -= OnRoomDescriptorReceived;
            if (_actionResultTransport != null)
                _actionResultTransport.ActionResultReceived -= OnActionResultReceived;
            if (_memberPresenceTransport != null)
                _memberPresenceTransport.MemberPresenceReceived -= OnMemberPresenceReceived;
            _disposed = true;
        }
    }
}
