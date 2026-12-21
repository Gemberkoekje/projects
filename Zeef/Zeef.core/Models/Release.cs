namespace Zeef.core.Models;

/// <summary>
/// One search result from Prowlarr, as the software path sees it. Stored as a snapshot in
/// <see cref="Events.ReleaseChosen"/>, so it is a plain bag of values.
/// </summary>
public sealed record Release
{
    /// <summary>The release name as the indexer lists it.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Prowlarr's id of the indexer; the key of the trust tiers.</summary>
    public int IndexerId { get; init; }

    /// <summary>The indexer's name, for display.</summary>
    public string Indexer { get; init; } = string.Empty;

    /// <summary>The BitTorrent v1 info-hash in lower-case hex, or empty when the indexer gave none.</summary>
    public string InfoHash { get; init; } = string.Empty;

    /// <summary>The size the indexer lists, in bytes; 0 when unknown.</summary>
    public long Size { get; init; }

    /// <summary>The seeders the indexer lists.</summary>
    public int Seeders { get; init; }

    /// <summary>When the release was published (UTC).</summary>
    public DateTime PublishedOn { get; init; }

    /// <summary>Prowlarr's download link: a .torrent, or a redirect to a magnet.</summary>
    public string DownloadUrl { get; init; } = string.Empty;

    /// <summary>The magnet link, when the indexer gave one.</summary>
    public string MagnetUrl { get; init; } = string.Empty;

    /// <summary>The release's page on the indexer.</summary>
    public string InfoUrl { get; init; } = string.Empty;

    /// <summary>The uploader, when the indexer names one.</summary>
    public string Uploader { get; init; } = string.Empty;

    /// <summary>Whether the indexer flags it as internal or from a trusted uploader.</summary>
    public bool Trusted { get; init; }
}
