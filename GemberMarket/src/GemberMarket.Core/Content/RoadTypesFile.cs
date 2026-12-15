namespace GemberMarket.Core.Content;

/// <summary>content/roadTypes.json (BUILD_BRIEF §6.3): each road type's base speed, congestion curve and spread; the curves; and the shape of trip variation.</summary>
public sealed record RoadTypesFile
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>One entry per road type.</summary>
    public required IReadOnlyList<RoadTypeEntry> RoadTypes { get; init; }

    /// <summary>Rush-hour curves by id: a road type's own, or a segment's override (its <c>curve</c>).</summary>
    public required IReadOnlyList<CongestionCurve> Curves { get; init; }

    /// <summary>The trip variation's shape, shared by every road type.</summary>
    public required TripVariationShape Variation { get; init; }
}
