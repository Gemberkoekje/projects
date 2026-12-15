using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>
/// The depot or a store: where vans load or unload. A store site's id is the store's id in stores.json (S2).
/// </summary>
public sealed record MapSite
{
    public required string Id { get; init; }

    public required SiteKind Kind { get; init; }

    public required string Name { get; init; }

    /// <summary>The node where vans stop: an end of the segment its lot faces.</summary>
    public required string Node { get; init; }

    /// <summary>The lot the site stands on.</summary>
    public required string Lot { get; init; }
}
