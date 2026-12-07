namespace Commonspoly.Core.Domain
{
    public enum SpeculatorActionKind
    {
        Move, Blocked, DetainPlayer, AttackPlayer, BuyTile, VandalizeTile
    }

    [System.Serializable]
    public sealed class SpeculatorActionRecord
    {
        public string Id;
        public int Round;
        public int SpeculatorId;
        public string SpeculatorName;
        public string SpeculatorColor;
        public SpeculatorActionKind Kind;
        public int FromTileId;
        public int ToTileId;
        public string TileName;
        public int DiceRoll;
        public GoodState? PreviousTileState;
        public GoodState? NextTileState;
        public string TargetPlayerName;
        public int? DeltaPoints;
        public int? DetentionRounds;
        public string Details;

        public SpeculatorActionRecord Clone() => (SpeculatorActionRecord)MemberwiseClone();
    }
}
