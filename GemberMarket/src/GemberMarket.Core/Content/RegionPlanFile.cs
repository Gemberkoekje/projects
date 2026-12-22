using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>
/// The region round a map, content/maps/region-plan.json: what is planned there and not built yet, in the map's own
/// metres (x east, y south). Only for showing: the traffic, the routes and the day don't use it. Its nodes and roads are
/// written as a map's are, so a planned road can move to the map when the game opens it.
/// </summary>
public sealed record RegionPlanFile
{
    /// <summary>Equals the file name without .json.</summary>
    public required string Id { get; init; }

    /// <summary>The map in the middle of it that is in play.</summary>
    public required string Map { get; init; }

    public required string Name { get; init; }

    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>The region's north-west corner.</summary>
    public required MapPoint Min { get; init; }

    /// <summary>The region's south-east corner.</summary>
    public required MapPoint Max { get; init; }

    /// <summary>The land's outlines, a little past the region's edges; the rest is sea.</summary>
    public required IReadOnlyList<IReadOnlyList<MapPoint>> Land { get; init; }

    /// <summary>The stretches of coast with a beach, as lines.</summary>
    public IReadOnlyList<IReadOnlyList<MapPoint>> Beaches { get; init; } = [];

    /// <summary>Rivers, canals and lakes.</summary>
    public IReadOnlyList<PlannedWater> Water { get; init; } = [];

    /// <summary>Junctions and road ends that the map doesn't have.</summary>
    public required IReadOnlyList<MapNode> Nodes { get; init; }

    /// <summary>Planned roads, between nodes of the plan or the map.</summary>
    public required IReadOnlyList<PlannedRoad> Roads { get; init; }

    /// <summary>Cities, towns and villages.</summary>
    public required IReadOnlyList<PlannedPlace> Places { get; init; }

    /// <summary>What lies between the places: the airport, malls, factories.</summary>
    public IReadOnlyList<PlannedSite> Sites { get; init; } = [];

    /// <summary>The airport's runways, as lines.</summary>
    public IReadOnlyList<IReadOnlyList<MapPoint>> Runways { get; init; } = [];

    /// <summary>Plots where a distribution centre could stand.</summary>
    public IReadOnlyList<PlannedPlot> Plots { get; init; } = [];

    /// <summary>Railways.</summary>
    public IReadOnlyList<PlannedRailway> Railways { get; init; } = [];

    /// <summary>Railway stations.</summary>
    public IReadOnlyList<MapPoint> Stations { get; init; } = [];

    /// <summary>Ferries, which join two nodes over water.</summary>
    public IReadOnlyList<PlannedFerry> Ferries { get; init; } = [];

    /// <summary>The ground's height over the region.</summary>
    public required PlannedHeights Heights { get; init; }
}
