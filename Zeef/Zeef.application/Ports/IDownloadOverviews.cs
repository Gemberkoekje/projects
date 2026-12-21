namespace Zeef.application.Ports;

/// <summary>The read side of the software downloads, for the Bezig and Quarantaine pages.</summary>
public interface IDownloadOverviews
{
    /// <summary>
    /// Everything still going on (running, seeding or in quarantine), plus whatever ended since
    /// <paramref name="since"/>; newest first.
    /// </summary>
    /// <param name="since">How far back finished downloads are shown.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The overviews.</returns>
    Task<IReadOnlyList<DownloadOverview>> RecentAsync(DateTime since, CancellationToken cancellationToken = default);

    /// <summary>How many downloads are running and how many are in quarantine, for the tab bar.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The two counts.</returns>
    Task<DownloadCounts> CountsAsync(CancellationToken cancellationToken = default);
}
