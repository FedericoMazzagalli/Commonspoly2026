namespace Commonspoly.Core.Domain
{
    [System.Serializable]
    public sealed class ReputationEvent
    {
        public string Id;
        public int Round;
        public int Delta;
        public string Reason;
        public bool Positive;
    }
}
