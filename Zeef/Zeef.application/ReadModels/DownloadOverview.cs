namespace Zeef.application.ReadModels;

/// <summary>
/// One software download as the Bezig and Quarantaine pages list it, refreshed on every save of
/// its stream. The stream stays the source of truth.
/// </summary>
public sealed record DownloadOverview
{
    /// <summary>The download's id (the stream id).</summary>
    public Guid Id { get; init; }

    /// <summary>The release name.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>What was searched for, to find the next result of the same search.</summary>
    public string Query { get; init; } = string.Empty;

    /// <summary>Prowlarr's id of the indexer the release came from.</summary>
    public int IndexerId { get; init; }

    /// <summary>The score the release had when it was chosen.</summary>
    public int Score { get; init; }

    /// <summary>The names of the files that are never downloaded (sieve 3).</summary>
    public IReadOnlyList<string> Skipped { get; init; } = [];

    /// <summary>How many files are downloaded and scanned.</summary>
    public int FileCount { get; init; }

    /// <summary>Where it came from.</summary>
    public string Indexer { get; init; } = string.Empty;

    /// <summary>Software or a game.</summary>
    public Category Category { get; init; }

    /// <summary>The listed size in bytes.</summary>
    public long Size { get; init; }

    /// <summary>Where it is now.</summary>
    public DownloadState State { get; init; }

    /// <summary>When it was chosen (UTC).</summary>
    public DateTime ChosenOn { get; init; }

    /// <summary>Since when it is in its state (UTC).</summary>
    public DateTime StateSince { get; init; }

    /// <summary>The torrent's info-hash, once added.</summary>
    public string InfoHash { get; init; } = string.Empty;

    /// <summary>Why it was rejected or quarantined.</summary>
    public IReadOnlyList<string> Reasons { get; init; } = [];

    /// <summary>Whether "Toch vrijgeven" is allowed.</summary>
    public bool Releasable { get; init; }

    /// <summary>Whether it was released and waits for the worker.</summary>
    public bool Released { get; init; }

    /// <summary>Whether the worker still has to look at it.</summary>
    public bool NeedsWorker { get; init; }

    /// <summary>The library folder, once promoted.</summary>
    public string LibraryPath { get; init; } = string.Empty;

    /// <summary>Takes the overview of a download.</summary>
    /// <param name="download">The download.</param>
    /// <returns>Its overview.</returns>
    public static DownloadOverview Of(SoftwareDownload download)
    {
        ArgumentNullException.ThrowIfNull(download);

        return new DownloadOverview
        {
            Id = (Guid)(Uuid)download.Id,
            Title = download.Release.Title,
            Query = download.Query,
            IndexerId = download.Release.IndexerId,
            Score = download.Score,
            Skipped = [.. download.Files.Where(f => download.Deselected.Contains(f.Index)).Select(f => f.Name)],
            FileCount = download.WantedFiles.Count(),
            Indexer = download.Release.Indexer,
            Category = download.Category,
            Size = download.Release.Size,
            State = download.State,
            ChosenOn = download.ChosenOn,
            StateSince = download.StateSince,
            InfoHash = download.InfoHash,
            Reasons = download.Reasons,
            Releasable = download.Releasable,
            Released = download.Released,
            NeedsWorker = download.NeedsWorker,
            LibraryPath = download.LibraryPath,
        };
    }
}
