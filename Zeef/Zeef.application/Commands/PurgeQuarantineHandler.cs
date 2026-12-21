namespace Zeef.application.Commands;

/// <summary>Deletes a quarantined release's files, then records it.</summary>
public sealed class PurgeQuarantineHandler(ISoftwareDownloadRepository repository, ISoftwareLibrary library, ILogger<PurgeQuarantineHandler> logger)
{
    private readonly ISoftwareDownloadRepository repository = repository ?? throw new ArgumentNullException(nameof(repository));
    private readonly ISoftwareLibrary library = library ?? throw new ArgumentNullException(nameof(library));
    private readonly ILogger<PurgeQuarantineHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The download.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or the messages that stopped it.</returns>
    public Task<Result> HandleAsync(PurgeQuarantine command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return RunPurgeAsync(command, cancellationToken);
    }

    private async Task<Result> RunPurgeAsync(PurgeQuarantine command, CancellationToken cancellationToken)
    {
        var result = await DownloadMutation.RunAsync(repository, command.DownloadId, d => PurgeAsync(d, cancellationToken), cancellationToken);
        if (!result.IsValid)
        {
            logger.LogWarning("Software download {DownloadId} not purged: {Reasons}", command.DownloadId, result.Reasons());
            return result;
        }

        logger.LogInformation("Quarantined software download {DownloadId} purged by hand", command.DownloadId);
        return Result.OK;
    }

    private async Task<Result<SoftwareDownload>> PurgeAsync(SoftwareDownload download, CancellationToken cancellationToken)
    {
        var purged = download.Purge();
        if (!purged.IsValid)
        {
            return purged;
        }

        var deleted = await library.PurgeAsync(download.Id, cancellationToken);
        return deleted.IsValid ? purged : Result.WithMessages<SoftwareDownload>(deleted.Messages);
    }
}
