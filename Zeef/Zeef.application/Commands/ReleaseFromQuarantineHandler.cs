namespace Zeef.application.Commands;

/// <summary>Records the release; the worker promotes the files on its next tick. Never after a ClamAV hit.</summary>
public sealed class ReleaseFromQuarantineHandler(ISoftwareDownloadRepository repository, ILogger<ReleaseFromQuarantineHandler> logger)
{
    private readonly ISoftwareDownloadRepository repository = repository ?? throw new ArgumentNullException(nameof(repository));
    private readonly ILogger<ReleaseFromQuarantineHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The download.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or the messages that stopped it.</returns>
    public Task<Result> HandleAsync(ReleaseFromQuarantine command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return ReleaseAsync(command, cancellationToken);
    }

    private async Task<Result> ReleaseAsync(ReleaseFromQuarantine command, CancellationToken cancellationToken)
    {
        var result = await DownloadMutation.RunAsync(repository, command.DownloadId, d => Task.FromResult(d.ReleaseFromQuarantine()), cancellationToken);
        if (!result.IsValid)
        {
            logger.LogWarning("Software download {DownloadId} not released: {Reasons}", command.DownloadId, result.Reasons());
            return result;
        }

        logger.LogInformation("Software download {DownloadId} released from quarantine by hand", command.DownloadId);
        return Result.OK;
    }
}
