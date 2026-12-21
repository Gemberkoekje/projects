namespace Zeef.application.ReadModels;

/// <summary>What qBittorrent says about one torrent.</summary>
public sealed record TorrentStatus
{
    /// <summary>The answer for a torrent qBittorrent doesn't know (any more).</summary>
    public static TorrentStatus Missing { get; } = new() { Exists = false };

    /// <summary>Whether qBittorrent knows the torrent.</summary>
    public bool Exists { get; init; } = true;

    /// <summary>qBittorrent's state, e.g. <c>metaDL</c>, <c>downloading</c>, <c>stoppedUP</c>.</summary>
    public string State { get; init; } = string.Empty;

    /// <summary>Whether the metadata (the file list) is in.</summary>
    public bool HasMetadata { get; init; }

    /// <summary>Whether every wanted file is complete.</summary>
    public bool Complete { get; init; }

    /// <summary>Whether seeding stopped at the share limit (ratio or time).</summary>
    public bool SeedingStopped { get; init; }

    /// <summary>How far the download is, 0 to 1.</summary>
    public double Progress { get; init; }

    /// <summary>The save path; the torrent's file paths are relative to it.</summary>
    public string SavePath { get; init; } = string.Empty;
}
