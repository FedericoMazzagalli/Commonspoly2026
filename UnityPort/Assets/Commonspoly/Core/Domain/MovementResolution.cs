using System.Collections.Generic;

namespace Commonspoly.Core.Domain
{
    [System.Serializable]
    public sealed class MovementResolution
    {
        public string PlayerId;
        public int FromPosition;
        public int ToPosition;
        public int DiceValue;
        public bool PassedStart;
        public bool Rebounded;
        public bool EnteredAgora;
        public bool ExitedAgora;
        public int StartWellnessBonus;
        public List<int> PathTileIds = new List<int>();
    }
}
