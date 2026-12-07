namespace GemberFit.core.Model;

/// <summary>Small sums the model shares.</summary>
internal static class Stats
{
    /// <summary>The median of some values; the mean of the middle two for an even count.</summary>
    /// <param name="values">At least one value.</param>
    /// <returns>The median.</returns>
    public static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        var middle = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }

    /// <summary>Rounds half away from zero, so a value prints the same everywhere.</summary>
    /// <param name="value">The value.</param>
    /// <param name="decimals">The decimals to keep.</param>
    /// <returns>The rounded value.</returns>
    public static double Round(double value, int decimals) => Math.Round(value, decimals, MidpointRounding.AwayFromZero);
}
