namespace Zeef.infrastructure.Adapters.QBittorrent;

/// <summary>What the qBittorrent adapter needs besides its base address, read once in the composition root.</summary>
public sealed record QBittorrentSettings
{
    /// <summary>
    /// The WebUI's API key (<c>QBITTORRENT__APIKEY</c> in the <c>zeef-stack</c> item), the one Sonarr,
    /// Radarr, Chaptarr and Cleanuparr use too. Sent as <c>Authorization: Bearer</c>.
    /// </summary>
    public required string ApiKey { get; init; }

    /// <summary>
    /// Where the software and games categories save, e.g. <c>/data/@Downloads/complete</c>; the
    /// category name is appended (DESIGN.md 5.1).
    /// </summary>
    public required string CompletePath { get; init; }
}
