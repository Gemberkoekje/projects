namespace GemberMarket.Core.Content;

/// <summary>
/// A map, content/maps/&lt;id&gt;.json (BUILD_BRIEF §5.8): flat ground in metres, x east and y south.
/// The track contract: Track S routes over its nodes and segments, Track W builds the world from all of it.
/// </summary>
public sealed record MapFile
{
    /// <summary>Equals the file name without .json.</summary>
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    public required IReadOnlyList<MapNode> Nodes { get; init; }

    public required IReadOnlyList<MapSegment> Segments { get; init; }

    public IReadOnlyList<MapArea> Areas { get; init; } = [];

    public IReadOnlyList<MapLot> Lots { get; init; } = [];

    public IReadOnlyList<MapSite> Sites { get; init; } = [];
}
