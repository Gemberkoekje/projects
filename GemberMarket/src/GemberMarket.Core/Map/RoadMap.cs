using GemberMarket.Core.Content;

namespace GemberMarket.Core.Map;

/// <summary>
/// A validated map compiled for fast lookups: nodes and segments by index, each segment's centre line
/// in one flat array. Indices follow the order in the file. Built by <see cref="MapLoader"/>.
/// </summary>
public sealed class RoadMap
{
    private readonly Dictionary<string, int> nodeIndex;
    private readonly Dictionary<string, int> segmentIndex;
    private readonly MapPoint[] nodePositions;
    private readonly int[] segmentFrom;
    private readonly int[] segmentTo;
    private readonly int[] pointStart;
    private readonly int[] pointCount;
    private readonly MapPoint[] points;
    // Distance from the segment's start to each of its points, parallel to points.
    private readonly double[] distances;

    internal RoadMap(MapFile file)
    {
        File = file;
        nodeIndex = new Dictionary<string, int>(file.Nodes.Count, StringComparer.Ordinal);
        nodePositions = new MapPoint[file.Nodes.Count];
        for (var i = 0; i < file.Nodes.Count; i++)
        {
            nodeIndex.Add(file.Nodes[i].Id, i);
            nodePositions[i] = new MapPoint(file.Nodes[i].X, file.Nodes[i].Y);
        }

        var segments = file.Segments;
        segmentIndex = new Dictionary<string, int>(segments.Count, StringComparer.Ordinal);
        segmentFrom = new int[segments.Count];
        segmentTo = new int[segments.Count];
        pointStart = new int[segments.Count];
        pointCount = new int[segments.Count];
        points = new MapPoint[segments.Sum(s => s.Bends.Count + 2)];
        distances = new double[points.Length];
        var next = 0;
        for (var s = 0; s < segments.Count; s++)
        {
            var segment = segments[s];
            segmentIndex.Add(segment.Id, s);
            segmentFrom[s] = nodeIndex[segment.From];
            segmentTo[s] = nodeIndex[segment.To];
            pointStart[s] = next;
            pointCount[s] = segment.Bends.Count + 2;
            points[next] = nodePositions[segmentFrom[s]];
            distances[next] = 0;
            next++;
            foreach (var bend in segment.Bends.Append(nodePositions[segmentTo[s]]))
            {
                points[next] = bend;
                distances[next] = distances[next - 1] + points[next - 1].DistanceTo(bend);
                next++;
            }
        }
    }

    /// <summary>The map's content, including the areas, lots and sites Track W builds from.</summary>
    public MapFile File { get; }

    /// <summary>The map's id.</summary>
    public string Id => File.Id;

    /// <summary>How many nodes there are.</summary>
    public int NodeCount => nodePositions.Length;

    /// <summary>How many segments there are.</summary>
    public int SegmentCount => segmentFrom.Length;

    /// <summary>Finds a node's index.</summary>
    /// <param name="id">The node's id.</param>
    /// <param name="index">Its index when found.</param>
    /// <returns>True when the node exists.</returns>
    public bool TryGetNode(string id, out int index) => nodeIndex.TryGetValue(id, out index);

    /// <summary>Finds a segment's index.</summary>
    /// <param name="id">The segment's id.</param>
    /// <param name="index">Its index when found.</param>
    /// <returns>True when the segment exists.</returns>
    public bool TryGetSegment(string id, out int index) => segmentIndex.TryGetValue(id, out index);

    /// <summary>A segment's index.</summary>
    /// <param name="id">The segment's id.</param>
    /// <returns>The index.</returns>
    /// <exception cref="KeyNotFoundException">No segment has that id.</exception>
    public int SegmentIndexOf(string id) =>
        segmentIndex.TryGetValue(id, out var index) ? index : throw new KeyNotFoundException($"Map '{Id}' has no segment '{id}'.");

    /// <summary>A node's position.</summary>
    /// <param name="node">The node's index.</param>
    /// <returns>The position in metres.</returns>
    public MapPoint NodePosition(int node) => nodePositions[node];

    /// <summary>A segment's content record.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <returns>The record.</returns>
    public MapSegment Segment(int segment) => File.Segments[segment];

    /// <summary>The index of a segment's start node.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <returns>The node's index.</returns>
    public int SegmentFrom(int segment) => segmentFrom[segment];

    /// <summary>The index of a segment's end node.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <returns>The node's index.</returns>
    public int SegmentTo(int segment) => segmentTo[segment];

    /// <summary>A segment's length along its centre line.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <returns>The length in metres.</returns>
    public double SegmentLength(int segment) => distances[pointStart[segment] + pointCount[segment] - 1];

    /// <summary>A segment's whole centre line, from its start node through its bends to its end node.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <returns>The points, without copying.</returns>
    public ReadOnlySpan<MapPoint> CentreLine(int segment) => points.AsSpan(pointStart[segment], pointCount[segment]);

    /// <summary>
    /// The point at a fraction of a segment's length from its start node, and the centre line's direction
    /// there. Doesn't allocate.
    /// </summary>
    /// <param name="segment">The segment's index.</param>
    /// <param name="fraction">0 at the start node, 1 at the end node; clamped to that range.</param>
    /// <returns>The pose.</returns>
    public MapPose PoseAt(int segment, double fraction)
    {
        var first = pointStart[segment];
        var last = first + pointCount[segment] - 1;
        var target = Math.Clamp(fraction, 0, 1) * distances[last];
        var piece = first;
        while (piece < last - 1 && distances[piece + 1] < target)
        {
            piece++;
        }

        var a = points[piece];
        var b = points[piece + 1];
        var length = distances[piece + 1] - distances[piece];
        var t = length > 0 ? (target - distances[piece]) / length : 0;
        var position = new MapPoint(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t));
        return length > 0
            ? new MapPose(position, (b.X - a.X) / length, (b.Y - a.Y) / length)
            : new MapPose(position, 1, 0);
    }
}
