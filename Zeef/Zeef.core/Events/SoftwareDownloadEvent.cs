namespace Zeef.core.Events;

/// <summary>Base of every event on a <see cref="SoftwareDownload"/>: one user, so only when.</summary>
/// <remarks>
/// Streams are kept, so an event is only ever added, never changed;
/// <c>SoftwareDownloadEvent_schema_guard_specs</c> holds that line.
/// </remarks>
public abstract record SoftwareDownloadEvent
{
    /// <summary>When the event happened (UTC).</summary>
    public DateTime When { get; init; } = Clock.UtcNow();
}

/// <summary>A release was chosen on the Zoeken page ("Downloaden").</summary>
public sealed record ReleaseChosen : SoftwareDownloadEvent
{
    /// <summary>What was searched for.</summary>
    public string Query { get; init; } = string.Empty;

    /// <summary>Software or a game: which library folder it goes to.</summary>
    public Category Category { get; init; }

    /// <summary>The release as it was listed.</summary>
    public Release Release { get; init; } = new();

    /// <summary>Its score in sieve 2.</summary>
    public int Score { get; init; }

    /// <summary>How the score came about, one line per reason ("+15 Gecontroleerde uploaders").</summary>
    public IReadOnlyList<string> ScoreLines { get; init; } = [];
}

/// <summary>The torrent is in qBittorrent, stopped until its metadata has arrived.</summary>
public sealed record TorrentAdded : SoftwareDownloadEvent
{
    /// <summary>The torrent's info-hash in lower-case hex: how qBittorrent knows it.</summary>
    public string InfoHash { get; init; } = string.Empty;
}

/// <summary>The file list arrived and went through sieve 3.</summary>
public sealed record MetadataInspected : SoftwareDownloadEvent
{
    /// <summary>Every file in the torrent.</summary>
    public IReadOnlyList<FileEntry> Files { get; init; } = [];

    /// <summary>Whether the payload may come in.</summary>
    public bool Accepted { get; init; }

    /// <summary>Why it was rejected.</summary>
    public IReadOnlyList<string> Reasons { get; init; } = [];

    /// <summary>The indexes of the files that are never downloaded.</summary>
    public IReadOnlyList<int> Deselected { get; init; } = [];
}

/// <summary>No metadata arrived in time, so the torrent was dropped.</summary>
public sealed record MetadataNotReceived : SoftwareDownloadEvent;

/// <summary>The junk was deselected and the torrent started.</summary>
public sealed record DownloadStarted : SoftwareDownloadEvent;

/// <summary>Every wanted file is in staging.</summary>
public sealed record DownloadCompleted : SoftwareDownloadEvent
{
    /// <summary>qBittorrent's save path: the file paths of the torrent are relative to it.</summary>
    public string SavePath { get; init; } = string.Empty;
}

/// <summary>Sieve 4 passed: every file clean, or plain data.</summary>
public sealed record Scanned : SoftwareDownloadEvent
{
    /// <summary>The outcome per file.</summary>
    public IReadOnlyList<FileScan> Results { get; init; } = [];
}

/// <summary>Sieve 4 failed: the torrent left qBittorrent and its files went to the quarantine folder.</summary>
public sealed record Quarantined : SoftwareDownloadEvent
{
    /// <summary>The outcome per file.</summary>
    public IReadOnlyList<FileScan> Results { get; init; } = [];

    /// <summary>Why, in Dutch.</summary>
    public IReadOnlyList<string> Reasons { get; init; } = [];

    /// <summary>Whether "Toch vrijgeven" is allowed: never after a ClamAV hit.</summary>
    public bool Releasable { get; init; }
}

/// <summary>"Toch vrijgeven": a quarantined release may go into the library after all.</summary>
public sealed record ReleasedFromQuarantine : SoftwareDownloadEvent;

/// <summary>The files are hardlinked into the library.</summary>
public sealed record Promoted : SoftwareDownloadEvent
{
    /// <summary>The release's folder in the library, e.g. <c>/data/Software/Tool v2</c>.</summary>
    public string LibraryPath { get; init; } = string.Empty;
}

/// <summary>qBittorrent's share limit was reached; the torrent and its staging copy are gone.</summary>
public sealed record SeedingFinished : SoftwareDownloadEvent;

/// <summary>Stopped by hand ("Annuleren").</summary>
public sealed record Cancelled : SoftwareDownloadEvent;

/// <summary>The quarantined files were deleted ("Wissen", or after 14 days).</summary>
public sealed record Purged : SoftwareDownloadEvent;
