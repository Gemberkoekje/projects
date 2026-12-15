using GemberMarket.Core.Content;
using GemberMarket.Core.Map;
using GemberMarket.Core.Visual;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// One feed vehicle's way through the street as the world draws it: its moves laid along the traffic's lanes and
/// across junctions on their connectors, and a smooth schedule along that path. The feed moves a vehicle at a steady
/// pace within each move and changes pace at once between moves; the world eases the changes (a monotone cubic
/// through the move boundaries, standing still where a move stands), so the van brakes and pulls away, while it is
/// exactly where the feed says at the end of every move (BUILD_BRIEF §8.2). It also pulls in to the kerb on the
/// store's side to stop, and out again to leave.
/// </summary>
internal sealed class FeedRoute
{
    private readonly List<Piece> pieces = [];
    private readonly List<RouteMove> moves = [];
    private readonly List<(double Distance, float Side)> stops = [];
    private double[] knotTime = [];
    private double[] knotDistance = [];
    private double[] tangent = [];
    private float pullOver;
    private float pullDistance;

    private FeedRoute(string id)
    {
        Id = id;
    }

    /// <summary>The feed vehicle's id.</summary>
    public string Id { get; }

    /// <summary>When its first move starts, in seconds of the day.</summary>
    public double Start => knotTime[0];

    /// <summary>When its last move ends.</summary>
    public double End => knotTime[^1];

    /// <summary>The length of its path, in metres.</summary>
    public double Length => pieces.Count == 0 ? 0 : pieces[^1].Start + pieces[^1].Path.Length;

    /// <summary>Its moves, in order, with their times and where they start and end along the path.</summary>
    public IReadOnlyList<RouteMove> Moves => moves;

    /// <summary>Lays a feed vehicle's moves along the network.</summary>
    /// <param name="vehicle">The vehicle in the feed's script.</param>
    /// <param name="map">The map the feed runs on.</param>
    /// <param name="network">The traffic's lanes.</param>
    /// <param name="streets">The street rules, for lanes on roads the world doesn't build.</param>
    /// <param name="delivery">How far it pulls in to stop.</param>
    /// <param name="doors">The store doors, to pull in on their side.</param>
    public static FeedRoute Build(FeedVehicle vehicle, RoadMap map, LaneNetwork network, StreetRules streets, DeliveryRules delivery, IReadOnlyList<Vector2> doors)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(network);
        ArgumentNullException.ThrowIfNull(streets);
        ArgumentNullException.ThrowIfNull(delivery);
        ArgumentNullException.ThrowIfNull(doors);
        var route = new FeedRoute(vehicle.Id)
        {
            pullOver = (float)delivery.PullOver,
            pullDistance = (float)delivery.PullDistance,
        };
        route.Lay(vehicle, map, network, streets, doors);
        return route;
    }

    /// <summary>How far along its path the vehicle is at a time; clamped to the path's ends outside its moves.</summary>
    public double DistanceAt(double time)
    {
        if (time <= knotTime[0])
        {
            return knotDistance[0];
        }

        if (time >= knotTime[^1])
        {
            return knotDistance[^1];
        }

        var k = Knot(time);
        var h = knotTime[k + 1] - knotTime[k];
        var s = (time - knotTime[k]) / h;
        var s2 = s * s;
        var s3 = s2 * s;
        return (((2 * s3) - (3 * s2) + 1) * knotDistance[k])
            + ((s3 - (2 * s2) + s) * h * tangent[k])
            + (((-2 * s3) + (3 * s2)) * knotDistance[k + 1])
            + ((s3 - s2) * h * tangent[k + 1]);
    }

    /// <summary>Its speed along the path at a time, in m/s.</summary>
    public double SpeedAt(double time)
    {
        if (time <= knotTime[0] || time >= knotTime[^1])
        {
            return 0;
        }

        var k = Knot(time);
        var h = knotTime[k + 1] - knotTime[k];
        var s = (time - knotTime[k]) / h;
        var s2 = s * s;
        return ((((6 * s2) - (6 * s)) * knotDistance[k]) / h)
            + (((3 * s2) - (4 * s) + 1) * tangent[k])
            + ((((-6 * s2) + (6 * s)) * knotDistance[k + 1]) / h)
            + (((3 * s2) - (2 * s)) * tangent[k + 1]);
    }

    /// <summary>The move under way at a time (the first or last outside them).</summary>
    public RouteMove MoveAt(double time)
    {
        foreach (var move in moves)
        {
            if (time < move.End)
            {
                return move;
            }
        }

        return moves[^1];
    }

    /// <summary>The next time at or after <paramref name="time"/> that the vehicle is moving; <see cref="End"/> if never.</summary>
    public double NextDeparture(double time)
    {
        foreach (var move in moves)
        {
            if (move.End > time && move.To > move.From + 0.01)
            {
                return Math.Max(time, move.Start);
            }
        }

        return End;
    }

    /// <summary>
    /// The next stop at the kerb (standing still, stopped or unloading) that hasn't ended by <paramref name="time"/>:
    /// where along the path, and when it ends. Back-to-back standing moves count as one stop.
    /// </summary>
    /// <returns>False when there is none.</returns>
    public bool TryNextStop(double time, out double distance, out double until)
    {
        distance = -1;
        until = 0;
        foreach (var move in moves)
        {
            var standing = move.To <= move.From + 0.01 && move.Motion is VehicleMotion.Stopped or VehicleMotion.Unloading;
            if (distance >= 0)
            {
                if (!standing || Math.Abs(move.From - distance) > 0.01)
                {
                    return true;
                }

                until = move.End;
            }
            else if (standing && move.End > time)
            {
                distance = move.From;
                until = move.End;
            }
        }

        return distance >= 0;
    }

    /// <summary>How far it has pulled in to the kerb at a distance along the path: positive to the right of travel.</summary>
    public float LateralAt(double distance)
    {
        var lateral = 0f;
        foreach (var (at, side) in stops)
        {
            var away = (float)Math.Abs(distance - at);
            if (away < pullDistance)
            {
                var t = 1 - (away / pullDistance);
                lateral = side * pullOver * t * t * (3 - (2 * t));
            }
        }

        return lateral;
    }

    /// <summary>The point on the path at a distance, moved sideways, and the direction of travel there.</summary>
    public (Vector2 Position, Vector2 Direction) PoseAt(double distance, float lateral)
    {
        var piece = PieceAt(distance);
        var along = (float)(distance - piece.Start);
        var position = piece.Path.PointAt(along);
        var direction = piece.Path.DirectionAt(along);
        return (position + (new Vector2(-direction.Y, direction.X) * lateral), direction);
    }

    /// <summary>The network edge under a distance along the path and how far along it that is; −1 off the network.</summary>
    public (int Edge, float Along) EdgeAt(double distance)
    {
        var piece = PieceAt(distance);
        return (piece.Edge, (float)(distance - piece.Start));
    }

    /// <summary>The pieces of path between two distances, as network edges and the stretch of each covered.</summary>
    public IEnumerable<(int Edge, float From, float To)> EdgesBetween(double from, double to)
    {
        foreach (var piece in pieces)
        {
            var start = piece.Start;
            var end = piece.Start + piece.Path.Length;
            if (end < from || start > to || piece.Edge < 0)
            {
                continue;
            }

            yield return (piece.Edge, (float)(Math.Max(from, start) - start), (float)(Math.Min(to, end) - start));
        }
    }

    /// <summary>The network edges the path takes between two distances, with the distance along the path where each starts.</summary>
    public IEnumerable<(int Edge, double Start)> PiecesBetween(double from, double to)
    {
        foreach (var piece in pieces)
        {
            if (piece.Start + piece.Path.Length >= from && piece.Start <= to && piece.Edge >= 0)
            {
                yield return (piece.Edge, piece.Start);
            }
        }
    }

    private void Lay(FeedVehicle vehicle, RoadMap map, LaneNetwork network, StreetRules streets, IReadOnlyList<Vector2> doors)
    {
        // Legs: runs of moves along one segment in one direction.
        var legs = new List<Leg>();
        var reverse = false;
        var legOfMove = new int[vehicle.Moves.Count];
        for (var m = 0; m < vehicle.Moves.Count; m++)
        {
            var move = vehicle.Moves[m];
            if (move.To != move.From)
            {
                reverse = move.To < move.From;
            }

            if (!map.TryGetSegment(move.Segment, out var segment))
            {
                throw new InvalidDataException($"Feed vehicle '{vehicle.Id}': the map has no segment '{move.Segment}'.");
            }

            if (legs.Count == 0 || legs[^1].Segment != segment || legs[^1].Reverse != reverse)
            {
                legs.Add(MakeLeg(map, network, streets, segment, reverse, move.Lane));
            }

            legOfMove[m] = legs.Count - 1;
        }

        // Pieces: each leg's lane, and a connector to the next.
        var distance = 0.0;
        for (var i = 0; i < legs.Count; i++)
        {
            var leg = legs[i];
            leg.LaneStart = distance;
            pieces.Add(new Piece(leg.Path, leg.Edge, distance));
            distance += leg.Path.Length;
            if (i + 1 < legs.Count)
            {
                var next = legs[i + 1];
                Polyline path;
                var edge = -1;
                if (leg.Edge >= 0 && next.Edge >= 0 && network.TryGetConnector(leg.Edge, next.Edge, out var connector))
                {
                    path = connector.Path;
                    edge = connector.Index;
                }
                else
                {
                    path = LaneNetwork.Curve(leg.Path.End, leg.Path.DirectionAt(leg.Path.Length), next.Path.Start, next.Path.DirectionAt(0));
                }

                leg.ConnectorAfter = path.Length;
                pieces.Add(new Piece(path, edge, distance));
                distance += path.Length;
            }
        }

        // Knots: where each move starts and ends, in time and along the path.
        var times = new List<double>();
        var distances = new List<double>();
        var time = (double)vehicle.Start.Seconds;
        for (var m = 0; m < vehicle.Moves.Count; m++)
        {
            var move = vehicle.Moves[m];
            var l = legOfMove[m];
            var from = Along(legs, l, move.From);
            var to = Along(legs, l, move.To);
            moves.Add(new RouteMove(time, time + move.Seconds, from, to, move.Motion, move.DoorsOpen));
            if (times.Count == 0 || time > times[^1] + 1e-6)
            {
                times.Add(time);
                distances.Add(from);
            }

            time += move.Seconds;
            times.Add(time);
            distances.Add(Math.Max(to, distances[^1]));
        }

        knotTime = times.ToArray();
        knotDistance = distances.ToArray();
        tangent = Tangents(knotTime, knotDistance);

        // Stops to pull in for: standing moves other than queuing, on the side of the nearest store door.
        foreach (var move in moves.Where(m => m.To <= m.From + 0.01 && m.Motion is VehicleMotion.Stopped or VehicleMotion.Unloading))
        {
            if (stops.Count > 0 && Math.Abs(stops[^1].Distance - move.From) < 0.5)
            {
                continue;
            }

            var (position, direction) = PoseAt(move.From, 0);
            var side = 1f;
            if (doors.Count > 0)
            {
                var door = doors.OrderBy(d => d.DistanceSquaredTo(position)).First();
                if (door.DistanceTo(position) < 40)
                {
                    side = (door - position).Dot(new Vector2(-direction.Y, direction.X)) >= 0 ? 1 : -1;
                }
            }

            stops.Add((move.From, side));
        }
    }

    private static Leg MakeLeg(RoadMap map, LaneNetwork network, StreetRules streets, int segment, bool reverse, int lane)
    {
        var full = (float)map.SegmentLength(segment);
        if (network.TryGetLane(segment, reverse, lane, out var edge))
        {
            return new Leg(segment, reverse, edge.Path, edge.Index, edge.TrimStart, edge.TrimEnd, edge.FullLength);
        }

        // A road the world doesn't build: its centre line moved to the lane, untrimmed.
        var record = map.Segment(segment);
        var profile = RoadProfile.Of(record, streets);
        var laneWidth = (float)streets.Roads[record.RoadType].LaneWidth;
        var points = map.CentreLine(segment).ToArray().Select(Polygons.From).ToArray();
        if (reverse)
        {
            Array.Reverse(points);
        }

        var offset = profile.CarriageHalf - ((Math.Min(lane, record.LanesPerDirection - 1) + 0.5f) * laneWidth);
        return new Leg(segment, reverse, new Polyline(Polyline.Offset(points, offset)), -1, 0, 0, full);
    }

    // A feed fraction on a leg's segment as a distance along the path: on the lane between the trims, and on the
    // connectors either side (scaled to fit) within a junction.
    private static double Along(List<Leg> legs, int l, double fraction)
    {
        var leg = legs[l];
        var u = (leg.Reverse ? 1 - fraction : fraction) * leg.Full;
        var inner = leg.Full - leg.TrimStart - leg.TrimEnd;
        if (u < leg.TrimStart)
        {
            if (l == 0)
            {
                return leg.LaneStart;
            }

            var before = legs[l - 1];
            var share = (leg.TrimStart - u) / (before.TrimEnd + leg.TrimStart);
            return leg.LaneStart - (before.ConnectorAfter * share);
        }

        if (u > leg.Full - leg.TrimEnd)
        {
            var past = u - (leg.Full - leg.TrimEnd);
            if (l + 1 == legs.Count)
            {
                return leg.LaneStart + leg.Path.Length;
            }

            var share = past / (leg.TrimEnd + legs[l + 1].TrimStart);
            return leg.LaneStart + leg.Path.Length + (leg.ConnectorAfter * share);
        }

        return leg.LaneStart + ((u - leg.TrimStart) * (inner > 0.01 ? leg.Path.Length / inner : 1));
    }

    // Fritsch–Butland tangents: a cubic through the knots that never runs backwards and stands still where a move does.
    private static double[] Tangents(double[] t, double[] d)
    {
        var n = t.Length;
        var m = new double[n];
        if (n < 2)
        {
            return m;
        }

        var slope = new double[n - 1];
        for (var k = 0; k + 1 < n; k++)
        {
            slope[k] = (d[k + 1] - d[k]) / (t[k + 1] - t[k]);
        }

        m[0] = slope[0];
        m[n - 1] = slope[n - 2];
        for (var k = 1; k + 1 < n; k++)
        {
            var a = slope[k - 1];
            var b = slope[k];
            if (a <= 1e-9 || b <= 1e-9)
            {
                m[k] = 0;
                continue;
            }

            var h0 = t[k] - t[k - 1];
            var h1 = t[k + 1] - t[k];
            m[k] = 3 * (h0 + h1) / ((((2 * h1) + h0) / a) + ((h1 + (2 * h0)) / b));
        }

        // Moves that stand still start and end at rest.
        for (var k = 0; k + 1 < n; k++)
        {
            if (slope[k] <= 1e-9)
            {
                m[k] = 0;
                m[k + 1] = 0;
            }
        }

        return m;
    }

    private int Knot(double time)
    {
        var low = 0;
        var high = knotTime.Length - 2;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            if (knotTime[mid] <= time)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        return low;
    }

    private Piece PieceAt(double distance)
    {
        for (var i = pieces.Count - 1; i > 0; i--)
        {
            if (distance >= pieces[i].Start)
            {
                return pieces[i];
            }
        }

        return pieces[0];
    }

    private sealed record Piece(Polyline Path, int Edge, double Start);

    private sealed class Leg(int segment, bool reverse, Polyline path, int edge, float trimStart, float trimEnd, float full)
    {
        public int Segment { get; } = segment;

        public bool Reverse { get; } = reverse;

        public Polyline Path { get; } = path;

        public int Edge { get; } = edge;

        public float TrimStart { get; } = trimStart;

        public float TrimEnd { get; } = trimEnd;

        public float Full { get; } = full;

        public double LaneStart { get; set; }

        public float ConnectorAfter { get; set; }
    }
}
