namespace Zeef.application.Commands;

/// <summary>Removes the torrent and its staging files, then records the cancellation.</summary>
public sealed class CancelDownloadHandler(ISoftwareDownloadRepository repository, ITorrentClient torrents, ILogger<CancelDownloadHandler> logger)
{
    private readonly ISoftwareDownloadRepository repository = repository ?? throw new ArgumentNullException(nameof(repository));
    private readonly ITorrentClient torrents = torrents ?? throw new ArgumentNullException(nameof(torrents));
    private readonly ILogger<CancelDownloadHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The download.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or the messages that stopped it.</returns>
    public Task<Result> HandleAsync(CancelDownload command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return RunCancelAsync(command, cancellationToken);
    }

    private async Task<Result> RunCancelAsync(CancelDownload command, CancellationToken cancellationToken)
    {
        var result = await DownloadMutation.RunAsync(repository, command.DownloadId, d => CancelAsync(d, cancellationToken), cancellationToken);
        if (!result.IsValid)
        {
            logger.LogWarning("Software download {DownloadId} not cancelled: {Reasons}", command.DownloadId, result.Reasons());
            return result;
        }

        logger.LogInformation("Software download {DownloadId} cancelled by hand", command.DownloadId);
        return Result.OK;
    }

    private async Task<Result<SoftwareDownload>> CancelAsync(SoftwareDownload download, CancellationToken cancellationToken)
    {
        var cancelled = download.Cancel();
        if (!cancelled.IsValid || string.IsNullOrEmpty(download.InfoHash))
        {
            return cancelled;
        }

        var removed = await torrents.RemoveAsync(download.InfoHash, deleteFiles: true, cancellationToken);
        return removed.IsValid ? cancelled : Result.WithMessages<SoftwareDownload>(removed.Messages);
    }
}
