using GemberMarket.Core.Map;

namespace GemberMarket.Core.Routing;

/// <summary>
/// The map as arcs for routing: each segment is an arc from its start to its end and, unless one-way, one
/// back. Arcs leaving a node are stored together, so routing walks them without allocating.
/// </summary>
public sealed class RoadGraph
{
    private readonly int[] firstArc;
    private readonly int[] arcSegment;
    private readonly int[] arcSource;
    private readonly int[] arcTarget;

    /// <summary>The graph of a map.</summary>
    /// <param name="map">The map.</param>
    public RoadGraph(RoadMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        Map = map;
        var arcs = new List<(int Source, int Target, int Segment)>();
        for (var s = 0; s < map.SegmentCount; s++)
        {
            arcs.Add((map.SegmentFrom(s), map.SegmentTo(s), s));
            if (!map.Segment(s).OneWay)
            {
                arcs.Add((map.SegmentTo(s), map.SegmentFrom(s), s));
            }
        }

        arcs.Sort((a, b) => a.Source != b.Source ? a.Source.CompareTo(b.Source) : a.Segment.CompareTo(b.Segment));
        arcSegment = arcs.Select(a => a.Segment).ToArray();
        arcSource = arcs.Select(a => a.Source).ToArray();
        arcTarget = arcs.Select(a => a.Target).ToArray();
        firstArc = new int[map.NodeCount + 1];
        foreach (var arc in arcs)
        {
            firstArc[arc.Source + 1]++;
        }

        for (var n = 0; n < map.NodeCount; n++)
        {
            firstArc[n + 1] += firstArc[n];
        }
    }

    /// <summary>The map.</summary>
    public RoadMap Map { get; }

    /// <summary>How many arcs there are.</summary>
    public int ArcCount => arcSegment.Length;

    /// <summary>The first arc leaving a node.</summary>
    /// <param name="node">The node's index.</param>
    /// <returns>An arc index.</returns>
    public int FirstArc(int node) => firstArc[node];

    /// <summary>One past the last arc leaving a node.</summary>
    /// <param name="node">The node's index.</param>
    /// <returns>An arc index.</returns>
    public int EndArc(int node) => firstArc[node + 1];

    /// <summary>The segment an arc drives along.</summary>
    /// <param name="arc">The arc's index.</param>
    /// <returns>The segment's index.</returns>
    public int Segment(int arc) => arcSegment[arc];

    /// <summary>The node an arc leaves.</summary>
    /// <param name="arc">The arc's index.</param>
    /// <returns>The node's index.</returns>
    public int Source(int arc) => arcSource[arc];

    /// <summary>The node an arc reaches.</summary>
    /// <param name="arc">The arc's index.</param>
    /// <returns>The node's index.</returns>
    public int Target(int arc) => arcTarget[arc];

    /// <summary>Whether an arc drives its segment from start to end.</summary>
    /// <param name="arc">The arc's index.</param>
    /// <returns>True when forward.</returns>
    public bool Forward(int arc) => arcSource[arc] == Map.SegmentFrom(arcSegment[arc]);
}
