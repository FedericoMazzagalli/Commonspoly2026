using System;
using System.Collections.Generic;
using Commonspoly.Core.Data;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    [Serializable]
    public sealed class InitialDifficultyRolls
    {
        public int Health = 3;
        public int Urban = 3;
        public int Knowledge = 4;
        public int Environment = 4;
        public void Validate()
        {
            ValidateDie(Health, nameof(Health));
            ValidateDie(Urban, nameof(Urban));
            ValidateDie(Knowledge, nameof(Knowledge));
            ValidateDie(Environment, nameof(Environment));
        }
        private static void ValidateDie(int value, string field)
        {
            if (value < 1 || value > 6)
                throw new ArgumentOutOfRangeException(field, "Initial setup values must be dice faces from 1 to 6.");
        }
        public InitialDifficultyRolls Clone() => (InitialDifficultyRolls)MemberwiseClone();
    }

    [Serializable]
    public sealed class AgoraColumnMoveResult
    {
        public int TargetPosition;
        public bool EnteredAgora;
        public bool ReboundedInColumn;
        public List<int> PathTileIds = new List<int>();
    }

    public static class BoardInitializationRules
    {
        private sealed class AgoraColumn
        {
            public int EntryTileId;
            public int[] TileIds;
        }

        private static readonly AgoraColumn[] AgoraColumns =
        {
            new AgoraColumn { EntryTileId = 5, TileIds = new[] { 41, 42, 43 } },
            new AgoraColumn { EntryTileId = 15, TileIds = new[] { 45, 46, 47 } },
            new AgoraColumn { EntryTileId = 25, TileIds = new[] { 48, 49, 50 } },
            new AgoraColumn { EntryTileId = 35, TileIds = new[] { 51, 52, 53 } }
        };

        public static List<BoardTile> CreateDifficultyBoard(InitialDifficultyRolls rolls)
        {
            if (rolls == null) throw new ArgumentNullException(nameof(rolls));
            rolls.Validate();
            var tiles = BoardTileCatalog.CreateInitialTiles();
            foreach (var tile in tiles)
            {
                if (tile.Category == TileCategory.InalienableCommon)
                {
                    tile.State = GoodState.Common;
                    tile.HasExplicitState = true;
                    continue;
                }
                if (!tile.GoodType.HasValue) continue;
                tile.State = StateFromRoll(GetRollForGoodType(rolls, tile.GoodType.Value));
                tile.HasExplicitState = true;
            }
            return tiles;
        }

        public static GoodState StateFromRoll(int roll)
        {
            if (roll < 1 || roll > 6) throw new ArgumentOutOfRangeException(nameof(roll));
            if (roll <= 2) return GoodState.Private;
            return roll <= 4 ? GoodState.Public : GoodState.Common;
        }

        private static int GetRollForGoodType(InitialDifficultyRolls rolls, GoodType type)
        {
            switch (type)
            {
                case GoodType.Health: return rolls.Health;
                case GoodType.Urban: return rolls.Urban;
                case GoodType.Knowledge: return rolls.Knowledge;
                case GoodType.Environment: return rolls.Environment;
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        public static bool IsAgoraEntryOrColumnTile(int tileId)
        {
            foreach (var column in AgoraColumns)
            {
                if (column.EntryTileId == tileId) return true;
                foreach (var id in column.TileIds)
                    if (id == tileId) return true;
            }
            return false;
        }

        /// <summary>Exact port of computeAgoraColumnMove in src/data/tiles.ts.</summary>
        public static AgoraColumnMoveResult ComputeAgoraColumnMove(int currentPosition, int roll, bool collectiveLegitimacyMet)
        {
            if (roll < 1 || roll > 6) throw new ArgumentOutOfRangeException(nameof(roll));
            AgoraColumn selected = null;
            foreach (var column in AgoraColumns)
            {
                if (column.EntryTileId == currentPosition) { selected = column; break; }
                foreach (var id in column.TileIds)
                    if (id == currentPosition) { selected = column; break; }
                if (selected != null) break;
            }
            if (selected == null) return null;

            var insideColumn = Array.IndexOf(selected.TileIds, currentPosition) >= 0;
            if (!insideColumn && !collectiveLegitimacyMet) return null;

            var chain = new List<int> { selected.EntryTileId };
            chain.AddRange(selected.TileIds);
            chain.Add(100);
            var index = chain.IndexOf(currentPosition);
            if (index < 0) return null;

            var direction = 1;
            var rebounded = false;
            var path = new List<int> { chain[index] };
            var maxReachableIndex = collectiveLegitimacyMet ? 4 : 3;
            for (var step = 1; step <= roll; step++)
            {
                if (index >= maxReachableIndex) { direction = -1; rebounded = true; }
                else if (index <= 0) { direction = 1; }
                index += direction;
                path.Add(chain[index]);
            }

            return new AgoraColumnMoveResult
            {
                TargetPosition = chain[index],
                EnteredAgora = chain[index] == 100,
                ReboundedInColumn = rebounded,
                PathTileIds = path
            };
        }
    }
}
