using Marten;

namespace GemberFit.infrastructure.Adapters;

/// <summary>Keeps the model's rows in Marten, one document per local day.</summary>
public sealed class MartenDailyMetricsStore(IDocumentStore store) : IDailyMetricsStore
{
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public Task<Result> ReplaceAllAsync(IReadOnlyList<DailyMetrics> rows, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);

        return ReplaceAsync(rows, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DailyMetrics>> ListAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();
        return await session.Query<DailyMetrics>()
            .Where(row => row.Date >= from && row.Date <= to)
            .OrderBy(row => row.Date)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<DailyMetrics>> LatestAsync(CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();
        var latest = await session.Query<DailyMetrics>().OrderByDescending(row => row.Date).Take(1).ToListAsync(cancellationToken);
        return latest.Count == 0
            ? Result.WithMessages<DailyMetrics>(ValidationMessage.Error("The model has not run yet."))
            : latest[0];
    }

    private async Task<Result> ReplaceAsync(IReadOnlyList<DailyMetrics> rows, CancellationToken cancellationToken)
    {
        await using var session = store.LightweightSession();

        // Rows for days that are no longer in the output go; the others are overwritten. IsOneOf,
        // not Contains: C# 14 binds array.Contains in an expression to a span method.
        var ids = rows.Select(row => row.Id).ToArray();
        session.DeleteWhere<DailyMetrics>(row => !row.Id.IsOneOf(ids));
        if (rows.Count > 0)
        {
            session.Store(rows.ToArray());
        }

        await session.SaveChangesAsync(cancellationToken);
        return Result.OK;
    }
}
