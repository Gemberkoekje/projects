using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>
/// A road between two nodes. Its centre line runs from <see cref="From"/> through <see cref="Bends"/> to
/// <see cref="To"/>, so it always starts and ends at its nodes. Traffic drives on the right; lane 0 is
/// the kerb-side lane in the direction of travel.
/// </summary>
public sealed record MapSegment
{
    public required string Id { get; init; }

    /// <summary>The street name, shown on the map; several segments share one.</summary>
    public required string Name { get; init; }

    /// <summary>The start node's id.</summary>
    public required string From { get; init; }

    /// <summary>The end node's id.</summary>
    public required string To { get; init; }

    public required RoadType RoadType { get; init; }

    /// <summary>Lanes each way; on a one-way segment, the lanes from <see cref="From"/> to <see cref="To"/>.</summary>
    public int LanesPerDirection { get; init; } = 1;

    /// <summary>True when traffic may only drive from <see cref="From"/> to <see cref="To"/>.</summary>
    public bool OneWay { get; init; }

    /// <summary>The centre line's points between the two nodes, in order from <see cref="From"/>.</summary>
    public IReadOnlyList<MapPoint> Bends { get; init; } = [];

    /// <summary>The id of a congestion curve that overrides the road type's (roadTypes.json, S1); "" for the road type's own.</summary>
    public string Curve { get; init; } = "";

    /// <summary>
    /// The speed limit in km/h where it differs from the road type's base speed (roadTypes.json), such as
    /// 80 on a provincial road that is a main road; 0 for the road type's own.
    /// </summary>
    public int SpeedLimit { get; init; }

    /// <summary>Who may enter and when; open to every vehicle at every hour when left out.</summary>
    public SegmentAccess Access { get; init; } = SegmentAccess.Open;

    public bool BikeLane { get; init; }
}
