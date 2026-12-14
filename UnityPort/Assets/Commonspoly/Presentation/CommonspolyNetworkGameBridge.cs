using System;
using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Networking;
using UnityEngine;

namespace Commonspoly.Presentation
{
    /// <summary>
    /// Connects the authoritative online room session to the Unity game session.
    /// Transport callbacks only enqueue work; all GameObject and gameplay operations run in Update.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CommonspolyNetworkGameBridge : MonoBehaviour
    {
        private const float HostHeartbeatIntervalSeconds =
            CommonspolyRoomLifecycleRules.HeartbeatIntervalMilliseconds / 1000f;
        private const float HostClaimRetryIntervalSeconds = 5f;
        private const float HostRecoverySnapshotGraceSeconds = 5f;
        private const float MemberPresenceHeartbeatSeconds =
            CommonspolyRoomLifecycleRules.HeartbeatIntervalMilliseconds / 1000f;
        private const float MemberPresenceEvaluationSeconds = 5f;

        private readonly object _queueLock = new object();
        private readonly Queue<NetworkRoomAction> _pendingActions = new Queue<NetworkRoomAction>();
        private readonly Queue<NetworkActionResult> _pendingActionResults =
            new Queue<NetworkActionResult>();
        private IList<NetworkMemberPresence> _latestMemberPresence =
            new List<NetworkMemberPresence>();
        private int _memberPresenceRevision;
        private bool _hasMemberPresenceSnapshot;
        private bool _memberPresenceReconciliationPending;
        private bool _memberPresenceReconciliationInFlight;
        private int _memberPresenceCommitEpoch;
        private string _memberPresenceRoomKey;
        private float _nextMemberPresenceHeartbeatAt;
        private float _nextMemberPresenceEvaluationAt;
        private float _nextMemberPresenceReconcileAttemptAt;
        private long _presenceServerTimeAnchorUnixMilliseconds;
        private float _presenceRealtimeAnchorSeconds;
        private NetworkGameSnapshot _pendingSnapshot;
        private bool _hasPendingSnapshot;
        private CommonspolyNetworkSession _network;
        private CommonspolyGameSession _game;
        private string _subscribedRoomKey;
        private int _lastAppliedSnapshotVersion;
        private bool _hostStateDirty;
        private bool _actionCommitInFlight;
        private string _actionCommitRoomKey;
        private int _gameStateRevision;
        private float _nextHostPublishAttemptAt;
        private float _nextHostHeartbeatAt;
        private float _nextHostClaimAttemptAt;
        private string _hostLeaseRoomKey;
        private bool _roomChangedPending;
        private bool _connectionRestoredPending;
        private bool _hostRecoveryPending;
        private bool _hostRecoveryFailureReported;
        private float _hostRecoveryStartedAt;
        private string _hostRecoveryRoomKey;
        private bool _guestSeatReclaimPending;
        private bool _guestSeatReclaimAwaitingSnapshot;
        private string _guestSeatReclaimRoomKey;
        private string _guestSeatReclaimActionId;
        private string _observedRoomHostKey;
        private float _nextGuestSeatReclaimAttemptAt;
        private bool _initialized;

        public int LastAppliedSnapshotVersion => _lastAppliedSnapshotVersion;

        public event Action<string, string> ChatReceived;
        public event Action<string, string> ActionRejected;
        public event Action<IList<string>> SnapshotWarnings;

        public void Initialize(CommonspolyNetworkSession network, CommonspolyGameSession game)
        {
            if (network == null) throw new ArgumentNullException(nameof(network));
            if (game == null) throw new ArgumentNullException(nameof(game));
            Shutdown();

            _network = network;
            _game = game;
            _game.UiSetNetworkBridge(this);
            _network.RoomChanged += HandleRoomChanged;
            _network.ConnectionChanged += HandleConnectionChanged;
            _network.PendingActionsReceived += EnqueueActions;
            _network.ActionResultReceived += EnqueueActionResult;
            _network.MemberPresenceChanged += EnqueueMemberPresence;
            _network.SnapshotApplied += EnqueueSnapshot;
            _game.StateChanged += HandleGameStateChanged;
            _initialized = true;
            _hostStateDirty = _network.IsHost;
            lock (_queueLock) _roomChangedPending = true;
            if (!_network.IsHost && _network.Room != null &&
                _network.Room.Status == NetworkRoomStatus.Playing)
            {
                // Re-attaching the bridge to an already joined match (for example
                // after reopening the client) must also offer the current member a
                // reclaim attempt when their seat was handed to a BOT.
                _guestSeatReclaimPending = true;
                _guestSeatReclaimRoomKey =
                    _network.Room.RoomId + ":" + _network.Room.HostUid;
            }
            if (!_network.IsHost && _network.LatestSnapshot != null)
                EnqueueSnapshot(_network.LatestSnapshot);
        }

        private bool _launchPending;

        /// <summary>
        /// Host-only launch entry point for the online lobby UI. The local game
        /// loop stays paused until Firestore confirms the room transaction.
        /// </summary>
        public bool TryLaunchOnlineRoom(uint seed, out string rejection)
        {
            rejection = null;
            if (!_initialized || _network == null || _game == null)
            {
                rejection = "NETWORK_BRIDGE_NOT_INITIALIZED";
                return false;
            }
            if (_launchPending)
            {
                rejection = "ROOM_LAUNCH_ALREADY_PENDING";
                return false;
            }

            NetworkRoomDescriptor room = _network.Room;
            if (room == null || room.Status != NetworkRoomStatus.Waiting)
            {
                rejection = "ROOM_NOT_WAITING";
                return false;
            }
            if (!_network.IsHost)
            {
                rejection = "HOST_ONLY_ROOM_LAUNCH";
                return false;
            }

            GameState previousState = _game.State == null ? null : _game.State.DeepClone();
            NetworkGameSnapshot initialSnapshot;
            if (!_game.UiPrepareOnlineLaunch(room, seed, out initialSnapshot, out rejection))
                return false;

            _launchPending = true;
            if (!_network.TryLaunchRoom(initialSnapshot, (success, error) =>
            {
                _launchPending = false;
                if (_game == null) return;

                if (success)
                {
                    _game.UiSetNetworkLaunchPending(false);
                    _hostStateDirty = true;
                    _nextHostPublishAttemptAt = 0f;
                    return;
                }

                _game.UiRestoreNetworkLaunchState(previousState);
                _hostStateDirty = false;
                ActionRejected?.Invoke("room_launch", error ?? "ROOM_LAUNCH_FAILED");
            }, out rejection))
            {
                _launchPending = false;
                _game.UiRestoreNetworkLaunchState(previousState);
                return false;
            }

            return true;
        }

        private void Update()
        {
            if (!_initialized) return;
            ProcessRoomChange();

            ProcessPendingSnapshot();
            ProcessPendingActionResults();
            TryResumeGuestSeatReclaim();
            ProcessMemberPresenceHeartbeat();
            EvaluateMemberPresenceExpiry();
            ProcessHostRecovery();
            ProcessMemberPresenceReconciliation();
            ProcessHostStateChange();
            ProcessHostLease();
            _network?.RetryPendingActionCompletions(
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            if (_hostRecoveryPending || _actionCommitInFlight ||
                _memberPresenceReconciliationPending || _memberPresenceReconciliationInFlight ||
                _network == null || _network.ConnectionState != NetworkConnectionState.Connected ||
                !_network.IsHost || _network.Room == null ||
                _network.Room.Status != NetworkRoomStatus.Playing)
                return;

            while (true)
            {
                NetworkRoomAction action;
                lock (_queueLock)
                {
                    if (_pendingActions.Count == 0) break;
                    action = _pendingActions.Dequeue();
                }
                ProcessAction(action);
                // At most one state-changing action may be in flight. The next
                // queued intent cannot observe an uncommitted local-only state.
                if (_actionCommitInFlight) return;
            }
        }

        private void HandleRoomChanged(NetworkRoomDescriptor room)
        {
            lock (_queueLock) _roomChangedPending = true;
        }

        private void HandleConnectionChanged(NetworkConnectionState state)
        {
            if (state != NetworkConnectionState.Connected) return;

            // A transport listener may be lost when the socket/Firestore stream drops.
            // Defer re-subscription to Update so provider callbacks never touch Unity objects.
            lock (_queueLock)
            {
                _roomChangedPending = true;
                _connectionRestoredPending = true;
            }
        }

        private void ProcessRoomChange()
        {
            bool changed;
            bool connectionRestored;
            lock (_queueLock)
            {
                changed = _roomChangedPending;
                _roomChangedPending = false;
                connectionRestored = _connectionRestoredPending;
                _connectionRestoredPending = false;
            }
            if (!changed || _network == null) return;

            if (connectionRestored)
                _subscribedRoomKey = null;

            var room = _network.Room;
            string incomingRoomHostKey = room == null
                ? null : room.RoomId + ":" + room.HostUid;
            bool roomHostEpochChanged = !string.IsNullOrEmpty(_observedRoomHostKey) &&
                !string.Equals(_observedRoomHostKey, incomingRoomHostKey, StringComparison.Ordinal);
            _observedRoomHostKey = incomingRoomHostKey;
            _game?.UiSetNetworkReplica(room != null && !_network.IsHost);
            if (room == null)
            {
                _subscribedRoomKey = null;
                _lastAppliedSnapshotVersion = 0;
                lock (_queueLock)
                {
                    _pendingSnapshot = null;
                    _hasPendingSnapshot = false;
                    _pendingActions.Clear();
                }
                _hostRecoveryPending = false;
                _hostRecoveryRoomKey = null;
                _hostRecoveryFailureReported = false;
                _hostRecoveryStartedAt = 0f;
                _actionCommitInFlight = false;
                _actionCommitRoomKey = null;
                _guestSeatReclaimPending = false;
                _guestSeatReclaimAwaitingSnapshot = false;
                _guestSeatReclaimRoomKey = null;
                _guestSeatReclaimActionId = null;
                _observedRoomHostKey = null;
                _memberPresenceRoomKey = null;
                _latestMemberPresence = new List<NetworkMemberPresence>();
                _hasMemberPresenceSnapshot = false;
                _memberPresenceReconciliationPending = false;
                _memberPresenceReconciliationInFlight = false;
                unchecked { _memberPresenceCommitEpoch++; }
                _nextMemberPresenceHeartbeatAt = 0f;
                _nextMemberPresenceEvaluationAt = 0f;
                _nextMemberPresenceReconcileAttemptAt = 0f;
                _presenceServerTimeAnchorUnixMilliseconds = 0L;
                _presenceRealtimeAnchorSeconds = 0f;
                _nextGuestSeatReclaimAttemptAt = 0f;
                return;
            }

            string presenceRoomKey = room.RoomId + ":" + room.HostUid;
            bool presenceRoomChanged = !string.Equals(
                _memberPresenceRoomKey, presenceRoomKey, StringComparison.Ordinal);
            if (presenceRoomChanged)
            {
                _memberPresenceRoomKey = presenceRoomKey;
                _presenceServerTimeAnchorUnixMilliseconds =
                    room.HostHeartbeatAtUnixMilliseconds;
                _presenceRealtimeAnchorSeconds = Time.realtimeSinceStartup;
                _latestMemberPresence = new List<NetworkMemberPresence>();
                _hasMemberPresenceSnapshot = false;
                _memberPresenceReconciliationPending = false;
                _memberPresenceReconciliationInFlight = false;
                unchecked { _memberPresenceCommitEpoch++; }
                _nextMemberPresenceEvaluationAt =
                    Time.unscaledTime + MemberPresenceEvaluationSeconds;
                _nextMemberPresenceReconcileAttemptAt = 0f;
            }
            if (room.HostHeartbeatAtUnixMilliseconds >
                _presenceServerTimeAnchorUnixMilliseconds)
            {
                _presenceServerTimeAnchorUnixMilliseconds =
                    room.HostHeartbeatAtUnixMilliseconds;
                _presenceRealtimeAnchorSeconds = Time.realtimeSinceStartup;
            }

            if (presenceRoomChanged || connectionRestored)
                _nextMemberPresenceHeartbeatAt = 0f;

            if (connectionRestored && !presenceRoomChanged)
            {
                // Never reconcile from presence data cached before the outage:
                // still-connected guests may have refreshed their leases while
                // this host listener was offline. Wait for its fresh initial snapshot.
                _latestMemberPresence = new List<NetworkMemberPresence>();
                _hasMemberPresenceSnapshot = false;
                _memberPresenceReconciliationPending = false;
                _memberPresenceReconciliationInFlight = false;
                unchecked { _memberPresenceCommitEpoch++; }
                _nextMemberPresenceEvaluationAt =
                    Time.unscaledTime + MemberPresenceEvaluationSeconds;
            }

            if (_network.IsHost && room.Status != NetworkRoomStatus.Finished)
            {
                string presenceRejection;
                if (!_network.SubscribeToMemberPresence(out presenceRejection) &&
                    presenceRejection != "MEMBER_PRESENCE_NOT_SUPPORTED")
                    ActionRejected?.Invoke("presence_subscription", presenceRejection);
            }

            if (!_network.IsHost && room.Status == NetworkRoomStatus.Playing)
            {
                string guestRoomKey = room.RoomId + ":" + room.HostUid;
                if (!string.IsNullOrEmpty(_guestSeatReclaimRoomKey) &&
                    !string.Equals(_guestSeatReclaimRoomKey, guestRoomKey, StringComparison.Ordinal))
                {
                    // Any reclaim intent belongs to the previous host epoch. Let
                    // the successor receive a fresh intent only after its snapshot
                    // has become the current local replica.
                    _guestSeatReclaimActionId = null;
                    _guestSeatReclaimAwaitingSnapshot = false;
                    _guestSeatReclaimPending = true;
                    _nextGuestSeatReclaimAttemptAt = 0f;
                }
                _guestSeatReclaimRoomKey = guestRoomKey;
                if (connectionRestored || roomHostEpochChanged)
                {
                    // A reconnect event can arrive while the local descriptor still
                    // names this client as host. Also trigger when the successor
                    // descriptor arrives afterwards, even if Connected was emitted first.
                    _guestSeatReclaimPending = true;
                    _nextGuestSeatReclaimAttemptAt = 0f;
                }
            }
            else if (_network.IsHost)
            {
                _guestSeatReclaimPending = false;
                _guestSeatReclaimAwaitingSnapshot = false;
                _guestSeatReclaimRoomKey = null;
                _guestSeatReclaimActionId = null;
                _nextGuestSeatReclaimAttemptAt = 0f;
            }

            if (room.Status != NetworkRoomStatus.Playing || !_network.IsHost)
            {
                _subscribedRoomKey = null;
                _memberPresenceReconciliationPending = false;
                _memberPresenceReconciliationInFlight = false;
                unchecked { _memberPresenceCommitEpoch++; }
                // This bridge no longer owns the host queue (or the room is no
                // longer playing). Never carry old-epoch intents into a later lease.
                lock (_queueLock) _pendingActions.Clear();
                _actionCommitInFlight = false;
                _actionCommitRoomKey = null;
                _hostRecoveryPending = false;
                _hostRecoveryRoomKey = null;
                _hostRecoveryFailureReported = false;
                _hostRecoveryStartedAt = 0f;
                return;
            }

            var key = room.RoomId + ":" + room.HostUid;
            if (_actionCommitInFlight &&
                !string.Equals(_actionCommitRoomKey, key, StringComparison.Ordinal))
            {
                // A pending commit belongs to the previous room/host epoch. It must
                // not lock a different room when this bridge is reused.
                _actionCommitInFlight = false;
                _actionCommitRoomKey = null;
            }

            bool isHostTakeover = _network.IsHost &&
                !string.IsNullOrWhiteSpace(_network.PreviousHostUid) &&
                !string.Equals(_network.PreviousHostUid, room.HostUid, StringComparison.Ordinal);
            if (isHostTakeover && _hostRecoveryRoomKey != key)
            {
                _hostRecoveryPending = true;
                _hostRecoveryFailureReported = false;
                _hostRecoveryStartedAt = Time.unscaledTime;
                _hostRecoveryRoomKey = key;
                _hostStateDirty = false;
            }

            if (_subscribedRoomKey != key)
            {
                _subscribedRoomKey = key;
                if (!_hostRecoveryPending)
                    _hostStateDirty = true;
                _lastAppliedSnapshotVersion = 0;
                try
                {
                    _network.SubscribeToPendingActions();
                }
                catch (Exception exception)
                {
                    ActionRejected?.Invoke(string.Empty, "ACTION_SUBSCRIPTION_FAILED: " + exception.Message);
                }
            }
        }

        private void HandleGameStateChanged(GameState state)
        {
            if (_network != null && _network.IsHost && state != null)
            {
                unchecked { _gameStateRevision++; }
                _hostStateDirty = true;
            }
        }

        private void ProcessHostStateChange()
        {
            if (!_hostStateDirty || _hostRecoveryPending || _actionCommitInFlight ||
                _memberPresenceReconciliationPending || _memberPresenceReconciliationInFlight ||
                _network == null || _game == null ||
                _network.ConnectionState != NetworkConnectionState.Connected ||
                !_network.IsHost || _network.Room == null ||
                _network.Room.Status != NetworkRoomStatus.Playing ||
                _game.State == null || Time.unscaledTime < _nextHostPublishAttemptAt)
                return;

            try
            {
                var nextVersion = _network.Room.StateVersion + 1;
                if (nextVersion > 999999)
                {
                    ActionRejected?.Invoke(string.Empty, "SNAPSHOT_VERSION_LIMIT_REACHED");
                    _hostStateDirty = false;
                    return;
                }

                var snapshot = CommonspolySnapshotMapper.Create(
                    _game.State, _network.Room, nextVersion, _game.NetworkActiveModal);
                string rejection;
                if (!_network.TryPublishSnapshot(snapshot, out rejection))
                {
                    ActionRejected?.Invoke("snapshot_" + nextVersion, rejection ?? "SNAPSHOT_PUBLISH_REJECTED");
                    _nextHostPublishAttemptAt = Time.unscaledTime + 1f;
                    return;
                }

                _hostStateDirty = false;
                // Snapshot mutations also refresh hostHeartbeatAt in the same Firestore
                // transaction, so defer the separate heartbeat instead of racing writes.
                _nextHostHeartbeatAt = Time.unscaledTime + HostHeartbeatIntervalSeconds;
                _nextHostPublishAttemptAt = 0f;
            }
            catch (Exception exception)
            {
                ActionRejected?.Invoke(string.Empty, "SNAPSHOT_PUBLISH_EXCEPTION: " + exception.Message);
                _nextHostPublishAttemptAt = Time.unscaledTime + 1f;
            }
        }

        private void EnqueueSnapshot(NetworkGameSnapshot snapshot)
        {
            if (snapshot == null || _network == null || _network.IsHost) return;
            lock (_queueLock)
            {
                if (_pendingSnapshot == null ||
                    snapshot.StateVersion > _pendingSnapshot.StateVersion)
                    _pendingSnapshot = snapshot;
                _hasPendingSnapshot = true;
            }
        }

        private void ProcessHostRecovery()
        {
            if (!_hostRecoveryPending || _network == null || _game == null ||
                !_network.IsHost || _network.Room == null ||
                _network.Room.Status != NetworkRoomStatus.Playing)
                return;

            var room = _network.Room;
            var snapshot = _network.LatestSnapshot;
            if (snapshot == null)
            {
                if (Time.unscaledTime - _hostRecoveryStartedAt >=
                    HostRecoverySnapshotGraceSeconds)
                    ReportHostRecoveryFailure("HOST_RECOVERY_SNAPSHOT_MISSING");
                return;
            }

            if (snapshot.RoomId != room.RoomId)
            {
                ReportHostRecoveryFailure("HOST_RECOVERY_SNAPSHOT_ROOM_MISMATCH");
                return;
            }

            // The room listener emits its descriptor before its gameplay snapshot.
            // A takeover descriptor may therefore arrive one callback ahead of the
            // snapshot carrying the incremented version. Keep the action queue paused
            // during this short hand-off window instead of reporting a false failure.
            if (snapshot.StateVersion < room.StateVersion)
            {
                if (Time.unscaledTime - _hostRecoveryStartedAt >=
                    HostRecoverySnapshotGraceSeconds)
                    ReportHostRecoveryFailure("HOST_RECOVERY_SNAPSHOT_VERSION_MISMATCH");
                return;
            }
            if (snapshot.StateVersion > room.StateVersion)
            {
                ReportHostRecoveryFailure("HOST_RECOVERY_SNAPSHOT_VERSION_MISMATCH");
                return;
            }

            NetworkRoomDescriptor snapshotRoom = room;
            if (snapshot.HostUid != room.HostUid)
            {
                if (string.IsNullOrWhiteSpace(_network.PreviousHostUid) ||
                    snapshot.HostUid != _network.PreviousHostUid)
                {
                    ReportHostRecoveryFailure("HOST_RECOVERY_SNAPSHOT_HOST_MISMATCH");
                    return;
                }

                // This snapshot was accepted from the former host before the backend
                // confirmed takeover. Its payload is authoritative at this exact version,
                // while the current descriptor correctly names the successor as host.
                snapshotRoom = CopyRoomWithHost(room, snapshot.HostUid);
            }

            string rejection;
            IList<string> warnings;
            if (!_game.UiApplyNetworkSnapshot(snapshotRoom, snapshot, out rejection, out warnings))
            {
                ReportHostRecoveryFailure("HOST_RECOVERY_SNAPSHOT_APPLY_FAILED: " + rejection);
                return;
            }

            _lastAppliedSnapshotVersion = snapshot.StateVersion;
            _hostRecoveryPending = false;
            _hostRecoveryFailureReported = false;
            _hostRecoveryStartedAt = 0f;
            _hostStateDirty = true;
            _nextHostPublishAttemptAt = 0f;
            if (warnings != null && warnings.Count > 0)
                SnapshotWarnings?.Invoke(warnings);
        }

        private void ReportHostRecoveryFailure(string reason)
        {
            if (_hostRecoveryFailureReported) return;
            _hostRecoveryFailureReported = true;
            ActionRejected?.Invoke("host_recovery", reason);
        }

        private static NetworkRoomDescriptor CopyRoomWithHost(
            NetworkRoomDescriptor source,
            string hostUid)
        {
            return new NetworkRoomDescriptor
            {
                RoomId = source.RoomId,
                RoomCode = source.RoomCode,
                HostUid = hostUid,
                Status = source.Status,
                StateVersion = source.StateVersion,
                Round = source.Round,
                ActivePlayerIndex = source.ActivePlayerIndex,
                MaxPlayers = source.MaxPlayers,
                IsPublic = source.IsPublic,
                Difficulty = source.Difficulty,
                RulesetMode = source.RulesetMode,
                HostHeartbeatAtUnixMilliseconds = source.HostHeartbeatAtUnixMilliseconds,
                DisconnectedUids = source.DisconnectedUids == null
                    ? new List<string>()
                    : new List<string>(source.DisconnectedUids),
                RecentChats = source.RecentChats == null
                    ? new List<string>()
                    : new List<string>(source.RecentChats),
                MemberUids = source.MemberUids == null
                    ? new List<string>()
                    : new List<string>(source.MemberUids),
                Members = source.Members == null
                    ? new List<NetworkMemberInfo>()
                    : source.Members.Select(member => member == null ? null : new NetworkMemberInfo
                    {
                        Uid = member.Uid,
                        DisplayAlias = member.DisplayAlias,
                        CharacterId = member.CharacterId,
                        Ready = member.Ready,
                        IsHost = member.IsHost,
                        Connected = member.Connected,
                        LastSeenAtUnixMilliseconds = member.LastSeenAtUnixMilliseconds
                    }).ToList()
            };
        }

        /// <summary>
        /// Maintains the host lease while connected. Host heartbeat writes are scheduled
        /// every ten seconds; connected guests attempt takeover only after the cached lease
        /// is stale. Competing claims are safe: Firestore serializes the transaction and
        /// security rules authorize only the first valid successor.
        /// </summary>
        private void ProcessHostLease()
        {
            if (_network == null || _network.Room == null ||
                _network.Room.Status == NetworkRoomStatus.Finished ||
                _network.ConnectionState != NetworkConnectionState.Connected)
            {
                _hostLeaseRoomKey = null;
                return;
            }

            NetworkRoomDescriptor room = _network.Room;
            string roomKey = room.RoomId + ":" + room.HostUid;
            if (!string.Equals(_hostLeaseRoomKey, roomKey, StringComparison.Ordinal))
            {
                _hostLeaseRoomKey = roomKey;
                _nextHostHeartbeatAt = 0f;
                _nextHostClaimAttemptAt = 0f;
            }

            float now = Time.unscaledTime;
            if (_network.IsHost)
            {
                _nextHostClaimAttemptAt = 0f;
                if (now < _nextHostHeartbeatAt) return;

                string heartbeatRejection;
                if (!_network.TrySendHostHeartbeat(out heartbeatRejection))
                {
                    ActionRejected?.Invoke("host_heartbeat",
                        heartbeatRejection ?? "HOST_HEARTBEAT_FAILED");
                }

                _nextHostHeartbeatAt = now + HostHeartbeatIntervalSeconds;
                return;
            }

            _nextHostHeartbeatAt = 0f;
            // A takeover needs a complete gameplay snapshot to migrate. Waiting
            // lobbies keep their heartbeat but do not run the PLAYING-state recovery path.
            if (room.Status != NetworkRoomStatus.Playing)
            {
                _nextHostClaimAttemptAt = 0f;
                return;
            }
            if (now < _nextHostClaimAttemptAt) return;

            long nowUnixMilliseconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (!CommonspolyRoomLifecycleRules.IsHeartbeatStale(
                room, room.HostHeartbeatAtUnixMilliseconds, nowUnixMilliseconds))
            {
                _nextHostClaimAttemptAt = now + HostClaimRetryIntervalSeconds;
                return;
            }

            string claimRejection;
            if (!_network.TryClaimHost(nowUnixMilliseconds, out claimRejection) &&
                !string.Equals(claimRejection, "HOST_STILL_ACTIVE", StringComparison.Ordinal))
            {
                ActionRejected?.Invoke("host_claim", claimRejection ?? "HOST_CLAIM_FAILED");
            }

            // ClaimHost is a transaction. Do not grant local authority here; wait for
            // the authenticated room descriptor that announces the winning host UID.
            _nextHostClaimAttemptAt = now + HostClaimRetryIntervalSeconds;
        }

        private void ProcessPendingSnapshot()
        {
            NetworkGameSnapshot snapshot = null;
            lock (_queueLock)
            {
                if (_hasPendingSnapshot)
                {
                    snapshot = _pendingSnapshot;
                    _pendingSnapshot = null;
                    _hasPendingSnapshot = false;
                }
            }

            if (snapshot == null || _network == null || _game == null || _network.IsHost)
                return;

            _game.UiSetNetworkReplica(true);
            string rejection;
            IList<string> warnings;
            if (!_game.UiApplyNetworkSnapshot(_network.Room, snapshot, out rejection, out warnings))
            {
                ActionRejected?.Invoke("snapshot_" + snapshot.StateVersion,
                    "SNAPSHOT_APPLY_FAILED: " + rejection);
                return;
            }

            _lastAppliedSnapshotVersion = snapshot.StateVersion;
            FinalizeGuestSeatReclaimFromSnapshot();
            if (warnings != null && warnings.Count > 0)
                SnapshotWarnings?.Invoke(warnings);
        }

        private void EnqueueActionResult(NetworkActionResult result)
        {
            if (result == null) return;
            lock (_queueLock) _pendingActionResults.Enqueue(result);
        }

        private void ProcessPendingActionResults()
        {
            while (true)
            {
                NetworkActionResult result;
                lock (_queueLock)
                {
                    if (_pendingActionResults.Count == 0) return;
                    result = _pendingActionResults.Dequeue();
                }

                if (_game != null)
                    _game.UiReceiveNetworkActionResult(result);

                if (!string.IsNullOrEmpty(_guestSeatReclaimActionId) &&
                    result.RoomId == (_network == null || _network.Room == null
                        ? null : _network.Room.RoomId) &&
                    result.ActionId == _guestSeatReclaimActionId)
                {
                    if (result.Status == NetworkActionResultStatus.Accepted)
                    {
                        _guestSeatReclaimAwaitingSnapshot = !IsGuestSeatReclaimed();
                        if (!_guestSeatReclaimAwaitingSnapshot)
                            _guestSeatReclaimActionId = null;
                    }
                    else
                    {
                        _guestSeatReclaimActionId = null;
                        _guestSeatReclaimAwaitingSnapshot = false;
                        _guestSeatReclaimPending = false;
                    }
                }
            }
        }

        private void TryResumeGuestSeatReclaim()
        {
            if (!_guestSeatReclaimPending || _guestSeatReclaimAwaitingSnapshot ||
                !string.IsNullOrEmpty(_guestSeatReclaimActionId) ||
                _network == null || _game == null || _network.IsHost ||
                _network.ConnectionState != NetworkConnectionState.Connected ||
                _network.Room == null || _network.Room.Status != NetworkRoomStatus.Playing ||
                Time.unscaledTime < _nextGuestSeatReclaimAttemptAt)
                return;

            NetworkRoomDescriptor room = _network.Room;
            string roomKey = room.RoomId + ":" + room.HostUid;
            if (!string.Equals(_guestSeatReclaimRoomKey, roomKey, StringComparison.Ordinal))
            {
                _guestSeatReclaimRoomKey = roomKey;
                _guestSeatReclaimActionId = null;
                _guestSeatReclaimAwaitingSnapshot = false;
            }

            NetworkGameSnapshot snapshot = _network.LatestSnapshot;
            if (snapshot == null || snapshot.RoomId != room.RoomId ||
                snapshot.HostUid != room.HostUid || snapshot.StateVersion != room.StateVersion ||
                _lastAppliedSnapshotVersion != snapshot.StateVersion)
                return;

            NetworkMemberInfo member = room.Members == null
                ? null : room.Members.FirstOrDefault(item =>
                    item != null && item.Uid == _network.LocalUid);
            if (member == null || string.IsNullOrWhiteSpace(member.CharacterId))
            {
                _guestSeatReclaimPending = false;
                return;
            }

            bool markedDisconnected = room.DisconnectedUids != null &&
                room.DisconnectedUids.Contains(_network.LocalUid);
            var player = snapshot.Players == null ? null :
                snapshot.Players.FirstOrDefault(item =>
                    item != null && item.Id == member.CharacterId);
            bool seatIsBotControlled = player != null && player.Controller == "BOT";
            if (!markedDisconnected && !seatIsBotControlled)
            {
                _guestSeatReclaimPending = false;
                return;
            }

            string actionId;
            string rejection = null;
            if (TrySendGuestAction(
                NetworkActionKind.ReclaimSeat, string.Empty, out actionId, out rejection))
            {
                _guestSeatReclaimActionId = actionId;
                _guestSeatReclaimPending = false;
                return;
            }

            // A reconnect callback may precede the latest room/snapshot delivery.
            // Keep the recovery request, but bound retries instead of generating
            // one action per frame while Firestore is still resuming.
            _nextGuestSeatReclaimAttemptAt = Time.unscaledTime + 1f;
            if (rejection != "LATEST_SNAPSHOT_NOT_APPLIED" &&
                rejection != "NOT_CONNECTED" &&
                rejection != "NO_ACTIVE_ROOM")
                ActionRejected?.Invoke("seat_reclaim",
                    "AUTOMATIC_SEAT_RECLAIM_PENDING: " + (rejection ?? "UNKNOWN_ERROR"));
        }

        private bool IsGuestSeatReclaimed()
        {
            if (_network == null || _network.Room == null ||
                _network.LatestSnapshot == null)
                return false;

            var room = _network.Room;
            var member = room.Members == null ? null :
                room.Members.FirstOrDefault(item =>
                    item != null && item.Uid == _network.LocalUid);
            if (member == null || string.IsNullOrWhiteSpace(member.CharacterId))
                return false;

            bool stillMarkedDisconnected = room.DisconnectedUids != null &&
                room.DisconnectedUids.Contains(_network.LocalUid);
            var player = _network.LatestSnapshot.Players == null ? null :
                _network.LatestSnapshot.Players.FirstOrDefault(item =>
                    item != null && item.Id == member.CharacterId);
            return !stillMarkedDisconnected && player != null && player.Controller == "HUMAN";
        }

        private void FinalizeGuestSeatReclaimFromSnapshot()
        {
            if (!_guestSeatReclaimAwaitingSnapshot || !IsGuestSeatReclaimed())
                return;
            _guestSeatReclaimActionId = null;
            _guestSeatReclaimAwaitingSnapshot = false;
            _guestSeatReclaimPending = false;
        }

        private void ProcessMemberPresenceHeartbeat()
        {
            if (_network == null || _network.Room == null ||
                _network.ConnectionState != NetworkConnectionState.Connected ||
                !_network.Room.MemberUids.Contains(_network.LocalUid) ||
                Time.unscaledTime < _nextMemberPresenceHeartbeatAt)
                return;

            _nextMemberPresenceHeartbeatAt =
                Time.unscaledTime + MemberPresenceHeartbeatSeconds;
            string rejection;
            bool started = _network.TryPublishMemberPresence(true, (success, error) =>
            {
                if (!success)
                    _nextMemberPresenceHeartbeatAt = Time.unscaledTime + 3f;
            }, out rejection);
            if (!started && rejection != "NOT_CONNECTED")
                _nextMemberPresenceHeartbeatAt = Time.unscaledTime + 3f;
        }

        private void EnqueueMemberPresence(IList<NetworkMemberPresence> presences)
        {
            if (presences == null) return;
            var copy = new List<NetworkMemberPresence>();
            for (int i = 0; i < presences.Count; i++)
            {
                NetworkMemberPresence item = presences[i];
                if (item == null) continue;
                copy.Add(new NetworkMemberPresence
                {
                    Uid = item.Uid,
                    Connected = item.Connected,
                    LastSeenAtUnixMilliseconds = item.LastSeenAtUnixMilliseconds
                });
            }

            lock (_queueLock)
            {
                _latestMemberPresence = copy;
                _hasMemberPresenceSnapshot = true;
                unchecked { _memberPresenceRevision++; }
                _memberPresenceReconciliationPending = true;
            }
        }

        private void EvaluateMemberPresenceExpiry()
        {
            if (_network == null || !_network.IsHost || _network.Room == null ||
                _network.Room.Status != NetworkRoomStatus.Playing ||
                _network.ConnectionState != NetworkConnectionState.Connected ||
                Time.unscaledTime < _nextMemberPresenceEvaluationAt)
                return;

            _nextMemberPresenceEvaluationAt =
                Time.unscaledTime + MemberPresenceEvaluationSeconds;
            lock (_queueLock)
            {
                if (_hasMemberPresenceSnapshot && !_memberPresenceReconciliationInFlight)
                    _memberPresenceReconciliationPending = true;
            }
        }

        private void ProcessMemberPresenceReconciliation()
        {
            if (!_memberPresenceReconciliationPending ||
                _memberPresenceReconciliationInFlight ||
                Time.unscaledTime < _nextMemberPresenceReconcileAttemptAt ||
                _network == null || _game == null || !_network.IsHost ||
                _network.ConnectionState != NetworkConnectionState.Connected ||
                _network.Room == null || _network.Room.Status != NetworkRoomStatus.Playing ||
                _hostRecoveryPending || _actionCommitInFlight)
                return;

            IList<NetworkMemberPresence> presenceSnapshot;
            int presenceRevision;
            lock (_queueLock)
            {
                if (!_hasMemberPresenceSnapshot) return;
                presenceSnapshot = _latestMemberPresence
                    .Select(item => new NetworkMemberPresence
                    {
                        Uid = item.Uid,
                        Connected = item.Connected,
                        LastSeenAtUnixMilliseconds = item.LastSeenAtUnixMilliseconds
                    }).ToList();
                presenceRevision = _memberPresenceRevision;
            }

            NetworkRoomDescriptor room = _network.Room;
            if (room.StateVersion >= 999999)
            {
                ActionRejected?.Invoke("member_presence", "SNAPSHOT_VERSION_LIMIT_REACHED");
                _memberPresenceReconciliationPending = false;
                return;
            }

            long nowUnixMilliseconds = EstimatePresenceServerNowUnixMilliseconds();
            var presenceByUid = new Dictionary<string, NetworkMemberPresence>();
            for (int i = 0; i < presenceSnapshot.Count; i++)
                if (presenceSnapshot[i] != null &&
                    !string.IsNullOrWhiteSpace(presenceSnapshot[i].Uid))
                    presenceByUid[presenceSnapshot[i].Uid] = presenceSnapshot[i];

            var disconnectedSet = new HashSet<string>(
                room.DisconnectedUids ?? new List<string>());
            for (int i = 0; i < room.MemberUids.Count; i++)
            {
                string uid = room.MemberUids[i];
                if (uid == room.HostUid) continue;

                NetworkMemberPresence presence;
                if (!presenceByUid.TryGetValue(uid, out presence))
                    continue; // No lease yet: do not falsely disconnect a new member.

                long age = nowUnixMilliseconds - presence.LastSeenAtUnixMilliseconds;
                bool leaseIsFresh = presence.Connected && age <=
                    CommonspolyRoomLifecycleRules.HostStaleAfterMilliseconds && age >= -5000L;
                if (leaseIsFresh)
                    disconnectedSet.Remove(uid);
                else
                    disconnectedSet.Add(uid);
            }

            var disconnected = new List<string>();
            for (int i = 0; i < room.MemberUids.Count; i++)
                if (disconnectedSet.Contains(room.MemberUids[i]) &&
                    room.MemberUids[i] != room.HostUid)
                    disconnected.Add(room.MemberUids[i]);

            bool disconnectedListChanged = !SequenceEqual(
                room.DisconnectedUids ?? new List<string>(), disconnected);
            bool playerControllersChanged = false;
            for (int i = 0; i < room.Members.Count; i++)
            {
                NetworkMemberInfo member = room.Members[i];
                if (member == null || !disconnected.Contains(member.Uid))
                    continue;

                var player = _game.State == null || _game.State.Players == null
                    ? null : _game.State.Players.FirstOrDefault(
                        item => item != null && item.Id == member.CharacterId);
                if (player != null && player.Controller != ControllerType.Bot)
                {
                    if (_game.UiSetPlayerControllerById(
                        member.CharacterId, ControllerType.Bot))
                        playerControllersChanged = true;
                }
            }

            if (!disconnectedListChanged && !playerControllersChanged)
            {
                _memberPresenceReconciliationPending = false;
                return;
            }

            try
            {
                var nextSnapshot = CommonspolySnapshotMapper.Create(
                    _game.State, room, room.StateVersion + 1, _game.NetworkActiveModal);
                int commitStateRevision = _gameStateRevision;
                int presenceCommitEpoch = _memberPresenceCommitEpoch;
                _memberPresenceReconciliationInFlight = true;
                _memberPresenceReconciliationPending = false;
                _hostStateDirty = false;

                string rejection;
                bool started = _network.TryReconcileMemberPresence(
                    nextSnapshot, disconnected,
                    (success, error) =>
                    {
                        if (presenceCommitEpoch != _memberPresenceCommitEpoch)
                            return; // Ignore a late result from before reconnect/host change.
                        _memberPresenceReconciliationInFlight = false;
                        if (success)
                        {
                            _hostStateDirty = _gameStateRevision != commitStateRevision;
                            if (presenceRevision != _memberPresenceRevision ||
                                _network.Room == null ||
                                _network.Room.StateVersion != nextSnapshot.StateVersion)
                                _memberPresenceReconciliationPending = true;
                            _nextHostPublishAttemptAt = 0f;
                            _nextMemberPresenceReconcileAttemptAt = 0f;
                        }
                        else
                        {
                            _memberPresenceReconciliationPending = true;
                            _nextMemberPresenceReconcileAttemptAt = Time.unscaledTime + 1f;
                            ActionRejected?.Invoke("member_presence",
                                "PRESENCE_RECONCILIATION_RETRY_PENDING: " +
                                (error ?? "UNKNOWN_ERROR"));
                        }
                    }, out rejection);

                if (!started)
                {
                    _memberPresenceReconciliationInFlight = false;
                    _memberPresenceReconciliationPending = true;
                    _nextMemberPresenceReconcileAttemptAt = Time.unscaledTime + 1f;
                    ActionRejected?.Invoke("member_presence",
                        rejection ?? "PRESENCE_RECONCILIATION_COULD_NOT_START");
                }
            }
            catch (Exception exception)
            {
                _memberPresenceReconciliationInFlight = false;
                _memberPresenceReconciliationPending = true;
                _nextMemberPresenceReconcileAttemptAt = Time.unscaledTime + 1f;
                ActionRejected?.Invoke("member_presence",
                    "PRESENCE_RECONCILIATION_EXCEPTION: " + exception.Message);
            }
        }

        private long EstimatePresenceServerNowUnixMilliseconds()
        {
            if (_presenceServerTimeAnchorUnixMilliseconds <= 0L)
                return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            double elapsedSeconds = Math.Max(
                0.0, Time.realtimeSinceStartup - _presenceRealtimeAnchorSeconds);
            return _presenceServerTimeAnchorUnixMilliseconds +
                (long)(elapsedSeconds * 1000.0);
        }

        private static bool SequenceEqual(IList<string> left, IList<string> right)
        {
            if (left == null || right == null || left.Count != right.Count)
                return false;
            for (int i = 0; i < left.Count; i++)
                if (left[i] != right[i]) return false;
            return true;
        }

        private void EnqueueActions(IList<NetworkRoomAction> actions)
        {
            if (actions == null) return;
            lock (_queueLock)
            {
                for (int i = 0; i < actions.Count; i++)
                    if (actions[i] != null)
                        _pendingActions.Enqueue(actions[i]);
            }
        }

        private void ProcessAction(NetworkRoomAction action)
        {
            try
            {
                ProcessActionCore(action);
            }
            catch (Exception exception)
            {
                // A handler exception must not poison the pending-action queue forever.
                // Acknowledge this failed intent so the host can continue processing later actions.
                // The rejection is logged; gameplay handlers should validate before mutating state.
                Acknowledge(action, NetworkActionResultStatus.Rejected,
                    "ACTION_PROCESSING_EXCEPTION");
                ActionRejected?.Invoke(action == null ? string.Empty : action.ActionId,
                    "ACTION_PROCESSING_EXCEPTION: " + exception.Message);
            }
        }

        private void ProcessActionCore(NetworkRoomAction action)
        {
            if (action == null || _network == null || _game == null || !_network.IsHost) return;
            var room = _network.Room;
            if (room == null || room.Status != NetworkRoomStatus.Playing) return;

            // A successor drains old queued actions but never applies them under
            // a different host epoch or later round.
            if (action.HostUid != room.HostUid)
            {
                RejectAndAcknowledge(action, "HOST_EPOCH_EXPIRED");
                return;
            }
            if (action.TargetRound != room.Round)
            {
                RejectAndAcknowledge(action, "ACTION_ROUND_EXPIRED");
                return;
            }

            var member = room.Members.FirstOrDefault(m => m != null && m.Uid == action.Uid);
            if (member == null)
            {
                RejectAndAcknowledge(action, "ACTION_MEMBER_NOT_FOUND");
                return;
            }
            if (member.DisplayAlias != action.DisplayAlias)
            {
                RejectAndAcknowledge(action, "ACTION_DISPLAY_ALIAS_MISMATCH");
                return;
            }

            if (action.Kind != NetworkActionKind.ReclaimSeat)
            {
                bool authorMarkedDisconnected = room.DisconnectedUids != null &&
                    room.DisconnectedUids.Contains(action.Uid);
                var latestForAuthor = _network.LatestSnapshot;
                bool authorSeatIsBot = latestForAuthor != null &&
                    latestForAuthor.Players != null &&
                    latestForAuthor.Players.Any(player => player != null &&
                        player.Id == member.CharacterId && player.Controller == "BOT");
                if (authorMarkedDisconnected || authorSeatIsBot)
                {
                    RejectAndAcknowledge(action, "ACTION_MEMBER_DISCONNECTED");
                    return;
                }
            }

            if (action.Kind == NetworkActionKind.Chat)
            {
                if (string.IsNullOrWhiteSpace(action.PayloadText))
                {
                    RejectAndAcknowledge(action, "EMPTY_CHAT_MESSAGE");
                    return;
                }

                ChatReceived?.Invoke(action.DisplayAlias, action.PayloadText);
                Acknowledge(action, NetworkActionResultStatus.Accepted, "OK");
                return;
            }

            if (action.Kind == NetworkActionKind.ReclaimSeat)
            {
                bool markedDisconnected = room.DisconnectedUids != null &&
                    room.DisconnectedUids.Contains(action.Uid);
                var latest = _network.LatestSnapshot;
                bool seatIsBotControlled = latest != null && latest.Players != null &&
                    latest.Players.Any(p => p != null &&
                        p.Id == member.CharacterId && p.Controller == "BOT");
                if (!markedDisconnected && !seatIsBotControlled)
                {
                    RejectAndAcknowledge(action, "RECLAIM_NOT_REQUIRED");
                    return;
                }

                if (!_game.UiSetPlayerControllerById(member.CharacterId, ControllerType.Human))
                {
                    RejectAndAcknowledge(action, "RECLAIM_CHARACTER_NOT_FOUND");
                    return;
                }

                var remainingDisconnected = (room.DisconnectedUids ?? new List<string>())
                    .Where(uid => uid != action.Uid)
                    .ToList();

                // Keep the room's disconnected-member metadata inside the same
                // transaction as the new player-controller snapshot and receipt.
                Acknowledge(action, NetworkActionResultStatus.Accepted, "OK",
                    true, remainingDisconnected);
                return;
            }

            var activePlayer = _game.State == null ? null : _game.State.ActivePlayer;
            if (activePlayer == null || string.IsNullOrEmpty(member.CharacterId) ||
                activePlayer.Id != member.CharacterId)
            {
                RejectAndAcknowledge(action, "ACTION_NOT_FROM_ACTIVE_PLAYER");
                return;
            }

            string rejection;
            if (!_game.UiApplyNetworkAction(action, out rejection))
            {
                RejectAndAcknowledge(action, rejection ?? "GAME_REJECTED_ACTION");
                return;
            }

            Acknowledge(action, NetworkActionResultStatus.Accepted, "OK", true);
        }

        private void RejectAndAcknowledge(NetworkRoomAction action, string reason)
        {
            ActionRejected?.Invoke(action == null ? string.Empty : action.ActionId, reason);
            Acknowledge(action, NetworkActionResultStatus.Rejected, reason);
        }

        private void Acknowledge(
            NetworkRoomAction action,
            NetworkActionResultStatus resultStatus,
            string resultCode,
            bool includeSnapshot = false,
            IList<string> disconnectedUids = null)
        {
            if (action == null || _network == null) return;
            try
            {
                // Preserve the previous synchronization behavior: when a recoverable
                // room snapshot exists, every host decision advances the room version.
                includeSnapshot = includeSnapshot ||
                    (_network.LatestSnapshot != null && _game != null && _game.State != null);
                int commitStateRevision = _gameStateRevision;
                NetworkGameSnapshot snapshot = null;
                if (includeSnapshot)
                {
                    NetworkRoomDescriptor room = _network.Room;
                    if (room == null || _game == null || _game.State == null)
                    {
                        ActionRejected?.Invoke(action.ActionId, "ACTION_COMMIT_STATE_MISSING");
                        return;
                    }
                    if (room.StateVersion >= 999999)
                    {
                        ActionRejected?.Invoke(action.ActionId, "SNAPSHOT_VERSION_LIMIT_REACHED");
                        return;
                    }

                    snapshot = CommonspolySnapshotMapper.Create(
                        _game.State, room, room.StateVersion + 1, _game.NetworkActiveModal);
                }

                // Once local rules have run, pause queue consumption until the backend
                // confirms the atomic snapshot+receipt transaction. Failed attempts keep
                // the same snapshot payload and are retried without replaying the action.
                _actionCommitInFlight = true;
                var commitRoom = _network.Room;
                _actionCommitRoomKey = commitRoom == null
                    ? null : commitRoom.RoomId + ":" + commitRoom.HostUid;
                string commitRoomKey = _actionCommitRoomKey;
                bool started = _network.TryCommitPendingAction(
                    action.ActionId, resultStatus, resultCode, snapshot, disconnectedUids,
                    (success, error) =>
                    {
                        if (!string.Equals(_actionCommitRoomKey, commitRoomKey,
                            StringComparison.Ordinal))
                            return;
                        if (!success)
                        {
                            ActionRejected?.Invoke(action.ActionId,
                                "ACTION_COMMIT_RETRY_PENDING: " + (error ?? "UNKNOWN_ERROR"));
                            return;
                        }

                        _actionCommitInFlight = false;
                        _actionCommitRoomKey = null;
                        if (snapshot != null)
                        {
                            // A local host-side state mutation that happened while the
                            // transaction was in flight must still be published after
                            // this commit; never clear a newer dirty state.
                            _hostStateDirty = _gameStateRevision != commitStateRevision;
                            if (!_hostStateDirty)
                                _nextHostPublishAttemptAt = 0f;
                            _nextHostHeartbeatAt =
                                Time.unscaledTime + HostHeartbeatIntervalSeconds;
                        }
                    });
                if (!started)
                {
                    ActionRejected?.Invoke(action.ActionId, "ACTION_COMMIT_COULD_NOT_START");
                    // Do not consume later actions against a local state that has not
                    // been durably committed. A room/host transition clears this gate.
                    return;
                }
            }
            catch (Exception exception)
            {
                ActionRejected?.Invoke(action.ActionId,
                    "ACTION_COMMIT_FAILED: " + exception.Message);
            }
        }

        /// <summary>Queues a guest intent for the current host; host-owned turns stay local.</summary>
        public bool TrySendGuestAction(
            NetworkActionKind kind, string payloadText, out string rejection)
        {
            string ignoredActionId;
            return TrySendGuestAction(kind, payloadText, out ignoredActionId, out rejection);
        }

        public bool TrySendGuestAction(
            NetworkActionKind kind, string payloadText,
            out string actionId, out string rejection)
        {
            actionId = null;
            rejection = null;
            if (!_initialized || _network == null || _network.Room == null)
            {
                rejection = "NO_ACTIVE_ROOM";
                return false;
            }
            if (_network.IsHost)
            {
                rejection = "HOST_ACTIONS_ARE_LOCAL";
                return false;
            }
            if (_network.Room.Status != NetworkRoomStatus.Playing)
            {
                rejection = "ROOM_NOT_PLAYING";
                return false;
            }

            var latestSnapshot = _network.LatestSnapshot;
            if (latestSnapshot == null || latestSnapshot.RoomId != _network.Room.RoomId ||
                latestSnapshot.StateVersion != _lastAppliedSnapshotVersion)
            {
                rejection = "LATEST_SNAPSHOT_NOT_APPLIED";
                return false;
            }

            var member = _network.Room.Members.FirstOrDefault(m =>
                m != null && m.Uid == _network.LocalUid);
            if (member == null || string.IsNullOrWhiteSpace(member.DisplayAlias))
            {
                rejection = "LOCAL_ROOM_MEMBER_MISSING";
                return false;
            }
            var snapshotForLocalSeat = _network.LatestSnapshot;
            bool localSeatMarkedDisconnected = _network.Room.DisconnectedUids != null &&
                _network.Room.DisconnectedUids.Contains(_network.LocalUid);
            bool localSeatIsBotControlled = snapshotForLocalSeat != null &&
                snapshotForLocalSeat.Players != null &&
                snapshotForLocalSeat.Players.Any(player => player != null &&
                    player.Id == member.CharacterId && player.Controller == "BOT");

            if (kind == NetworkActionKind.ReclaimSeat)
            {
                if (!localSeatMarkedDisconnected && !localSeatIsBotControlled)
                {
                    rejection = "RECLAIM_NOT_REQUIRED";
                    return false;
                }
            }
            else if (localSeatMarkedDisconnected || localSeatIsBotControlled)
            {
                rejection = "LOCAL_SEAT_DISCONNECTED";
                return false;
            }

            if (kind != NetworkActionKind.Chat && kind != NetworkActionKind.ReclaimSeat)
            {
                var snapshot = _network.LatestSnapshot;
                if (snapshot == null || snapshot.ActivePlayerIndex < 0 ||
                    snapshot.ActivePlayerIndex >= snapshot.Players.Count ||
                    snapshot.Players[snapshot.ActivePlayerIndex] == null ||
                    snapshot.Players[snapshot.ActivePlayerIndex].Id != member.CharacterId)
                {
                    rejection = "NOT_LOCAL_PLAYER_TURN";
                    return false;
                }
            }

            var action = new NetworkActionEnvelope
            {
                ActionId = "act_" + Guid.NewGuid().ToString("N"),
                RoomId = _network.Room.RoomId,
                Uid = _network.LocalUid,
                HostUid = _network.Room.HostUid,
                DisplayAlias = member.DisplayAlias,
                TargetRound = _network.Room.Round,
                Kind = kind,
                PayloadJson = payloadText ?? string.Empty
            };

            try
            {
                if (!_network.TrySubmitAction(action, out rejection))
                    return false;
            }
            catch (Exception exception)
            {
                rejection = "ACTION_SUBMISSION_FAILED: " + exception.Message;
                return false;
            }

            actionId = action.ActionId;
            return true;
        }

        public void Shutdown()
        {
            if (_initialized && _network != null && _network.Room != null &&
                _network.ConnectionState == NetworkConnectionState.Connected)
            {
                // Best-effort offline lease. If the device is already offline,
                // the host still expires the last server timestamp after 25 seconds.
                string ignored;
                _network.TryPublishMemberPresence(false, null, out ignored);
            }

            if (_network != null)
            {
                _network.RoomChanged -= HandleRoomChanged;
                _network.ConnectionChanged -= HandleConnectionChanged;
                _network.PendingActionsReceived -= EnqueueActions;
                _network.ActionResultReceived -= EnqueueActionResult;
                _network.MemberPresenceChanged -= EnqueueMemberPresence;
                _network.SnapshotApplied -= EnqueueSnapshot;
            }
            if (_game != null)
                _game.StateChanged -= HandleGameStateChanged;

            lock (_queueLock)
            {
                _pendingActions.Clear();
                _pendingActionResults.Clear();
                _pendingSnapshot = null;
                _hasPendingSnapshot = false;
                _roomChangedPending = false;
                _connectionRestoredPending = false;
            }

            _hostRecoveryPending = false;
            _hostRecoveryFailureReported = false;
            _hostRecoveryRoomKey = null;
            _hostRecoveryStartedAt = 0f;
            _memberPresenceRoomKey = null;
            _latestMemberPresence = new List<NetworkMemberPresence>();
            _hasMemberPresenceSnapshot = false;
            _memberPresenceRevision = 0;
            _memberPresenceReconciliationPending = false;
            _memberPresenceReconciliationInFlight = false;
            unchecked { _memberPresenceCommitEpoch++; }
            _nextMemberPresenceHeartbeatAt = 0f;
            _nextMemberPresenceEvaluationAt = 0f;
            _nextMemberPresenceReconcileAttemptAt = 0f;
            _presenceServerTimeAnchorUnixMilliseconds = 0L;
            _presenceRealtimeAnchorSeconds = 0f;
            _actionCommitInFlight = false;
            _actionCommitRoomKey = null;
            _guestSeatReclaimPending = false;
            _guestSeatReclaimAwaitingSnapshot = false;
            _guestSeatReclaimRoomKey = null;
            _guestSeatReclaimActionId = null;
            _observedRoomHostKey = null;
            _nextGuestSeatReclaimAttemptAt = 0f;
            _gameStateRevision = 0;
            _game?.UiSetNetworkReplica(false);
            _game?.UiSetNetworkBridge(null);
            _network = null;
            _game = null;
            _subscribedRoomKey = null;
            _lastAppliedSnapshotVersion = 0;
            _hostStateDirty = false;
            _nextHostPublishAttemptAt = 0f;
            _nextHostHeartbeatAt = 0f;
            _nextHostClaimAttemptAt = 0f;
            _hostLeaseRoomKey = null;
            _initialized = false;
        }

        private void OnApplicationPause(bool paused)
        {
            if (!_initialized || _network == null || _network.Room == null)
                return;

            if (paused)
            {
                string ignored;
                _network.TryPublishMemberPresence(false, null, out ignored);
            }
            else
            {
                _nextMemberPresenceHeartbeatAt = 0f;
                if (!_network.IsHost && _network.Room.Status == NetworkRoomStatus.Playing)
                {
                    _guestSeatReclaimPending = true;
                    _nextGuestSeatReclaimAttemptAt = 0f;
                }
            }
        }

        private void OnDisable()
        {
            Shutdown();
        }
    }
}
