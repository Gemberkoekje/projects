using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>A river, canal or lake of the region round the map.</summary>
public sealed record PlannedWater
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>The outline, not closed.</summary>
    public required IReadOnlyList<MapPoint> Polygon { get; init; }
}
