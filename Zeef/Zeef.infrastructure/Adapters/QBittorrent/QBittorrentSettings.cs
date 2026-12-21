namespace Zeef.infrastructure.Adapters.QBittorrent;

/// <summary>What the qBittorrent adapter needs besides its base address, read once in the composition root.</summary>
public sealed record QBittorrentSettings
{
    /// <summary>The WebUI user.</summary>
    public required string Username { get; init; }

    /// <summary>The WebUI password (<c>QBITTORRENT__PASSWORD</c> in the <c>zeef-stack</c> item).</summary>
    public required string Password { get; init; }

    /// <summary>
    /// Where the software and games categories save, e.g. <c>/data/@Downloads/complete</c>; the
    /// category name is appended (DESIGN.md 5.1).
    /// </summary>
    public required string CompletePath { get; init; }
}
