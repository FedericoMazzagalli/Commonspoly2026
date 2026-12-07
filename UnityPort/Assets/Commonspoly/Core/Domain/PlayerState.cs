using System;

namespace Commonspoly.Core.Domain
{
    [Serializable]
    public sealed class PlayerState
    {
        public string Id;
        public string Name;
        public string Bio;
        public string IdentityTag;
        public bool HasCitizenship;
        public string SocialClass;
        public string Color;
        public string AccentColor;
        public int Care;
        public int Occupy;
        public int Share;
        public int Regenerate;
        public string UniqueBonusId;
        public string UniqueBonusTitle;
        public string UniqueBonusShortLabel;
        public string UniqueBonusDescription;
        public GoodType? UniqueBonusGoodType;

        public int Wellness = 5;
        public int Legitimacy = 5;
        public int Position;
        public bool IsDetained;
        public int DetentionRoundsLeft;
        public bool InAgora;
        public int RoundsInAgora;
        public ControllerType Controller = ControllerType.Human;
        public int NeighborhoodReputation;

        public PlayerState Clone() => (PlayerState)MemberwiseClone();
    }

    [Serializable]
    public sealed class SpeculatorState
    {
        public int Id;
        public int Position;
        public string Name;
        public string Color;
    }
}
