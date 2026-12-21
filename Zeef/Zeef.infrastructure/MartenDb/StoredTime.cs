namespace Zeef.infrastructure.MartenDb;

/// <summary>
/// A moment to compare with a <see cref="DateTime"/> inside a Marten document. Marten reads such a
/// member as <c>timestamp without time zone</c> and Npgsql refuses to send a UTC
/// <see cref="DateTime"/> as one. Every time Zeef stores is UTC (Qowaiv's <c>Clock</c>), and
/// PostgreSQL drops the "Z" of the stored JSON when it casts, so the same wall-clock time without a
/// kind compares correctly.
/// </summary>
internal static class StoredTime
{
    /// <summary>The UTC moment, without its kind.</summary>
    /// <param name="utc">A UTC moment.</param>
    /// <returns>The same wall-clock time, kind unspecified.</returns>
    internal static DateTime Of(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
}
