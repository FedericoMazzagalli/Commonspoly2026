using System.Collections.Generic;

namespace Commonspoly.Core.Domain
{
    [System.Serializable]
    [System.Serializable]
    public sealed class NeighborhoodDecisionState
    {
        public string Id;
        public string I18nKey;
        public string Title;
        public string Description;
        public List<int> TargetTileIds = new List<int>();
        public List<string> VotesCast = new List<string>();
        public double TrustAccumulated;
        public double RequiredTrust = 2.0;
        public string RewardSummary;

        public NeighborhoodDecisionState Clone()
        {
            var copy = (NeighborhoodDecisionState)MemberwiseClone();
            copy.TargetTileIds = TargetTileIds == null ? new List<int>() : new List<int>(TargetTileIds);
            copy.VotesCast = VotesCast == null ? new List<string>() : new List<string>(VotesCast);
            return copy;
        }
    }
}
