namespace GemberFit.Api.Weather;

/// <summary>When the forecast is fetched (PLAN.md D55).</summary>
public sealed record ForecastSchedule
{
    /// <summary>The time between fetches (<c>Weather:FetchMinutes</c>, an hour).</summary>
    public TimeSpan Interval { get; init; } = TimeSpan.FromHours(1);
}
