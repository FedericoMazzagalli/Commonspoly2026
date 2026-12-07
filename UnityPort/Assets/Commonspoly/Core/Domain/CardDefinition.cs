namespace Commonspoly.Core.Domain
{
    public enum CardKind { Global, Situation }

    [System.Serializable]
    public sealed class CardDefinition
    {
        public CardKind Kind;
        public string Id;
        public string Title;
        public string Quote;
        public string Description;
        public string ImpactText;
    }
}
