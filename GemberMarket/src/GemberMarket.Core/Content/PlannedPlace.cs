using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>A planned city, town or village.</summary>
public sealed record PlannedPlace
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required PlannedPlaceKind Kind { get; init; }

    /// <summary>The node in its middle.</summary>
    public required string Node { get; init; }

    /// <summary>The built-up areas' outlines, the largest and its suburbs, none closed.</summary>
    public required IReadOnlyList<IReadOnlyList<MapPoint>> Outlines { get; init; }

    /// <summary>The old centre's outline; empty for a village.</summary>
    public IReadOnlyList<MapPoint> Core { get; init; } = [];
}
