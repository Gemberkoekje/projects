using Zeef.application.Pipeline;

namespace Zeef.application.Commands;

/// <summary>
/// The worker's tick: takes every download that needs the worker one step further and saves what
/// changed. One download's failure doesn't hold up the others.
/// </summary>
public sealed class AdvanceDownloadsHandler(
    ISoftwareDownloadRepository repository,
    DownloadPipeline pipeline,
    ILogger<AdvanceDownloadsHandler> logger)
{
    private readonly ISoftwareDownloadRepository repository = repository ?? throw new ArgumentNullException(nameof(repository));
    private readonly DownloadPipeline pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
    private readonly ILogger<AdvanceDownloadsHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Runs one tick.</summary>
    /// <param name="cancellationToken">Stops the tick between downloads.</param>
    /// <returns>How many downloads moved on.</returns>
    public async Task<int> HandleAsync(CancellationToken cancellationToken = default)
    {
        var moved = 0;
        foreach (var id in await repository.NeedingWorkerAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var before = DownloadState.None;
            var result = await DownloadMutation.RunAsync(
                repository,
                id,
                download =>
                {
                    before = download.State;
                    return pipeline.AdvanceAsync(download, Clock.UtcNow(), cancellationToken);
                },
                cancellationToken);

            if (!result.IsValid)
            {
                logger.LogWarning("Software download {DownloadId} stuck in {State}: {Reasons}", id, before, result.Reasons());
            }
            else if (result.Value.State != before)
            {
                moved++;
                logger.LogInformation("Software download {DownloadId} moved from {From} to {To}", id, before, result.Value.State);
            }
        }

        return moved;
    }
}
