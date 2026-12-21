using Qowaiv.DomainModel;
using Zeef.core.Validators;

namespace Zeef.core.Models;

/// <summary>
/// One release on its way from Prowlarr into <c>Software/</c> or <c>Games/</c> (DESIGN.md 7.2). The
/// aggregate only records and guards the steps; the worker does the I/O and reports back. Every
/// mutation returns a <see cref="Result{T}"/>: nothing throws for a business failure.
/// </summary>
public sealed class SoftwareDownload(SoftwareDownloadId aggregateId)
    : Aggregate<SoftwareDownload, SoftwareDownloadId>(aggregateId, new SoftwareDownloadValidator())
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SoftwareDownload"/> class with a fresh id; the
    /// repository uses this to replay a stream.
    /// </summary>
    public SoftwareDownload()
        : this(SoftwareDownloadId.Next())
    {
    }

    /// <summary>What was searched for.</summary>
    public string Query { get; private set; } = string.Empty;

    /// <summary>Software or a game.</summary>
    public Category Category { get; private set; }

    /// <summary>The release as it was listed when chosen.</summary>
    public Release Release { get; private set; } = new();

    /// <summary>Its score in sieve 2.</summary>
    public int Score { get; private set; }

    /// <summary>Where it is now.</summary>
    public DownloadState State { get; private set; }

    /// <summary>When it was chosen (UTC).</summary>
    public DateTime ChosenOn { get; private set; }

    /// <summary>When it last changed state (UTC): the worker's clock for time-outs.</summary>
    public DateTime StateSince { get; private set; }

    /// <summary>The torrent's info-hash once it is in qBittorrent.</summary>
    public string InfoHash { get; private set; } = string.Empty;

    /// <summary>Every file in the torrent, once the metadata is in.</summary>
    public IReadOnlyList<FileEntry> Files { get; private set; } = [];

    /// <summary>The indexes of the files that are never downloaded.</summary>
    public IReadOnlyList<int> Deselected { get; private set; } = [];

    /// <summary>The files that are downloaded, scanned and promoted.</summary>
    public IEnumerable<FileEntry> WantedFiles => Files.Where(f => !Deselected.Contains(f.Index));

    /// <summary>qBittorrent's save path once complete: the torrent's file paths are relative to it.</summary>
    public string SavePath { get; private set; } = string.Empty;

    /// <summary>Why it was rejected or quarantined; empty otherwise.</summary>
    public IReadOnlyList<string> Reasons { get; private set; } = [];

    /// <summary>The scan outcome per file, once scanned.</summary>
    public IReadOnlyList<FileScan> Scans { get; private set; } = [];

    /// <summary>Whether sieve 4 passed.</summary>
    public bool ScanPassed { get; private set; }

    /// <summary>Whether a quarantined release may be released by hand.</summary>
    public bool Releasable { get; private set; }

    /// <summary>Whether a quarantined release was released and waits to be promoted.</summary>
    public bool Released { get; private set; }

    /// <summary>The release's folder in the library, once promoted.</summary>
    public string LibraryPath { get; private set; } = string.Empty;

    /// <summary>
    /// Whether the worker still has something to do with it: every state up to seeding, and a
    /// quarantined release (to promote it once released, or to purge it after 14 days).
    /// </summary>
    public bool NeedsWorker => State is DownloadState.Chosen or DownloadState.FetchingMetadata or DownloadState.Inspected
        or DownloadState.Downloading or DownloadState.Scanning or DownloadState.Seeding or DownloadState.Quarantined;

    /// <summary>Starts a download: a release was chosen ("Downloaden").</summary>
    /// <param name="query">What was searched for.</param>
    /// <param name="category">Software or a game.</param>
    /// <param name="ranked">The chosen release, as sieve 2 ranked it.</param>
    /// <returns>The new download, or the messages that stopped it.</returns>
    public static Result<SoftwareDownload> Choose(string query, Category category, RankedRelease ranked)
    {
        ArgumentNullException.ThrowIfNull(ranked);

        return new SoftwareDownload(SoftwareDownloadId.Next()).ApplyEvent(new ReleaseChosen
        {
            Query = (query ?? string.Empty).Trim(),
            Category = category,
            Release = ranked.Release,
            Score = ranked.Score,
            ScoreLines = [.. ranked.Lines.Select(l => $"{l.Points:+#;-#;0} {l.Reason}")],
        });
    }

    /// <summary>The torrent is in qBittorrent, waiting for its metadata.</summary>
    /// <param name="infoHash">The torrent's info-hash.</param>
    /// <returns>This download, or the messages that stopped it.</returns>
    public Result<SoftwareDownload> TorrentAdded(string infoHash)
    {
        if (State != DownloadState.Chosen)
        {
            return Refuse("de torrent is al toegevoegd");
        }

        if (string.IsNullOrWhiteSpace(infoHash))
        {
            return Result.WithMessages<SoftwareDownload>(ValidationMessage.Error("qBittorrent gaf geen info-hash terug."));
        }

        return ApplyEvent(new TorrentAdded { InfoHash = infoHash.Trim().ToLowerInvariant() });
    }

    /// <summary>Records sieve 3's verdict on the file list.</summary>
    /// <param name="files">Every file in the torrent.</param>
    /// <param name="verdict">What sieve 3 decided.</param>
    /// <returns>This download, inspected or rejected, or the messages that stopped it.</returns>
    public Result<SoftwareDownload> Inspected(IReadOnlyList<FileEntry> files, FileListVerdict verdict)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(verdict);

        if (State != DownloadState.FetchingMetadata)
        {
            return Refuse("er wordt geen metadata verwacht");
        }

        return ApplyEvent(new MetadataInspected
        {
            Files = files,
            Accepted = verdict.Accepted,
            Reasons = verdict.Reasons,
            Deselected = verdict.Deselected,
        });
    }

    /// <summary>No metadata arrived in time.</summary>
    /// <returns>This download, rejected, or the messages that stopped it.</returns>
    public Result<SoftwareDownload> MetadataNotReceived()
        => State == DownloadState.FetchingMetadata
            ? ApplyEvent(new MetadataNotReceived())
            : Refuse("er wordt geen metadata verwacht");

    /// <summary>The junk is deselected and the torrent started.</summary>
    /// <returns>This download, downloading, or the messages that stopped it.</returns>
    public Result<SoftwareDownload> DownloadStarted()
        => State == DownloadState.Inspected
            ? ApplyEvent(new DownloadStarted())
            : Refuse("de bestandslijst is nog niet goedgekeurd");

    /// <summary>Every wanted file is in staging.</summary>
    /// <param name="savePath">qBittorrent's save path of the torrent.</param>
    /// <returns>This download, waiting for the scan, or the messages that stopped it.</returns>
    public Result<SoftwareDownload> DownloadCompleted(string savePath)
    {
        if (State != DownloadState.Downloading)
        {
            return Refuse("er wordt niets gedownload");
        }

        return string.IsNullOrWhiteSpace(savePath)
            ? Result.WithMessages<SoftwareDownload>(ValidationMessage.Error("qBittorrent gaf geen opslagmap terug."))
            : ApplyEvent(new DownloadCompleted { SavePath = savePath });
    }

    /// <summary>Records sieve 4's verdict.</summary>
    /// <param name="results">The outcome per file.</param>
    /// <param name="verdict">What sieve 4 decided.</param>
    /// <returns>This download, scanned or quarantined, or the messages that stopped it.</returns>
    public Result<SoftwareDownload> Scanned(IReadOnlyList<FileScan> results, ScanVerdict verdict)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(verdict);

        if (State != DownloadState.Scanning || ScanPassed)
        {
            return Refuse("er staat geen scan open");
        }

        return verdict.Clean
            ? ApplyEvent(new Scanned { Results = results })
            : ApplyEvent(new Quarantined { Results = results, Reasons = verdict.Reasons, Releasable = verdict.Releasable });
    }

    /// <summary>"Toch vrijgeven": a quarantined release may go into the library after all.</summary>
    /// <returns>This download, waiting to be promoted, or the messages that stopped it.</returns>
    public Result<SoftwareDownload> ReleaseFromQuarantine()
    {
        if (State != DownloadState.Quarantined || Released)
        {
            return Refuse("hij staat niet in quarantaine");
        }

        return Releasable
            ? ApplyEvent(new ReleasedFromQuarantine())
            : Result.WithMessages<SoftwareDownload>(ValidationMessage.Error("ClamAV vond een virus: deze release wordt nooit vrijgegeven."));
    }

    /// <summary>The files are hardlinked into the library.</summary>
    /// <param name="libraryPath">The release's folder in the library.</param>
    /// <returns>This download, seeding (or done, from quarantine), or the messages that stopped it.</returns>
    public Result<SoftwareDownload> Promoted(string libraryPath)
    {
        if (string.IsNullOrWhiteSpace(libraryPath))
        {
            return Result.WithMessages<SoftwareDownload>(ValidationMessage.Error("Geen map in de bibliotheek opgegeven."));
        }

        var mayPromote = (State == DownloadState.Scanning && ScanPassed) || (State == DownloadState.Quarantined && Released);
        return mayPromote
            ? ApplyEvent(new Promoted { LibraryPath = libraryPath })
            : Refuse("hij is niet goedgekeurd");
    }

    /// <summary>qBittorrent's share limit was reached and the staging copy is gone.</summary>
    /// <returns>This download, done, or the messages that stopped it.</returns>
    public Result<SoftwareDownload> SeedingFinished()
        => State == DownloadState.Seeding
            ? ApplyEvent(new SeedingFinished())
            : Refuse("hij wordt niet geseed");

    /// <summary>Stops the download by hand ("Annuleren"). A quarantined one is wiped instead.</summary>
    /// <returns>This download, cancelled, or the messages that stopped it.</returns>
    public Result<SoftwareDownload> Cancel()
    {
        var running = State is DownloadState.Chosen or DownloadState.FetchingMetadata or DownloadState.Inspected
            or DownloadState.Downloading or DownloadState.Scanning;

        return running ? ApplyEvent(new Cancelled()) : Refuse("hij loopt niet meer");
    }

    /// <summary>The quarantined files were deleted ("Wissen", or after 14 days).</summary>
    /// <returns>This download, purged, or the messages that stopped it.</returns>
    public Result<SoftwareDownload> Purge()
        => State == DownloadState.Quarantined && !Released
            ? ApplyEvent(new Purged())
            : Refuse("hij staat niet in quarantaine");

    /// <summary>Marks every buffered event as committed, after the repository stored them.</summary>
    public void MarkAllAsCommitted() => Buffer = Buffer.MarkAllAsCommitted();

    internal void When(ReleaseChosen @event)
    {
        Query = @event.Query;
        Category = @event.Category;
        Release = @event.Release;
        Score = @event.Score;
        ChosenOn = @event.When;
        Move(DownloadState.Chosen, @event);
    }

    internal void When(TorrentAdded @event)
    {
        InfoHash = @event.InfoHash;
        Move(DownloadState.FetchingMetadata, @event);
    }

    internal void When(MetadataInspected @event)
    {
        Files = @event.Files;
        Deselected = @event.Deselected;
        Reasons = @event.Reasons;
        Move(@event.Accepted ? DownloadState.Inspected : DownloadState.Rejected, @event);
    }

    internal void When(MetadataNotReceived @event)
    {
        Reasons = ["Geen metadata binnen 10 minuten: niemand deelt deze torrent."];
        Move(DownloadState.Rejected, @event);
    }

    internal void When(DownloadStarted @event) => Move(DownloadState.Downloading, @event);

    internal void When(DownloadCompleted @event)
    {
        SavePath = @event.SavePath;
        Move(DownloadState.Scanning, @event);
    }

    internal void When(Scanned @event)
    {
        Scans = @event.Results;
        ScanPassed = true;
        StateSince = @event.When;
    }

    internal void When(Quarantined @event)
    {
        Scans = @event.Results;
        Reasons = @event.Reasons;
        Releasable = @event.Releasable;
        Move(DownloadState.Quarantined, @event);
    }

    internal void When(ReleasedFromQuarantine @event)
    {
        Released = true;
        StateSince = @event.When;
    }

    internal void When(Promoted @event)
    {
        LibraryPath = @event.LibraryPath;

        // From quarantine the torrent is already out of qBittorrent: nothing left to seed.
        Move(State == DownloadState.Quarantined ? DownloadState.Done : DownloadState.Seeding, @event);
    }

    internal void When(SeedingFinished @event) => Move(DownloadState.Done, @event);

    internal void When(Cancelled @event) => Move(DownloadState.Cancelled, @event);

    internal void When(Purged @event) => Move(DownloadState.Purged, @event);

    private void Move(DownloadState state, SoftwareDownloadEvent @event)
    {
        State = state;
        StateSince = @event.When;
    }

    private static Result<SoftwareDownload> Refuse(string why)
        => Result.WithMessages<SoftwareDownload>(ValidationMessage.Error($"Dat kan nu niet: {why}."));
}
