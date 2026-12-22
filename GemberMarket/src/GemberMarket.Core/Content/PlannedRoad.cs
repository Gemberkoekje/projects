using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>A planned road between two nodes, in the words of a <see cref="MapSegment"/>.</summary>
public sealed record PlannedRoad
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>The start node's id, in the plan or the map.</summary>
    public required string From { get; init; }

    /// <summary>The end node's id, in the plan or the map.</summary>
    public required string To { get; init; }

    public required RoadType RoadType { get; init; }

    public int LanesPerDirection { get; init; } = 1;

    /// <summary>The speed limit in km/h where it differs from the road type's; 0 for the road type's own.</summary>
    public int SpeedLimit { get; init; }

    /// <summary>True for a stretch that is narrower than the road it belongs to (a bridge, a junction), where traffic jams first.</summary>
    public bool Narrow { get; init; }

    /// <summary>The centre line's points between the two nodes, in order from <see cref="From"/>.</summary>
    public IReadOnlyList<MapPoint> Bends { get; init; } = [];
}
