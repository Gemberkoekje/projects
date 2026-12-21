namespace Zeef.core.Enums;

/// <summary>Where a <see cref="Models.SoftwareDownload"/> is in its life (DESIGN.md 7.2).</summary>
public enum DownloadState
{
    /// <summary>Nothing happened yet.</summary>
    None = 0,

    /// <summary>A release was chosen; the torrent is not in qBittorrent yet.</summary>
    Chosen = 1,

    /// <summary>In qBittorrent, stopped until its file list (the metadata) has arrived.</summary>
    FetchingMetadata = 2,

    /// <summary>The file list passed sieve 3; the junk is deselected and the payload can start.</summary>
    Inspected = 3,

    /// <summary>The payload is coming in.</summary>
    Downloading = 4,

    /// <summary>Complete, in staging, waiting for the scan (sieve 4) and the hardlink.</summary>
    Scanning = 5,

    /// <summary>Clean and hardlinked into the library; qBittorrent seeds the staging copy.</summary>
    Seeding = 6,

    /// <summary>Failed sieve 4: out of qBittorrent, files in the quarantine folder.</summary>
    Quarantined = 7,

    /// <summary>Finished: in the library, nothing left in staging.</summary>
    Done = 8,

    /// <summary>Stopped before the payload: no metadata, or the file list failed sieve 3.</summary>
    Rejected = 9,

    /// <summary>Stopped by hand.</summary>
    Cancelled = 10,

    /// <summary>A quarantined release whose files were deleted.</summary>
    Purged = 11,
}
