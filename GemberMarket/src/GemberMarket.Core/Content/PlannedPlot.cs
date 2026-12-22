using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>A plot where the player may one day put a distribution centre.</summary>
public sealed record PlannedPlot
{
    public required string Id { get; init; }

    /// <summary>What the map calls it, such as "A".</summary>
    public required string Name { get; init; }

    /// <summary>The junction it stands at, in the plan or the map.</summary>
    public required string Node { get; init; }

    /// <summary>The outline, not closed.</summary>
    public required IReadOnlyList<MapPoint> Polygon { get; init; }
}
