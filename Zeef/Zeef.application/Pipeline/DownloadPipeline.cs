namespace Zeef.application.Pipeline;

/// <summary>
/// Moves one software download a step further (DESIGN.md 7.2): the worker calls it every few seconds
/// for every download that <see cref="SoftwareDownload.NeedsWorker"/>. It does the I/O of the step
/// and returns the download with the new events, unsaved. A failed step changes nothing and is
/// simply tried again on the next tick.
/// </summary>
public sealed class DownloadPipeline(
    ITorrentClient torrents,
    ISoftwareLibrary library,
    DownloadScanner scanner,
    ILogger<DownloadPipeline> logger)
{
    /// <summary>How long a magnet may take to find its metadata.</summary>
    public static readonly TimeSpan MetadataTimeout = TimeSpan.FromMinutes(10);

    /// <summary>How long a quarantined release is kept before its files are deleted.</summary>
    public static readonly TimeSpan QuarantineRetention = TimeSpan.FromDays(14);

    private readonly ITorrentClient torrents = torrents ?? throw new ArgumentNullException(nameof(torrents));
    private readonly ISoftwareLibrary library = library ?? throw new ArgumentNullException(nameof(library));
    private readonly DownloadScanner scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
    private readonly ILogger<DownloadPipeline> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>The tag that finds a download's torrent back in qBittorrent.</summary>
    /// <param name="id">The download.</param>
    /// <returns>The tag.</returns>
    public static string Tag(SoftwareDownloadId id) => $"zeef-{id}";

    /// <summary>Takes the next step, when there is one.</summary>
    /// <param name="download">The download, as loaded.</param>
    /// <param name="now">The tick's moment (UTC), for the time-outs.</param>
    /// <param name="cancellationToken">Cancels the step.</param>
    /// <returns>The download with any new events, or the messages that stopped the step.</returns>
    public Task<Result<SoftwareDownload>> AdvanceAsync(SoftwareDownload download, DateTime now, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(download);

        return download.State switch
        {
            DownloadState.Chosen => AddAsync(download, cancellationToken),
            DownloadState.FetchingMetadata => InspectAsync(download, now, cancellationToken),
            DownloadState.Inspected => StartAsync(download, cancellationToken),
            DownloadState.Downloading => CheckCompleteAsync(download, cancellationToken),
            DownloadState.Scanning => ScanAsync(download, cancellationToken),
            DownloadState.Seeding => CheckSeedingAsync(download, cancellationToken),
            DownloadState.Quarantined => TendQuarantineAsync(download, now, cancellationToken),
            _ => Task.FromResult(Result.For(download)),
        };
    }

    /// <summary>Adds the torrent, stopped at its metadata.</summary>
    internal async Task<Result<SoftwareDownload>> AddAsync(SoftwareDownload download, CancellationToken cancellationToken)
    {
        var added = await torrents.AddAsync(download.Release, download.Category, Tag(download.Id), cancellationToken);
        return added.IsValid ? download.TorrentAdded(added.Value) : Result.WithMessages<SoftwareDownload>(added.Messages);
    }

    private async Task<Result<SoftwareDownload>> InspectAsync(SoftwareDownload download, DateTime now, CancellationToken cancellationToken)
    {
        var status = await torrents.StatusAsync(download.InfoHash, cancellationToken);
        if (!status.IsValid)
        {
            return Result.WithMessages<SoftwareDownload>(status.Messages);
        }

        if (!status.Value.Exists)
        {
            return Vanished(download);
        }

        if (!status.Value.HasMetadata)
        {
            if (now - download.StateSince < MetadataTimeout)
            {
                return download;
            }

            var dropped = await torrents.RemoveAsync(download.InfoHash, deleteFiles: true, cancellationToken);
            return dropped.IsValid ? download.MetadataNotReceived() : Result.WithMessages<SoftwareDownload>(dropped.Messages);
        }

        var files = await torrents.FilesAsync(download.InfoHash, cancellationToken);
        if (!files.IsValid)
        {
            return Result.WithMessages<SoftwareDownload>(files.Messages);
        }

        var verdict = FileListScreen.Inspect(files.Value, download.Release.Size);
        var inspected = download.Inspected(files.Value, verdict);
        if (!inspected.IsValid)
        {
            return inspected;
        }

        if (!verdict.Accepted)
        {
            logger.LogWarning("Software download {DownloadId} rejected at its file list: {Reasons}", download.Id, string.Join("; ", verdict.Reasons));
            var removed = await torrents.RemoveAsync(download.InfoHash, deleteFiles: true, cancellationToken);
            return removed.IsValid ? inspected : Result.WithMessages<SoftwareDownload>(removed.Messages);
        }

        return await StartAsync(inspected.Value, cancellationToken);
    }

    private async Task<Result<SoftwareDownload>> StartAsync(SoftwareDownload download, CancellationToken cancellationToken)
    {
        if (download.Deselected.Count > 0)
        {
            var skipped = await torrents.SkipFilesAsync(download.InfoHash, download.Deselected, cancellationToken);
            if (!skipped.IsValid)
            {
                return Result.WithMessages<SoftwareDownload>(skipped.Messages);
            }
        }

        var started = await torrents.StartAsync(download.InfoHash, cancellationToken);
        return started.IsValid ? download.DownloadStarted() : Result.WithMessages<SoftwareDownload>(started.Messages);
    }

    private async Task<Result<SoftwareDownload>> CheckCompleteAsync(SoftwareDownload download, CancellationToken cancellationToken)
    {
        var status = await torrents.StatusAsync(download.InfoHash, cancellationToken);
        if (!status.IsValid)
        {
            return Result.WithMessages<SoftwareDownload>(status.Messages);
        }

        if (!status.Value.Exists)
        {
            return Vanished(download);
        }

        return status.Value.Complete ? download.DownloadCompleted(status.Value.SavePath) : download;
    }

    private async Task<Result<SoftwareDownload>> ScanAsync(SoftwareDownload download, CancellationToken cancellationToken)
    {
        var wanted = download.WantedFiles.ToArray();

        // Scanned earlier, but the hardlinks failed: only the promotion is left.
        if (download.ScanPassed)
        {
            return await PromoteAsync(download, download.SavePath, wanted, cancellationToken);
        }

        var scans = await scanner.ScanAsync(download.Id, download.SavePath, wanted, cancellationToken);
        if (!scans.IsValid)
        {
            return Result.WithMessages<SoftwareDownload>(scans.Messages);
        }

        var verdict = ScanPolicy.Judge(scans.Value);
        var scanned = download.Scanned(scans.Value, verdict);
        if (!scanned.IsValid)
        {
            return scanned;
        }

        if (verdict.Clean)
        {
            var promoted = await PromoteAsync(scanned.Value, download.SavePath, wanted, cancellationToken);

            // A failed hardlink keeps the scan: the next tick only retries the promotion.
            return promoted.IsValid ? promoted : scanned;
        }

        logger.LogWarning(
            "Software download {DownloadId} quarantined (releasable: {Releasable}): {Reasons}",
            download.Id,
            verdict.Releasable,
            string.Join("; ", verdict.Reasons));

        // Out of qBittorrent first, so nothing seeds what failed; the files stay for the move.
        var removed = await torrents.RemoveAsync(download.InfoHash, deleteFiles: false, cancellationToken);
        if (!removed.IsValid)
        {
            return Result.WithMessages<SoftwareDownload>(removed.Messages);
        }

        var moved = await library.QuarantineAsync(download.Id, download.SavePath, wanted, verdict.Reasons, cancellationToken);
        return moved.IsValid ? scanned : Result.WithMessages<SoftwareDownload>(moved.Messages);
    }

    private async Task<Result<SoftwareDownload>> PromoteAsync(SoftwareDownload download, string root, IReadOnlyCollection<FileEntry> wanted, CancellationToken cancellationToken)
    {
        var folder = LibraryLayout.ReleaseFolder(download.Category, download.Release.Title);
        var linked = await library.PromoteAsync(folder, root, wanted, cancellationToken);
        if (!linked.IsValid)
        {
            logger.LogError("Software download {DownloadId} not promoted to {Folder}: {Reasons}", download.Id, folder, string.Join("; ", linked.Messages.Select(m => m.Message)));
            return Result.WithMessages<SoftwareDownload>(linked.Messages);
        }

        return download.Promoted(linked.Value);
    }

    private async Task<Result<SoftwareDownload>> CheckSeedingAsync(SoftwareDownload download, CancellationToken cancellationToken)
    {
        var status = await torrents.StatusAsync(download.InfoHash, cancellationToken);
        if (!status.IsValid)
        {
            return Result.WithMessages<SoftwareDownload>(status.Messages);
        }

        if (!status.Value.Exists)
        {
            // Removed by hand in qBittorrent: the library copy is a hardlink and stays.
            return download.SeedingFinished();
        }

        if (!status.Value.SeedingStopped)
        {
            return download;
        }

        var removed = await torrents.RemoveAsync(download.InfoHash, deleteFiles: true, cancellationToken);
        return removed.IsValid ? download.SeedingFinished() : Result.WithMessages<SoftwareDownload>(removed.Messages);
    }

    private async Task<Result<SoftwareDownload>> TendQuarantineAsync(SoftwareDownload download, DateTime now, CancellationToken cancellationToken)
    {
        if (download.Released)
        {
            var promoted = await PromoteAsync(download, library.QuarantineFolder(download.Id), [.. download.WantedFiles], cancellationToken);
            if (promoted.IsValid)
            {
                // The library holds hardlinks; the quarantine copy can go.
                var purged = await library.PurgeAsync(download.Id, cancellationToken);
                if (!purged.IsValid)
                {
                    logger.LogWarning("Quarantine folder of released download {DownloadId} not deleted: {Reasons}", download.Id, string.Join("; ", purged.Messages.Select(m => m.Message)));
                }
            }

            return promoted;
        }

        if (now - download.StateSince < QuarantineRetention)
        {
            return download;
        }

        var deleted = await library.PurgeAsync(download.Id, cancellationToken);
        return deleted.IsValid ? download.Purge() : Result.WithMessages<SoftwareDownload>(deleted.Messages);
    }

    private Result<SoftwareDownload> Vanished(SoftwareDownload download)
    {
        logger.LogWarning("Software download {DownloadId} disappeared from qBittorrent; cancelled", download.Id);
        return download.Cancel();
    }
}
