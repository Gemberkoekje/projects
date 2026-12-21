using Marten;
using Zeef.application.ReadModels;

namespace Zeef.infrastructure.MartenDb;

/// <summary>The <see cref="DownloadOverview"/> documents behind <see cref="IDownloadOverviews"/>.</summary>
public sealed class MartenDownloadOverviews(IDocumentStore store) : IDownloadOverviews
{
    private static readonly DownloadState[] Running = [.. DownloadStates.Running];

    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));

    /// <inheritdoc />
    public async Task<IReadOnlyList<DownloadOverview>> RecentAsync(DateTime since, CancellationToken cancellationToken = default)
    {
        var from = StoredTime.Of(since);
        await using var session = store.QuerySession();
        return await session.Query<DownloadOverview>()
            .Where(o => o.NeedsWorker || o.State == DownloadState.Seeding || o.StateSince >= from)
            .OrderByDescending(o => o.ChosenOn)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<DownloadCounts> CountsAsync(CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();
        var running = await session.Query<DownloadOverview>().CountAsync(o => o.State.In(Running), cancellationToken);
        var quarantined = await session.Query<DownloadOverview>().CountAsync(o => o.State == DownloadState.Quarantined, cancellationToken);
        return new DownloadCounts { Running = running, Quarantined = quarantined };
    }
}
