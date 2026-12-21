namespace Zeef.application.Ports;

/// <summary>Loads and saves <see cref="SoftwareDownload"/> aggregates; saving also refreshes the <see cref="DownloadOverview"/>.</summary>
public interface ISoftwareDownloadRepository
{
    /// <summary>Replays a download from its stream.</summary>
    /// <param name="id">The download.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The download, or a message when it doesn't exist.</returns>
    Task<Result<SoftwareDownload>> LoadAsync(SoftwareDownloadId id, CancellationToken cancellationToken = default);

    /// <summary>Appends the buffered events and refreshes the overview.</summary>
    /// <param name="download">The download with uncommitted events.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>OK, or a message when the stream moved on in the meantime.</returns>
    Task<Result> SaveAsync(SoftwareDownload download, CancellationToken cancellationToken = default);

    /// <summary>The downloads the worker still has to look at (<see cref="SoftwareDownload.NeedsWorker"/>).</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>Their ids, oldest first.</returns>
    Task<IReadOnlyList<SoftwareDownloadId>> NeedingWorkerAsync(CancellationToken cancellationToken = default);
}
