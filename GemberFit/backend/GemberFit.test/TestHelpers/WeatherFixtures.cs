using static GemberFit.test.TestHelpers.ModelFixtures;
using static GemberFit.test.TestHelpers.PlanFixtures;

namespace GemberFit.test.TestHelpers;

/// <summary>Made-up forecasts: every hour of a local day, dry unless said otherwise.</summary>
internal static class WeatherFixtures
{
    /// <summary>Every hour of a day at one temperature, raining in the given hours (from included, to excluded).</summary>
    public static IEnumerable<ForecastHour> Day(DateOnly day, double temperature, params (int From, int To)[] rain)
        => Enumerable.Range(0, 24).Select(hour =>
        {
            var wet = rain.Any(range => hour >= range.From && hour < range.To);
            return new ForecastHour { Start = At(day, hour), RainMillimetres = wet ? 0.8 : 0, RainChance = wet ? 80 : 10, Temperature = temperature };
        });

    /// <summary>A day of rain.</summary>
    public static IEnumerable<ForecastHour> Wet(DateOnly day, double temperature) => Day(day, temperature, (0, 24));

    /// <summary>A forecast fetched at a time.</summary>
    public static Forecast Fetched(DateTimeOffset at, params IEnumerable<ForecastHour>[] days)
        => new Forecast { FetchedAt = at, Hours = days.SelectMany(hours => hours).ToArray() };

    /// <summary>
    /// The De Bilt forecast of Monday 7 December 2026 in short (PLAN.md D56): Monday, Tuesday, Friday
    /// and Saturday dry; Wednesday, Thursday and Sunday wet.
    /// </summary>
    public static Forecast DeBilt(DateTimeOffset fetchedAt) => Fetched(
        fetchedAt,
        Day(Monday, 6),
        Day(Monday.AddDays(1), 7),
        Wet(Monday.AddDays(2), 9),
        Wet(Monday.AddDays(3), 8),
        Day(Monday.AddDays(4), 5),
        Day(Monday.AddDays(5), 4),
        Wet(Monday.AddDays(6), 6));

    /// <summary>A week of dry days.</summary>
    public static Forecast DryWeek(DateTimeOffset fetchedAt)
        => Fetched(fetchedAt, Enumerable.Range(0, 7).Select(offset => Day(Monday.AddDays(offset), 5)).ToArray());
}
