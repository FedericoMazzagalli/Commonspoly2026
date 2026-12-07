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
        private bool _disposed;

        public NetworkConnectionState ConnectionState { get; private set; }
        public NetworkRoomDescriptor Room { get; private set; }
        public NetworkGameSnapshot LatestSnapshot { get; private set; }
        public string LocalUid { get; private set; }
        public string LastError { get; private set; }

        public event Action<NetworkGameSnapshot> SnapshotApplied;
        public event Action<NetworkConnectionState> ConnectionChanged;

        public bool IsHost
        {
            get { return Room != null && !string.IsNullOrEmpty(LocalUid) && Room.HostUid == LocalUid; }
        }

        public CommonspolyNetworkSession(ICommonspolyTransport transport)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            ConnectionState = NetworkConnectionState.Disconnected;
            _transport.SnapshotReceived += OnSnapshotReceived;
            _transport.ConnectionStateChanged += OnConnectionStateChanged;
        }

        public void Connect(string localUid, string roomId)
        {
            ThrowIfDisposed();
            if (string.IsNullOrWhiteSpace(localUid)) throw new ArgumentException("Local UID is required.", nameof(localUid));
            if (!IsValidRoomId(roomId)) throw new ArgumentException("Room ID must match room_[A-Z0-9]{4,8}.", nameof(roomId));
            LocalUid = localUid;
            SetConnectionState(NetworkConnectionState.Connecting);
            _transport.Connect();
            _transport.JoinRoom(roomId);
        }

        public void SetRoomDescriptor(NetworkRoomDescriptor room)
        {
            ThrowIfDisposed();
            if (room == null) throw new ArgumentNullException(nameof(room));
            if (!IsValidRoomId(room.RoomId)) throw new ArgumentException("Invalid room ID.", nameof(room));
            if (room.MaxPlayers < 2 || room.MaxPlayers > 4) throw new ArgumentOutOfRangeException(nameof(room.MaxPlayers));
            if (room.MemberUids == null || room.MemberUids.Count > room.MaxPlayers)
                throw new InvalidOperationException("Room member count exceeds capacity.");
            Room = room;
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
            if (action.ExpectedStateVersion != Room.StateVersion)
                return Reject("STALE_STATE_VERSION", out rejection);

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

        private static bool IsValidRoomId(string roomId)
        {
            if (string.IsNullOrEmpty(roomId) || !roomId.StartsWith("room_", StringComparison.Ordinal)) return false;
            string code = roomId.Substring(5);
            if (code.Length < 4 || code.Length > 8) return false;
            for (int i = 0; i < code.Length; i++)
            {
                char c = code[i];
                if (!((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))) return false;
            }
            return true;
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
            _disposed = true;
        }
    }
}
