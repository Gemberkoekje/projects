using System.Diagnostics.CodeAnalysis;
using System.Text;
using Zeef.core.Sieves;

namespace Zeef.infrastructure.Adapters.Library;

/// <summary>
/// The Multimedia share, mounted at <c>/data</c> in every pod (DESIGN.md 5.1), behind
/// <see cref="ISoftwareLibrary"/>. Staging, quarantine and the library are on the same export, so a
/// promotion is a hardlink and a quarantine is a rename: instant, and no extra space.
/// </summary>
/// <remarks>
/// A torrent's paths come from strangers. Every path is resolved and checked to stay inside its
/// folder, so a file named <c>../../Movies/x</c> can never be read or written outside it.
/// </remarks>
public sealed class NfsHardlinkSoftwareLibrary(string root, ILogger<NfsHardlinkSoftwareLibrary> logger) : ISoftwareLibrary
{
    /// <summary>The name of the text file with the reasons, next to quarantined files.</summary>
    internal const string ReasonsFile = "zeef-redenen.txt";

    private readonly string shareRoot = Path.GetFullPath(root ?? throw new ArgumentNullException(nameof(root)));
    private readonly ILogger<NfsHardlinkSoftwareLibrary> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc />
    public string QuarantineFolder(SoftwareDownloadId id) => Path.Combine(shareRoot, "@Downloads", "quarantine", id.ToString());

    /// <inheritdoc />
    public Task<Result<FileKind>> ProbeAsync(string root, FileEntry file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        return ProbeFileAsync(root, file, cancellationToken);
    }

    /// <inheritdoc />
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP005:Return type should indicate that the value should be disposed", Justification = "The Result carries the stream; ISoftwareLibrary.OpenRead says the caller disposes it.")]
    public Result<Stream> OpenRead(string root, FileEntry file)
    {
        ArgumentNullException.ThrowIfNull(file);

        var path = Inside(root, file.Path);
        if (!path.IsValid)
        {
            return Result.WithMessages<Stream>(path.Messages);
        }

        try
        {
            return new FileStream(path.Value, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        }
        catch (IOException exception)
        {
            logger.LogError(exception, "Cannot open {Path}", path.Value);
            return Result.WithMessages<Stream>(ValidationMessage.Error($"Kan {file.Path} niet openen."));
        }
    }

    private async Task<Result<FileKind>> ProbeFileAsync(string root, FileEntry file, CancellationToken cancellationToken)
    {
        var path = Inside(root, file.Path);
        if (!path.IsValid)
        {
            return Result.WithMessages<FileKind>(path.Messages);
        }

        try
        {
            var stream = new FileStream(path.Value, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.Asynchronous);
            await using (stream.ConfigureAwait(false))
            {
                var head = new byte[MagicBytes.HeadLength];
                var length = await stream.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false, cancellationToken);
                return MagicBytes.Classify(head.AsSpan(0, length));
            }
        }
        catch (IOException exception)
        {
            logger.LogError(exception, "Cannot read {Path}", path.Value);
            return Result.WithMessages<FileKind>(ValidationMessage.Error($"Kan {file.Path} niet lezen."));
        }
        catch (UnauthorizedAccessException exception)
        {
            logger.LogError(exception, "No access to {Path}", path.Value);
            return Result.WithMessages<FileKind>(ValidationMessage.Error($"Geen toegang tot {file.Path}."));
        }
    }

    /// <inheritdoc />
    public Task<Result<string>> PromoteAsync(string releaseFolder, string root, IReadOnlyCollection<FileEntry> files, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(releaseFolder);
        ArgumentNullException.ThrowIfNull(files);

        return Task.FromResult(Promote(releaseFolder, root, files, cancellationToken));
    }

    /// <inheritdoc />
    public Task<Result> QuarantineAsync(SoftwareDownloadId id, string root, IReadOnlyCollection<FileEntry> files, IReadOnlyList<string> reasons, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(reasons);

        return Task.FromResult(Quarantine(id, root, files, reasons, cancellationToken));
    }

    /// <inheritdoc />
    public Task<Result> PurgeAsync(SoftwareDownloadId id, CancellationToken cancellationToken = default)
    {
        var folder = QuarantineFolder(id);
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }

            return Task.FromResult(Result.OK);
        }
        catch (IOException exception)
        {
            logger.LogError(exception, "Cannot delete quarantine folder {Folder}", folder);
            return Task.FromResult(Result.WithMessages(ValidationMessage.Error("De quarantainemap kon niet weg.")));
        }
    }

    /// <summary>Joins a folder and a torrent path, refusing anything that would land outside the folder.</summary>
    internal static Result<string> Inside(string folder, string relative)
    {
        var baseFolder = Path.GetFullPath(folder);
        var full = Path.GetFullPath(Path.Combine(baseFolder, relative));
        var prefix = baseFolder.EndsWith(Path.DirectorySeparatorChar) ? baseFolder : baseFolder + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        return full.StartsWith(prefix, comparison)
            ? full
            : Result.WithMessages<string>(ValidationMessage.Error($"Pad buiten de map geweigerd: {relative}"));
    }

    private Result<string> Promote(string releaseFolder, string sourceRoot, IReadOnlyCollection<FileEntry> files, CancellationToken cancellationToken)
    {
        var library = Inside(shareRoot, releaseFolder);
        if (!library.IsValid)
        {
            return library;
        }

        foreach (var (source, target) in LibraryLayout.Targets(files))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var from = Inside(sourceRoot, source);
            var to = Inside(library.Value, target);
            if (!from.IsValid || !to.IsValid)
            {
                return Result.WithMessages<string>(from.Messages.Concat(to.Messages));
            }

            if (File.Exists(to.Value))
            {
                // A retry after a half-finished promotion: the same size means the same file.
                if (new FileInfo(to.Value).Length == new FileInfo(from.Value).Length)
                {
                    continue;
                }

                return Result.WithMessages<string>(ValidationMessage.Error($"Er staat al een ander bestand: {Path.Combine(releaseFolder, target)}"));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(to.Value));
            var linked = HardLink.Create(from.Value, to.Value);
            if (!linked.IsValid)
            {
                // Never a silent copy (DESIGN.md 5.3): a failed hardlink is an error.
                return Result.WithMessages<string>(linked.Messages);
            }
        }

        logger.LogInformation("Promoted {Count} files into {Folder}", files.Count, library.Value);
        return library;
    }

    private Result Quarantine(SoftwareDownloadId id, string sourceRoot, IReadOnlyCollection<FileEntry> files, IReadOnlyList<string> reasons, CancellationToken cancellationToken)
    {
        var folder = QuarantineFolder(id);
        try
        {
            foreach (var path in files.Select(f => f.Path))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var from = Inside(sourceRoot, path);
                var to = Inside(folder, path);
                if (!from.IsValid || !to.IsValid)
                {
                    return Result.WithMessages(from.Messages.Concat(to.Messages));
                }

                // A retry after a half-finished move: what is already there stays.
                if (!File.Exists(from.Value) && File.Exists(to.Value))
                {
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(to.Value));
                File.Move(from.Value, to.Value);
            }

            File.WriteAllText(Path.Combine(folder, ReasonsFile), string.Join(Environment.NewLine, reasons) + Environment.NewLine, Encoding.UTF8);
            return Result.OK;
        }
        catch (IOException exception)
        {
            logger.LogError(exception, "Cannot move download {DownloadId} into quarantine", id);
            return Result.WithMessages(ValidationMessage.Error("De bestanden konden niet naar quarantaine."));
        }
    }
}
