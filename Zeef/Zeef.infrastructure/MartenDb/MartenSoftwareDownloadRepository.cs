using Marten;

namespace Zeef.infrastructure.MartenDb;

/// <summary>
/// Loads and saves software downloads, and refreshes their <see cref="DownloadOverview"/> after
/// every save.
/// </summary>
public sealed class MartenSoftwareDownloadRepository(
    SoftwareDownloadStreams streams,
    IDocumentStore store,
    ILogger<MartenSoftwareDownloadRepository> logger) : ISoftwareDownloadRepository
{
    private readonly SoftwareDownloadStreams streams = streams ?? throw new ArgumentNullException(nameof(streams));
    private readonly IDocumentStore store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly ILogger<MartenSoftwareDownloadRepository> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc />
    public Task<Result<SoftwareDownload>> LoadAsync(SoftwareDownloadId id, CancellationToken cancellationToken = default)
        => streams.LoadAsync(id, cancellationToken);

    /// <inheritdoc />
    public Task<Result> SaveAsync(SoftwareDownload download, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(download);

        return AppendAsync(download, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SoftwareDownloadId>> NeedingWorkerAsync(CancellationToken cancellationToken = default)
    {
        await using var session = store.QuerySession();
        var ids = await session.Query<DownloadOverview>()
            .Where(o => o.NeedsWorker)
            .OrderBy(o => o.ChosenOn)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);

        return [.. ids.Select(id => SoftwareDownloadId.Create((Uuid)id))];
    }

    private async Task<Result> AppendAsync(SoftwareDownload download, CancellationToken cancellationToken)
    {
        var appended = await streams.SaveAsync(download, cancellationToken);
        if (!appended.IsValid)
        {
            return appended;
        }

        try
        {
            await using var session = store.LightweightSession();
            session.Store(DownloadOverview.Of(download));
            await session.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The events landed; only the overview is behind, until the next save of this download.
            logger.LogError(exception, "Overview of software download {DownloadId} not refreshed", download.Id);
        }

        return appended;
    }
}
