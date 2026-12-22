using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>A ferry between two nodes.</summary>
public sealed record PlannedFerry
{
    public required string Id { get; init; }

    /// <summary>The node it leaves from.</summary>
    public required string From { get; init; }

    /// <summary>The node it sails to.</summary>
    public required string To { get; init; }

    public required IReadOnlyList<MapPoint> Line { get; init; }
}
