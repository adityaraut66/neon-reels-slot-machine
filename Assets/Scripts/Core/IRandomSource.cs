namespace SlotGame.Core
{
    /// <summary>
    /// Abstraction over a random number generator so gameplay never depends on a concrete RNG.
    /// Production spins use <see cref="CryptoRandomSource"/>; tests use <see cref="SystemRandomSource"/>
    /// with a fixed seed to get repeatable results.
    /// </summary>
    public interface IRandomSource
    {
        /// <summary>Returns a uniformly distributed double in [0, 1).</summary>
        double NextDouble();

        /// <summary>
        /// Returns a uniformly distributed integer in [minInclusive, maxExclusive).
        /// Implementations are expected to avoid modulo bias.
        /// </summary>
        int NextInt(int minInclusive, int maxExclusive);
    }
}
