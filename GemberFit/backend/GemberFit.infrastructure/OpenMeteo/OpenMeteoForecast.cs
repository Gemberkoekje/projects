using System.Text.Json;

namespace GemberFit.infrastructure.OpenMeteo;

/// <summary>
/// Reads Open-Meteo's hourly answer (<c>timeformat=unixtime</c>). Rain and rain chance at a time are
/// those of the hour before it, the temperature is the one at that time; so a forecast hour from
/// 12:00 to 13:00 takes the rain stamped 13:00 and the temperature stamped 12:00. An hour with an
/// empty value is left out.
/// </summary>
internal static class OpenMeteoForecast
{
    private const long SecondsPerHour = 3600;

    /// <summary>Reads the answer.</summary>
    /// <param name="json">Open-Meteo's JSON.</param>
    /// <param name="fetchedAt">When it was fetched.</param>
    /// <returns>The forecast, or why the answer could not be read.</returns>
    public static Result<Forecast> Parse(string json, DateTimeOffset fetchedAt)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var hourly = document.RootElement.GetProperty("hourly");
            var times = Values(hourly, "time", time => time.GetInt64());
            var temperatures = Values(hourly, "temperature_2m");
            var rain = Values(hourly, "precipitation");
            var chance = Values(hourly, "precipitation_probability");
            if (temperatures.Length != times.Length || rain.Length != times.Length || chance.Length != times.Length)
            {
                return Error("Open-Meteo's hourly lists differ in length.");
            }

            var temperatureAt = Enumerable.Range(0, times.Length)
                .Where(i => !double.IsNaN(temperatures[i]))
                .ToDictionary(i => times[i], i => temperatures[i]);
            var hours = Enumerable.Range(0, times.Length)
                .Where(i => !double.IsNaN(rain[i]) && !double.IsNaN(chance[i]) && temperatureAt.ContainsKey(times[i] - SecondsPerHour))
                .Select(i => new ForecastHour
                {
                    Start = DateTimeOffset.FromUnixTimeSeconds(times[i] - SecondsPerHour),
                    RainMillimetres = rain[i],
                    RainChance = (int)Math.Round(chance[i], MidpointRounding.AwayFromZero),
                    Temperature = temperatureAt[times[i] - SecondsPerHour],
                })
                .ToArray();
            return hours.Length == 0
                ? Error("Open-Meteo's answer has no complete hour.")
                : new Forecast { FetchedAt = fetchedAt, Hours = hours };
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException)
        {
            return Error($"Open-Meteo's answer is not the hourly forecast asked for: {ex.GetType().Name}.");
        }
    }

    /// <summary>A list of numbers; an empty value (null) becomes NaN.</summary>
    private static double[] Values(JsonElement hourly, string name)
        => Values(hourly, name, value => value.ValueKind == JsonValueKind.Number ? value.GetDouble() : double.NaN);

    private static T[] Values<T>(JsonElement hourly, string name, Func<JsonElement, T> read)
    {
        var values = new List<T>();
        using var array = hourly.GetProperty(name).EnumerateArray();
        foreach (var value in array)
        {
            values.Add(read(value));
        }

        return values.ToArray();
    }

    private static Result<Forecast> Error(string message) => Result.WithMessages<Forecast>(ValidationMessage.Error(message));
}
