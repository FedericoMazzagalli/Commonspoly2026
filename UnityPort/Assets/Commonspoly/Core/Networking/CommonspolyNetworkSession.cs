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
        private readonly ICommonspolyRoomTransport _roomTransport;
        private string _requestedRoomId;
        private string _requestedRoomCode;
        private bool _disposed;

        public NetworkConnectionState ConnectionState { get; private set; }
        public NetworkRoomDescriptor Room { get; private set; }
        public NetworkGameSnapshot LatestSnapshot { get; private set; }
        public string LocalUid { get; private set; }
        public string LastError { get; private set; }

        public event Action<NetworkGameSnapshot> SnapshotApplied;
        public event Action<NetworkConnectionState> ConnectionChanged;
        public event Action<NetworkRoomDescriptor> RoomChanged;

        public bool IsHost
        {
            get { return Room != null && !string.IsNullOrEmpty(LocalUid) && Room.HostUid == LocalUid; }
        }

        public CommonspolyNetworkSession(ICommonspolyTransport transport)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _roomTransport = transport as ICommonspolyRoomTransport;
            ConnectionState = NetworkConnectionState.Disconnected;
            _transport.SnapshotReceived += OnSnapshotReceived;
            _transport.ConnectionStateChanged += OnConnectionStateChanged;
            if (_roomTransport != null)
                _roomTransport.RoomDescriptorReceived += OnRoomDescriptorReceived;
        }

        public void Connect(string localUid, string roomId)
        {
            ThrowIfDisposed();
            if (string.IsNullOrWhiteSpace(localUid)) throw new ArgumentException("Local UID is required.", nameof(localUid));
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(roomId)) throw new ArgumentException("Room ID must match room_[A-Z0-9]{4,8}.", nameof(roomId));
            LocalUid = localUid;
            Room = null;
            LatestSnapshot = null;
            _requestedRoomId = roomId;
            _requestedRoomCode = null;
            var authenticatedTransport = _transport as CommonspolyAuthenticatedRoomTransport;
            if (authenticatedTransport != null) authenticatedTransport.ExpectedUid = localUid;
            SetConnectionState(NetworkConnectionState.Connecting);
            _transport.Connect();
            _transport.JoinRoom(roomId);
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
            LatestSnapshot = null;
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
            Room = room;
            LastError = null;
            RoomChanged?.Invoke(room);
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
            if (string.IsNullOrWhiteSpace(action.ActionId) || string.IsNullOrWhiteSpace(action.Uid))
                return Reject("INVALID_ACTION_IDENTITY", out rejection);
            if (action.RoomId != Room.RoomId || action.Uid != LocalUid)
                return Reject("ACTION_IDENTITY_MISMATCH", out rejection);
            if (!Room.MemberUids.Contains(LocalUid))
                return Reject("NOT_ROOM_MEMBER", out rejection);
            if (action.HostUid != Room.HostUid)
                return Reject("HOST_EPOCH_MISMATCH", out rejection);
            if (action.TargetRound != Room.Round)
                return Reject("ROUND_MISMATCH", out rejection);

            _transport.SendAction(action);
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
            if (Room.Status == NetworkRoomStatus.Finished)
                return Reject("ROOM_FINISHED", out rejection);
            if (snapshot.StateVersion <= Room.StateVersion)
                return Reject("STALE_OR_DUPLICATE_VERSION", out rejection);
            if (snapshot.Round < 1 || snapshot.Round > 20)
                return Reject("INVALID_ROUND", out rejection);
            if (snapshot.ActivePlayerIndex < 0 || snapshot.ActivePlayerIndex > 7)
                return Reject("INVALID_ACTIVE_PLAYER", out rejection);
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
            SnapshotApplied?.Invoke(snapshot);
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
            LatestSnapshot = null;
            _processedIds.Clear();
            _processedOrder.Clear();
            SetConnectionState(NetworkConnectionState.Disconnected);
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
            _disposed = true;
        }
    }
}
