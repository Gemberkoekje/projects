namespace GemberMarket.Core.Game;

/// <summary>
/// Counter-based random numbers (BUILD_BRIEF §5.5): every draw is a hash of the world seed, a stream and
/// up to three counters, mixed SplitMix64-style. A draw depends only on what it is keyed by, so the
/// variation for segment X in block T is the same whoever asks and in whatever order, and a different
/// plan meets the same traffic. There is no state to advance.
/// </summary>
public static class CounterRandom
{
    private const ulong Golden = 0x9E3779B97F4A7C15UL;
    private const double UnitScale = 1.0 / (1UL << 53);

    /// <summary>A 64-bit hash of the seed, stream and counters.</summary>
    /// <param name="worldSeed">The scenario's seed.</param>
    /// <param name="stream">Which kind of draw.</param>
    /// <param name="a">The first counter, e.g. the segment.</param>
    /// <param name="b">The second counter, e.g. the time block.</param>
    /// <param name="c">The third counter.</param>
    /// <returns>The hash.</returns>
    public static ulong Hash(ulong worldSeed, RandomStream stream, long a, long b = 0, long c = 0)
    {
        var h = Mix(worldSeed ^ Golden);
        h = Mix(h ^ (ulong)stream);
        h = Mix(h ^ unchecked((ulong)a));
        h = Mix(h ^ unchecked((ulong)b));
        return Mix(h ^ unchecked((ulong)c));
    }

    /// <summary>A uniform draw in [0, 1), from the top 53 bits of <see cref="Hash"/>.</summary>
    /// <param name="worldSeed">The scenario's seed.</param>
    /// <param name="stream">Which kind of draw.</param>
    /// <param name="a">The first counter.</param>
    /// <param name="b">The second counter.</param>
    /// <param name="c">The third counter.</param>
    /// <returns>The draw.</returns>
    public static double Unit(ulong worldSeed, RandomStream stream, long a, long b = 0, long c = 0) =>
        (Hash(worldSeed, stream, a, b, c) >> 11) * UnitScale;

    // SplitMix64's finaliser: a bijection that spreads every input bit over the output.
    private static ulong Mix(ulong z)
    {
        z += Golden;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
