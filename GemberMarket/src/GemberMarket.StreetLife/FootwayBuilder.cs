namespace GemberMarket.StreetLife;

/// <summary>
/// Adds the ways people walk: along both sides of every walked road, round the corners and over the road at the
/// junctions. People keep to the right, so each way is walked in one direction. A pavement winds round the lamp posts,
/// trees and parked bicycles on it.
/// </summary>
internal sealed class FootwayBuilder(IReadOnlyList<Junction> junctions, List<Way> ways, RoadSurfaces roads, RoadSurfaces driven, Func<Vector2, float, bool> isFree)
{
    private const float WalkingSpeed = 2;

    // Half the room between people who walk in opposite directions.
    private const float KeepRight = 0.42f;

    // The room a person needs round them, and how finely the pavement is searched for a way through.
    private const float Room = 0.36f;
    private const float Step = 0.5f;
    private const float Across = 0.25f;

    // Where the roads leave little room, the end of a pavement may lie this far onto one.
    private const float OntoRoad = 0.3f;

    // People wait this far from the edge of the road.
    internal const float WaitBack = 0.8f;

    // Where ways join, by junction, arm, side of the road (+1 to the right, looking outwards) and whether one leaves the junction there.
    private readonly record struct Spot(int Junction, int Arm, int Side, bool Out);

    // One direction along one side of a road.
    private readonly record struct Pavement(List<Vector2> Points, Spot Start, Spot End, int Segment, bool Reverse);

    private readonly Dictionary<Spot, List<Way>> from = [];
    private readonly List<(Way Way, Spot To)> to = [];

    // Where the pavements of two roads meet in one point: that point, and the spot of the next road that goes on there.
    private readonly Dictionary<Spot, Vector2> shared = [];
    private readonly Dictionary<Spot, Spot> goesOnAt = [];

    public void Build()
    {
        foreach (var junction in junctions)
        {
            for (var a = 0; a < junction.arms.Count; a++)
            {
                Join(junction, a, (a + 1) % junction.arms.Count);
            }
        }

        // Finding a way past everything that stands on a pavement takes the time, and each can be done by itself.
        var pavements = junctions.SelectMany(j => Enumerable.Range(0, j.arms.Count).Where(a => j.arms[a] is { Walked: true, AtStart: true }).Select(a => (Junction: j, Arm: a))).ToList();
        foreach (var way in pavements.AsParallel().AsOrdered().Select(p => Pavements(p.Junction, p.Arm).ToList()).ToList().SelectMany(p => p))
        {
            Add(WayKind.Pavement, way.Points, way.Start, way.End, way.Segment, way.Reverse);
        }

        foreach (var junction in junctions)
        {
            for (var a = 0; a < junction.arms.Count; a++)
            {
                if (junction.arms[a].Walked)
                {
                    AddCorner(junction, a, (a + 1) % junction.arms.Count);
                    AddWayBack(junction, a);
                    if (junction.arms.Count > 2)
                    {
                        AddCrossings(junction, a);
                    }
                }
            }
        }

        foreach (var (way, spot) in to)
        {
            // Not straight back over the road, and not back the way one came when there is another way on.
            var options = from.GetValueOrDefault(spot, []).Concat(goesOnAt.TryGetValue(spot, out var there) ? from.GetValueOrDefault(there, []) : []).Where(w => way.Kind != WayKind.Crossing || w.Kind != WayKind.Crossing).ToList();
            way.next.AddRange(options);
        }

        // A way that leads nowhere is no way.
        for (var found = true; found;)
        {
            found = false;
            foreach (var (way, _) in to.Where(t => t.Way.next.Count > 0))
            {
                found |= way.next.RemoveAll(w => w.next.Count == 0) > 0;
            }
        }
    }

    // How far from the centre line people walk at a junction, for one side and direction.
    private static float Beside(Arm arm, int side, bool isOut)
    {
        var middle = arm.Shape.OuterHalf + Math.Clamp((arm.Shape.PavementHalf - arm.Shape.OuterHalf) / 2, 1.1f, 2.1f);
        return middle + (side > 0 == isOut ? KeepRight : -KeepRight);
    }

    private static Vector2 At(Arm arm, int side, float beside, float distance) =>
        arm.Line.PointAt(distance) + (WayLine.Right(arm.Line.DirectionAt(distance)) * (side * beside));

    private Vector2 At(Spot spot)
    {
        if (shared.TryGetValue(spot, out var at))
        {
            return at;
        }

        var arm = junctions[spot.Junction].arms[spot.Arm];
        return At(arm, spot.Side, Beside(arm, spot.Side, spot.Out), arm.CrossingAt);
    }

    private void Add(WayKind kind, IEnumerable<Vector2> points, Spot start, Spot end, int segment = -1, bool reverse = false, (float, float) road = default)
    {
        if (roads.Depth(At(start)) > OntoRoad || roads.Depth(At(end)) > OntoRoad)
        {
            // Two roads run so close together here that there is no pavement between them.
            return;
        }

        var way = new Way(ways.Count, kind, new WayLine(points), WalkingSpeed)
        {
            Junction = end.Junction,
            Arms = (start.Arm, end.Arm),
            Segment = segment,
            Reverse = reverse,
            Road = road,
        };
        ways.Add(way);
        if (!from.TryGetValue(start, out var list))
        {
            from[start] = list = [];
        }

        list.Add(way);
        to.Add((way, end));
    }

    // Both directions along both sides of a road.
    private IEnumerable<Pavement> Pavements(Junction junction, int a)
    {
        var arm = junction.arms[a];
        var other = junctions.First(j => j.arms.Any(x => x.Segment == arm.Segment && !x.AtStart));
        var b = other.arms.FindIndex(x => x.Segment == arm.Segment && !x.AtStart);
        var far = other.arms[b];
        var length = arm.Line.Length - arm.CrossingAt - far.CrossingAt;
        if (length < 3)
        {
            yield break;
        }

        foreach (var side in new[] { 1, -1 })
        {
            // Seen from the far end the same pavement is on the other side.
            var starts = new[] { new Spot(junction.Index, a, side, true), new Spot(junction.Index, a, side, false) };
            var ends = new[] { new Spot(other.Index, b, -side, false), new Spot(other.Index, b, -side, true) };
            var steps = Math.Max(2, (int)(length / Step));
            var low = arm.Shape.OuterHalf + 0.6f;
            var free = Free(steps, low, arm.Shape.PavementHalf - 0.35f, i =>
            {
                var distance = arm.CrossingAt + (length * i / steps);
                return (arm.Line.PointAt(distance), WayLine.Right(arm.Line.DirectionAt(distance)) * side);
            });
            for (var way = 0; way < 2; way++)
            {
                var begin = Beside(arm, starts[way].Side, starts[way].Out);
                var finish = Beside(far, ends[way].Side, ends[way].Out);
                var beside = Thread(free, low, i => begin + ((finish - begin) * i / steps));
                if (beside.Length == 0)
                {
                    continue;
                }

                var line = new List<Vector2> { At(starts[way]) };
                var end = At(ends[way]);
                for (var i = 1; i < steps; i++)
                {
                    // On the inside of a bend the points beside the road run back on themselves: those are left out, and
                    // near the end also those past it. Further away a road may well lead off the other way at first.
                    var distance = arm.CrossingAt + (length * i / steps);
                    var point = At(arm, side, beside[i], distance);
                    var forward = arm.Line.DirectionAt(distance);
                    var near = length * (steps - i) / steps < 12;
                    if (Vector2.Dot(point - line[^1], forward) > 0.2f && (!near || Vector2.Dot(end - point, forward) > 0.2f))
                    {
                        line.Add(point);
                    }
                }

                line.Add(end);
                if (way == 1)
                {
                    line.Reverse();
                }

                yield return way == 0 ? new Pavement(line, starts[0], ends[0], arm.Segment, false) : new Pavement(line, ends[1], starts[1], arm.Segment, true);
            }
        }
    }

    // The two ways round the corner between a road and the next one clockwise, one for each direction.
    private static (Spot From, Spot To)[] Corners(Junction junction, int a, int b) =>
        a == b || !junction.arms[a].Walked || !junction.arms[b].Walked
            ? []
            : [(new Spot(junction.Index, a, 1, false), new Spot(junction.Index, b, -1, true)), (new Spot(junction.Index, b, -1, false), new Spot(junction.Index, a, 1, true))];

    private void Join(Junction junction, int a, int b)
    {
        foreach (var (start, end) in Corners(junction, a, b))
        {
            var p = At(start);
            var q = At(end);
            if (Vector2.Distance(p, q) < 0.7f)
            {
                shared[start] = shared[end] = (p + q) / 2;
                goesOnAt[start] = end;
            }
        }
    }

    // From the right-hand side of one road to the left-hand side of the next one clockwise, and back.
    private void AddCorner(Junction junction, int a, int b)
    {
        foreach (var (start, end) in Corners(junction, a, b).Where(c => !goesOnAt.ContainsKey(c.From)))
        {
            var p = At(start);
            var q = At(end);
            var into = -junction.arms[start.Arm].Line.DirectionAt(junction.arms[start.Arm].CrossingAt);
            var out2 = junction.arms[end.Arm].Line.DirectionAt(junction.arms[end.Arm].CrossingAt);
            var points = new List<Vector2> { p, q };
            var cross = (into.X * out2.Y) - (into.Y * out2.X);
            if (Math.Abs(cross) > 0.2f)
            {
                var gap = q - p;
                var along = ((gap.X * out2.Y) - (gap.Y * out2.X)) / cross;
                var meeting = p + (into * along);
                if (along is > 0.3f and < 30 && Vector2.Dot(q - meeting, out2) > 0.3f)
                {
                    points = [p, meeting, q];
                }
            }

            var line = new WayLine(WayLine.Rounded(points, 1.2f, 1));
            var steps = Math.Max(2, (int)(line.Length / 0.6f));
            (Vector2 Middle, Vector2 Across) Place(int i) => (line.PointAt(line.Length * i / steps), WayLine.Right(line.DirectionAt(line.Length * i / steps)));
            var beside = Thread(Free(steps, -1.25f, 1.25f, Place, driven), -1.25f, _ => 0);
            if (beside.Length > 0)
            {
                Add(WayKind.Corner, Enumerable.Range(1, steps - 1).Select(i => Place(i).Middle + (Place(i).Across * beside[i])).Prepend(p).Append(q), start, end);
            }
        }
    }

    // At the end of the pavement people turn round.
    private void AddWayBack(Junction junction, int a)
    {
        foreach (var side in new[] { 1, -1 })
        {
            var start = new Spot(junction.Index, a, side, false);
            var end = new Spot(junction.Index, a, side, true);
            var ahead = junction.arms[a].Line.DirectionAt(junction.arms[a].CrossingAt) * -0.3f;
            Add(WayKind.Corner, WayLine.Rounded([At(start), At(start) + ahead, At(end) + ahead, At(end)], 0.3f, 1), start, end);
        }
    }

    // Over a road, both ways, from and to where people arrive and where they leave.
    private void AddCrossings(Junction junction, int a)
    {
        var arm = junction.arms[a];
        foreach (var side in new[] { 1, -1 })
        {
            // Keeping right, the two directions cross half a metre either side of the middle.
            var shift = side * 0.55f;
            var kerb = At(arm, side, arm.Shape.OuterHalf + 0.1f, arm.CrossingAt + shift);
            var kerbThere = At(arm, -side, arm.Shape.OuterHalf + 0.1f, arm.CrossingAt + shift);
            foreach (var start in new[] { new Spot(junction.Index, a, side, false), new Spot(junction.Index, a, side, true) })
            {
                foreach (var end in new[] { new Spot(junction.Index, a, -side, false), new Spot(junction.Index, a, -side, true) })
                {
                    var first = Vector2.Distance(At(start), kerb);
                    Add(WayKind.Crossing, [At(start), kerb, kerbThere, At(end)], start, end, road: (first, first + Vector2.Distance(kerb, kerbThere)));
                }
            }
        }
    }

    // Which places across a pavement a person fits, step by step along it.
    private bool[,] Free(int steps, float low, float high, Func<int, (Vector2 Middle, Vector2 Across)> place, params RoadSurfaces[] alsoOff)
    {
        var count = Math.Max(1, (int)((high - low) / Across) + 1);
        var free = new bool[steps + 1, count];
        for (var i = 0; i <= steps; i++)
        {
            var (middle, across) = place(i);
            for (var k = 0; k < count; k++)
            {
                var at = middle + (across * (low + (k * Across)));
                free[i, k] = roads.Depth(at) <= 0 && Array.TrueForAll(alsoOff, r => r.Depth(at) <= 0) && isFree(at, Room);
            }
        }

        return free;
    }

    // The easiest way through: near the wanted distance from the road, without sharp swerves. Empty when there is none.
    private static float[] Thread(bool[,] free, float low, Func<int, float> wanted)
    {
        var steps = free.GetLength(0) - 1;
        var count = free.GetLength(1);
        var cost = new float[steps + 1, count];
        var via = new int[steps + 1, count];
        for (var i = 0; i <= steps; i++)
        {
            for (var k = 0; k < count; k++)
            {
                var off = low + (k * Across) - wanted(i);
                var pinned = i == 0 || i == steps;
                var here = !pinned && !free[i, k] ? float.PositiveInfinity : (pinned ? 60 : 0.2f) * off * off;
                var best = i == 0 ? 0 : float.PositiveInfinity;
                for (var before = Math.Max(0, k - 2); i > 0 && before <= Math.Min(count - 1, k + 2); before++)
                {
                    var swerve = (k - before) * Across;
                    var total = cost[i - 1, before] + (6 * swerve * swerve);
                    if (total < best)
                    {
                        best = total;
                        via[i, k] = before;
                    }
                }

                cost[i, k] = here + best;
            }
        }

        var at = Enumerable.Range(0, count).MinBy(k => cost[steps, k]);
        if (float.IsPositiveInfinity(cost[steps, at]))
        {
            return [];
        }

        var beside = new float[steps + 1];
        for (var i = steps; i >= 0; i--)
        {
            beside[i] = low + (at * Across);
            at = via[i, at];
        }

        // Taking the corners off the steps keeps within half a step of them.
        var smooth = (float[])beside.Clone();
        for (var i = 1; i < steps; i++)
        {
            smooth[i] = (beside[i - 1] + (2 * beside[i]) + beside[i + 1]) / 4;
        }

        return smooth;
    }
}
