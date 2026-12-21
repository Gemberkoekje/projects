namespace Zeef.application.Ports;

/// <summary>The files on the share: staging, quarantine and the library.</summary>
public interface ISoftwareLibrary
{
    /// <summary>The quarantine folder of a download (<c>@Downloads/quarantine/&lt;id&gt;</c>), absolute.</summary>
    /// <param name="id">The download.</param>
    /// <returns>The folder.</returns>
    string QuarantineFolder(SoftwareDownloadId id);

    /// <summary>Reads the head of a file and says what it is.</summary>
    /// <param name="root">The folder the torrent's paths are relative to.</param>
    /// <param name="file">The file.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>What it is, or a message when it can't be read.</returns>
    Task<Result<FileKind>> ProbeAsync(string root, FileEntry file, CancellationToken cancellationToken = default);

    /// <summary>Opens a file for the scanner.</summary>
    /// <param name="root">The folder the torrent's paths are relative to.</param>
    /// <param name="file">The file.</param>
    /// <returns>A stream the caller disposes, or a message when it can't be opened.</returns>
    Result<Stream> OpenRead(string root, FileEntry file);

    /// <summary>
    /// Hardlinks the files into the library, never copying. A file already linked there is left
    /// alone, so a retry is safe.
    /// </summary>
    /// <param name="releaseFolder">The release's folder relative to the share, from <see cref="LibraryLayout.ReleaseFolder"/>.</param>
    /// <param name="root">The folder the torrent's paths are relative to (staging or quarantine).</param>
    /// <param name="files">The wanted files.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The absolute library folder, or a message.</returns>
    Task<Result<string>> PromoteAsync(string releaseFolder, string root, IReadOnlyCollection<FileEntry> files, CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves the files from staging to the download's quarantine folder, with a text file of the
    /// reasons. A file that is already there is left alone, so a retry is safe.
    /// </summary>
    /// <param name="id">The download.</param>
    /// <param name="root">The staging folder the torrent's paths are relative to.</param>
    /// <param name="files">The wanted files.</param>
    /// <param name="reasons">Why, written next to them.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or a message.</returns>
    Task<Result> QuarantineAsync(SoftwareDownloadId id, string root, IReadOnlyCollection<FileEntry> files, IReadOnlyList<string> reasons, CancellationToken cancellationToken = default);

    /// <summary>Deletes the download's quarantine folder. A folder that is already gone is OK.</summary>
    /// <param name="id">The download.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or a message.</returns>
    Task<Result> PurgeAsync(SoftwareDownloadId id, CancellationToken cancellationToken = default);
}
