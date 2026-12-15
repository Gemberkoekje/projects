namespace GemberMarket.Core.Game;

/// <summary>
/// A daily window from <see cref="Start"/> up to (not including) <see cref="End"/>. A window whose
/// end is before its start runs past midnight, e.g. 22:00-06:00. Written in content as "HH:mm-HH:mm".
/// </summary>
/// <param name="Start">The first second inside the window.</param>
/// <param name="End">The first second after the window; 24:00 for the end of the day.</param>
public readonly record struct TimeWindow(ClockTime Start, ClockTime End)
{
    /// <summary>Whether the window runs past midnight.</summary>
    public bool WrapsMidnight => End.Seconds < Start.Seconds;

    /// <summary>Whether a time of day falls inside the window.</summary>
    /// <param name="secondOfDay">Seconds since midnight, 0 to 86399.</param>
    /// <returns>True when inside.</returns>
    public bool Contains(int secondOfDay) =>
        WrapsMidnight
            ? secondOfDay >= Start.Seconds || secondOfDay < End.Seconds
            : secondOfDay >= Start.Seconds && secondOfDay < End.Seconds;

    /// <summary>Reads "HH:mm-HH:mm" (seconds allowed). The start can't be 24:00 and the two can't be equal.</summary>
    /// <param name="text">The text, e.g. "07:00-11:00".</param>
    /// <param name="window">The window when the text is valid.</param>
    /// <returns>True when the text is a valid window.</returns>
    public static bool TryParse(string text, out TimeWindow window)
    {
        window = default;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var dash = text.IndexOf('-', StringComparison.Ordinal);
        if (dash < 0
            || !ClockTime.TryParse(text[..dash], out var start)
            || !ClockTime.TryParse(text[(dash + 1)..], out var end)
            || start.Seconds == ClockTime.SecondsPerDay
            || start.Seconds == end.Seconds)
        {
            return false;
        }

        window = new TimeWindow(start, end);
        return true;
    }

    /// <summary>"HH:mm-HH:mm".</summary>
    /// <returns>The text form.</returns>
    public override string ToString() => $"{Start}-{End}";
}
