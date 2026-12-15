using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// One piece of the decorative traffic's network (<see cref="LaneNetwork"/>): a lane or bike lane along one
/// segment in one direction, trimmed clear of the junctions at its ends, or a connector across a junction from one
/// lane's end to another's start. Positions along it are metres from its start.
/// </summary>
internal sealed class Edge
{
    /// <summary>A new edge; the network fills in the rest.</summary>
    public Edge(int index, EdgeKind kind, Polyline path)
    {
        Index = index;
        Kind = kind;
        Path = path;
        Length = path.Length;
    }

    /// <summary>Its index in <see cref="LaneNetwork.Edges"/>.</summary>
    public int Index { get; }

    /// <summary>Lane, bike lane or connector.</summary>
    public EdgeKind Kind { get; }

    /// <summary>Its line on the map, in the direction of travel.</summary>
    public Polyline Path { get; }

    /// <summary>Its length in metres.</summary>
    public float Length { get; }

    /// <summary>Lanes: the map segment; connectors: −1.</summary>
    public int Segment { get; init; } = -1;

    /// <summary>Lanes: true when it runs from the segment's end node to its start node.</summary>
    public bool Reverse { get; init; }

    /// <summary>Lanes: 0 is the kerb-side lane in its direction.</summary>
    public int LaneIndex { get; init; }

    /// <summary>The map node it starts at (connectors: the junction).</summary>
    public int StartNode { get; init; }

    /// <summary>The map node it ends at (connectors: the junction).</summary>
    public int EndNode { get; init; }

    /// <summary>Free-flow speed in m/s; on a connector, the speed its bend allows.</summary>
    public float Speed { get; init; }

    /// <summary>The road type it belongs to (connectors: the one they come from).</summary>
    public RoadType Road { get; init; }

    /// <summary>Busier roads have higher numbers; smaller roads give way to them.</summary>
    public int Priority { get; init; }

    /// <summary>Lanes: metres cut off its start, clear of the junction there.</summary>
    public float TrimStart { get; init; }

    /// <summary>Lanes: metres cut off its end.</summary>
    public float TrimEnd { get; init; }

    /// <summary>Lanes: the untrimmed length, node to node.</summary>
    public float FullLength { get; init; }

    /// <summary>Connectors: the lane they come from; lanes: −1.</summary>
    public int FromLane { get; init; } = -1;

    /// <summary>Connectors: the lane they lead to; lanes: −1.</summary>
    public int ToLane { get; init; } = -1;

    /// <summary>Lanes: metres from its middle to the edge of the carriageway (a bike lane: of the bike lane) on its right.</summary>
    public float RoomRight { get; init; }

    /// <summary>Lanes: metres from its middle to the far edge of the carriageway on its left, across any other lanes.</summary>
    public float RoomLeft { get; init; }

    /// <summary>Only cyclists use it: bike lanes, and connectors to or from them.</summary>
    public bool BikesOnly { get; init; }

    /// <summary>Lanes: the connectors leaving its end; connectors: the lane they lead to.</summary>
    public List<int> Next { get; } = [];

    /// <summary>Connectors: the other connectors at the same junction whose paths cross this one's.</summary>
    public List<int> Crossings { get; } = [];

    /// <summary>Connectors: the other connectors at the same junction that lead into the same lane (they take turns).</summary>
    public List<int> Merges { get; } = [];

    /// <summary>Lanes: the connectors that lead into it.</summary>
    public List<int> Previous { get; } = [];

    /// <summary>Metres from its start to the nearest way out of the network for a car (−1: none).</summary>
    public float CarExit { get; set; } = -1;

    /// <summary>Metres from its start to the nearest way out of the network for a cyclist (−1: none).</summary>
    public float BikeExit { get; set; } = -1;

    /// <summary>Whether this is a lane or bike lane (not a connector).</summary>
    public bool IsLane => Kind != EdgeKind.Connector;
}
