namespace Zeef.application.Ports;

/// <summary>The torrent client (qBittorrent) as the software path uses it.</summary>
public interface ITorrentClient
{
    /// <summary>
    /// Adds a release, stopped as soon as its metadata is in (<c>stopCondition=MetadataReceived</c>),
    /// so nothing but the file list is downloaded until sieve 3 has looked at it.
    /// </summary>
    /// <param name="release">The release: its magnet, or Prowlarr's download link.</param>
    /// <param name="category">Decides the qBittorrent category and so the staging folder.</param>
    /// <param name="tag">A tag that finds the torrent back, unique per download.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The torrent's info-hash, or the messages that stopped it.</returns>
    Task<Result<string>> AddAsync(Release release, Category category, string tag, CancellationToken cancellationToken = default);

    /// <summary>Looks a torrent up.</summary>
    /// <param name="infoHash">The torrent.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>Its status (<see cref="TorrentStatus.Missing"/> when qBittorrent doesn't know it), or a message when qBittorrent can't be reached.</returns>
    Task<Result<TorrentStatus>> StatusAsync(string infoHash, CancellationToken cancellationToken = default);

    /// <summary>The torrent's file list; empty until its metadata is in.</summary>
    /// <param name="infoHash">The torrent.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The files, or a message when qBittorrent can't be reached.</returns>
    Task<Result<IReadOnlyList<FileEntry>>> FilesAsync(string infoHash, CancellationToken cancellationToken = default);

    /// <summary>Marks files as "do not download".</summary>
    /// <param name="infoHash">The torrent.</param>
    /// <param name="indexes">The files.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>OK, or a message.</returns>
    Task<Result> SkipFilesAsync(string infoHash, IReadOnlyCollection<int> indexes, CancellationToken cancellationToken = default);

    /// <summary>Starts (resumes) the torrent.</summary>
    /// <param name="infoHash">The torrent.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>OK, or a message.</returns>
    Task<Result> StartAsync(string infoHash, CancellationToken cancellationToken = default);

    /// <summary>Removes the torrent. A torrent qBittorrent doesn't know is already removed: OK.</summary>
    /// <param name="infoHash">The torrent.</param>
    /// <param name="deleteFiles">Whether its files in staging go too.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>OK, or a message.</returns>
    Task<Result> RemoveAsync(string infoHash, bool deleteFiles, CancellationToken cancellationToken = default);
}
