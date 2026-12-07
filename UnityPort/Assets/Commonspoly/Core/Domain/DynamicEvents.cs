using System.Collections.Generic;

namespace Commonspoly.Core.Domain
{
    public enum CrisisSeverity { Warning, Critical, Opportunity }
    public enum DynamicWeatherEventKind { Drought, TorrentialRain, Heatwave, FrostWave, SolarBloom }
    public enum DynamicWeatherSeverity { Hazard, Warning, Beneficial }
    public enum WeatherType { Rain, Snow, Sunny, Drought, Temperate }
    public enum WeatherMode { Auto, Rain, Snow, Sunny, Drought, Temperate }

    [System.Serializable]
    public sealed class UnexpectedCrisisEvent
    {
        public string Id;
        public string Title;
        public string Description;
        public GoodType? AffectedGoodType;
        public bool AffectsAllGoods;
        public int UnlockCostDelta;
        public int CommonYieldDelta;
        public int TurnsRemaining;
        public int TotalTurns;
        public CrisisSeverity Severity;
        public int TriggeredAtRound;

        public UnexpectedCrisisEvent Clone() => (UnexpectedCrisisEvent)MemberwiseClone();
    }

    [System.Serializable]
    public sealed class DynamicWeatherEvent
    {
        public string Id;
        public DynamicWeatherEventKind Kind;
        public WeatherType WeatherType;
        public string Title;
        public string Description;
        public string AlertMessage;
        public List<int> AffectedTileIds = new List<int>();
        public List<string> AffectedTileNames = new List<string>();
        public List<GoodType> AffectedGoodTypes = new List<GoodType>();
        public int UnlockCostDelta;
        public int ResourceYieldDelta;
        public int TurnsRemaining;
        public int TotalTurns;
        public DynamicWeatherSeverity Severity;
        public int TriggeredAtRound;

        public DynamicWeatherEvent Clone()
        {
            var copy = (DynamicWeatherEvent)MemberwiseClone();
            copy.AffectedTileIds = AffectedTileIds == null ? new List<int>() : new List<int>(AffectedTileIds);
            copy.AffectedTileNames = AffectedTileNames == null ? new List<string>() : new List<string>(AffectedTileNames);
            copy.AffectedGoodTypes = AffectedGoodTypes == null ? new List<GoodType>() : new List<GoodType>(AffectedGoodTypes);
            return copy;
        }
    }

    [System.Serializable]
    public sealed class WeatherAdvancedConfig
    {
        public double EventFrequencyMultiplier = 1.0;
        public int MinCooldownTurns = 2;
        public double ParticleDensityScale = 1.0;
        public double AtmosphereImpactScale = 1.0;
        public double HudOverlayOpacity = 0.85;

        public WeatherAdvancedConfig Clone() => (WeatherAdvancedConfig)MemberwiseClone();
    }
}
