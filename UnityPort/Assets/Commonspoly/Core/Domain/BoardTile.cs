namespace Commonspoly.Core.Domain
{
    [System.Serializable]
    public sealed class BoardTile
    {
        public int Id;
        public string Code;
        public string DisplayName;
        public string Description;
        public TileCategory Category;
        public GoodType? GoodType;
        public GoodState State;
        public bool HasExplicitState;
        public SpecialTileType SpecialType;
        public string TransformedById;
        public string TransformedByName;
        public int? TransformedAtRound;
        public string ColumnId;
        public int? ColumnIndex;
        public float X;
        public float Z;
        public float Width = 1.4f;
        public float Depth = 1.4f;
        public float Rotation;

        public BoardTile Clone() => (BoardTile)MemberwiseClone();
    }
}
