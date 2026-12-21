namespace Zeef.core.Models;

/// <summary>One file of a torrent, as qBittorrent lists it once the metadata is in.</summary>
public sealed record FileEntry
{
    /// <summary>qBittorrent's index of the file in the torrent.</summary>
    public int Index { get; init; }

    /// <summary>The path inside the torrent, with forward slashes.</summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>The size in bytes.</summary>
    public long Size { get; init; }

    /// <summary>The file name without its folders.</summary>
    public string Name => Path[(Path.LastIndexOf('/') + 1)..];
}
