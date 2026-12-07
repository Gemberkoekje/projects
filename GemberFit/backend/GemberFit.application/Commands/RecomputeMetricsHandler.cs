namespace GemberFit.application.Commands;

/// <summary>
/// Runs the model over all history and replaces the stored rows (PLAN.md D31). The result depends
/// only on the stored data, the profile and today's date.
/// </summary>
public sealed class RecomputeMetricsHandler(
    IHealthDataStore healthData,
    IProfileStore profiles,
    IDailyMetricsStore metrics,
    ModelSettings settings,
    ILogger<RecomputeMetricsHandler> logger)
{
    private readonly IHealthDataStore healthData = healthData ?? throw new ArgumentNullException(nameof(healthData));
    private readonly IProfileStore profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
    private readonly IDailyMetricsStore metrics = metrics ?? throw new ArgumentNullException(nameof(metrics));
    private readonly ModelSettings settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly ILogger<RecomputeMetricsHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The command.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was stored, or why it could not be.</returns>
    public Task<Result<RecomputeReceipt>> HandleAsync(RecomputeMetrics command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return RecomputeAsync(command, cancellationToken);
    }

    private async Task<Result<RecomputeReceipt>> RecomputeAsync(RecomputeMetrics command, CancellationToken cancellationToken)
    {
        var history = await healthData.HistoryAsync(cancellationToken);
        var profile = await profiles.GetAsync(cancellationToken);
        var now = new DateTimeOffset(Clock.UtcNow(), TimeSpan.Zero);

        var rows = DailyModel.Compute(history, profile, now, settings);
        var saved = await metrics.ReplaceAllAsync(rows, cancellationToken);
        if (!saved.IsValid)
        {
            return Result.WithMessages<RecomputeReceipt>(saved.Messages);
        }

        var receipt = new RecomputeReceipt
        {
            Days = rows.Count,
            From = rows.Count == 0 ? default : rows[0].Date,
            To = rows.Count == 0 ? default : rows[^1].Date,
            Fingerprint = MetricsFingerprint.Of(rows),
            ModelVersion = DailyModel.Version,
            MaxHeartRate = rows.Count == 0
                ? MaxHeartRate.For(profile, 0, settings)
                : new MaxHeartRate { Value = rows[^1].MaxHeartRate, Source = rows[^1].MaxHeartRateSource },
        };

        logger.LogInformation(
            "Recomputed {Reason}: {Days} days from {From} to {To} with model {ModelVersion}, fingerprint {Fingerprint}",
            command.Reason,
            receipt.Days,
            receipt.From,
            receipt.To,
            receipt.ModelVersion,
            receipt.Fingerprint);

        return receipt;
    }
}
