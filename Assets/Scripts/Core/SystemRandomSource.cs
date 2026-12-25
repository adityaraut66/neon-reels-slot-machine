using System;

namespace SlotGame.Core
{
    /// <summary>
    /// Deterministic pseudo random source backed by <see cref="System.Random"/>.
    /// Used by unit tests (fixed seed) and as the fallback when the OS random generator is unavailable.
    /// Not used for production gameplay spins on platforms where the crypto RNG works.
    /// </summary>
    public sealed class SystemRandomSource : IRandomSource
    {
        private readonly Random _random;

        /// <summary>Creates a time seeded generator (non-deterministic between runs).</summary>
        public SystemRandomSource()
        {
            _random = new Random();
        }

        /// <summary>Creates a deterministic generator with the given seed.</summary>
        public SystemRandomSource(int seed)
        {
            _random = new Random(seed);
        }

        public double NextDouble()
        {
            return _random.NextDouble();
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "maxExclusive must be greater than minInclusive.");
            }

            return _random.Next(minInclusive, maxExclusive);
        }
    }
}
