using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>
/// A plot along a street. A lot can hold a row of buildings: Track W's building kit splits it into
/// buildings of its kind, fronts facing <see cref="Faces"/>.
/// </summary>
public sealed record MapLot
{
    public required string Id { get; init; }

    public required LotKind Kind { get; init; }

    /// <summary>The id of the segment the lot's front faces.</summary>
    public required string Faces { get; init; }

    /// <summary>The id of the site on this lot (a store or the depot); "" for none.</summary>
    public string Site { get; init; } = "";

    /// <summary>The outline, at least three points, not closed.</summary>
    public required IReadOnlyList<MapPoint> Polygon { get; init; }
}
