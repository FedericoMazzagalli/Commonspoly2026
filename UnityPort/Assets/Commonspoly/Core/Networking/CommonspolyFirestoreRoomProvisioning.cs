using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Commonspoly.Core.Data;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Networking
{
    /// <summary>
    /// Builds the original waiting-room document from the real Commonspoly setup
    /// rules. A waiting room starts with the creator character, the selected
    /// difficulty board, the official speculator count, and server timestamps.
    /// </summary>
    public static class CommonspolyFirestoreRoomProvisioning
    {
        private const string RoomCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        /// <summary>
        /// Creates a six-character code using a cryptographic random source and
        /// the same alphabet used by CommonspolyRoomLifecycleRules.
        /// </summary>
        public static string GenerateRoomCode()
        {
            const int length = 6;
            var chars = new char[length];
            byte[] buffer = new byte[1];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                for (int i = 0; i < length; i++)
                {
                    random.GetBytes(buffer);
                    // Alphabet length is 32, so every byte maps without modulo bias.
                    chars[i] = RoomCodeAlphabet[buffer[0] % RoomCodeAlphabet.Length];
                }
            }
            return new string(chars);
        }

        /// <summary>
        /// Produces the exact descriptor required to create a new WAITING room.
        /// Provisioning then turns it into the full Firestore document using the
        /// selected character, official setup rolls and board initialization rules.
        /// </summary>
        public static NetworkRoomDescriptor CreateWaitingRoomDescriptor(
            string creatorUid,
            string displayAlias,
            string characterId,
            string difficulty = "EN_TRANSICION",
            string rulesetMode = "EXPANDED",
            int maxPlayers = 4,
            bool isPublic = true)
        {
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(creatorUid))
                throw new ArgumentException("INVALID_CREATOR_UID", nameof(creatorUid));
            if (string.IsNullOrWhiteSpace(displayAlias) || displayAlias.Trim().Length > 32)
                throw new ArgumentException("INVALID_DISPLAY_ALIAS", nameof(displayAlias));
            if (maxPlayers < 2 || maxPlayers > CommonspolyRoomLifecycleRules.MaximumMembers)
                throw new ArgumentOutOfRangeException(nameof(maxPlayers));

            string difficultyKey = (difficulty ?? string.Empty).Trim().ToUpperInvariant();
            if (difficultyKey != "MAD_MAX" && difficultyKey != "COMUNLANDIA" &&
                difficultyKey != "EN_TRANSICION")
                throw new ArgumentException("INVALID_ROOM_DIFFICULTY", nameof(difficulty));

            string rulesetKey = (rulesetMode ?? string.Empty).Trim().ToUpperInvariant();
            if (rulesetKey != "OFFICIAL" && rulesetKey != "EXPANDED")
                throw new ArgumentException("INVALID_ROOM_RULESET", nameof(rulesetMode));

            var roster = OfficialCharacterCatalog.CreateCharacters();
            if (string.IsNullOrWhiteSpace(characterId) ||
                !roster.Exists(player => player.Id == characterId))
                throw new ArgumentException("INVALID_CREATOR_CHARACTER", nameof(characterId));

            string code = GenerateRoomCode();
            return new NetworkRoomDescriptor
            {
                RoomId = "room_" + code,
                RoomCode = code,
                HostUid = creatorUid,
                Status = NetworkRoomStatus.Waiting,
                StateVersion = 1,
                Round = 1,
                ActivePlayerIndex = 0,
                MaxPlayers = maxPlayers,
                IsPublic = isPublic,
                Difficulty = difficultyKey,
                RulesetMode = rulesetKey,
                MemberUids = new List<string> { creatorUid },
                DisconnectedUids = new List<string>(),
                RecentChats = new List<string>(),
                Members = new List<NetworkMemberInfo>
                {
                    new NetworkMemberInfo
                    {
                        Uid = creatorUid,
                        DisplayAlias = displayAlias.Trim(),
                        CharacterId = characterId,
                        Ready = true,
                        IsHost = true
                    }
                }
            };
        }

        public static bool TryBuildWaitingRoomDocument(
            NetworkRoomDescriptor room,
            uint seed,
            out Dictionary<string, object> fields,
            out string rejection)
        {
            fields = null;
            rejection = null;
            if (room == null)
                return Reject("ROOM_DESCRIPTOR_MISSING", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(room.RoomId) ||
                !CommonspolyRoomLifecycleRules.IsValidRoomCode(room.RoomCode) ||
                room.RoomCode != room.RoomId.Substring(5))
                return Reject("INVALID_ROOM_ID_OR_CODE", out rejection);
            if (room.Status != NetworkRoomStatus.Waiting)
                return Reject("NEW_ROOM_MUST_START_WAITING", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(room.HostUid) ||
                room.MemberUids == null || room.MemberUids.Count != 1 ||
                room.MemberUids[0] != room.HostUid ||
                room.Members == null || room.Members.Count != 1 ||
                room.Members[0] == null || room.Members[0].Uid != room.HostUid ||
                !room.Members[0].IsHost || !room.Members[0].Ready ||
                string.IsNullOrWhiteSpace(room.Members[0].DisplayAlias) ||
                room.Members[0].DisplayAlias.Trim().Length > 32 ||
                room.DisconnectedUids == null || room.DisconnectedUids.Count != 0)
                return Reject("NEW_ROOM_MUST_START_WITH_READY_CREATOR", out rejection);
            if (room.MaxPlayers < 2 || room.MaxPlayers > CommonspolyRoomLifecycleRules.MaximumMembers)
                return Reject("INVALID_ROOM_CAPACITY", out rejection);
            if (room.StateVersion < 1 || room.StateVersion > 999999 ||
                room.Round != 1 || room.ActivePlayerIndex != 0)
                return Reject("INVALID_INITIAL_ROOM_STATE", out rejection);

            string difficultyKey = (room.Difficulty ?? string.Empty).Trim().ToUpperInvariant();
            if (difficultyKey != "MAD_MAX" && difficultyKey != "COMUNLANDIA" &&
                difficultyKey != "EN_TRANSICION")
                return Reject("INVALID_ROOM_DIFFICULTY", out rejection);
            string rulesetKey = (room.RulesetMode ?? string.Empty).Trim().ToUpperInvariant();
            if (rulesetKey != "OFFICIAL" && rulesetKey != "EXPANDED")
                return Reject("INVALID_ROOM_RULESET", out rejection);

            string characterId = room.Members[0].CharacterId;
            var roster = OfficialCharacterCatalog.CreateCharacters();
            if (string.IsNullOrWhiteSpace(characterId) ||
                !roster.Exists(player => player.Id == characterId))
                return Reject("INVALID_CREATOR_CHARACTER", out rejection);

            Commonspoly.Core.Domain.DifficultyLevel difficulty;
            Commonspoly.Core.Domain.RulesetMode ruleset;
            Commonspoly.Core.Rules.InitialDifficultyRolls rolls;
            int speculatorCount;
            ResolveSetup(room, out difficulty, out ruleset, out rolls, out speculatorCount);
            rolls.Validate();

            PlayerState unused = null;
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].Id != characterId)
                {
                    unused = roster[i];
                    break;
                }
            }
            if (unused == null)
                return Reject("SECOND_SETUP_CHARACTER_UNAVAILABLE", out rejection);

            try
            {
                var state = new Commonspoly.Core.Rules.BasicGameRules().CreateNewGame(
                    new Commonspoly.Core.Rules.NewGameConfig
                    {
                        Seed = seed == 0 ? 1u : seed,
                        Mode = Commonspoly.Core.Domain.GameMode.OnlineMultiplayer,
                        Difficulty = difficulty,
                        Ruleset = ruleset,
                        PlayerCount = 2,
                        HumanPlayerCount = 2,
                        SpeculatorCount = speculatorCount,
                        SetupRolls = rolls,
                        SelectedCharacterIds = new List<string> { characterId, unused.Id }
                    });

                // The official web protocol creates a lobby with the creator's
                // character only. The full roster is built when the host launches.
                state.Players.RemoveAt(1);
                NetworkGameSnapshot snapshot = CommonspolySnapshotMapper.Create(
                    state, room, room.StateVersion);

                fields = CommonspolyFirestoreWireMapper.ToCompleteRoomDocumentFields(
                    room, snapshot);
                fields["hostHeartbeatAt"] = CommonspolyFirestoreServerTimestamp.Value;
                fields["createdAt"] = CommonspolyFirestoreServerTimestamp.Value;
                fields["updatedAt"] = CommonspolyFirestoreServerTimestamp.Value;
                return true;
            }
            catch (Exception exception)
            {
                fields = null;
                return Reject("ROOM_INITIALIZATION_FAILED: " + exception.Message, out rejection);
            }
        }

        /// <summary>
        /// Creates the authoritative initial GameState for a room launch. Registered
        /// members become HUMAN seats in room order; remaining seats up to four are
        /// filled with the first unused official characters as BOTs, matching the
        /// original web lobby's launch behavior.
        /// </summary>
        public static bool TryCreateLaunchGameState(
            NetworkRoomDescriptor room,
            uint seed,
            out GameState state,
            out string rejection)
        {
            state = null;
            rejection = null;
            if (room == null)
                return Reject("ROOM_DESCRIPTOR_MISSING", out rejection);
            if (room.Status != NetworkRoomStatus.Waiting)
                return Reject("ROOM_NOT_WAITING", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidRoomId(room.RoomId) ||
                !CommonspolyRoomLifecycleRules.IsValidRoomCode(room.RoomCode) ||
                room.RoomCode != room.RoomId.Substring(5))
                return Reject("INVALID_ROOM_ID_OR_CODE", out rejection);
            if (!CommonspolyRoomLifecycleRules.IsValidMemberUid(room.HostUid) ||
                room.MemberUids == null || room.Members == null ||
                room.MemberUids.Count < 1 || room.MemberUids.Count > CommonspolyRoomLifecycleRules.MaximumMembers ||
                room.MemberUids.Count != room.Members.Count ||
                room.MaxPlayers < 2 || room.MaxPlayers > CommonspolyRoomLifecycleRules.MaximumMembers ||
                room.MemberUids.Count > room.MaxPlayers ||
                !room.MemberUids.Contains(room.HostUid))
                return Reject("INVALID_ROOM_MEMBERSHIP", out rejection);
            if (room.StateVersion < 1 || room.StateVersion >= 999999 ||
                room.Round != 1 || room.ActivePlayerIndex != 0)
                return Reject("INVALID_INITIAL_ROOM_STATE", out rejection);

            string difficultyKey = (room.Difficulty ?? string.Empty).Trim().ToUpperInvariant();
            if (difficultyKey != "MAD_MAX" &&
                difficultyKey != "COMUNLANDIA" &&
                difficultyKey != "EN_TRANSICION")
                return Reject("INVALID_ROOM_DIFFICULTY", out rejection);
            string rulesetKey = (room.RulesetMode ?? string.Empty).Trim().ToUpperInvariant();
            if (rulesetKey != "OFFICIAL" && rulesetKey != "EXPANDED")
                return Reject("INVALID_ROOM_RULESET", out rejection);

            var official = OfficialCharacterCatalog.CreateCharacters();
            var selectedIds = new List<string>();
            var uniqueUids = new HashSet<string>();
            var uniqueCharacters = new HashSet<string>();

            for (int i = 0; i < room.Members.Count; i++)
            {
                NetworkMemberInfo member = room.Members[i];
                if (member == null ||
                    member.Uid != room.MemberUids[i] ||
                    !CommonspolyRoomLifecycleRules.IsValidMemberUid(member.Uid) ||
                    !uniqueUids.Add(member.Uid) ||
                    string.IsNullOrWhiteSpace(member.CharacterId) ||
                    !official.Exists(character => character.Id == member.CharacterId) ||
                    !uniqueCharacters.Add(member.CharacterId))
                    return Reject("INVALID_ROOM_MEMBER_ROSTER", out rejection);
                selectedIds.Add(member.CharacterId);
            }

            Commonspoly.Core.Domain.DifficultyLevel difficulty;
            Commonspoly.Core.Domain.RulesetMode ruleset;
            InitialDifficultyRolls rolls;
            int speculatorCount;
            ResolveSetup(room, out difficulty, out ruleset, out rolls, out speculatorCount);

            for (int i = 0; i < official.Count && selectedIds.Count < 4; i++)
            {
                string candidate = official[i].Id;
                if (uniqueCharacters.Add(candidate))
                    selectedIds.Add(candidate);
            }
            if (selectedIds.Count != 4)
                return Reject("ONLINE_LAUNCH_REQUIRES_FOUR_OFFICIAL_CHARACTERS", out rejection);

            try
            {
                var rules = new Commonspoly.Core.Rules.BasicGameRules();
                state = rules.CreateNewGame(new Commonspoly.Core.Rules.NewGameConfig
                {
                    Seed = seed == 0 ? 1u : seed,
                    Mode = Commonspoly.Core.Domain.GameMode.OnlineMultiplayer,
                    Difficulty = difficulty,
                    Ruleset = ruleset,
                    PlayerCount = 4,
                    HumanPlayerCount = room.MemberUids.Count,
                    SpeculatorCount = speculatorCount,
                    SetupRolls = rolls,
                    SelectedCharacterIds = selectedIds
                });

                Commonspoly.Core.Rules.RuleResult validation = rules.ValidateState(state);
                if (validation == null || !validation.Success || validation.State == null)
                {
                    state = null;
                    return Reject(validation == null ? "ONLINE_LAUNCH_STATE_VALIDATION_MISSING" :
                        (validation.ErrorCode ?? "ONLINE_LAUNCH_STATE_INVALID"), out rejection);
                }
                return true;
            }
            catch (Exception exception)
            {
                state = null;
                return Reject("ONLINE_LAUNCH_STATE_CREATION_FAILED: " + exception.Message, out rejection);
            }
        }

        private static void ResolveSetup(
            NetworkRoomDescriptor room,
            out Commonspoly.Core.Domain.DifficultyLevel difficulty,
            out Commonspoly.Core.Domain.RulesetMode ruleset,
            out Commonspoly.Core.Rules.InitialDifficultyRolls rolls,
            out int speculatorCount)
        {
            switch ((room.Difficulty ?? string.Empty).Trim().ToUpperInvariant())
            {
                case "MAD_MAX":
                    difficulty = Commonspoly.Core.Domain.DifficultyLevel.MadMax;
                    rolls = new Commonspoly.Core.Rules.InitialDifficultyRolls
                    {
                        Health = 2, Urban = 2, Knowledge = 3, Environment = 2
                    };
                    speculatorCount = 1;
                    break;
                case "COMUNLANDIA":
                    difficulty = Commonspoly.Core.Domain.DifficultyLevel.Comunlandia;
                    rolls = new Commonspoly.Core.Rules.InitialDifficultyRolls
                    {
                        Health = 5, Urban = 4, Knowledge = 5, Environment = 4
                    };
                    speculatorCount = 3;
                    break;
                default:
                    difficulty = Commonspoly.Core.Domain.DifficultyLevel.InTransition;
                    rolls = new Commonspoly.Core.Rules.InitialDifficultyRolls
                    {
                        Health = 3, Urban = 3, Knowledge = 4, Environment = 4
                    };
                    speculatorCount = 2;
                    break;
            }

            ruleset = string.Equals(room.RulesetMode, "OFFICIAL", StringComparison.OrdinalIgnoreCase)
                ? Commonspoly.Core.Domain.RulesetMode.Official
                : Commonspoly.Core.Domain.RulesetMode.Expanded;
        }

        private static bool Reject(string reason, out string rejection)
        {
            rejection = reason;
            return false;
        }
    }
}
