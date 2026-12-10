namespace GemberFit.application.Commands;

/// <summary>Fetch the forecast, store it, and make today's plan again (PLAN.md D55).</summary>
public sealed record FetchForecast
{
    /// <summary>The hourly fetch.</summary>
    public static readonly FetchForecast Hourly = new FetchForecast { Reason = "hourly" };

    /// <summary>Why the forecast is fetched, for the log.</summary>
    public string Reason { get; init; } = string.Empty;
}
