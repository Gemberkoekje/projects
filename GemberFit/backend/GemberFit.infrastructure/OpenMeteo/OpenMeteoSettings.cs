namespace GemberFit.infrastructure.OpenMeteo;

/// <summary>Where and how to ask Open-Meteo for the forecast (PLAN.md D7, D55).</summary>
public sealed record OpenMeteoSettings
{
    /// <summary>Open-Meteo's API (<c>Weather:BaseAddress</c>); the API doesn't start without it once the coordinates are set.</summary>
    public Uri BaseAddress { get; init; }

    /// <summary>The home's latitude, rounded to two decimals (about a kilometre).</summary>
    public double Latitude { get; init; }

    /// <summary>The home's longitude, rounded to two decimals.</summary>
    public double Longitude { get; init; }

    /// <summary>The zone the forecast's days follow: the model's zone.</summary>
    public string TimeZone { get; init; } = "Europe/Amsterdam";

    /// <summary>The weather model: KNMI's, with coarser models filling in further ahead.</summary>
    public string Model { get; init; } = "knmi_seamless";

    /// <summary>The days ahead, today included.</summary>
    public int Days { get; init; } = 7;
}
