using System.Globalization;
using GemberFit.infrastructure.OpenMeteo;
using Microsoft.Extensions.Configuration;

namespace GemberFit.Api.Weather;

/// <summary>
/// Reads the forecast's settings under <c>Weather:</c> (PLAN.md D55). Without
/// <c>Weather:Latitude</c> and <c>Weather:Longitude</c> no forecast is fetched and the plan stays
/// indoor; with them set but unreadable the API doesn't start.
/// </summary>
public static class WeatherConfiguration
{
    /// <summary>Whether the home's coordinates are set.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>True when both are; false when either is empty.</returns>
    public static bool IsSet(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return !string.IsNullOrWhiteSpace(configuration["Weather:Latitude"]) && !string.IsNullOrWhiteSpace(configuration["Weather:Longitude"]);
    }

    /// <summary>Where and how to fetch the forecast.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="timeZone">The model's zone, which the forecast's days follow.</param>
    /// <returns>The settings.</returns>
    /// <exception cref="InvalidOperationException">A coordinate is not a number in range.</exception>
    public static OpenMeteoSettings Settings(IConfiguration configuration, string timeZone)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var d = new OpenMeteoSettings();
        return new OpenMeteoSettings
        {
            BaseAddress = Address(configuration),
            Latitude = Coordinate(configuration, "Weather:Latitude", 90),
            Longitude = Coordinate(configuration, "Weather:Longitude", 180),
            TimeZone = timeZone,
            Model = configuration["Weather:Model"] is { Length: > 0 } model ? model : d.Model,
            Days = configuration.GetValue("Weather:Days", d.Days),
        };
    }

    /// <summary>How often the forecast is fetched (<c>Weather:FetchMinutes</c>, 60).</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The schedule.</returns>
    public static ForecastSchedule Schedule(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return new ForecastSchedule { Interval = TimeSpan.FromMinutes(Math.Max(5, configuration.GetValue("Weather:FetchMinutes", 60))) };
    }

    private static Uri Address(IConfiguration configuration)
        => Uri.TryCreate(configuration["Weather:BaseAddress"], UriKind.Absolute, out var address)
            ? address
            : throw new InvalidOperationException("Weather:BaseAddress is not set to Open-Meteo's address.");

    private static double Coordinate(IConfiguration configuration, string key, double limit)
    {
        var text = configuration[key];
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || Math.Abs(value) > limit)
        {
            throw new InvalidOperationException($"{key} is not a coordinate from -{limit} to {limit} with a decimal point, such as 52.10.");
        }

        return Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
