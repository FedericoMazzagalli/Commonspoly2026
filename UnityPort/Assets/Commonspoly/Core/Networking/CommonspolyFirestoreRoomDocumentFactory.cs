using System;
using System.Collections.Generic;
using Commonspoly.Core.Data;

namespace Commonspoly.Core.Networking
{
    /// <summary>
    /// Builds the initial WAITING room document with the exact allowlisted Firestore
    /// schema used by the web client. The temporary one-member snapshot is a lobby
    /// placeholder; the host publishes the actual full game state when launch begins.
    /// </summary>
    public static class CommonspolyFirestoreRoomDocumentFactory
    {
        public static bool TryBuildInitialDocument(
            NetworkRoomDescriptor room,
            out Dictionary<string, object> fields,
            out string rejection)
        {
            fields = null;
            rejection = null;

            if (room == null)
                return Reject("ROOM_DESCRIPTOR_MISSING", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(room.RoomId))
                return Reject("INVALID_ROOM_ID", out rejection);
            string roomCode = room.RoomId.Substring(5);
            if (!CommonspolyRoomLifecycleRules.IsValidRoomCode(roomCode))
                return Reject("INVALID_ROOM_CODE", out rejection);
            if (room.Status != NetworkRoomStatus.Waiting)
                return Reject("NEW_ROOM_MUST_BE_WAITING", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(room.HostUid) ||
                room.MemberUids == null || room.MemberUids.Count != 1 ||
                room.MemberUids[0] != room.HostUid ||
                room.Members == null || room.Members.Count != 1 ||
                room.Members[0] == null || room.Members[0].Uid != room.HostUid)
                return Reject("NEW_ROOM_MUST_START_WITH_CREATOR_ONLY", out rejection);

            NetworkMemberInfo host = room.Members[0];
            if (string.IsNullOrWhiteSpace(host.DisplayAlias) || host.DisplayAlias.Trim().Length > 32)
                return Reject("INVALID_DISPLAY_ALIAS", out rejection);
            if (!IsOfficialCharacter(host.CharacterId))
                return Reject("INVALID_CHARACTER_ID", out rejection);

            var initialRoom = new NetworkRoomDescriptor
            {
                RoomId = room.RoomId,
                RoomCode = roomCode,
                HostUid = room.HostUid,
                Status = NetworkRoomStatus.Waiting,
                IsPublic = room.IsPublic,
                Difficulty = string.IsNullOrWhiteSpace(room.Difficulty) ? "EN_TRANSICION" : room.Difficulty,
                RulesetMode = string.IsNullOrWhiteSpace(room.RulesetMode) ? "EXPANDED" : room.RulesetMode,
                MaxPlayers = room.MaxPlayers < 2 || room.MaxPlayers > 4 ? 4 : room.MaxPlayers,
                StateVersion = 1,
                Round = 1,
                ActivePlayerIndex = 0,
                MemberUids = new List<string> { room.HostUid },
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo
                    {
                        Uid = room.HostUid,
                        DisplayAlias = host.DisplayAlias.Trim(),
                        CharacterId = host.CharacterId,
                        Ready = true,
                        IsHost = true
                    }
                },
                DisconnectedUids = new List<string>(),
                RecentChats = new List<string>()
            };

            if (initialRoom.MaxPlayers < 2)
                return Reject("INVALID_ROOM_CAPACITY", out rejection);

            var snapshot = new NetworkGameSnapshot
            {
                RoomId = initialRoom.RoomId,
                HostUid = initialRoom.HostUid,
                StateVersion = 1,
                Status = NetworkRoomStatus.Waiting,
                Round = 1,
                ActivePlayerIndex = 0,
                Phase = "PLAYER_TURN_READY",
                CurrentDiceRoll = 0,
                ActiveModal = "NONE",
                WeatherMode = "AUTO",
                WeatherIntensityPercent = 85,
                ActiveCrisisId = string.Empty,
                ActiveDecisionId = string.Empty,
                GameResult = "NONE",
                GameResultDetails = string.Empty,
                TileStates = new List<string>()
            };

            for (int i = 0; i < CommonspolySnapshotMapper.TileStateCount; i++)
                snapshot.TileStates.Add("NONE");

            snapshot.Players.Add(new NetworkPlayerSummary
            {
                Id = host.CharacterId,
                Name = initialRoom.Members[0].DisplayAlias,
                Color = "#FFFFFF",
                Controller = "HUMAN",
                Position = 0
            });
            snapshot.Speculators.Add(new NetworkSpeculatorSummary
            {
                Id = 1,
                Position = 0,
                Name = "Fondo Buitre Inmobiliario",
                Color = "#FFFFFF"
            });

            try
            {
                fields = CommonspolyFirestoreWireMapper.ToCompleteRoomDocumentFields(
                    initialRoom, snapshot);
                fields["hostHeartbeatAt"] = CommonspolyFirestoreServerTimestamp.Value;
                fields["createdAt"] = CommonspolyFirestoreServerTimestamp.Value;
                fields["updatedAt"] = CommonspolyFirestoreServerTimestamp.Value;
                return true;
            }
            catch (Exception exception)
            {
                fields = null;
                return Reject("ROOM_DOCUMENT_MAPPING_FAILED: " + exception.Message, out rejection);
            }
        }

        private static bool IsOfficialCharacter(string characterId)
        {
            if (string.IsNullOrWhiteSpace(characterId))
                return false;
            return OfficialCharacterCatalog.CreateCharacters()
                .Exists(character => character.Id == characterId);
        }

        private static bool Reject(string reason, out string rejection)
        {
            rejection = reason;
            return false;
        }
    }
}
