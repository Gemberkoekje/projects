namespace GemberFit.core.Weather;

/// <summary>
/// The latest hourly forecast for the user's home (PLAN.md D55): rain, rain chance and temperature
/// per hour for the coming 7 days. The backend keeps only the latest one.
/// </summary>
public sealed record Forecast
{
    /// <summary>The id of the one stored forecast.</summary>
    public const string LatestId = "latest";

    /// <summary>No forecast: no coordinates set, or nothing fetched yet.</summary>
    public static readonly Forecast None = new Forecast();

    /// <summary>Always <see cref="LatestId"/>: the document's id.</summary>
    public string Id { get; init; } = LatestId;

    /// <summary>When it was fetched; the planner ignores a forecast older than 6 hours (D55).</summary>
    public DateTimeOffset FetchedAt { get; init; }

    /// <summary>The hours, oldest first. An hour the source left empty is missing.</summary>
    public IReadOnlyList<ForecastHour> Hours { get; init; } = [];

    /// <summary>Compares the hours, not the time of fetching.</summary>
    /// <param name="other">Another forecast.</param>
    /// <returns>True when both say the same about every hour.</returns>
    public bool SameHoursAs(Forecast other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return (Hours ?? []).SequenceEqual(other.Hours ?? []);
    }
}
