namespace Commonspoly.Core.Domain
{
    [System.Serializable]
    public sealed class ReputationEvent
    {
        public string Id;
        public int Round;
        public int Delta;
        public string Reason;
        public string ReasonKey;
        public string[] ReasonArguments = new string[0];
        public bool Positive;
    }
}
