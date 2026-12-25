using System;
using System.Security.Cryptography;

namespace SlotGame.Core
{
    /// <summary>
    /// Cryptographically strong random source used for every gameplay random decision.
    ///
    /// Why: slot outcomes must be unpredictable and free of modulo bias.
    ///   * NextDouble reads 64 random bits and keeps the top 53, which is exactly representable
    ///     as a double in [0, 1) (no rounding artefacts).
    ///   * NextInt uses rejection sampling: the largest multiple of "range" that fits in 64 bits
    ///     is accepted, every other value is discarded and redrawn. That removes the modulo bias
    ///     a plain "value % range" would introduce.
    ///
    /// Some restricted platforms can throw from the crypto API. In that case we transparently
    /// fall back to <see cref="SystemRandomSource"/> so the game keeps working instead of crashing.
    /// </summary>
    public sealed class CryptoRandomSource : IRandomSource
    {
        private const double DoubleScale = 1.0 / (1UL << 53);

        private readonly SystemRandomSource _fallback;
        private bool _cryptoUnavailable;

        /// <summary>True once the platform refused to provide OS randomness and the fallback is in use.</summary>
        public bool IsUsingFallback => _cryptoUnavailable;

        public CryptoRandomSource()
        {
            _fallback = new SystemRandomSource();
        }

        /// <summary>Creates a source with a deterministic fallback seed (useful for reproducible tests).</summary>
        public CryptoRandomSource(int fallbackSeed)
        {
            _fallback = new SystemRandomSource(fallbackSeed);
        }

        public double NextDouble()
        {
            if (_cryptoUnavailable)
            {
                return _fallback.NextDouble();
            }

            Span<byte> bytes = stackalloc byte[8];
            if (!TryFill(bytes))
            {
                return _fallback.NextDouble();
            }

            ulong value = BitConverter.ToUInt64(bytes) >> 11; // keep 53 bits
            return value * DoubleScale;
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "maxExclusive must be greater than minInclusive.");
            }

            if (_cryptoUnavailable)
            {
                return _fallback.NextInt(minInclusive, maxExclusive);
            }

            ulong range = (ulong)((long)maxExclusive - minInclusive);
            if (range == 1UL)
            {
                return minInclusive;
            }

            // Largest multiple of range that fits below 2^64 - 1. Values >= limit are rejected.
            ulong limit = ulong.MaxValue - (ulong.MaxValue % range);
            Span<byte> bytes = stackalloc byte[8];
            while (true)
            {
                if (!TryFill(bytes))
                {
                    return _fallback.NextInt(minInclusive, maxExclusive);
                }

                ulong value = BitConverter.ToUInt64(bytes);
                if (value < limit)
                {
                    return (int)(minInclusive + (long)(value % range));
                }
            }
        }

        private bool TryFill(Span<byte> buffer)
        {
            try
            {
                RandomNumberGenerator.Fill(buffer);
                return true;
            }
            catch (Exception)
            {
                // Remember the failure so we do not throw on every draw afterwards.
                _cryptoUnavailable = true;
                return false;
            }
        }
    }
}
