using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// People on the living street's pavements (W3): a walking line down the middle of each pavement (over a
/// bridge, its footway), stopping short of the junctions like the kerbs and where the pavement meets water.
/// Walkers keep to their own side of the line, walk round a corner to the next pavement where one is near,
/// and turn round where none is or when they feel like it. They never step onto the carriageway.
/// </summary>
internal sealed class Pedestrians
{
    // Metres between the points of a walking line.
    private const float Spacing = 1.5f;

    private readonly List<WalkPath> paths = [];
    private readonly List<Walker> walkers = [];
    private readonly PedestrianRules rules;
    private readonly DecorColours colours;
    private readonly string seed;

    private Pedestrians(PedestrianRules rules, DecorColours colours, string seed)
    {
        this.rules = rules;
        this.colours = colours;
        this.seed = seed;
    }

    /// <summary>The people on the street now.</summary>
    public IReadOnlyList<Walker> Walkers => walkers;

    /// <summary>Lays the walking lines for the selected part of the map.</summary>
    public static Pedestrians Build(MapSelection selection, StreetRules streets, TrafficRules traffic, IReadOnlyList<BridgeSpan> bridges, string seed)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(streets);
        ArgumentNullException.ThrowIfNull(traffic);
        ArgumentNullException.ThrowIfNull(bridges);
        var people = new Pedestrians(traffic.Pedestrians, traffic.Colours, seed);
        foreach (var segment in selection.Segments)
        {
            people.AddPaths(selection, segment, streets, bridges);
        }

        people.Link(selection, streets);
        return people;
    }

    /// <summary>Puts everyone back where they start.</summary>
    public void Reset()
    {
        walkers.Clear();
        var random = StableRandom.For(seed, 0, "walkers");
        for (var p = 0; p < paths.Count; p++)
        {
            var path = paths[p];
            var count = (int)Math.Floor((path.Line.Length * path.PerMetre) + random.NextDouble());
            for (var i = 0; i < count; i++)
            {
                var walker = new Walker
                {
                    Path = p,
                    Along = random.Range(0, path.Line.Length),
                    Forward = random.Chance(0.5),
                    Across = random.Range(-1, 1),
                    Speed = random.Range(rules.Speed.Min, rules.Speed.Max),
                    Phase = random.Range(0, MathF.Tau),
                    Turn = random.Range(rules.Walk.Min, rules.Walk.Max),
                    Clothes = (random.Between(0, colours.Shirts.Count - 1), random.Between(0, colours.Trousers.Count - 1), random.Between(0, colours.Skins.Count - 1), random.Between(0, colours.Hairs.Count - 1)),
                };
                Place(walker);
                walkers.Add(walker);
            }
        }
    }

    /// <summary>Walks everyone on by a step.</summary>
    public void Step(float dt, StableRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        foreach (var walker in walkers)
        {
            var moved = walker.Speed * dt;
            walker.Phase = (walker.Phase + (moved / (float)rules.Stride * MathF.PI)) % MathF.Tau;
            walker.Walked += moved;
            if (walker.Path < 0)
            {
                var length = walker.CornerFrom.DistanceTo(walker.CornerTo);
                walker.Along += moved;
                if (walker.Along >= length)
                {
                    var (path, forward) = walker.Joins;
                    walker.Path = path;
                    walker.Forward = forward;
                    walker.Along = forward ? 0 : paths[path].Line.Length;
                }

                Place(walker);
                continue;
            }

            var line = paths[walker.Path];
            walker.Along += walker.Forward ? moved : -moved;
            if (walker.Walked > walker.Turn)
            {
                walker.Walked = 0;
                walker.Forward = !walker.Forward;
            }

            var atEnd = walker.Forward ? walker.Along >= line.Line.Length : walker.Along <= 0;
            if (atEnd)
            {
                walker.Along = Math.Clamp(walker.Along, 0, line.Line.Length);
                var links = walker.Forward ? line.AtEnd : line.AtStart;
                if (links.Count > 0)
                {
                    var (next, joinsAtStart) = links[random.Between(0, links.Count - 1)];
                    var target = paths[next];
                    walker.CornerFrom = Point(line, walker.Along, walker.Across, walker.Forward);
                    walker.CornerTo = Point(target, joinsAtStart ? 0 : target.Line.Length, walker.Across, joinsAtStart);
                    walker.Joins = (next, joinsAtStart);
                    walker.Path = -1;
                    walker.Along = 0;
                }
                else
                {
                    walker.Forward = !walker.Forward;
                }
            }

            Place(walker);
        }
    }

    private void Place(Walker walker)
    {
        if (walker.Path < 0)
        {
            var way = walker.CornerTo - walker.CornerFrom;
            var length = way.Length();
            var t = length > 0.01f ? Math.Clamp(walker.Along / length, 0, 1) : 1;
            walker.Position = walker.CornerFrom.Lerp(walker.CornerTo, t);
            if (length > 0.01f)
            {
                walker.Facing = way / length;
            }

            return;
        }

        var path = paths[walker.Path];
        walker.Position = Point(path, walker.Along, walker.Across, walker.Forward);
        var direction = path.Line.DirectionAt(walker.Along);
        walker.Facing = walker.Forward ? direction : -direction;
    }

    // A point on a walking line: people keep a little to their right, and spread across the band.
    private static Vector2 Point(WalkPath path, float along, float across, bool forward)
    {
        var direction = path.Line.DirectionAt(along);
        var right = new Vector2(-direction.Y, direction.X);
        var band = path.HalfBand[Math.Clamp((int)Math.Round(along / Spacing), 0, path.HalfBand.Length - 1)];
        var offset = Math.Clamp((across * 0.6f) + (forward ? 0.4f : -0.4f), -1, 1) * band;
        return path.Line.PointAt(along) + (right * offset);
    }

    private void AddPaths(MapSelection selection, SelectedSegment segment, StreetRules streets, IReadOnlyList<BridgeSpan> bridges)
    {
        var record = segment.Record;
        var perMetre = (float)rules.PerMetre[record.RoadType];
        var profile = RoadProfile.Of(record, streets);
        var kerb = (float)streets.Kerb.Width;
        var inset = (float)rules.Inset;
        if (perMetre <= 0 || profile.PavementHalf < profile.OuterHalf + kerb + (2 * inset) + 0.4f)
        {
            return;
        }

        var line = segment.Line;
        var from = LaneNetwork.Trim(selection, segment, segment.From, streets) + 1;
        var to = line.Length - LaneNetwork.Trim(selection, segment, segment.To, streets) - 1;
        if (to - from < 4)
        {
            return;
        }

        var spans = bridges.Where(b => b.Segment.Index == segment.Index).ToList();
        var footway = (float)streets.Bridge.Footway;
        var middle = (profile.OuterHalf + kerb + profile.PavementHalf) / 2;
        var band = Math.Max(0.2f, ((profile.PavementHalf - profile.OuterHalf - kerb) / 2) - inset);
        foreach (var side in new[] { -1f, 1f })
        {
            var points = new List<Vector2>();
            var bands = new List<float>();
            var startNode = segment.From;
            void Flush(int endNode)
            {
                if (points.Count >= 3)
                {
                    paths.Add(new WalkPath(new Polyline(points), bands.ToArray(), perMetre, startNode, endNode));
                }

                points.Clear();
                bands.Clear();
                startNode = -1;
            }

            for (var d = from; d <= to + 0.01f; d += Spacing)
            {
                var centre = line.PointAt(d);
                var direction = line.DirectionAt(d);
                var right = new Vector2(-direction.Y, direction.X) * side;
                var bridge = spans.FirstOrDefault(b => b.Covers(centre, 0.5f));
                var offset = bridge is null ? middle : bridge.Profile.OuterHalf + (footway / 2);
                var point = centre + (right * offset);
                if (selection.InWater(point) && bridge is null)
                {
                    Flush(-1);
                    continue;
                }

                points.Add(point);
                bands.Add(bridge is null ? band : Math.Max(0.15f, (footway / 2) - 0.35f));
            }

            Flush(segment.To);
        }
    }

    // Corners: path ends at the same junction, near each other, joined by a walk that keeps off the carriageways.
    private void Link(MapSelection selection, StreetRules streets)
    {
        var reach = (float)rules.Reach;
        var ends = new List<(int Path, bool AtStart, int Node, Vector2 Point)>();
        for (var p = 0; p < paths.Count; p++)
        {
            if (paths[p].StartNode >= 0)
            {
                ends.Add((p, true, paths[p].StartNode, paths[p].Line.Start));
            }

            if (paths[p].EndNode >= 0)
            {
                ends.Add((p, false, paths[p].EndNode, paths[p].Line.End));
            }
        }

        foreach (var a in ends)
        {
            foreach (var b in ends)
            {
                if (a.Path == b.Path || a.Node != b.Node || a.Point.DistanceTo(b.Point) > reach)
                {
                    continue;
                }

                var middle = (a.Point + b.Point) / 2;
                var onRoad = selection.Segments
                    .Where(s => s.From == a.Node || s.To == a.Node)
                    .Any(s => s.Line.DistanceTo(middle) < RoadProfile.Of(s.Record, streets).OuterHalf + 0.3f
                        || s.Line.DistanceTo(a.Point.Lerp(b.Point, 0.25f)) < RoadProfile.Of(s.Record, streets).OuterHalf + 0.3f
                        || s.Line.DistanceTo(a.Point.Lerp(b.Point, 0.75f)) < RoadProfile.Of(s.Record, streets).OuterHalf + 0.3f);
                if (onRoad)
                {
                    continue;
                }

                // Leaving a path at its start (walking it backwards) or end; joining the other at its start walks it forwards.
                var links = a.AtStart ? paths[a.Path].AtStart : paths[a.Path].AtEnd;
                links.Add((b.Path, b.AtStart));
            }
        }
    }

    private sealed class WalkPath(Polyline line, float[] halfBand, float perMetre, int startNode, int endNode)
    {
        public Polyline Line { get; } = line;

        public float[] HalfBand { get; } = halfBand;

        public float PerMetre { get; } = perMetre;

        public int StartNode { get; } = startNode;

        public int EndNode { get; } = endNode;

        public List<(int Path, bool AtStart)> AtStart { get; } = [];

        public List<(int Path, bool AtStart)> AtEnd { get; } = [];
    }
}
