using System;

namespace Commonspoly.Core.Randomness
{
    /// <summary>
    /// Bit-for-bit Mulberry32 port of src/utils/prng.ts.
    /// Keep arithmetic explicitly unchecked so overflow matches JavaScript 32-bit operations.
    /// </summary>
    public sealed class DeterministicRandom
    {
        private uint _state;

        public DeterministicRandom(uint seed)
        {
            _state = seed == 0u ? 1u : seed;
        }

        public uint NextUInt()
        {
            unchecked
            {
                uint a = _state + 0x6D2B79F5u;
                _state = a;
                uint t = (a ^ (a >> 15)) * (1u | a);
                t = (t + ((t ^ (t >> 7)) * (61u | t))) ^ t;
                return t ^ (t >> 14);
            }
        }

        public double NextDouble()
        {
            return NextUInt() / 4294967296.0;
        }

        public float NextFloat()
        {
            return (float)NextDouble();
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            return minInclusive + (int)Math.Floor(NextDouble() * (maxExclusive - minInclusive));
        }

        public int RollDie() => NextInt(1, 7);

        public static uint HashStringToSeed(string input)
        {
            unchecked
            {
                uint hash = 2166136261u;
                if (input != null)
                {
                    for (var i = 0; i < input.Length; i++)
                    {
                        hash ^= input[i];
                        hash *= 16777619u;
                    }
                }
                return hash == 0u ? 1u : hash;
            }
        }
    }
}
