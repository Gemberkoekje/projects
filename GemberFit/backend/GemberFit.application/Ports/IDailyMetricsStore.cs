namespace GemberFit.application.Ports;

/// <summary>Keeps the model's output: one row per local day.</summary>
public interface IDailyMetricsStore
{
    /// <summary>Replaces every row with these, in one transaction (PLAN.md D31: always a full recompute).</summary>
    /// <param name="rows">The new rows, possibly none.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>OK, or why they could not be stored.</returns>
    Task<Result> ReplaceAllAsync(IReadOnlyList<DailyMetrics> rows, CancellationToken cancellationToken = default);

    /// <summary>The rows from one day up to and including another.</summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The rows, in date order.</returns>
    Task<IReadOnlyList<DailyMetrics>> ListAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default);

    /// <summary>The row of the latest day.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The row, or an error while the model has not run yet.</returns>
    Task<Result<DailyMetrics>> LatestAsync(CancellationToken cancellationToken = default);
}
