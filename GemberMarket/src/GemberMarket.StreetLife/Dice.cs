namespace GemberMarket.StreetLife;

/// <summary>Random numbers from a seed (SplitMix64): the same seed always gives the same street life.</summary>
internal struct Dice(ulong seed)
{
    private ulong state = seed;

    /// <summary>The next number from 0 up to 1.</summary>
    public double Next()
    {
        state += 0x9E3779B97F4A7C15;
        var z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return ((z ^ (z >> 31)) >> 11) * (1.0 / (1UL << 53));
    }

    /// <summary>A number between two others.</summary>
    public float Range(double from, double to) => (float)(from + ((to - from) * Next()));

    /// <summary>True with a probability.</summary>
    public bool Chance(double probability) => Next() < probability;

    /// <summary>An index, each as likely as its weight says; -1 when no weight is above 0.</summary>
    public int Pick(ReadOnlySpan<float> weights)
    {
        var sum = 0f;
        foreach (var weight in weights)
        {
            sum += weight;
        }

        if (sum <= 0)
        {
            return -1;
        }

        var left = (float)Next() * sum;
        for (var i = 0; i < weights.Length; i++)
        {
            left -= weights[i];
            if (left < 0 && weights[i] > 0)
            {
                return i;
            }
        }

        return weights.Length - 1;
    }
}
