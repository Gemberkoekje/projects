namespace GemberMarket.Presentation.World.Geometry;

/// <summary>
/// Deterministic variation for the world: a SplitMix64 stream seeded from a stable FNV-1a hash of ids,
/// so every run builds the same town and screenshots stay comparable. Never seeded from time.
/// </summary>
internal sealed class StableRandom
{
    private ulong state;

    private StableRandom(ulong seed)
    {
        state = seed;
    }

    /// <summary>A stream for an id and an optional index and purpose, e.g. a lot's id, a building number and "style".</summary>
    public static StableRandom For(string key, int index = 0, string purpose = "") =>
        new(Hash(key) ^ (Hash(purpose) * 0x9E3779B97F4A7C15UL) ^ ((ulong)(uint)index * 0xD1B54A32D192ED03UL));

    /// <summary>FNV-1a, 64 bits, over the string's UTF-16 code units: the same on every machine and run.</summary>
    public static ulong Hash(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var hash = 14695981039346656037UL;
        foreach (var c in text)
        {
            hash = (hash ^ c) * 1099511628211UL;
        }

        return hash;
    }

    /// <summary>The next 64 random bits.</summary>
    public ulong NextBits()
    {
        state += 0x9E3779B97F4A7C15UL;
        var z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>A number in [0, 1).</summary>
    public double NextDouble() => (NextBits() >> 11) * (1.0 / (1UL << 53));

    /// <summary>A number in [min, max).</summary>
    public float Range(double min, double max) => (float)(min + ((max - min) * NextDouble()));

    /// <summary>A whole number from min to max, both included.</summary>
    public int Between(int min, int max) => min + (int)(NextDouble() * (max - min + 1));

    /// <summary>True with the given probability.</summary>
    public bool Chance(double probability) => NextDouble() < probability;

    /// <summary>One item, uniformly.</summary>
    public T Pick<T>(IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return items[Math.Min(items.Count - 1, (int)(NextDouble() * items.Count))];
    }

    /// <summary>One key, with the chance of each proportional to its weight. Keys are taken in the order given.</summary>
    public T Weighted<T>(IReadOnlyList<KeyValuePair<T, double>> weights)
    {
        ArgumentNullException.ThrowIfNull(weights);
        var total = weights.Sum(w => w.Value);
        var roll = NextDouble() * total;
        foreach (var (key, weight) in weights)
        {
            roll -= weight;
            if (roll < 0)
            {
                return key;
            }
        }

        return weights[^1].Key;
    }
}
