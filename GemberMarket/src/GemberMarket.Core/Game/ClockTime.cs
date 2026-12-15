using System.Globalization;

namespace GemberMarket.Core.Game;

/// <summary>
/// A time of day in whole seconds since midnight, from 00:00 to 24:00 (24:00 only ends a window).
/// Written in content as "HH:mm" or "HH:mm:ss".
/// </summary>
/// <param name="Seconds">Seconds since midnight, 0 to 86400.</param>
public readonly record struct ClockTime(int Seconds)
{
    /// <summary>Seconds in a game day.</summary>
    public const int SecondsPerDay = 24 * 60 * 60;

    /// <summary>Midnight at the start of the day.</summary>
    public static readonly ClockTime Midnight = new(0);

    /// <summary>Midnight at the end of the day, 24:00.</summary>
    public static readonly ClockTime EndOfDay = new(SecondsPerDay);

    /// <summary>Reads "HH:mm" or "HH:mm:ss", from 00:00 to 24:00.</summary>
    /// <param name="text">The text, e.g. "07:30".</param>
    /// <param name="time">The time when the text is valid.</param>
    /// <returns>True when the text is a valid time of day.</returns>
    public static bool TryParse(string text, out ClockTime time)
    {
        time = Midnight;
        if (string.IsNullOrEmpty(text) || (text.Length != 5 && text.Length != 8))
        {
            return false;
        }

        if (!TryTwoDigits(text, 0, out var hours) || text[2] != ':' || !TryTwoDigits(text, 3, out var minutes))
        {
            return false;
        }

        var seconds = 0;
        if (text.Length == 8 && (text[5] != ':' || !TryTwoDigits(text, 6, out seconds)))
        {
            return false;
        }

        if (minutes > 59 || seconds > 59 || hours > 24 || (hours == 24 && (minutes > 0 || seconds > 0)))
        {
            return false;
        }

        time = new ClockTime((hours * 3600) + (minutes * 60) + seconds);
        return true;
    }

    /// <summary>Reads "HH:mm" or "HH:mm:ss".</summary>
    /// <param name="text">The text, e.g. "07:30".</param>
    /// <returns>The time.</returns>
    /// <exception cref="FormatException">The text isn't a time of day.</exception>
    public static ClockTime Parse(string text) =>
        TryParse(text, out var time) ? time : throw new FormatException($"'{text}' is not a time of day (HH:mm or HH:mm:ss, 00:00 to 24:00).");

    /// <summary>"HH:mm", or "HH:mm:ss" when the seconds aren't zero.</summary>
    /// <returns>The text form.</returns>
    public override string ToString()
    {
        var hours = Seconds / 3600;
        var minutes = Seconds / 60 % 60;
        var seconds = Seconds % 60;
        return seconds == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours:00}:{minutes:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{hours:00}:{minutes:00}:{seconds:00}");
    }

    private static bool TryTwoDigits(string text, int start, out int value)
    {
        value = 0;
        if (!char.IsAsciiDigit(text[start]) || !char.IsAsciiDigit(text[start + 1]))
        {
            return false;
        }

        value = ((text[start] - '0') * 10) + (text[start + 1] - '0');
        return true;
    }
}
