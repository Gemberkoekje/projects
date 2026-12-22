using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Props;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// The driver unloads: walks round to the back, opens the doors, lets the tail lift out, and takes the roll cages down
/// one at a time and into the store. Behind a roller door they stay in sight, so the driver leaves them side by side.
/// As many cages as fit in the time the feed gives; the others stay in the hold, for the next stop. The whole scene is
/// played once beforehand and kept as frames, so any moment of it can be shown at any time. Decoration: how many cages
/// the store gets is the simulation's to say.
/// </summary>
internal sealed class Unloading
{
    private const double FrameStep = 1.0 / 30;
    private const int MostCages = 5;

    // Metres per second, and degrees per frame for turning round.
    private const float Walk = 1.35f;
    private const float Push = 1.05f;
    private const float TurnPerFrame = 11;

    // From the middle of a cage to the driver who holds it.
    private const float Reach = 0.72f;
    private const float LiftDown = 0.07f;
    private const float DoorAngle = 98;

    // Seconds the driver needs before the first cage and after the last.
    private const double Before = 8.5;
    private const double After = 9;

    // A roller door takes this long to open or shut, and stays open in between.
    private const float Rolling = 3.4f;

    // Where the cages stand in the hold: from the van's middle, to the left and forward. The first comes out first.
    private static readonly Vector2[] Places = [new(0, -1.95f), new(-0.41f, -0.72f), new(0.41f, -0.72f), new(-0.41f, 0.01f), new(0.41f, 0.01f)];

    private readonly double from;
    private readonly Transform3D van;
    private readonly DeliveryPoint point;
    private readonly Func<Vector2, float> ground;
    private readonly WalkingFigure driver;
    private readonly List<Node3D> cages = [];
    private readonly List<Frame> frames = [];
    private readonly Frame now;
    private bool opening;

    /// <summary>Plays the scene and adds its models under <paramref name="parent"/>, out of sight.</summary>
    /// <param name="parent">Where to add the driver and the roll cages.</param>
    /// <param name="van">Where the van stands, facing +Z of the transform.</param>
    /// <param name="point">Where the goods go in.</param>
    /// <param name="from">When the feed starts unloading.</param>
    /// <param name="to">When it ends.</param>
    /// <param name="ground">The height of the street and the pavement at a point of the map.</param>
    /// <param name="driver">The driver's figure.</param>
    /// <param name="models">The model library, for the roll cages.</param>
    public Unloading(Node3D parent, Transform3D van, DeliveryPoint point, double from, double to, Func<Vector2, float> ground, WalkingFigure driver, ModelLibrary models)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(point);
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(driver);
        ArgumentNullException.ThrowIfNull(models);
        this.from = from;
        this.van = van;
        this.point = point;
        this.ground = ground;
        this.driver = driver;
        now = new Frame(MostCages);
        parent.AddChild(driver.Node);

        for (var i = 0; i < MostCages; i++)
        {
            var cage = models.Instance("roll-cage");
            RollCageRig.SetLoad(cage, i % 2 == 0 ? CargoLoad.Ambient : CargoLoad.Chilled);
            parent.AddChild(cage);
            cages.Add(cage);
        }

        Arrive();
        var ready = frames.Count;
        var time = to - from;
        for (var i = 0; i < MostCages; i++)
        {
            var before = frames.Count;
            var kept = now.Copy();
            Deliver(i);
            if ((frames.Count * FrameStep) + After > time)
            {
                // This one no longer fits: undo it.
                frames.RemoveRange(before, frames.Count - before);
                now.CopyFrom(kept);
                break;
            }

            Cages++;
        }

        if (frames.Count == ready)
        {
            Hold(Math.Max(0, time - (ready * FrameStep) - After));
        }

        Leave();
        Clear();
    }

    /// <summary>How many roll cages go into the store.</summary>
    public int Cages { get; }

    /// <summary>Shows a moment: the driver, the cages, the van's doors and lift, and the store's doors.</summary>
    /// <param name="time">In the feed's seconds.</param>
    /// <param name="model">The van's model.</param>
    public void Show(double time, Node3D model)
    {
        var at = (time - from) / FrameStep;
        var on = at >= 0 && at < frames.Count;
        if (!on)
        {
            Clear();
            if (VanRig.HasRearDoors(model))
            {
                VanRig.SetRearDoors(model, 0);
                VanRig.StowTailLift(model);
            }

            return;
        }

        var i = Math.Min((int)at, frames.Count - 1);
        var a = frames[i];
        var b = frames[Math.Min(i + 1, frames.Count - 1)];
        var t = (float)(at - i);
        driver.Node.Visible = a.DriverSeen;
        driver.Node.Transform = Stand(a.Driver.Lerp(b.Driver, t), Mathf.LerpAngle(a.DriverTurn, b.DriverTurn, t));
        driver.Pose(Mathf.Lerp(a.Walked, b.Walked, t), Mathf.Lerp(a.Pace, b.Pace, t), Mathf.Lerp(a.Holding, b.Holding, t));
        for (var c = 0; c < cages.Count; c++)
        {
            cages[c].Visible = a.Seen[c];
            cages[c].Transform = Stand(a.Cage[c].Lerp(b.Cage[c], t), Mathf.LerpAngle(a.CageTurn[c], b.CageTurn[c], t));
        }

        point.Door.SetOpen(Mathf.Lerp(a.Store, b.Store, t));
        VanRig.SetRearDoors(model, Mathf.Lerp(a.Doors, b.Doors, t));
        VanRig.SetTailLift(model, Mathf.Lerp(a.LiftOut, b.LiftOut, t), Mathf.Lerp(a.LiftHeight, b.LiftHeight, t));
    }

    /// <summary>Where the driver is while unloading.</summary>
    /// <param name="time">In the feed's seconds.</param>
    /// <param name="who">The driver's place on the map.</param>
    /// <param name="cage">The place of the roll cage the driver holds, or the driver's own.</param>
    /// <returns>False when the driver isn't outside then.</returns>
    public bool TryDriver(double time, out Vector2 who, out Vector2 cage)
    {
        var i = (int)Math.Floor((time - from) / FrameStep);
        if (i < 0 || i >= frames.Count || !frames[i].DriverSeen)
        {
            who = cage = default;
            return false;
        }

        var frame = frames[i];
        var driverAt = new Vector2(frame.Driver.X, frame.Driver.Z);
        who = cage = driverAt;
        for (var c = 0; c < cages.Count; c++)
        {
            var at = new Vector2(frame.Cage[c].X, frame.Cage[c].Z);
            if (frame.Seen[c] && at.DistanceTo(driverAt) < Reach + 0.1f)
            {
                cage = at;
            }
        }

        return true;
    }

    // Nobody about and every door shut, so nobody sees what is in the hold either.
    private void Clear()
    {
        driver.Node.Visible = false;
        cages.ForEach(c => c.Visible = false);
        point.Door.SetOpen(0);
    }

    private static Transform3D Stand(Vector3 at, float turn) => new(new Basis(Vector3.Up, turn), at);

    // --- The scene, move by move. Local places are in metres from the van's middle: x to its left, z forward.
    private void Arrive()
    {
        for (var i = 0; i < MostCages; i++)
        {
            now.Cage[i] = Local(Places[i].X, VanRig.HoldFloor, Places[i].Y);
            now.CageTurn[i] = Facing(van.Basis.Z) + (i == 0 ? Mathf.Pi : Places[i].X > 0 ? -Mathf.Pi / 2 : Mathf.Pi / 2);
            now.Seen[i] = true;
        }

        now.LiftHeight = VanRig.LiftStowedHeight;
        now.DriverSeen = true;
        now.Driver = Grounded(Local(1.45f, 0, 1.35f));
        now.DriverTurn = Facing(van.Basis.X);
        WalkTo([Local(1.95f, 0, 0.6f), Local(1.95f, 0, -3.0f), Local(0.55f, 0, -3.9f), Local(0, 0, -4.35f)]);
        Play(0.4, _ => Face(van.Basis.Z));
        Play(1.6, u =>
        {
            now.Doors = DoorAngle * Ease(u);
            now.Holding = MathF.Sin(u * Mathf.Pi);
        });
        now.Holding = 0;
        Play(1.4, u => now.LiftOut = Ease(u));
        Play(0.6, u => now.LiftHeight = Mathf.Lerp(VanRig.LiftStowedHeight, LiftDown, Ease(u)));
        opening = true;
    }

    private bool Rolls => point.Inside.Count > 0;

    private void Deliver(int i)
    {
        // Up on the lift, into the hold, and back out with the cage.
        MoveOn(Local(0, LiftDown, -3.55f), 0.9f);
        Play(2.2, u => Lift(Mathf.Lerp(LiftDown, VanRig.HoldFloor, Ease(u))));
        var place = Places[i];
        MoveOn(Local(place.X, VanRig.HoldFloor, place.Y - Reach), 1.1f);
        Play(0.4, u => now.Holding = u);
        var start = now.Cage[i];
        var turn = now.CageTurn[i];
        var middle = Local(place.X * 0.2f, VanRig.HoldFloor, Math.Min(place.Y, -1.95f));
        var end = Local(0, VanRig.HoldFloor, -3.04f);
        var straight = Facing(van.Basis.Z) + Mathf.Pi;
        Play(1.2 + (start.DistanceTo(end) / 0.9), u =>
        {
            var e = Ease(u);
            var at = start.Lerp(middle, e).Lerp(middle.Lerp(end, e), e);
            MoveDriver(at - (van.Basis.Z * Reach));
            now.Cage[i] = at;
            now.CageTurn[i] = Mathf.LerpAngle(turn, straight, Math.Min(1, e * 1.6f));
            Face(van.Basis.Z);
        });
        Play(2.4, u =>
        {
            Lift(Mathf.Lerp(VanRig.HoldFloor, LiftDown, Ease(u)));
            now.Cage[i] = new Vector3(now.Cage[i].X, now.LiftHeight, now.Cage[i].Z);
        });

        // Off the lift, still pulling; then round to the other side of it, to push.
        start = now.Cage[i];
        end = Grounded(Local(0.1f, 0, -4.95f));
        Play(2.0, u =>
        {
            now.Cage[i] = OnGround(start.Lerp(end, Ease(u)), start.Y, u);
            MoveDriver(OnGround(now.Cage[i] - (van.Basis.Z * Reach), LiftDown, u));
            Face(van.Basis.Z);
        });
        Play(0.3, u => now.Holding = 1 - u);
        var way = WayIn(end, i);
        var first = To3(way.DirectionAt(0.3));
        var behind = end - (first * Reach);
        var side = Vector3.Up.Cross(first) * (Vector3.Up.Cross(first).Dot(now.Driver - end) >= 0 ? 1 : -1);
        turn = now.CageTurn[i];
        var driverFrom = now.Driver;
        var round = new DrivePath([Point(driverFrom, 1), Point(end + (side * 0.95f), 0.8f), Point(behind + (side * 0.2f), 0.3f), Point(behind, 0.1f)]);
        Follow(round, Walk, at =>
        {
            now.CageTurn[i] = Mathf.LerpAngle(turn, Facing(first), Ease((float)(at / round.Length)));
        });
        Play(0.4, u =>
        {
            now.Holding = u;
            Face(first);
        });

        // Over the kerb and the pavement and in at the door.
        var length = way.Length;
        var seconds = length / Push;
        var threshold = length - 1.9;
        Play(seconds + 0.6, u =>
        {
            var at = length * EaseIn(u, (float)(0.8 / seconds));
            var direction = To3((way.PointAt(at + 0.25) - way.PointAt(at - 0.25)).Normalized());
            now.Cage[i] = Grounded(To3(way.PointAt(at)));
            now.CageTurn[i] = Mathf.LerpAngle(now.CageTurn[i], Facing(direction), 0.12f);
            MoveDriver(Grounded(now.Cage[i] - (direction * Reach)));
            Face(direction);
            now.Store = Rolls ? now.Store : Math.Clamp(now.Store + (at > threshold - 3.4 ? (float)FrameStep / 0.9f : 0), 0, 1);
        });
        if (Rolls)
        {
            // Lets go of it and walks back out past the others.
            Play(0.4, u => now.Holding = 1 - u);
            WalkTo([point.At - (point.Outward * 1.6f), point.At + (point.Outward * 2.0f), Local(0.9f, 0, -5.2f), Local(0, 0, -4.35f)]);
            Play(0.3, _ => Face(van.Basis.Z));
            return;
        }

        // The doors slide shut behind them; the driver comes back out alone.
        Play(0.4, u => now.Holding = 1 - u);
        Play(1.0, u => now.Store = 1 - Ease(u));
        now.Seen[i] = false;
        now.DriverSeen = false;
        Hold(0.8);
        now.DriverSeen = true;
        now.Driver = Grounded(point.At - (point.Outward * 1.2f));
        now.DriverTurn = Facing(point.Outward);
        Play(0.8, u => now.Store = Ease(u));
        var back = new DrivePath([Point(now.Driver, 1), Point(point.At + (point.Outward * 2.6f), 1.2f), Point(Local(0.9f, 0, -5.2f), 1), Point(Local(0, 0, -4.35f), 0.5f)]);
        Follow(back, Walk, at => now.Store = at > 3.2 ? Math.Max(0, now.Store - ((float)FrameStep / 0.9f)) : now.Store);
        Play(0.3, _ => Face(van.Basis.Z));
        now.Store = 0;
    }

    private void Leave()
    {
        opening = false;
        Play(0.5, u => now.LiftHeight = Mathf.Lerp(LiftDown, VanRig.LiftStowedHeight, Ease(u)));
        Play(1.4, u => now.LiftOut = 1 - Ease(u));
        Play(1.4, u =>
        {
            now.Doors = DoorAngle * (1 - Ease(u));
            now.Holding = MathF.Sin(u * Mathf.Pi);
        });
        now.Holding = 0;
        WalkTo([Local(0.55f, 0, -3.9f), Local(1.95f, 0, -3.0f), Local(1.95f, 0, 0.6f), Local(1.45f, 0, 1.35f)]);
        now.DriverSeen = false;
        Hold(0.1);
    }

    // From behind the van to in front of the door, then square to the front and in; inside to where the cage is left.
    private DrivePath WayIn(Vector3 start, int i)
    {
        if (Rolls)
        {
            var place = point.Inside[i % point.Inside.Count];
            var out2 = To3(new Vector2(point.Outward.X, point.Outward.Z));
            return new DrivePath([Point(start, 1), Point(point.At + (out2 * 1.7f), 1.6f), Point(point.At - (out2 * 1.3f), 1.2f), Point(place + (out2 * 1.0f), 0.8f), Point(place, 1)]);
        }

        var before = point.At + (point.Outward * 3.0f);
        return new DrivePath([Point(start, 1), Point(before, 2.4f), Point(point.At - (point.Outward * 1.6f), 1)]);
    }

    // --- The tools it is played with.
    private void Play(double seconds, Action<float> move)
    {
        var count = Math.Max(1, (int)Math.Round(seconds / FrameStep));
        for (var k = 1; k <= count; k++)
        {
            var before = now.Driver;
            move(k / (float)count);
            var step = new Vector2(now.Driver.X - before.X, now.Driver.Z - before.Z).Length();
            now.Walked += step;
            if (Rolls)
            {
                now.Store = Mathf.MoveToward(now.Store, opening ? 1 : 0, (float)FrameStep / Rolling);
            }

            now.Pace = Mathf.Lerp(now.Pace, Math.Clamp(step / (float)FrameStep / 1.1f, 0, 1), 0.25f);
            frames.Add(now.Copy());
        }
    }

    private void Hold(double seconds) => Play(seconds, _ => { });

    private void WalkTo(IReadOnlyList<Vector3> points)
    {
        var way = new DrivePath([Point(now.Driver, 0.8f), .. points.Select(p => Point(p, 0.8f))]);
        Follow(way, Walk, _ => { });
    }

    // Walks a line on the ground at a pace, facing along it.
    private void Follow(DrivePath way, float pace, Action<double> also)
    {
        var seconds = way.Length / pace;
        Play(seconds + 0.3, u =>
        {
            var at = way.Length * EaseIn(u, (float)Math.Min(0.4, 0.35 / seconds));
            MoveDriver(Grounded(To3(way.PointAt(at))));
            Face(To3(way.DirectionAt(at)));
            also(at);
        });
    }

    // Straight to a place on the lift or in the hold.
    private void MoveOn(Vector3 to, float pace)
    {
        var start = now.Driver;
        Play(start.DistanceTo(to) / pace, u =>
        {
            MoveDriver(start.Lerp(to, Ease(u)));
            Face(van.Basis.Z);
        });
    }

    private void Lift(float height)
    {
        now.LiftHeight = height;
        now.Driver = new Vector3(now.Driver.X, height, now.Driver.Z);
    }

    private void MoveDriver(Vector3 to) => now.Driver = to;

    // Turns towards a direction, no faster than a person does.
    private void Face(Vector3 direction)
    {
        var most = Mathf.DegToRad(TurnPerFrame);
        now.DriverTurn += Math.Clamp(Mathf.AngleDifference(now.DriverTurn, Facing(direction)), -most, most);
    }

    private Vector3 Local(float left, float up, float forward) => van * new Vector3(left, up, forward);

    private Vector3 Grounded(Vector3 at) => new(at.X, ground(new Vector2(at.X, at.Z)), at.Z);

    // Off the lift: from its height down to the ground's.
    private Vector3 OnGround(Vector3 at, float height, float share)
    {
        var down = Grounded(at);
        return new Vector3(at.X, Mathf.Lerp(height, down.Y, Math.Clamp(share * 1.6f, 0, 1)), at.Z);
    }

    private static DrivePoint Point(Vector3 at, float rounding) => new(new Vector2(at.X, at.Z), 0, rounding);

    private static Vector3 To3(Vector2 at) => Polygons.To3(at);

    private static float Facing(Vector3 direction) => MathF.Atan2(direction.X, direction.Z);

    private static float Ease(float u) => u * u * (3 - (2 * u));

    // A steady pace with a short start and stop, each taking this share of the time.
    private static float EaseIn(float u, float share)
    {
        var s = Math.Clamp(share, 0.001f, 0.45f);
        var top = 1 / (1 - s);
        return u < s ? top * u * u / (2 * s)
            : u > 1 - s ? 1 - (top * (1 - u) * (1 - u) / (2 * s))
            : top * (u - (s / 2));
    }

    // Everything that moves, at one moment.
    private sealed class Frame(int count)
    {
        public Vector3 Driver;
        public float DriverTurn;
        public bool DriverSeen;
        public float Walked;
        public float Pace;
        public float Holding;
        public float Doors;
        public float LiftOut;
        public float LiftHeight;
        public float Store;

        public Vector3[] Cage { get; private set; } = new Vector3[count];

        public float[] CageTurn { get; private set; } = new float[count];

        public bool[] Seen { get; private set; } = new bool[count];

        public Frame Copy()
        {
            var copy = (Frame)MemberwiseClone();
            copy.Cage = [.. Cage];
            copy.CageTurn = [.. CageTurn];
            copy.Seen = [.. Seen];
            return copy;
        }

        public void CopyFrom(Frame other)
        {
            (Driver, DriverTurn, DriverSeen, Walked, Pace) = (other.Driver, other.DriverTurn, other.DriverSeen, other.Walked, other.Pace);
            (Holding, Doors, LiftOut, LiftHeight, Store) = (other.Holding, other.Doors, other.LiftOut, other.LiftHeight, other.Store);
            (Cage, CageTurn, Seen) = ([.. other.Cage], [.. other.CageTurn], [.. other.Seen]);
        }
    }
}
