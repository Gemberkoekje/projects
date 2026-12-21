namespace Zeef.application.Pipeline;

/// <summary>
/// Sieve 4's legwork: what each wanted file is by its first bytes, and what ClamAV says about it.
/// A file over the scanner's limit isn't sent; it counts as unscannable, and <see cref="ScanPolicy"/>
/// lets it through only when its magic bytes say plain data.
/// </summary>
public sealed class DownloadScanner(ISoftwareLibrary library, IMalwareScanner scanner, ScanProgress progress)
{
    private readonly ISoftwareLibrary library = library ?? throw new ArgumentNullException(nameof(library));
    private readonly IMalwareScanner scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
    private readonly ScanProgress progress = progress ?? throw new ArgumentNullException(nameof(progress));

    /// <summary>Scans every wanted file.</summary>
    /// <param name="id">The download, for <see cref="ScanProgress"/>.</param>
    /// <param name="root">The folder the torrent's paths are relative to.</param>
    /// <param name="files">The wanted files.</param>
    /// <param name="cancellationToken">Cancels the scan.</param>
    /// <returns>One result per file, or the first message that stopped the scan (try again later).</returns>
    public Task<Result<IReadOnlyList<FileScan>>> ScanAsync(SoftwareDownloadId id, string root, IReadOnlyCollection<FileEntry> files, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);

        return ScanAllAsync(id, root, files, cancellationToken);
    }

    private async Task<Result<IReadOnlyList<FileScan>>> ScanAllAsync(SoftwareDownloadId id, string root, IReadOnlyCollection<FileEntry> files, CancellationToken cancellationToken)
    {
        try
        {
            return await ScanEachAsync(id, root, files, cancellationToken);
        }
        finally
        {
            progress.Clear(id);
        }
    }

    private async Task<Result<IReadOnlyList<FileScan>>> ScanEachAsync(SoftwareDownloadId id, string root, IReadOnlyCollection<FileEntry> files, CancellationToken cancellationToken)
    {
        var scans = new List<FileScan>(files.Count);
        progress.Report(id, 0, files.Count);
        foreach (var file in files)
        {
            var kind = await library.ProbeAsync(root, file, cancellationToken);
            if (!kind.IsValid)
            {
                return Result.WithMessages<IReadOnlyList<FileScan>>(kind.Messages);
            }

            var scan = await ScanOneAsync(root, file, cancellationToken);
            if (!scan.IsValid)
            {
                return Result.WithMessages<IReadOnlyList<FileScan>>(scan.Messages);
            }

            scans.Add(new FileScan
            {
                Path = file.Path,
                Size = file.Size,
                Kind = kind.Value,
                Outcome = scan.Value.Outcome,
                Signature = scan.Value.Signature,
            });
            progress.Report(id, scans.Count, files.Count);
        }

        return scans;
    }

    private async Task<Result<MalwareScan>> ScanOneAsync(string root, FileEntry file, CancellationToken cancellationToken)
    {
        if (file.Size > scanner.MaxStreamBytes)
        {
            return new MalwareScan { Outcome = ScanOutcome.Unscannable };
        }

        var opened = library.OpenRead(root, file);
        if (!opened.IsValid)
        {
            return Result.WithMessages<MalwareScan>(opened.Messages);
        }

        await using var content = opened.Value;
        return await scanner.ScanAsync(content, cancellationToken);
    }
}
