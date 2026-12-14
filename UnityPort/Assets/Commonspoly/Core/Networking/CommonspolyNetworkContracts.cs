using System;
using System.Collections.Generic;

namespace Commonspoly.Core.Networking
{
    public enum NetworkConnectionState
    {
        Disconnected,
        Connecting,
        Connected,
        Reconnecting,
        Failed
    }

    public enum NetworkRoomStatus
    {
        Waiting,
        Playing,
        Finished
    }

    public enum NetworkActionResultStatus
    {
        Pending,
        Accepted,
        Rejected,
        Failed
    }

    [Serializable]
    public sealed class NetworkActionResult
    {
        public string RoomId;
        public string ActionId;
        public string Uid;
        public NetworkActionResultStatus Status;
        public string Code;
    }

    /// <summary>Optional receipt channel for clients that need a per-action host decision.</summary>
    public interface ICommonspolyActionResultGateway
    {
        event Action<NetworkActionResult> ActionResultReceived;
        void WatchOwnActionResult(string roomId, string actionId, string authenticatedUid);
    }

    public interface ICommonspolyActionResultTransport
    {
        event Action<NetworkActionResult> ActionResultReceived;
    }

    public interface ICommonspolyActionCompletionGateway
    {
        void MarkActionProcessed(
            string roomId, string actionId,
            NetworkActionResultStatus resultStatus, string resultCode,
            Action<bool, string> completed);
    }

    public interface ICommonspolyActionCompletionTransport
    {
        void MarkActionProcessed(
            string actionId, NetworkActionResultStatus resultStatus, string resultCode,
            Action<bool, string> completed);
    }

    /// <summary>
    /// Optional host capability that atomically records an action decision and,
    /// when present, the resulting room snapshot in one backend transaction.
    /// </summary>
    public interface ICommonspolyActionCommitGateway
    {
        void CommitAction(
            string roomId,
            string actionId,
            NetworkActionResultStatus resultStatus,
            string resultCode,
            NetworkGameSnapshot snapshot,
            IList<string> disconnectedUids,
            Action<bool, string> completed);
    }

    public interface ICommonspolyActionCommitTransport
    {
        void CommitAction(
            string actionId,
            NetworkActionResultStatus resultStatus,
            string resultCode,
            NetworkGameSnapshot snapshot,
            IList<string> disconnectedUids,
            Action<bool, string> completed);
    }

    public enum NetworkActionKind
    {
        RollDice,
        UnlockTile,
        PassTile,
        TryAgora,
        StayAgora,
        ResolveCard,
        AckGlobalCard,
        AgoraInsurrection,
        OpenDetentionRescue,
        DetentionRescue,
        TragedySelect,
        BureaucracyTransform,
        CrowdfundDonate,
        OpenNeighborhoodDecision,
        NeighborhoodVote,
        CloseModal,
        SkipDetentionRescue,
        RescuePlayer,
        ReclaimSeat,
        Chat
    }

    [Serializable]
    public sealed class NetworkMemberPresence
    {
        public string Uid;
        public bool Connected;
        public long LastSeenAtUnixMilliseconds;
    }

    /// <summary>
    /// Optional per-member presence channel. Each authenticated client writes
    /// only its own lease; the current host subscribes to the room-wide view.
    /// </summary>
    public interface ICommonspolyMemberPresenceGateway
    {
        event Action<IList<NetworkMemberPresence>> MemberPresenceReceived;
        void PublishMemberPresence(
            string roomId, string authenticatedUid, bool connected,
            Action<bool, string> completed);
        void SubscribeToMemberPresence(string roomId);
    }

    public interface ICommonspolyMemberPresenceTransport
    {
        event Action<IList<NetworkMemberPresence>> MemberPresenceReceived;
        void PublishMemberPresence(bool connected, Action<bool, string> completed);
        void SubscribeToMemberPresence();
    }

    /// <summary>
    /// Host-only transaction that commits a presence-derived BOT/HUMAN roster
    /// together with disconnectedUids and the next authoritative snapshot.
    /// </summary>
    public interface ICommonspolyPresenceReconciliationGateway
    {
        void ReconcileMemberPresence(
            string roomId, string authenticatedUid, NetworkGameSnapshot snapshot,
            IList<string> disconnectedUids, Action<bool, string> completed);
    }

    public interface ICommonspolyPresenceReconciliationTransport
    {
        void ReconcileMemberPresence(
            NetworkGameSnapshot snapshot, IList<string> disconnectedUids,
            Action<bool, string> completed);
    }

    [Serializable]
    public sealed class NetworkMemberInfo
    {
        public string Uid;
        public string DisplayAlias;
        public string CharacterId;
        public bool Ready;
        public bool IsHost;
        public bool Connected;
        public long LastSeenAtUnixMilliseconds;
    }

    [Serializable]
    public sealed class NetworkRoomDescriptor
    {
        public string RoomId;
        public string RoomCode;
        public string HostUid;
        public NetworkRoomStatus Status;
        public int StateVersion;
        public int Round;
        public int ActivePlayerIndex;
        public int MaxPlayers;
        public bool IsPublic;
        public string Difficulty;
        public string RulesetMode;
        public long HostHeartbeatAtUnixMilliseconds;
        public long UpdatedAtUnixMilliseconds;
        public List<string> DisconnectedUids = new List<string>();
        public List<string> RecentChats = new List<string>();
        public List<string> MemberUids = new List<string>();
        public List<NetworkMemberInfo> Members = new List<NetworkMemberInfo>();
    }

    // Snapshot compacto para sincronización; nunca serializar GameState directamente.
    [Serializable]
    public sealed class NetworkGameSnapshot
    {
        public string RoomId;
        public string HostUid;
        public int StateVersion;
        public NetworkRoomStatus Status;
        public int Round;
        public int ActivePlayerIndex;
        public string Phase;
        public int CurrentDiceRoll;
        public string ActiveModal;
        public string CurrentGlobalCardId;
        public string CurrentSituationCardId;
        public string WeatherMode;
        public int WeatherIntensityPercent;
        public string ActiveCrisisId;
        public int ActiveCrisisTurns;
        public string ActiveDecisionId;
        public int ActiveDecisionVotesCount;
        public bool HasActiveDecisionVoteDetails;
        public List<string> ActiveDecisionVoterIds = new List<string>();
        public double ActiveDecisionTrustAccumulated;
        public double ActiveDecisionRequiredTrust = 2.0;
        public bool HasActiveWeatherEventDetails;
        public NetworkWeatherEventSummary ActiveWeatherEvent;
        public int TurnsSinceLastWeatherEvent;
        public string LastWeatherKind;
        public int TurnsSinceLastCrisis;
        public string LastCrisisId;
        public double WeatherEventFrequencyMultiplier = 1.0;
        public int WeatherMinCooldownTurns = 2;
        public List<string> RecentChats = new List<string>();
        public string GameResult;
        public string GameResultDetails;
        public List<string> TileStates = new List<string>();
        public List<NetworkPlayerSummary> Players = new List<NetworkPlayerSummary>();
        public List<NetworkSpeculatorSummary> Speculators = new List<NetworkSpeculatorSummary>();
    }

    [Serializable]
    public sealed class NetworkWeatherEventSummary
    {
        public string Id;
        public string Kind;
        public string WeatherType;
        public string Title;
        public string Description;
        public string AlertMessage;
        public List<int> AffectedTileIds = new List<int>();
        public List<string> AffectedTileNames = new List<string>();
        public List<string> AffectedGoodTypes = new List<string>();
        public int UnlockCostDelta;
        public int ResourceYieldDelta;
        public int TurnsRemaining;
        public int TotalTurns;
        public string Severity;
        public int TriggeredAtRound;
    }

    [Serializable]
    public sealed class NetworkPlayerSummary
    {
        public string Id;
        public string Name;
        public string Color;
        public string Controller;
        public int Care;
        public int Occupy;
        public int Share;
        public int Regenerate;
        public int NeighborhoodReputation;
        public int Wellness;
        public int Legitimacy;
        public int Position;
        public bool IsDetained;
        public bool InAgora;
        public int DetentionRoundsLeft;
        public int RoundsInAgora;
    }

    [Serializable]
    public sealed class NetworkSpeculatorSummary
    {
        public int Id;
        public int Position;
        public string Name;
        public string Color;
    }

    [Serializable]
    public sealed class NetworkActionEnvelope
    {
        public string ActionId;
        public string RoomId;
        public string Uid;
        public string HostUid;
        public string DisplayAlias;
        public int TargetRound;
        public NetworkActionKind Kind;
        public string PayloadJson;
    }

    [Serializable]
    public sealed class NetworkRoomAction
    {
        public string ActionId;
        public string Uid;
        public string HostUid;
        public string DisplayAlias;
        public NetworkActionKind Kind;
        public string PayloadText;
        public int TargetRound;
        public bool Processed;
        public NetworkActionResultStatus ResultStatus;
        public string ResultCode;
        public long CreatedAtUnixMilliseconds;
    }

    /// <summary>
    /// Optional launch capability kept separate from the base room transport so
    /// non-Firebase/test transports can opt in without fake implementations.
    /// Completion fires after the backend transaction has committed or failed.
    /// </summary>
    public interface ICommonspolyRoomLaunchGateway
    {
        void LaunchRoom(
            NetworkGameSnapshot initialSnapshot,
            Action<bool, string> completed);
    }

    public interface ICommonspolyRoomLaunchTransport
    {
        void LaunchRoom(
            NetworkGameSnapshot initialSnapshot,
            Action<bool, string> completed);
    }

    public interface ICommonspolyRoomTransport : ICommonspolyTransport
    {
        // Emitted only after the authenticated transport validates membership and room identity.
        event Action<NetworkRoomDescriptor> RoomDescriptorReceived;
        void CreateRoom(NetworkRoomDescriptor room);
        void PublishSnapshot(NetworkGameSnapshot snapshot);
        void JoinRoomByCode(string roomCode);
        void UpdateMemberSelection(string characterId, bool ready);
        void SendHostHeartbeat();
        void ClaimHost(string newHostUid);
        void FetchPublicWaitingRooms(int maxRows, Action<IList<NetworkRoomDescriptor>> completed);
        void SubscribeToPendingActions(Action<IList<NetworkRoomAction>> onActions);
        void MarkActionProcessed(string actionId);
        void UpdateDisconnectedMembers(IList<string> disconnectedUids);
    }

    public interface ICommonspolyTransport
    {
        event Action<NetworkGameSnapshot> SnapshotReceived;
        event Action<NetworkConnectionState> ConnectionStateChanged;
        void Connect();
        void JoinRoom(string roomId);
        void SendAction(NetworkActionEnvelope action);
        void LeaveRoom();
        void Disconnect();
    }
}
