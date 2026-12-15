using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>An area of the map (old town, park, water, …) that Track W fills by rules per kind.</summary>
public sealed record MapArea
{
    public required string Id { get; init; }

    public required AreaKind Kind { get; init; }

    /// <summary>A name for the map, e.g. the canal's; "" for none.</summary>
    public string Name { get; init; } = "";

    /// <summary>The outline, at least three points, not closed (the last point joins the first).</summary>
    public required IReadOnlyList<MapPoint> Polygon { get; init; }
}
