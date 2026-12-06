namespace GemberFit.application.Queries;

/// <summary>Answers <see cref="GetSyncStatus"/> from the store.</summary>
public sealed class GetSyncStatusHandler(IHealthDataStore store)
{
    private readonly IHealthDataStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>One line per kind of data.</returns>
    public Task<SyncStatus> HandleAsync(GetSyncStatus query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return StatusAsync(cancellationToken);
    }

    private async Task<SyncStatus> StatusAsync(CancellationToken cancellationToken)
        => new SyncStatus { Types = await store.StatusAsync(cancellationToken) };
}
