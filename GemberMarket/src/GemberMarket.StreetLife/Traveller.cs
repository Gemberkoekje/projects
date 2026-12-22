namespace GemberMarket.StreetLife;

/// <summary>
/// A car, a cyclist or somebody on foot. <see cref="TownLife"/> moves it step by step and it remembers its way, so
/// that <see cref="TryPose"/> can show it at any moment that has been worked out.
/// </summary>
public sealed class Traveller
{
    // Cars and cyclists signal a turn from this far before it.
    private const float SignalFrom = 26;
    private readonly List<(Way Way, double Start)> ways = [];
    private readonly List<double> driven = [];
    private readonly List<float> sides = [];
    private int firstStep;
    private int seen;

    internal Traveller(TravellerKind kind, ulong key, int model, float length, float width, float axle, Way way, float at, int step)
    {
        Kind = kind;
        Key = key;
        Model = model;
        Length = length;
        HalfWidth = width / 2;
        Axle = axle;
        Way = way;
        Along = at;
        firstStep = step;
        ways.Add((way, 0));
    }

    /// <summary>What it is.</summary>
    public TravellerKind Kind { get; }

    /// <summary>A number of its own, the same every time the same town comes to life; its looks follow from it.</summary>
    public ulong Key { get; }

    /// <summary>For a car, its kind: the index in <see cref="LifeRules.Cars"/>. For people on foot, how many walk together.</summary>
    public int Model { get; }

    /// <summary>Its length in metres.</summary>
    public float Length { get; }

    /// <summary>Half its width in metres.</summary>
    public float HalfWidth { get; }

    /// <summary>From its middle to its axles, in metres; 0 on foot.</summary>
    public float Axle { get; }

    // --- As it is at the last step worked out.
    internal Way Way { get; set; }

    internal float Along { get; set; }

    internal float Speed { get; set; }

    internal float Acceleration { get; set; }

    // Its own speed: a share of the maximum for a car, m/s for the others.
    internal float Pace { get; set; }

    // Metres to the right of the way's line, and where it is going to.
    internal float Side { get; set; }

    internal float SideWanted { get; set; }

    // Where it goes after this way; none where it leaves the map.
    internal List<Way> Ahead { get; } = [];

    // On foot: has started to cross the road.
    internal bool MayGo { get; set; }

    internal float Waited { get; set; }

    internal float Queued { get; set; }

    internal bool Passing { get; set; }

    // A scripted vehicle comes up behind it, so it has to keep going.
    internal bool Hurried { get; set; }

    internal bool Gone { get; private set; }

    // The turns it has the right to drive, from when it may until its tail has left them.
    internal List<Way> Holds { get; } = [];

    // How far its tail is past the start of a way it is on, has been on or will go to.
    internal float TailPast(Way way)
    {
        var start = Start;
        return (float)(start - ways[IndexOf(way, start)].Start) + Rear;
    }

    internal float Front => Along + (Length / 2);

    internal float Rear => Along - (Length / 2);

    /// <summary>The traveller at a moment.</summary>
    /// <param name="time">The moment, in seconds.</param>
    /// <param name="pose">Where it is.</param>
    /// <returns>False when it isn't in the streets then, or that moment hasn't been worked out.</returns>
    public bool TryPose(double time, out TravellerPose pose)
    {
        var at = (time / TownLife.Step) - firstStep;
        if (at < 0 || at > driven.Count - 1 || driven.Count < 2)
        {
            pose = default;
            return false;
        }

        var i = Math.Min((int)at, driven.Count - 2);
        var t = at - i;
        var a = i > 0 ? driven[i - 1] : (2 * driven[0]) - driven[1];
        var b = driven[i];
        var c = driven[i + 1];
        var d = i + 2 < driven.Count ? driven[i + 2] : (2 * c) - b;
        var distance = b + (0.5 * t * (c - a + (t * ((2 * a) - (5 * b) + (4 * c) - d + (t * ((3 * (b - c)) + d - a))))));
        var speed = (((c - b) * (1 - Math.Abs((2 * t) - 1) / 2)) + ((t < 0.5 ? b - a : d - c) * Math.Abs((2 * t) - 1) / 2)) / TownLife.Step;
        var acceleration = (((c - (2 * b) + a) * (1 - t)) + ((d - (2 * c) + b) * t)) / (TownLife.Step * TownLife.Step);
        var side = (float)(sides[i] + ((sides[i + 1] - sides[i]) * t));

        // On its two axles, so that it turns the way a thing on wheels does.
        var middle = PointAt(distance, side);
        var forward = Vector2.UnitX;
        if (Axle > 0)
        {
            var front = PointAt(distance + Axle, side);
            var rear = PointAt(distance - Axle, side);
            middle = (front + rear) / 2;
            forward = Vector2.Distance(front, rear) > 1e-3f ? Vector2.Normalize(front - rear) : DirectionAt(distance);
        }
        else
        {
            forward = Facing(distance);
        }

        var (way, along) = WayAt(distance);
        var before = DirectionAt(distance - 1);
        var after = DirectionAt(distance + 1);
        pose = new TravellerPose(
            middle,
            forward,
            distance,
            (float)speed,
            (float)acceleration,
            MathF.Atan2((before.X * after.Y) - (before.Y * after.X), Vector2.Dot(before, after)) / 2,
            Kind == TravellerKind.Walker ? 0 : SignalAt(distance),
            way,
            along);
        return true;
    }

    /// <summary>The first and the last moment it can be shown.</summary>
    public (double From, double To) Seen => (firstStep * TownLife.Step, (firstStep + driven.Count - 1) * TownLife.Step);

    // Writes down where it is after a step.
    internal void Remember()
    {
        driven.Add(Start + Along);
        sides.Add(Side);
    }

    // Adds the ways it has chosen to go next, in place of the ones it had in mind.
    internal void Plan(IEnumerable<Way> next)
    {
        var now = Now();
        ways.RemoveRange(now + 1, ways.Count - now - 1);
        Ahead.Clear();
        foreach (var way in next)
        {
            ways.Add((way, ways[^1].Start + ways[^1].Way.Length));
            Ahead.Add(way);
        }
    }

    internal void Leave() => Gone = true;

    // Forgets what lies before a step, so that a town that is watched for hours doesn't fill the memory.
    internal void Forget(int beforeStep)
    {
        var count = Math.Min(beforeStep - firstStep, driven.Count - 2);
        if (count <= 0)
        {
            return;
        }

        driven.RemoveRange(0, count);
        sides.RemoveRange(0, count);
        firstStep += count;
        var needed = driven[0] - Length;
        var old = 0;
        while (old + 1 < ways.Count && ways[old + 1].Start < needed && !Holds.Contains(ways[old].Way))
        {
            old++;
        }

        ways.RemoveRange(0, old);
        seen = 0;
    }

    // Where the way it is on starts.
    private double Start => ways[Now()].Start;

    private int Now() => IndexOf(Way, (driven.Count > 0 ? driven[^1] : 0) - Along);

    // Round a small block it may have been on the same way before, or have it in mind again further on: the one that
    // starts nearest to a place counts.
    private int IndexOf(Way way, double near)
    {
        var found = -1;
        for (var i = 0; i < ways.Count; i++)
        {
            if (ways[i].Way == way && (found < 0 || Math.Abs(ways[i].Start - near) < Math.Abs(ways[found].Start - near)))
            {
                found = i;
            }
        }

        return found >= 0 ? found : throw new InvalidOperationException("A traveller is on a way it never took.");
    }

    private Vector2 PointAt(double distance, float side)
    {
        var (way, along) = WayAt(distance);
        var at = way.Line.PointAt(along);
        return Math.Abs(side) < 1e-3f ? at : at + (WayLine.Right(DirectionAt(distance)) * side);
    }

    // The direction over a metre, so that what rides beside the line doesn't jump in its bends.
    private Vector2 DirectionAt(double distance)
    {
        var (a, alongA) = WayAt(distance - 0.5);
        var (b, alongB) = WayAt(distance + 0.5);
        return Vector2.Normalize(b.Line.PointAt(alongB) - a.Line.PointAt(alongA));
    }

    // The way somebody on foot faces: they turn a corner in the course of a step or two, however sharp it is.
    private Vector2 Facing(double distance)
    {
        const int looks = 9;
        const double reach = 0.7;
        var angle = 0f;
        var sum = 0f;
        var last = Vector2.Zero;
        for (var i = 0; i < looks; i++)
        {
            var (way, along) = WayAt(distance + (reach * ((2.0 * i / (looks - 1)) - 1)));
            var here = way.Line.DirectionAt(along);
            angle = i == 0 ? MathF.Atan2(here.Y, here.X) : angle + MathF.Atan2((last.X * here.Y) - (last.Y * here.X), Vector2.Dot(last, here));
            sum += angle;
            last = here;
        }

        return new Vector2(MathF.Cos(sum / looks), MathF.Sin(sum / looks));
    }

    private (Way Way, float Along) WayAt(double distance)
    {
        var i = Find(distance);
        return (ways[i].Way, (float)(distance - ways[i].Start));
    }

    private int Find(double distance)
    {
        // What is asked for is nearly always close to what was asked for last.
        var i = Math.Min(seen, ways.Count - 1);
        while (i > 0 && ways[i].Start > distance)
        {
            i--;
        }

        while (i + 1 < ways.Count && ways[i + 1].Start <= distance)
        {
            i++;
        }

        seen = i;
        return i;
    }

    private int SignalAt(double distance)
    {
        var i = Find(distance);
        var turn = ways[i].Way.Kind is WayKind.Lane or WayKind.BikeLane && i + 1 < ways.Count && ways[i + 1].Start - distance < SignalFrom ? ways[i + 1].Way : ways[i].Way;
        return turn.Kind is WayKind.Turn or WayKind.BikeTurn && Math.Abs(turn.Bend) > 0.6f && turn.IsChoice ? Math.Sign(turn.Bend) : 0;
    }
}
