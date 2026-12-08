using System;
using System.Collections.Generic;
using System.Linq;

namespace Commonspoly.Core.Networking
{
    public static class CommonspolyRoomLifecycleRules
    {
        public const int HeartbeatIntervalMilliseconds = 10000;
        public const int HostStaleAfterMilliseconds = 25000;
        public const int MaximumMembers = 4;
        public const int MaximumPendingActions = 25;
        private const string RoomCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        public static string NormalizeRoomCode(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            var chars = raw.Trim().ToUpperInvariant().Where(char.IsLetterOrDigit).Take(6).ToArray();
            return new string(chars);
        }

        public static bool IsValidRoomCode(string code)
        {
            if (string.IsNullOrEmpty(code) || code.Length < 4 || code.Length > 8) return false;
            for (int i = 0; i < code.Length; i++)
                if (RoomCodeAlphabet.IndexOf(code[i]) < 0) return false;
            return true;
        }

        public static bool CanJoin(NetworkRoomDescriptor room, string uid, out string rejection)
        {
            rejection = null;
            if (room == null) return Reject("ROOM_NOT_FOUND", out rejection);
            if (string.IsNullOrWhiteSpace(uid)) return Reject("INVALID_UID", out rejection);
            if (!IsValidRoomId(room.RoomId)) return Reject("INVALID_ROOM_ID", out rejection);
            if (room.MemberUids != null && room.MemberUids.Contains(uid)) return true;
            if (room.Status != NetworkRoomStatus.Waiting) return Reject("ROOM_NOT_WAITING", out rejection);
            if (room.MemberUids == null || room.MemberUids.Count >= room.MaxPlayers)
                return Reject("ROOM_FULL", out rejection);
            if (room.MaxPlayers < 2 || room.MaxPlayers > MaximumMembers)
                return Reject("INVALID_ROOM_CAPACITY", out rejection);
            return true;
        }

        public static bool IsHeartbeatStale(NetworkRoomDescriptor room, long heartbeatAtUnixMilliseconds, long nowUnixMilliseconds)
        {
            if (room == null || string.IsNullOrEmpty(room.HostUid) ||
                room.MemberUids == null || !room.MemberUids.Contains(room.HostUid)) return true;
            if (heartbeatAtUnixMilliseconds <= 0) return false;
            return nowUnixMilliseconds - heartbeatAtUnixMilliseconds > HostStaleAfterMilliseconds;
        }

        public static string ElectNextHost(NetworkRoomDescriptor room, IEnumerable<string> disconnectedUids)
        {
            if (room == null || room.MemberUids == null) return null;
            var disconnected = new HashSet<string>(disconnectedUids ?? Enumerable.Empty<string>());
            foreach (var uid in room.MemberUids)
                if (!string.IsNullOrEmpty(uid) && uid != room.HostUid && !disconnected.Contains(uid))
                    return uid;
            foreach (var uid in room.MemberUids)
                if (!string.IsNullOrEmpty(uid) && uid != room.HostUid) return uid;
            return null;
        }

        public static bool CanClaimHost(NetworkRoomDescriptor room, string candidateUid,
            long heartbeatAtUnixMilliseconds, long nowUnixMilliseconds, out string rejection)
        {
            rejection = null;
            if (room == null || room.MemberUids == null) return Reject("ROOM_NOT_FOUND", out rejection);
            if (room.Status == NetworkRoomStatus.Finished) return Reject("ROOM_FINISHED", out rejection);
            if (string.IsNullOrWhiteSpace(candidateUid) || !room.MemberUids.Contains(candidateUid))
                return Reject("CANDIDATE_NOT_MEMBER", out rejection);
            if (candidateUid == room.HostUid) return Reject("ALREADY_HOST", out rejection);
            if (!IsHeartbeatStale(room, heartbeatAtUnixMilliseconds, nowUnixMilliseconds))
                return Reject("HOST_STILL_ACTIVE", out rejection);
            return true;
        }

        public static bool CanSubmitAction(NetworkRoomDescriptor room, NetworkActionEnvelope action,
            string authenticatedUid, out string rejection)
        {
            rejection = null;
            if (room == null || action == null) return Reject("NO_ACTIVE_ROOM", out rejection);
            if (room.Status == NetworkRoomStatus.Finished) return Reject("ROOM_FINISHED", out rejection);
            if (string.IsNullOrWhiteSpace(authenticatedUid) || action.Uid != authenticatedUid)
                return Reject("UID_MISMATCH", out rejection);
            if (room.MemberUids == null || !room.MemberUids.Contains(authenticatedUid))
                return Reject("NOT_ROOM_MEMBER", out rejection);
            if (action.RoomId != room.RoomId) return Reject("ROOM_MISMATCH", out rejection);
            if (action.HostUid != room.HostUid) return Reject("HOST_EPOCH_MISMATCH", out rejection);
            if (action.TargetRound != room.Round) return Reject("ROUND_MISMATCH", out rejection);
            if (string.IsNullOrWhiteSpace(action.ActionId)) return Reject("INVALID_ACTION_ID", out rejection);
            if (action.PayloadJson != null && action.PayloadJson.Length > 180)
                return Reject("INVALID_ACTION_PAYLOAD", out rejection);
            return true;
        }

        public static bool CanHostProcessAction(NetworkRoomDescriptor room, string authenticatedUid,
            NetworkActionEnvelope action, out string rejection)
        {
            rejection = null;
            if (room == null || action == null) return Reject("NO_ACTIVE_ROOM", out rejection);
            if (authenticatedUid != room.HostUid || action.HostUid != room.HostUid)
                return Reject("HOST_ONLY", out rejection);
            if (room.MemberUids == null || !room.MemberUids.Contains(action.Uid))
                return Reject("ACTION_AUTHOR_NOT_MEMBER", out rejection);
            if (action.RoomId != room.RoomId) return Reject("ROOM_MISMATCH", out rejection);
            if (action.TargetRound != room.Round) return Reject("ROUND_MISMATCH", out rejection);
            return true;
        }

        public static bool IsHeartbeatDue(long lastHeartbeatAtUnixMilliseconds, long nowUnixMilliseconds)
        {
            return lastHeartbeatAtUnixMilliseconds <= 0 ||
                   nowUnixMilliseconds - lastHeartbeatAtUnixMilliseconds >= HeartbeatIntervalMilliseconds;
        }

        public static bool IsValidMemberUid(string uid)
        {
            if (string.IsNullOrEmpty(uid) || uid.Length > 128) return false;
            for (int i = 0; i < uid.Length; i++)
            {
                char ch = uid[i];
                if (!(ch >= 'a' && ch <= 'z') && !(ch >= 'A' && ch <= 'Z') &&
                    !(ch >= '0' && ch <= '9') && ch != '_' && ch != '-')
                    return false;
            }
            return true;
        }

        public static bool IsValidRoomId(string roomId)
        {
            return !string.IsNullOrEmpty(roomId) &&
                   roomId.StartsWith("room_", StringComparison.Ordinal) &&
                   IsValidRoomCode(roomId.Substring(5));
        }

        private static bool Reject(string reason, out string rejection)
        {
            rejection = reason;
            return false;
        }
    }
}
