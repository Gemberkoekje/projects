using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>A planned site between the places, such as the airport or a mall.</summary>
public sealed record PlannedSite
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required PlannedSiteKind Kind { get; init; }

    /// <summary>The outline, not closed.</summary>
    public required IReadOnlyList<MapPoint> Polygon { get; init; }
}
