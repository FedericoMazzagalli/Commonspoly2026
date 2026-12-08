using System;
using System.Collections.Generic;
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
