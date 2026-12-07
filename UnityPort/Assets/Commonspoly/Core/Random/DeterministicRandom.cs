using System;

namespace Commonspoly.Core.Randomness
{
    /// <summary>Mulberry32 PRNG compatible with the source project's createMulberry32.</summary>
    public sealed class DeterministicRandom
    {
        private uint _state;
        public DeterministicRandom(uint seed) { _state = seed; }

        public uint NextUInt()
        {
            uint t = _state += 0x6D2B79F5u;
            t = t;
            t = (t ^ (t >> 15)) * (t | 1u);
            t ^= t + ((t ^ (t >> 7)) * (t | 61u));
            return t ^ (t >> 14);
        }

        public float NextFloat()
        {
            return NextUInt() / 4294967296f;
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            return minInclusive + (int)(NextFloat() * (maxExclusive - minInclusive));
        }
    }
}
