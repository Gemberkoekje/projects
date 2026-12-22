using GemberMarket.Core.Map;

namespace GemberMarket.StreetLife;

/// <summary>Builds the lanes and turns of a <see cref="StreetNetwork"/>; <see cref="FootwayBuilder"/> adds the pavements.</summary>
internal sealed class NetworkBuilder
{
    // Nodes closer together than this are one junction.
    private const float OnePlace = 14;

    // Lanes are drawn at most this far back from a junction, and never over more than this share of the road.
    private const float MostTrim = 45;
    private const float MostShare = 0.44f;

    // People walk over the road this far back from the corner, and vehicles wait this far before that.
    private const float CrossingBack = 1.4f;
    private const float StopBack = 2.9f;

    // A turn sharper than this, in radians, is a turn and not straight on; and one sharper than that is one nobody
    // makes who can go another way.
    private const float RealTurn = 0.6f;
    private const float TooSharp = 2.45f;

    private const float CarHalf = 0.95f;
    private const float BicycleHalf = 0.45f;

    // The corners of a car reach further than its middle line.
    private const float CornersOut = 1;

    // Two cars that pass each other need this much from middle to middle.
    private const float PassingSpace = 2.1f;

    // Two turns are looked at up to this far past the junction: their roads may lie close together there.
    private const float PastJunction = 14;

    private readonly RoadMap map;
    private readonly int[] segments;
    private readonly Dictionary<int, StreetShape> shapes;
    private readonly Func<Vector2, float, bool> isFree;
    private readonly List<Way> ways = [];
    private readonly List<Junction> junctions = [];
    private readonly Dictionary<int, WayLine> lines = [];

    // The lanes and bike lanes that leave a junction by an arm.
    private readonly Dictionary<(int Junction, int Arm), List<Way>> leaving = [];

    public NetworkBuilder(RoadMap map, int[] segments, Func<int, StreetShape> shapeOf, Func<Vector2, float, bool> isFree)
    {
        this.map = map;
        this.segments = segments;
        this.isFree = isFree;
        shapes = segments.ToDictionary(s => s, shapeOf);
        foreach (var s in segments)
        {
            lines[s] = new WayLine(map.CentreLine(s).ToArray().Select(p => new Vector2((float)p.X, (float)p.Y)));
        }
    }

    public StreetNetwork Build()
    {
        // Where roads meet at a sharp angle, a turn from one to another may pass where a third waits: that one waits
        // further back then, which makes its own turns longer.
        for (var i = 0; i < 4; i++)
        {
            junctions.Clear();
            ways.Clear();
            leaving.Clear();
            FindJunctions();
            foreach (var segment in segments.Where(s => shapes[s].Driven && !IsInside(s)))
            {
                AddLanes(segment);
            }

            junctions.ForEach(AddTurns);
            if (junctions.Count(MoveStopLines) == 0)
            {
                break;
            }
        }

        // Every junction by itself, so they can be looked at side by side.
        Parallel.ForEach(junctions, FindConflicts);

        var roads = new RoadSurfaces();
        foreach (var segment in segments)
        {
            roads.Add(lines[segment], shapes[segment].OuterHalf);
        }

        var driven = new RoadSurfaces();
        foreach (var turn in ways.Where(w => w.Kind is WayKind.Turn or WayKind.BikeTurn))
        {
            driven.Add(turn.Line, Half(turn) + 0.35f);
        }

        new FootwayBuilder(junctions, ways, roads, driven, isFree).Build();
        foreach (var way in ways)
        {
            foreach (var next in way.next)
            {
                next.previous.Add(way);
                next.IsChoice |= next.Arms.Out >= 0 && way.next.Select(w => w.Arms.Out).Distinct().Count() > 1;
            }
        }

        return new StreetNetwork(map, ways, junctions);
    }

    private readonly Dictionary<int, int> junctionOf = [];

    // How far back vehicles have to wait at least, by segment and end; the lanes the other way start there too, so that
    // whoever comes out of the junction is still on it as long as somebody can cross their path.
    private readonly Dictionary<(int Segment, bool AtStart), float> waitAt = [];

    private Vector2 At(int node) => new((float)map.NodePosition(node).X, (float)map.NodePosition(node).Y);

    // Whether a segment lies inside one junction.
    private bool IsInside(int segment) =>
        lines[segment].Length < OnePlace && junctionOf[map.SegmentFrom(segment)] == junctionOf[map.SegmentTo(segment)];

    private void FindJunctions()
    {
        var nodes = segments.SelectMany(s => new[] { map.SegmentFrom(s), map.SegmentTo(s) }).Distinct().Order().ToList();
        var places = nodes.ToDictionary(n => n, n => new List<int> { n });
        foreach (var s in segments.Where(s => lines[s].Length < OnePlace).OrderBy(s => lines[s].Length))
        {
            // The nearest first, and never a whole row of them.
            var a = places[map.SegmentFrom(s)];
            var b = places[map.SegmentTo(s)];
            if (a != b && a.TrueForAll(n => b.TrueForAll(o => Vector2.Distance(At(n), At(o)) < OnePlace)))
            {
                a.AddRange(b);
                b.ForEach(n => places[n] = a);
            }
        }

        foreach (var members in nodes.Select(n => places[n]).Distinct())
        {
            var middle = Vector2.Zero;
            foreach (var node in members)
            {
                middle += At(node);
                junctionOf[node] = junctions.Count;
            }

            junctions.Add(new Junction(junctions.Count, members, middle / members.Count));
        }

        foreach (var junction in junctions)
        {
            FindArms(junction);
        }
    }

    private void FindArms(Junction junction)
    {
        var ends = new List<(int Segment, bool AtStart, WayLine Line)>();
        foreach (var s in segments.Where(s => !IsInside(s)))
        {
            if (junctionOf[map.SegmentFrom(s)] == junction.Index)
            {
                ends.Add((s, true, lines[s]));
            }

            if (junctionOf[map.SegmentTo(s)] == junction.Index)
            {
                ends.Add((s, false, new WayLine(lines[s].Points.Reverse())));
            }
        }

        foreach (var (segment, atStart, line) in ends)
        {
            var shape = shapes[segment];
            var others = ends.Where(e => e.Segment != segment || e.AtStart != atStart).Select(e => (new WayLine(e.Line.Slice(0, Math.Min(e.Line.Length, 40))), shapes[e.Segment].OuterHalf)).ToList();
            var most = Math.Min(MostTrim, line.Length * MostShare);
            var walked = shape.Walked && shape.PavementHalf > shape.OuterHalf + 1.2f;
            var trim = 0f;
            while (trim < most && others.Count > 0 && !IsClear(line, trim, shape.OuterHalf + (walked ? 0.9f : 0), others))
            {
                trim += 0.5f;
            }

            var crossing = walked && ends.Count > 2 ? CrossingBack : 0.5f;
            if (walked)
            {
                trim = Math.Max(trim, ends.Where(e => e.Segment != segment || e.AtStart != atStart).Select(e => InnerCorner(line, shape, e.Line, shapes[e.Segment])).Append(0).Max());
            }

            var stop = ends.Count == 1 ? 0 : walked && ends.Count > 2 ? StopBack : 0.6f;
            var out2 = line.PointAt(Math.Min(7, line.Length)) - line.PointAt(0);
            junction.arms.Add(new Arm(
                segment,
                atStart,
                line,
                shape,
                MathF.Atan2(out2.Y, out2.X),
                Math.Min(trim, most),
                Math.Min(Math.Max(trim + stop, waitAt.GetValueOrDefault((segment, atStart))), line.Length * 0.47f),
                Math.Min(Math.Max(trim + stop, waitAt.GetValueOrDefault((segment, atStart))), line.Length * 0.46f),
                Math.Min(trim + crossing, line.Length * 0.44f)));
        }

        junction.arms.Sort((a, b) => a.Angle != b.Angle ? a.Angle.CompareTo(b.Angle) : a.Segment.CompareTo(b.Segment));
    }

    // How far from the junction the pavements in a wide bend meet, on its inside.
    private static float InnerCorner(WayLine line, StreetShape shape, WayLine other, StreetShape otherShape)
    {
        var angle = Math.Abs(Turn(line.DirectionAt(0), other.DirectionAt(0)));
        const float middle = 1.7f;
        return angle is > 1.7f and < 3.0f
            ? (otherShape.OuterHalf + middle + ((shape.OuterHalf + middle) * MathF.Cos(angle))) / MathF.Sin(angle)
            : 0;
    }

    // Whether vehicles have to wait further back somewhere than they do now, for the turns that pass there.
    private bool MoveStopLines(Junction junction)
    {
        var moved = false;
        foreach (var arrivals in junction.arriving.GroupBy(w => w.Arms.In))
        {
            var arm = junction.arms[arrivals.Key];
            var furthest = 0f;
            foreach (var turn in junction.arriving.Where(w => w.Arms.In != arrivals.Key).SelectMany(w => w.next))
            {
                for (var at = 0f; at <= turn.Length; at += 0.7f)
                {
                    var point = turn.Line.PointAt(at);
                    foreach (var lane in arrivals)
                    {
                        var (along, away) = lane.Line.Project(point);
                        if (away < Half(turn) + (lane.Kind == WayKind.BikeLane ? BicycleHalf : CarHalf) + 0.9f)
                        {
                            furthest = Math.Max(furthest, lane.Length - along);
                        }
                    }
                }
            }

            if (furthest > 0.3f && arm.StopLine < arm.Line.Length * 0.46f)
            {
                waitAt[(arm.Segment, arm.AtStart)] = arm.StopLine + furthest + 0.5f;
                moved = true;
            }
        }

        return moved;
    }

    // Whether a road is clear of the other roads at a distance from the junction: both its edges, and also its middle
    // where another runs off to the same side, because a narrow one can lie between the edges there.
    private static bool IsClear(WayLine line, float at, float half, List<(WayLine Line, float Half)> others)
    {
        var middle = line.PointAt(at);
        var across = WayLine.Right(line.DirectionAt(at)) * half;
        var direction = line.DirectionAt(0);
        return others.All(o =>
            o.Line.Project(middle + across).Away > o.Half + 0.7f
            && o.Line.Project(middle - across).Away > o.Half + 0.7f
            && (Vector2.Dot(direction, o.Line.DirectionAt(0)) <= 0 || o.Line.Project(middle).Away > o.Half + 0.7f));
    }

    private static int Rank(RoadType type) => type switch
    {
        RoadType.Motorway => 3,
        RoadType.MainRoad => 2,
        RoadType.CityStreet => 1,
        _ => 0,
    };

    private Way Add(Func<int, Way> make)
    {
        var way = make(ways.Count);
        ways.Add(way);
        return way;
    }

    private void AddLanes(int segment)
    {
        var record = map.Segment(segment);
        var shape = shapes[segment];
        var sides = new List<Way>[2];
        foreach (var reverse in record.OneWay ? new[] { false } : [false, true])
        {
            var here = sides[reverse ? 1 : 0] = [];
            var from = junctions[junctionOf[reverse ? map.SegmentTo(segment) : map.SegmentFrom(segment)]];
            var to = junctions[junctionOf[reverse ? map.SegmentFrom(segment) : map.SegmentTo(segment)]];
            var fromArm = from.arms.FindIndex(a => a.Segment == segment && a.AtStart != reverse);
            var toArm = to.arms.FindIndex(a => a.Segment == segment && a.AtStart == reverse);
            var line = from.arms[fromArm].Line;
            var middle = line.Slice(from.arms[fromArm].LeaveAt, line.Length - to.arms[toArm].StopLine);
            WayLine Beside(float right) => new(WayLine.Rounded(WayLine.Beside(middle, right), 8, 0.4f));

            for (var lane = 0; lane < record.LanesPerDirection; lane++)
            {
                var number = lane;
                here.Add(Add(i => new Way(i, WayKind.Lane, Beside(shape.CarriageHalf - ((number + 0.5f) * shape.LaneWidth)), shape.MaximumSpeed / 3.6f)
                {
                    Segment = segment,
                    Reverse = reverse,
                    Lane = number,
                    Junction = to.Index,
                    Arms = (toArm, -1),
                    Rank = Rank(record.RoadType),
                    BikeSide = (shape.LaneWidth / 2) - 0.55f,
                }));
            }

            if (shape.OuterHalf > shape.CarriageHalf + 0.5f)
            {
                here.Add(Add(i => new Way(i, WayKind.BikeLane, Beside((shape.CarriageHalf + shape.OuterHalf) / 2), shape.MaximumSpeed / 3.6f)
                {
                    Segment = segment,
                    Reverse = reverse,
                    Junction = to.Index,
                    Arms = (toArm, -1),
                    Rank = Rank(record.RoadType),
                }));
            }

            to.arriving.AddRange(here);
            leaving[(from.Index, fromArm)] = here;
        }

        if (record is { OneWay: false, LanesPerDirection: 1 })
        {
            sides[0][0].Opposite = sides[1][0].Index;
            sides[1][0].Opposite = sides[0][0].Index;
        }
    }

    // --- Across the junctions.
    private void AddTurns(Junction junction)
    {
        foreach (var from in junction.arriving)
        {
            var options = new List<(Way To, int Arm, float Bend)>();
            for (var arm = 0; arm < junction.arms.Count; arm++)
            {
                if (arm == from.Arms.In || !leaving.TryGetValue((junction.Index, arm), out var ways2))
                {
                    continue;
                }

                var bend = Turn(from.Line.DirectionAt(from.Length), ways2[0].Line.DirectionAt(0));
                options.AddRange(ways2.Select(w => (w, arm, bend)));
            }

            if (options.Exists(o => Math.Abs(o.Bend) < TooSharp && o.To.Kind == WayKind.Lane))
            {
                options.RemoveAll(o => Math.Abs(o.Bend) >= TooSharp);
            }

            var isBikeLane = from.Kind == WayKind.BikeLane;
            var lanes = junction.arriving.Count(w => w.Kind == WayKind.Lane && w.Arms.In == from.Arms.In);
            var cars = isBikeLane ? [] : options.Where(o => o.To.Kind == WayKind.Lane).ToList();
            var chosen = cars.Where(o => Fits(from, lanes, o, cars, junction.arms.Count)).ToList();
            if (chosen.Count == 0)
            {
                chosen = cars.Where(o => o.To.Lane == 0).ToList();
            }

            foreach (var (to, arm, bend) in chosen)
            {
                AddTurn(junction, from, to, arm, bend, WayKind.Turn);
            }

            if (isBikeLane || (from.Lane == 0 && from.Rank < 3))
            {
                // Cyclists go from the edge of one road to the edge of the next; from lane to lane the cars' turn will do.
                foreach (var group in options.Where(o => o.To.Rank < 3).GroupBy(o => o.Arm))
                {
                    var (to, arm, bend) = group.FirstOrDefault(o => o.To.Kind == WayKind.BikeLane, group.First(o => o.To.Lane == 0));
                    if (!from.next.Any(t => t.next[0] == to))
                    {
                        AddTurn(junction, from, to, arm, bend, WayKind.BikeTurn);
                    }
                }
            }
        }
    }

    // On a road with more lanes, right turns leave from the kerb side and left turns from the middle.
    private static bool Fits(Way from, int lanes, (Way To, int Arm, float Bend) option, List<(Way To, int Arm, float Bend)> all, int arms)
    {
        var lanesThere = all.Count(o => o.Arm == option.Arm);
        if (arms == 2 || Math.Abs(option.Bend) <= RealTurn)
        {
            return option.To.Lane == Math.Min(from.Lane, lanesThere - 1) || (from.Lane == lanes - 1 && option.To.Lane > from.Lane);
        }

        return option.Bend > 0
            ? from.Lane == 0 && option.To.Lane == 0
            : from.Lane == lanes - 1 && option.To.Lane == lanesThere - 1;
    }

    private void AddTurn(Junction junction, Way from, Way to, int arm, float bend, WayKind kind)
    {
        var swing = kind == WayKind.Turn && Math.Abs(bend) > RealTurn && junction.arriving.Count(w => w.Kind == WayKind.Lane && w.Arms.In == from.Arms.In) == 1 ? SwingOut(from, to) : 0;
        var line = new WayLine(TurnLine(from, to, bend, (kind == WayKind.Turn ? CarHalf : BicycleHalf) - swing));
        var turn = Add(i => new Way(i, kind, line, Math.Min(from.MaximumSpeed, to.MaximumSpeed))
        {
            Junction = junction.Index,
            Arms = (from.Arms.In, arm),
            Rank = from.Rank,
            Bend = bend,
            Swing = -Math.Sign(bend) * swing,
            BikeSide = kind == WayKind.BikeTurn ? 0 : bend > RealTurn ? -0.15f : Math.Min(from.BikeSide, to.BikeSide),
        });
        turn.next.Add(to);
        from.next.Add(turn);
        for (var a = 0; a < junction.arms.Count && junction.arms.Count > 2; a++)
        {
            // Mostly of the roads it comes from and goes to; where roads meet at a sharp angle also of another.
            var crossed = junction.arms[a];
            if (crossed.Walked && LastNear(line, crossed) is var last and >= 0)
            {
                turn.crossedAt.Add((a, last));
            }
        }
    }

    // How far along a turn a car's middle last is where people cross a road; -1 when it doesn't come there.
    private static float LastNear(WayLine turn, Arm arm)
    {
        var middle = arm.Line.PointAt(arm.CrossingAt);
        var across = WayLine.Right(arm.Line.DirectionAt(arm.CrossingAt)) * arm.Shape.OuterHalf;
        var crossing = new WayLine([middle - across, middle + across]);
        for (var at = turn.Length; at >= 0; at -= 0.5f)
        {
            if (crossing.Project(turn.PointAt(at)).Away < CarHalf + 0.9f)
            {
                return at;
            }
        }

        return -1;
    }

    // The widest arc round the corner that keeps clear of its kerb, which is sharp.
    private Vector2[] TurnLine(Way from, Way to, float bend, float half)
    {
        var start = from.Line.PointAt(from.Length);
        var into = from.Line.DirectionAt(from.Length);
        var end = to.Line.PointAt(0);
        var out2 = to.Line.DirectionAt(0);
        var plain = WayLine.Curve(start, into, end, out2);
        var sharp = (into.X * out2.Y) - (into.Y * out2.X);
        if (Math.Abs(sharp) < 0.12f)
        {
            return plain;
        }

        // Across, towards the inside of the bend.
        var side = Math.Sign(bend);
        var acrossIn = WayLine.Right(into) * side;
        var acrossOut = WayLine.Right(out2) * side;
        Vector2 Meet(float inwardsIn, float inwardsOut)
        {
            var p = start + (acrossIn * inwardsIn);
            var gap = end + (acrossOut * inwardsOut) - p;
            return p + (into * (((gap.X * out2.Y) - (gap.Y * out2.X)) / sharp));
        }

        var corner = Meet(ToKerb(from, side), ToKerb(to, side));
        var meeting = Meet(0, 0);
        for (var leg = Math.Min(Vector2.Dot(meeting - start, into), Vector2.Dot(end - meeting, out2)); leg > 1.5f; leg -= 0.25f)
        {
            var arc = WayLine.Curve(meeting - (into * leg), into, meeting + (out2 * leg), out2);
            if (new WayLine(arc).Project(corner).Away >= half + 0.2f)
            {
                return [start, .. arc, end];
            }
        }

        return plain;
    }

    // How far a car swings out for a sharp corner: as far as leaves room for one that does the same the other way.
    private float SwingOut(Way from, Way to) =>
        Math.Clamp((Math.Min(shapes[from.Segment].LaneWidth, shapes[to.Segment].LaneWidth) - PassingSpace) / 2, 0, 0.45f);

    // How far the kerb is from a lane, to its right (1) or its left (-1).
    private float ToKerb(Way lane, int side)
    {
        var shape = shapes[lane.Segment];
        var beside = lane.Kind == WayKind.BikeLane
            ? (shape.CarriageHalf + shape.OuterHalf) / 2
            : shape.CarriageHalf - ((lane.Lane + 0.5f) * shape.LaneWidth);
        return shape.OuterHalf - (side * beside);
    }

    private static void FindConflicts(Junction junction)
    {
        var turns = junction.arriving.SelectMany(w => w.next.Select(t => (From: w, Turn: t))).ToList();
        for (var i = 0; i < turns.Count; i++)
        {
            for (var j = i + 1; j < turns.Count; j++)
            {
                var (fromA, a) = turns[i];
                var (fromB, b) = turns[j];
                if (fromA == fromB)
                {
                    // One behind the other, until their ways part.
                    var apart = Apart(a, b);
                    a.siblings.Add((b, apart));
                    b.siblings.Add((a, apart));
                    continue;
                }

                if (!Meet(fromA, a, fromB, b, out var clearA, out var clearB))
                {
                    continue;
                }

                a.conflicts.Add(new Conflict(b, clearB + CornersOut, clearA + CornersOut, GoesFirst(fromB, b, fromA, a)));
                b.conflicts.Add(new Conflict(a, clearA + CornersOut, clearB + CornersOut, GoesFirst(fromA, a, fromB, b)));
            }
        }

        foreach (var (_, turn) in turns)
        {
            turn.ClearFrom = turn.conflicts.Select(c => c.MineTo).Append(turn.Length + 0.3f).Max();
        }
    }

    // How far along two turns from the same lane the last place is where there is no room beside each other.
    private static float Apart(Way a, Way b)
    {
        var room = Half(a) + Half(b) + 0.2f;
        var at = Math.Min(a.Length, b.Length);
        while (at > 0 && b.Line.Project(a.Line.PointAt(at)).Away > room)
        {
            at -= 0.7f;
        }

        return at + CornersOut;
    }

    // Whether two turns come too close, and how far along each the last such place is.
    private static bool Meet(Way fromA, Way a, Way fromB, Way b, out float clearA, out float clearB)
    {
        // Side by side from the same road, only turns that cross are in each other's way.
        var together = fromA.Arms.In == fromB.Arms.In;
        var room = Half(a) + Half(b) + (together ? -0.1f : 0.8f);
        clearA = clearB = -1;
        const float step = 0.7f;
        var sameTarget = a.next[0] == b.next[0];
        for (var s = 0f; s <= a.Length + Past(a); s += step)
        {
            var p = PointAt(a, s);
            for (var i = 0; i * step <= b.Length + Past(b); i++)
            {
                var t = i * step;
                if ((s > a.Length && t > b.Length) || (sameTarget && (s > a.Length || t > b.Length)))
                {
                    // Behind each other on the next lane, or each on its own.
                    break;
                }

                var away = Vector2.Distance(p, PointAt(b, t));
                if (away < room)
                {
                    clearA = Math.Max(clearA, s + step);
                    clearB = Math.Max(clearB, t + step);
                }
                else
                {
                    // From here it can't be close again any sooner.
                    i += (int)((away - room) / step);
                }
            }
        }

        return clearA >= 0;
    }

    private static float Past(Way turn) => Math.Min(PastJunction, turn.next[0].Length);

    private static Vector2 PointAt(Way turn, float along) =>
        along <= turn.Length ? turn.Line.PointAt(along) : turn.next[0].Line.PointAt(along - turn.Length);

    private static float Half(Way way) => way.Kind == WayKind.BikeTurn ? BicycleHalf : CarHalf;

    // Whether traffic on one turn goes before that on another: the busier road; straight on before a turn over the same
    // road's bike lane or against oncoming traffic; and else whoever comes from the right.
    private static bool GoesFirst(Way fromOne, Way one, Way fromOther, Way other)
    {
        if (fromOne.Arms.In == fromOther.Arms.In)
        {
            return Math.Abs(one.Bend) < Math.Abs(other.Bend) - 0.2f;
        }

        if (one.Rank != other.Rank)
        {
            return one.Rank > other.Rank;
        }

        var directionOne = fromOne.Line.DirectionAt(fromOne.Length);
        var directionOther = fromOther.Line.DirectionAt(fromOther.Length);
        if (Vector2.Dot(directionOne, directionOther) < -0.5f)
        {
            return one.Bend > -RealTurn && other.Bend < -RealTurn;
        }

        return Vector2.Dot(directionOne, WayLine.Right(directionOther)) < -0.3f;
    }

    private static float Turn(Vector2 from, Vector2 to) => MathF.Atan2((from.X * to.Y) - (from.Y * to.X), Vector2.Dot(from, to));
}
