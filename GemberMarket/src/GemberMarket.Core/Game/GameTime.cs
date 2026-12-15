using System.Globalization;

namespace GemberMarket.Core.Game;

/// <summary>
/// Game time is a whole number of game seconds since the scenario's first midnight (BUILD_BRIEF §5.2).
/// These helpers split it into days and times of day.
/// </summary>
public static class GameTime
{
    /// <summary>The game time of a clock time on a day, counted from 0.</summary>
    /// <param name="day">The day, 0 for the first.</param>
    /// <param name="time">The time of day.</param>
    /// <returns>Game seconds.</returns>
    public static int At(int day, ClockTime time) => (day * ClockTime.SecondsPerDay) + time.Seconds;

    /// <summary>The day a game time falls on, 0 for the first.</summary>
    /// <param name="time">Game seconds.</param>
    /// <returns>The day.</returns>
    public static int Day(int time) => time / ClockTime.SecondsPerDay;

    /// <summary>Seconds since that day's midnight.</summary>
    /// <param name="time">Game seconds.</param>
    /// <returns>0 to 86399.</returns>
    public static int TimeOfDay(int time) => time % ClockTime.SecondsPerDay;

    /// <summary>"HH:mm:ss", with "day N " in front after the first day.</summary>
    /// <param name="time">Game seconds.</param>
    /// <returns>The text.</returns>
    public static string Format(int time)
    {
        var day = Day(time);
        var of = TimeOfDay(time);
        var clock = string.Create(CultureInfo.InvariantCulture, $"{of / 3600:00}:{of / 60 % 60:00}:{of % 60:00}");
        return day == 0 ? clock : string.Create(CultureInfo.InvariantCulture, $"day {day + 1} {clock}");
    }

    /// <summary>"HH:mm" of the time of day, for notes and bulletins.</summary>
    /// <param name="time">Game seconds.</param>
    /// <returns>The text.</returns>
    public static string Clock(int time)
    {
        var of = TimeOfDay(time);
        return string.Create(CultureInfo.InvariantCulture, $"{of / 3600:00}:{of / 60 % 60:00}");
    }
}
