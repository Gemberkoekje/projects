using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// The lanes the living street's decorative traffic drives on: for every built segment, a lane per lane and
/// direction and a bike lane where it has one (and the other way along a one-way street's bike lanes), each
/// trimmed clear of the junctions at its ends like the kerbs are, and joined across each junction by curved
/// connectors. Connectors that cross or lead into the same lane are listed against each other, so the traffic
/// can let one vehicle at a time take them. Built once from the map; nothing in it changes while the street runs.
/// </summary>
internal sealed class LaneNetwork
{
    // How far apart two connectors' centre lines must stay not to count as crossing: a car's half width and a bike's.
    private const float Clearance = 1.3f;

    // A turn sharper than this (between the lane in and the lane out) is a U-turn, which nobody takes.
    private const float SharpestTurn = 2.6f;

    private readonly List<Edge> edges = [];
    private readonly Dictionary<(int Segment, bool Reverse, int Lane), int> carLanes = [];
    private readonly Dictionary<(int Segment, bool Reverse), int> bikeLanes = [];
    private readonly Dictionary<(int From, int To), int> connectors = [];

    private LaneNetwork()
    {
    }

    /// <summary>Every lane, bike lane and connector.</summary>
    public IReadOnlyList<Edge> Edges => edges;

    /// <summary>Lanes where cars come into the network: no connector leads into them.</summary>
    public List<int> CarSources { get; } = [];

    /// <summary>Lanes where cyclists come into the network.</summary>
    public List<int> BikeSources { get; } = [];

    /// <summary>Builds the network for the selected part of the map.</summary>
    public static LaneNetwork Build(MapSelection selection, StreetRules streets, TrafficRules traffic)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(streets);
        ArgumentNullException.ThrowIfNull(traffic);
        var network = new LaneNetwork();
        foreach (var segment in selection.Segments)
        {
            network.AddLanes(selection, segment, streets, traffic);
        }

        for (var node = 0; node < selection.Map.NodeCount; node++)
        {
            if (selection.Degree(node) >= 2)
            {
                network.AddConnectors(node, traffic.Junctions);
            }
        }

        network.FindExits();
        foreach (var lane in network.edges.Where(e => e.IsLane))
        {
            if (lane.Kind == EdgeKind.Lane && !lane.Previous.Any(c => !network.edges[c].BikesOnly))
            {
                network.CarSources.Add(lane.Index);
            }

            if (network.CarriesBikes(lane) && !lane.Previous.Any(c => network.CarriesBikes(network.edges[c])))
            {
                network.BikeSources.Add(lane.Index);
            }
        }

        return network;
    }

    /// <summary>A segment's car lane in a direction; the lane index is clamped to the lanes it has.</summary>
    public bool TryGetLane(int segment, bool reverse, int lane, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out Edge edge)
    {
        for (var i = Math.Max(0, lane); i >= 0; i--)
        {
            if (carLanes.TryGetValue((segment, reverse, i), out var index))
            {
                edge = edges[index];
                return true;
            }
        }

        edge = null;
        return false;
    }

    /// <summary>The connector from one lane to another, if the junction has one.</summary>
    public bool TryGetConnector(int from, int to, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out Edge edge)
    {
        if (connectors.TryGetValue((from, to), out var index))
        {
            edge = edges[index];
            return true;
        }

        edge = null;
        return false;
    }

    /// <summary>
    /// Whether cyclists ride along an edge: a bike lane, a street's kerb-side lane where it has no bike lane, or a
    /// connector between two such lanes.
    /// </summary>
    public bool CarriesBikes(Edge lane)
    {
        ArgumentNullException.ThrowIfNull(lane);
        if (!lane.IsLane)
        {
            return CarriesBikes(edges[lane.FromLane]) && CarriesBikes(edges[lane.ToLane]);
        }

        return lane.Kind == EdgeKind.BikeLane
            || (lane.Kind == EdgeKind.Lane && lane.LaneIndex == 0 && !bikeLanes.ContainsKey((lane.Segment, lane.Reverse)));
    }

    /// <summary>A smooth path from the end of one line to the start of another: a cubic Bézier, sampled.</summary>
    public static Polyline Curve(Vector2 from, Vector2 fromDirection, Vector2 to, Vector2 toDirection)
    {
        var chord = from.DistanceTo(to);
        if (chord < 0.05f)
        {
            return new Polyline([from, from + (fromDirection * 0.05f)]);
        }

        var reach = chord * 0.42f;
        var c1 = from + (fromDirection * reach);
        var c2 = to - (toDirection * reach);
        const int Pieces = 10;
        var points = new Vector2[Pieces + 1];
        for (var i = 0; i <= Pieces; i++)
        {
            var t = i / (float)Pieces;
            var u = 1 - t;
            points[i] = (from * (u * u * u)) + (c1 * (3 * u * u * t)) + (c2 * (3 * u * t * t)) + (to * (t * t * t));
        }

        return new Polyline(points);
    }

    private void AddLanes(MapSelection selection, SelectedSegment segment, StreetRules streets, TrafficRules traffic)
    {
        var record = segment.Record;
        var profile = RoadProfile.Of(record, streets);
        var laneWidth = (float)streets.Roads[record.RoadType].LaneWidth;
        var speed = (float)((record.SpeedLimit > 0 ? record.SpeedLimit : traffic.Speeds[record.RoadType]) / 3.6);
        var bikeSpeed = (float)(traffic.Bikes.Speed / 3.6);
        var full = segment.Line.Length;
        foreach (var reverse in new[] { false, true })
        {
            var start = reverse ? segment.To : segment.From;
            var end = reverse ? segment.From : segment.To;
            var trimStart = Trim(selection, segment, start, streets);
            var trimEnd = Trim(selection, segment, end, streets);
            if (trimStart + trimEnd > 0.8f * full)
            {
                var scale = 0.8f * full / (trimStart + trimEnd);
                trimStart *= scale;
                trimEnd *= scale;
            }

            var points = reverse ? segment.Line.Points.Reverse() : segment.Line.Points;
            var centre = new Polyline(points).Slice(trimStart, full - trimEnd);
            var bikeHalf = (profile.OuterHalf - profile.CarriageHalf) / 2;
            Edge Lane(EdgeKind kind, int lane, float offset, float laneSpeed) => new(edges.Count, kind, new Polyline(Polyline.Offset(centre, offset)))
            {
                RoomRight = kind == EdgeKind.BikeLane ? bikeHalf : profile.CarriageHalf - offset,
                RoomLeft = kind == EdgeKind.BikeLane ? bikeHalf : profile.CarriageHalf + offset,
                Segment = segment.Index,
                Reverse = reverse,
                LaneIndex = lane,
                StartNode = start,
                EndNode = end,
                Speed = laneSpeed,
                Road = record.RoadType,
                Priority = profile.Priority,
                TrimStart = trimStart,
                TrimEnd = trimEnd,
                FullLength = full,
                BikesOnly = kind == EdgeKind.BikeLane,
            };

            if (!record.OneWay || !reverse)
            {
                for (var i = 0; i < record.LanesPerDirection; i++)
                {
                    var lane = Lane(EdgeKind.Lane, i, profile.CarriageHalf - ((i + 0.5f) * laneWidth), speed);
                    carLanes[(segment.Index, reverse, i)] = lane.Index;
                    edges.Add(lane);
                }
            }

            if (record.BikeLane)
            {
                var bike = Lane(EdgeKind.BikeLane, 0, (profile.CarriageHalf + profile.OuterHalf) / 2, Math.Min(speed, bikeSpeed));
                bikeLanes[(segment.Index, reverse)] = bike.Index;
                edges.Add(bike);
            }
        }
    }

    /// <summary>How far from a node a segment's lanes stop: as far as its kerbs (StreetBuilder), clear of the other roads there.</summary>
    public static float Trim(MapSelection selection, SelectedSegment segment, int node, StreetRules streets)
    {
        if (selection.Degree(node) < 2)
        {
            return 0;
        }

        return selection.Segments
            .Where(s => s != segment && (s.From == node || s.To == node))
            .Select(s => RoadProfile.Of(s.Record, streets).OuterHalf + 0.9f)
            .DefaultIfEmpty(0)
            .Max();
    }

    private void AddConnectors(int node, JunctionRules junctions)
    {
        var incoming = edges.Where(e => e.IsLane && e.EndNode == node).ToList();
        var outgoing = edges.Where(e => e.IsLane && e.StartNode == node).ToList();
        var made = new List<Edge>();
        foreach (var from in incoming)
        {
            foreach (var to in outgoing)
            {
                if (from.Segment == to.Segment || !Pairs(from, to))
                {
                    continue;
                }

                var d0 = from.Path.DirectionAt(from.Length);
                var d1 = to.Path.DirectionAt(0);
                var turn = Math.Abs(d0.AngleTo(d1));
                if (turn > SharpestTurn)
                {
                    continue;
                }

                var path = Curve(from.Path.End, d0, to.Path.Start, d1);
                var cornerSpeed = turn < 0.2f
                    ? float.MaxValue
                    : (float)Math.Sqrt(junctions.Corner * path.Length / turn);
                var connector = new Edge(edges.Count, EdgeKind.Connector, path)
                {
                    StartNode = node,
                    EndNode = node,
                    Speed = Math.Min(Math.Min(from.Speed, to.Speed), cornerSpeed),
                    Road = from.Road,
                    Priority = from.Priority,
                    FromLane = from.Index,
                    ToLane = to.Index,
                    BikesOnly = from.Kind != EdgeKind.Lane || to.Kind != EdgeKind.Lane,
                };
                edges.Add(connector);
                connectors[(from.Index, to.Index)] = connector.Index;
                from.Next.Add(connector.Index);
                connector.Next.Add(to.Index);
                to.Previous.Add(connector.Index);
                made.Add(connector);
            }
        }

        for (var i = 0; i < made.Count; i++)
        {
            for (var j = i + 1; j < made.Count; j++)
            {
                var a = made[i];
                var b = made[j];
                if (a.FromLane == b.FromLane)
                {
                    continue;
                }

                if (a.ToLane == b.ToLane)
                {
                    a.Merges.Add(b.Index);
                    b.Merges.Add(a.Index);
                }
                else if (Cross(a.Path, b.Path))
                {
                    a.Crossings.Add(b.Index);
                    b.Crossings.Add(a.Index);
                }
            }
        }
    }

    // Which lanes join across a junction: cars from lane to lane (the kerb-side lane to the kerb-side lane, and so on);
    // cyclists from bike lane to bike lane, and between a bike lane and a street's kerb-side lane where it has none.
    private bool Pairs(Edge from, Edge to)
    {
        if (from.Kind == EdgeKind.Lane && to.Kind == EdgeKind.Lane)
        {
            var lanesOut = carLanes.Keys.Count(k => k.Segment == to.Segment && k.Reverse == to.Reverse);
            return to.LaneIndex == Math.Min(from.LaneIndex, lanesOut - 1);
        }

        return CarriesBikes(from) && CarriesBikes(to) && (from.Kind == EdgeKind.BikeLane || to.Kind == EdgeKind.BikeLane);
    }

    private static bool Cross(Polyline a, Polyline b)
    {
        var p = a.Points;
        var q = b.Points;
        for (var i = 0; i + 1 < p.Count; i++)
        {
            for (var j = 0; j + 1 < q.Count; j++)
            {
                if (Geometry2D.SegmentIntersectsSegment(p[i], p[i + 1], q[j], q[j + 1]).VariantType != Variant.Type.Nil)
                {
                    return true;
                }
            }
        }

        // Paths that come close without crossing (a bike lane's turn beside a car's) still can't be taken together.
        return p.Any(point => b.DistanceTo(point) < Clearance) || q.Any(point => a.DistanceTo(point) < Clearance);
    }

    // Distances to the nearest way out, relaxed backwards from the lanes that leave the network.
    private void FindExits()
    {
        foreach (var bikes in new[] { false, true })
        {
            var distance = new float[edges.Count];
            Array.Fill(distance, float.MaxValue);
            bool Usable(Edge e) => bikes ? CarriesBikes(e) : !e.BikesOnly;
            foreach (var lane in edges.Where(e => e.IsLane && Usable(e)))
            {
                if (!lane.Next.Any(c => Usable(edges[c])))
                {
                    distance[lane.Index] = lane.Length;
                }
            }

            for (var changed = true; changed;)
            {
                changed = false;
                foreach (var edge in edges.Where(Usable))
                {
                    foreach (var next in edge.Next)
                    {
                        if (Usable(edges[next]) && distance[next] < float.MaxValue && edge.Length + distance[next] < distance[edge.Index] - 0.01f)
                        {
                            distance[edge.Index] = edge.Length + distance[next];
                            changed = true;
                        }
                    }
                }
            }

            foreach (var edge in edges)
            {
                var value = distance[edge.Index] < float.MaxValue ? distance[edge.Index] : -1;
                if (bikes)
                {
                    edge.BikeExit = value;
                }
                else
                {
                    edge.CarExit = value;
                }
            }
        }
    }
}
