using System.Globalization;
using System.Net.Http;
using GemberFit.infrastructure.OpenMeteo;

namespace GemberFit.infrastructure.Adapters;

/// <summary>
/// Fetches the forecast from Open-Meteo (PLAN.md D7, D55): hourly rain, rain chance and temperature
/// for 7 days from KNMI's model. Open-Meteo needs no key; the rounded coordinates are all it gets.
/// </summary>
public sealed class OpenMeteoForecastSource(HttpClient http, OpenMeteoSettings settings) : IForecastSource
{
    private readonly HttpClient http = http ?? throw new ArgumentNullException(nameof(http));
    private readonly OpenMeteoSettings settings = settings ?? throw new ArgumentNullException(nameof(settings));

    /// <inheritdoc />
    public async Task<Result<Forecast>> FetchAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await http.GetAsync(RequestUri(settings), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Error($"Open-Meteo answered {(int)response.StatusCode} {response.ReasonPhrase}.");
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            return OpenMeteoForecast.Parse(json, new DateTimeOffset(Clock.UtcNow(), TimeSpan.Zero));
        }
        catch (HttpRequestException ex)
        {
            return Error($"Open-Meteo could not be reached: {ex.HttpRequestError}.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Error("Open-Meteo did not answer in time.");
        }
    }

    /// <summary>The request: the hourly fields D55 needs, with times in Unix seconds and the days in the model's zone.</summary>
    /// <param name="settings">Where and how.</param>
    /// <returns>The address, relative to <see cref="OpenMeteoSettings.BaseAddress"/>.</returns>
    internal static Uri RequestUri(OpenMeteoSettings settings)
    {
        var place = string.Create(CultureInfo.InvariantCulture, $"latitude={settings.Latitude:0.00}&longitude={settings.Longitude:0.00}");
        var model = $"models={Uri.EscapeDataString(settings.Model)}&timezone={Uri.EscapeDataString(settings.TimeZone)}";
        var days = string.Create(CultureInfo.InvariantCulture, $"forecast_days={settings.Days}");
        return new Uri($"v1/forecast?{place}&hourly=temperature_2m,precipitation,precipitation_probability&{model}&timeformat=unixtime&{days}", UriKind.Relative);
    }

    private static Result<Forecast> Error(string message) => Result.WithMessages<Forecast>(ValidationMessage.Error(message));
}
