namespace GemberFit.application.Queries;

/// <summary>Answers <see cref="GetSyncStatus"/> from the stores.</summary>
public sealed class GetSyncStatusHandler(IHealthDataStore store, IProfileStore profiles, IDailyMetricsStore metrics, ModelSettings settings)
{
    private readonly IHealthDataStore store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly IProfileStore profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
    private readonly IDailyMetricsStore metrics = metrics ?? throw new ArgumentNullException(nameof(metrics));
    private readonly ModelSettings settings = settings ?? throw new ArgumentNullException(nameof(settings));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>One line per kind of data, and the maximum heart rate in use.</returns>
    public Task<SyncStatus> HandleAsync(GetSyncStatus query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return StatusAsync(cancellationToken);
    }

    private async Task<SyncStatus> StatusAsync(CancellationToken cancellationToken)
        => new SyncStatus
        {
            Types = await store.StatusAsync(cancellationToken),
            MaxHeartRate = await MaxHeartRateAsync(cancellationToken),
        };

    /// <summary>
    /// From the current profile, so a new age shows at once, raised to what the band measured as of
    /// the model's last run. Only a lowered entry over a measured maximum waits for the next run.
    /// </summary>
    private async Task<MaxHeartRate> MaxHeartRateAsync(CancellationToken cancellationToken)
    {
        var profile = await profiles.GetAsync(cancellationToken);
        var latest = await metrics.LatestAsync(cancellationToken);
        var measured = latest.IsValid && latest.Value.MaxHeartRateSource == MaxHeartRateSource.Measured ? latest.Value.MaxHeartRate : 0;
        return MaxHeartRate.For(profile, measured, settings);
    }
}
