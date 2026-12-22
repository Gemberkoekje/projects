using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>A planned railway.</summary>
public sealed record PlannedRailway
{
    public required string Id { get; init; }

    public required IReadOnlyList<MapPoint> Line { get; init; }
}
