using System.Globalization;

namespace Zeef.core.Sieves;

/// <summary>Sizes in bytes as people read them, and back.</summary>
public static class ByteSize
{
    private static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl-NL");

    /// <summary>Formats a size for the Dutch UI, e.g. "1,5 GB".</summary>
    /// <param name="bytes">The size in bytes.</param>
    /// <returns>The size with a unit.</returns>
    public static string Format(long bytes) => bytes switch
    {
        >= 1L << 40 => string.Format(Dutch, "{0:0.#} TB", bytes / (double)(1L << 40)),
        >= 1L << 30 => string.Format(Dutch, "{0:0.#} GB", bytes / (double)(1L << 30)),
        >= 1L << 20 => string.Format(Dutch, "{0:0.#} MB", bytes / (double)(1L << 20)),
        >= 1L << 10 => string.Format(Dutch, "{0:0.#} kB", bytes / (double)(1L << 10)),
        _ => string.Format(Dutch, "{0} bytes", bytes),
    };

    /// <summary>Reads a number and a unit such as "40 GB" or "700MiB".</summary>
    /// <param name="number">The number, with a dot or a comma.</param>
    /// <param name="unit">KB, MB, GB or TB, with or without the "i".</param>
    /// <returns>The size in bytes, or 0 when it can't be read.</returns>
    internal static long Parse(string number, string unit)
    {
        if (!double.TryParse(number.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
        {
            return 0;
        }

        var shift = char.ToUpperInvariant(unit[0]) switch
        {
            'K' => 10,
            'M' => 20,
            'G' => 30,
            'T' => 40,
            _ => 0,
        };

        return (long)(value * (1L << shift));
    }
}
