namespace GemberFit.core.Model;

/// <summary>
/// The model works per minute, in UTC: a minute is the <see cref="DateTimeOffset"/> of its start,
/// with a zero offset, so minutes from different apps and zones line up.
/// </summary>
public static class Minutes
{
    /// <summary>The minute that <paramref name="time"/> falls in.</summary>
    /// <param name="time">Any time.</param>
    /// <returns>The minute's start, in UTC.</returns>
    public static DateTimeOffset Of(DateTimeOffset time)
        => new DateTimeOffset(time.UtcTicks - (time.UtcTicks % TimeSpan.TicksPerMinute), TimeSpan.Zero);

    /// <summary>The minutes from the one <paramref name="start"/> falls in, up to (not including) <paramref name="end"/>.</summary>
    /// <param name="start">The first moment.</param>
    /// <param name="end">The end, exclusive.</param>
    /// <returns>The minutes, in order.</returns>
    public static IEnumerable<DateTimeOffset> Between(DateTimeOffset start, DateTimeOffset end)
    {
        for (var minute = Of(start); minute < end; minute = minute.AddMinutes(1))
        {
            yield return minute;
        }
    }

    /// <summary>The local day a moment falls on.</summary>
    /// <param name="time">The moment.</param>
    /// <param name="zone">The zone of the days.</param>
    /// <returns>The date.</returns>
    public static DateOnly DayOf(DateTimeOffset time, TimeZoneInfo zone)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time, zone).DateTime);

    /// <summary>When a local day starts, in UTC.</summary>
    /// <param name="day">The date.</param>
    /// <param name="zone">The zone of the days.</param>
    /// <returns>Local midnight (never in a daylight-saving gap in Europe, which changes at night).</returns>
    public static DateTimeOffset StartOf(DateOnly day, TimeZoneInfo zone)
        => new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), zone), TimeSpan.Zero);
}
