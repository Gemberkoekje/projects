using Zeef.application.Pipeline;

namespace Zeef.application.Commands;

/// <summary>
/// Starts a software download from a search result and adds its torrent straight away. When
/// qBittorrent can't be reached the download is kept as chosen, and the worker adds it later.
/// </summary>
public sealed class ChooseReleaseHandler(
    ISearchStore searches,
    ISoftwareDownloadRepository repository,
    DownloadPipeline pipeline,
    ILogger<ChooseReleaseHandler> logger)
{
    private readonly ISearchStore searches = searches ?? throw new ArgumentNullException(nameof(searches));
    private readonly ISoftwareDownloadRepository repository = repository ?? throw new ArgumentNullException(nameof(repository));
    private readonly DownloadPipeline pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
    private readonly ILogger<ChooseReleaseHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The search and the result's place.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The new download's id, or the messages that stopped it.</returns>
    public Task<Result<SoftwareDownloadId>> HandleAsync(ChooseRelease command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return ChooseAsync(command, cancellationToken);
    }

    private async Task<Result<SoftwareDownloadId>> ChooseAsync(ChooseRelease command, CancellationToken cancellationToken)
    {
        var search = await searches.LoadAsync(command.SearchId, cancellationToken);
        if (!search.IsValid)
        {
            return Result.WithMessages<SoftwareDownloadId>(search.Messages);
        }

        if (command.Index < 0 || command.Index >= search.Value.Accepted.Count)
        {
            return Result.WithMessages<SoftwareDownloadId>(ValidationMessage.Error("Die zoekresultaat bestaat niet (meer). Zoek opnieuw."));
        }

        var chosen = SoftwareDownload.Choose(search.Value.Query, search.Value.Category, search.Value.Accepted[command.Index]);
        if (!chosen.IsValid)
        {
            return Result.WithMessages<SoftwareDownloadId>(chosen.Messages);
        }

        var saved = await repository.SaveAsync(chosen.Value, cancellationToken);
        if (!saved.IsValid)
        {
            return Result.WithMessages<SoftwareDownloadId>(saved.Messages);
        }

        var download = chosen.Value;
        logger.LogInformation("Software download {DownloadId} chosen: {Title} from {Indexer}", download.Id, download.Release.Title, download.Release.Indexer);

        var added = await pipeline.AddAsync(download, cancellationToken);
        if (added.IsValid)
        {
            await repository.SaveAsync(added.Value, cancellationToken);
        }
        else
        {
            logger.LogWarning("Software download {DownloadId} not added to qBittorrent yet: {Reasons}", download.Id, added.Reasons());
        }

        return download.Id;
    }
}
