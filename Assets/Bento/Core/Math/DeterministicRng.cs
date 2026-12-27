using System;
using System.Collections.Generic;

namespace Bento.Core.Math
{
    /// <summary>
    /// Deterministic SplitMix64 PRNG. Pure C#, identical sequence across all OS/CPU/.NET versions.
    /// </summary>
    public sealed class DeterministicRng
    {
        private ulong _state;

        public DeterministicRng(ulong seed)
        {
            _state = seed;
        }

        public DeterministicRng(long seed) : this(unchecked((ulong)seed))
        {
        }

        public ulong NextUInt64()
        {
            unchecked
            {
                ulong z = (_state += 0x9E3779B97F4A7C15UL);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Must be > 0.");
            ulong range = (ulong)maxExclusive;
            // Unbiased rejection sampling
            ulong threshold = (0UL - range) % range;
            while (true)
            {
                ulong r = NextUInt64();
                if (r >= threshold)
                    return (int)(r % range);
            }
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Must be > minInclusive.");
            return minInclusive + NextInt(maxExclusive - minInclusive);
        }

        public double NextDouble()
        {
            // Upper 53 bits for uniform double in [0, 1)
            return (NextUInt64() >> 11) * (1.0 / (1UL << 53));
        }

        public void Shuffle<T>(IList<T> list)
        {
            if (list == null) return;
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = NextInt(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
