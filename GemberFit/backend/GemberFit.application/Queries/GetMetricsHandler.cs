namespace GemberFit.application.Queries;

/// <summary>Answers <see cref="GetMetrics"/> from the store.</summary>
public sealed class GetMetricsHandler(IDailyMetricsStore metrics)
{
    private readonly IDailyMetricsStore metrics = metrics ?? throw new ArgumentNullException(nameof(metrics));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The rows, or an error when the range ends before it starts.</returns>
    public Task<Result<MetricsPage>> HandleAsync(GetMetrics query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return ListAsync(query, cancellationToken);
    }

    private async Task<Result<MetricsPage>> ListAsync(GetMetrics query, CancellationToken cancellationToken)
    {
        if (query.To < query.From)
        {
            return Result.WithMessages<MetricsPage>(ValidationMessage.Error($"The range ends ({query.To:yyyy-MM-dd}) before it starts ({query.From:yyyy-MM-dd}).", "to"));
        }

        return new MetricsPage { Days = await metrics.ListAsync(query.From, query.To, cancellationToken) };
    }
}
