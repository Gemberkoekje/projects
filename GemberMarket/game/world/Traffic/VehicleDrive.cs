using GemberMarket.Core.Content;
using GemberMarket.Core.Map;
using GemberMarket.Core.Visual;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// How one vehicle of a feed drives, for the eye. The frame buffer only says how far along which segment it is, at a
/// steady pace per move; this makes a drive of it: the right-hand lane, rounded corners, the rear axle following the
/// front one, and a speed that changes smoothly. It is decoration: at every node the vehicle is within a second of
/// where the feed has it. The whole drive is worked out beforehand, so any moment can be shown at any time.
/// </summary>
internal sealed class VehicleDrive
{
    // The e-van's axles, from its middle (tools/blender/e_van.py); near enough for the other vehicles.
    private const double FrontAxle = 1.45;
    private const double WheelBase = 3.0;

    private const double SampleStep = 0.05;
    private const double HeadingStep = 0.2;

    // The speed is averaged over this many seconds before and after, twice.
    private const double Smoothing = 0.5;

    // Out of the yard: how fast, and how quickly the vehicle gets going.
    private const double YardSpeed = 4.5;
    private const double YardAcceleration = 1.1;

    // A turn sharper than this, in radians, is a corner. Its direction is measured over so many metres of road.
    private const float SharpTurn = 0.6f;
    private const float CornerReach = 7;

    // Before a corner to the right a van moves over to the middle of the road, so its rear wheels clear the kerb, and it
    // eases back into its lane after it: this far left of the middle, over this distance.
    private const float SwingTo = -0.8f;
    private const float SwingOver = 16;
    private const float LaneChangeOver = 40;

    private readonly RoadMap map;
    private readonly StreetRules streets;
    private readonly List<Run> runs = [];
    private readonly List<(double Time, double Mark)> samples = [];
    private readonly List<(double From, double To)> unloading = [];
    private readonly List<Backing> backings = [];
    private readonly DrivePath path;
    private readonly double[] distances;
    private readonly Vector2[] rears;

    private VehicleDrive(IFrameSource source, double from, double to, int vehicle, RoadMap map, StreetRules streets, Func<string, IReadOnlyList<Vector2>> yardOf)
    {
        this.map = map;
        this.streets = streets;
        Record(source, from, to, vehicle);
        if (runs.Count == 0)
        {
            throw new InvalidDataException($"Vehicle {vehicle} of the feed is never on the map.");
        }

        var points = Lines();
        AddYard(points, yardOf(map.Segment(runs[0].Segment).Id));
        path = new DrivePath(points);
        Start = samples[0].Time;
        End = samples[^1].Time;
        distances = Smooth(samples.Select(s => path.AtMark(s.Mark)).ToArray());
        rears = Follow();
    }

    /// <summary>When the vehicle sets off, in the feed's seconds: out of the yard, if it starts beside one.</summary>
    public double Start { get; }

    /// <summary>When it leaves the map again.</summary>
    public double End { get; }

    /// <summary>When it unloads: from and to, in the feed's seconds.</summary>
    public IReadOnlyList<(double From, double To)> Unloading => unloading;

    /// <summary>Works out a vehicle's drive.</summary>
    /// <param name="source">The feed.</param>
    /// <param name="from">When the feed starts.</param>
    /// <param name="to">When it ends.</param>
    /// <param name="vehicle">The vehicle's place in the frame buffer.</param>
    /// <param name="map">The feed's map.</param>
    /// <param name="streets">The street rules, for the lanes.</param>
    /// <param name="yardOf">The way from a dock to a segment, by the segment's id: points on the map, none when there is no dock.</param>
    /// <returns>The drive.</returns>
    /// <exception cref="InvalidDataException">The vehicle is never on the map.</exception>
    public static VehicleDrive Create(IFrameSource source, double from, double to, int vehicle, RoadMap map, StreetRules streets, Func<string, IReadOnlyList<Vector2>> yardOf)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(streets);
        ArgumentNullException.ThrowIfNull(yardOf);
        return new VehicleDrive(source, from, to, vehicle, map, streets, yardOf);
    }

    /// <summary>The vehicle at a moment; before the start and after the end it stands still.</summary>
    /// <param name="time">In the feed's seconds.</param>
    /// <returns>The pose.</returns>
    public VehiclePose PoseAt(double time)
    {
        foreach (var backing in backings)
        {
            if (backing.Covers(time))
            {
                return backing.PoseAt(time);
            }
        }

        const double h = 0.15;
        var s = DistanceAt(time);
        var before = DistanceAt(time - h);
        var after = DistanceAt(time + h);
        var speed = (after - before) / (2 * h);
        var forward = ForwardAt(s);
        var front = path.DirectionAt(s + FrontAxle);
        var bend = ForwardAt(s - 1).AngleTo(ForwardAt(s + 1)) / 2;
        var rear = path.PointAt(s + FrontAxle) - (forward * (float)WheelBase);

        // On the map y runs south, so a positive angle turns right.
        return new VehiclePose(
            rear + (forward * (float)(WheelBase - FrontAxle)),
            forward,
            s,
            speed,
            (after - (2 * s) + before) / (h * h),
            -bend * speed * speed,
            -forward.AngleTo(front));
    }

    /// <summary>Lets the vehicle back off the street for a stop, and drive out again after it, while the feed has it standing still.</summary>
    /// <param name="stop">When it is unloaded, one of <see cref="Unloading"/>.</param>
    /// <param name="at">Where its middle has to be then.</param>
    /// <param name="facing">The way it looks there.</param>
    /// <exception cref="InvalidDataException">It can't get there from where it stands, or there is too little time.</exception>
    public void BackInto((double From, double To) stop, Vector2 at, Vector2 facing)
    {
        const double still = 0.02;
        var i = Math.Clamp((int)((stop.From - Start) / SampleStep), 0, distances.Length - 1);
        var (first, last) = (i, i);
        while (first > 0 && distances[first - 1] > distances[i] - still)
        {
            first--;
        }

        while (last < distances.Length - 1 && distances[last + 1] < distances[i] + still)
        {
            last++;
        }

        backings.Add(new Backing(PoseAt(stop.From), at, facing, (Start + (first * SampleStep), Start + (last * SampleStep)), stop));
    }

    /// <summary>When the vehicle passes a point of a segment for the first time.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <param name="fraction">How far along it, 0 at its start node.</param>
    /// <param name="time">The moment, in the feed's seconds.</param>
    /// <returns>False when it doesn't pass there.</returns>
    public bool TryTimeAt(int segment, double fraction, out double time)
    {
        foreach (var run in runs.Where(r => r.Segment == segment && fraction >= Math.Min(r.From, r.To) && fraction <= Math.Max(r.From, r.To)))
        {
            var mark = run.Mark + (Math.Abs(fraction - run.From) * map.SegmentLength(segment));
            time = samples.First(s => s.Mark >= mark - 1e-6).Time;
            return true;
        }

        time = 0;
        return false;
    }

    // --- What the feed says, sampled through its whole length.
    private void Record(IFrameSource source, double from, double to, int vehicle)
    {
        var buffer = source.CreateBuffer();
        var count = (int)Math.Ceiling((to - from) / SampleStep);
        for (var k = 0; k <= count; k++)
        {
            var time = Math.Min(to, from + (k * SampleStep));
            source.Fill(buffer, time);
            var frame = buffer.Vehicles[vehicle];
            if (!frame.OnMap)
            {
                if (runs.Count > 0)
                {
                    break;
                }

                continue;
            }

            if (runs.Count == 0 || runs[^1].Segment != frame.Segment || runs[^1].Reverse != frame.Reverse)
            {
                Begin(frame);
            }

            var run = runs[^1];
            run.To = frame.Fraction;
            if (run.Lanes[^1].Lane != frame.Lane)
            {
                run.Lanes.Add((Math.Abs(frame.Fraction - run.From) * map.SegmentLength(run.Segment), frame.Lane));
            }

            samples.Add((time, run.Mark + (Math.Abs(frame.Fraction - run.From) * map.SegmentLength(run.Segment))));
            var busy = frame.Motion == VehicleMotion.Unloading;
            if (busy && (unloading.Count == 0 || time - unloading[^1].To > SampleStep * 1.5))
            {
                unloading.Add((time, time));
            }
            else if (busy)
            {
                unloading[^1] = (unloading[^1].From, time);
            }
        }
    }

    // A run starts where the one before ended: at the node between them, which falls between two samples.
    private void Begin(VehicleFrame frame)
    {
        var mark = 0.0;
        var start = frame.Fraction;
        if (runs.Count > 0)
        {
            var last = runs[^1];
            if (last.Segment != frame.Segment)
            {
                last.To = last.Reverse ? 0 : 1;
                start = frame.Reverse ? 1 : 0;
            }

            mark = last.Mark + (Math.Abs(last.To - last.From) * map.SegmentLength(last.Segment));
        }

        runs.Add(new Run(frame.Segment, frame.Reverse, start, mark, frame.Lane));
    }

    // --- The line on the road: every run in its lane, joined at the nodes.
    private List<DrivePoint> Lines()
    {
        var points = new List<DrivePoint>();
        var legs = runs.Select(r => new Leg(r, map, streets)).ToList();
        for (var i = 0; i < legs.Count; i++)
        {
            var leg = legs[i];
            var entry = i > 0 ? Meet(legs[i - 1], leg) : new Meeting(leg.Side(0, leg.LaneOffset(0)), leg.LaneOffset(0), leg.LaneOffset(0), false);
            var exit = i + 1 < legs.Count
                ? Meet(leg, legs[i + 1])
                : new Meeting(leg.Side(leg.Length, leg.LaneOffset(leg.Length)), leg.LaneOffset(leg.Length), leg.LaneOffset(leg.Length), false);
            points.Add(new DrivePoint(entry.At, leg.Run.Mark, leg.Rounding));
            foreach (var distance in leg.Marks(entry.Sharp ? CornerReach : 1.5f, exit.Sharp ? CornerReach : 1.5f))
            {
                var fromStart = Math.Clamp(distance / Math.Min(SwingOver, leg.Length / 2), 0, 1);
                var toEnd = Math.Clamp((leg.Length - distance) / Math.Min(SwingOver, leg.Length / 2), 0, 1);
                var lane = leg.LaneOffset(distance);
                var offset = Mathf.Lerp(entry.Leaving, lane, fromStart) + Mathf.Lerp(exit.Arriving, lane, toEnd) - lane;
                points.Add(new DrivePoint(leg.Side(distance, offset), leg.Run.Mark + distance, leg.Rounding));
            }

            if (i + 1 == legs.Count)
            {
                points.Add(new DrivePoint(exit.At, leg.Run.Mark + leg.Length, leg.Rounding));
            }
        }

        return points;
    }

    // Where two runs' lanes cross at a node. In a narrow street a sharp right turn is taken from the middle of the road.
    private static Meeting Meet(Leg a, Leg b)
    {
        var node = b.Centre(0);
        var into = (a.Centre(a.Length) - a.Centre(a.Length - CornerReach)).Normalized();
        var out2 = (b.Centre(CornerReach) - b.Centre(0)).Normalized();
        var turn = into.AngleTo(out2);
        var arriving = a.LaneOffset(a.Length);
        var leaving = b.LaneOffset(0);
        var sharp = Math.Abs(turn) > SharpTurn;
        if (sharp && turn > 0)
        {
            arriving = Math.Min(arriving, SwingTo);
            leaving = Math.Max(Math.Min(leaving, SwingTo + 0.35f), leaving - 1.7f);
        }

        var p = node + (Right(into) * arriving);
        var q = node + (Right(out2) * leaving);
        var cross = into.Cross(out2);
        var at = (p + q) / 2;
        if (Math.Abs(cross) > 0.12f)
        {
            var meeting = p + (into * ((q - p).Cross(out2) / cross));
            at = meeting.DistanceTo(node) < 9 ? meeting : at;
        }

        return new Meeting(at, arriving, leaving, sharp);
    }

    private static Vector2 Right(Vector2 forward) => new(-forward.Y, forward.X);

    // --- Before the first segment: from the dock through the yard, from standing still.
    private void AddYard(List<DrivePoint> points, IReadOnlyList<Vector2> yard)
    {
        if (yard.Count == 0)
        {
            return;
        }

        var length = 0.0;
        var next = points[0].At;
        for (var i = yard.Count - 1; i >= 0; i--)
        {
            length += yard[i].DistanceTo(next);
            points.Insert(0, new DrivePoint(yard[i], -length, 9));
            next = yard[i];
        }

        var gettingGoing = YardSpeed / YardAcceleration;
        var seconds = gettingGoing + ((length - (YardSpeed * gettingGoing / 2)) / YardSpeed);
        var start = samples[0].Time - seconds;
        var before = new List<(double, double)>();
        for (var time = start; time < samples[0].Time - (SampleStep / 2); time += SampleStep)
        {
            var t = time - start;
            var driven = t < gettingGoing ? YardAcceleration * t * t / 2 : (YardSpeed * gettingGoing / 2) + (YardSpeed * (t - gettingGoing));
            before.Add((time, driven - length));
        }

        samples.InsertRange(0, before);
    }

    // --- The speed, smoothed: a moving average, twice, over the distances.
    private static double[] Smooth(double[] values)
    {
        var half = (int)Math.Round(Smoothing / SampleStep);
        for (var pass = 0; pass < 2; pass++)
        {
            var sums = new double[values.Length + 1];
            for (var i = 0; i < values.Length; i++)
            {
                sums[i + 1] = sums[i] + values[i];
            }

            var smooth = new double[values.Length];
            for (var i = 0; i < values.Length; i++)
            {
                // Before the first sample and after the last the vehicle stands still.
                var from = i - half;
                var to = i + half + 1;
                var sum = sums[Math.Min(to, values.Length)] - sums[Math.Max(from, 0)]
                    + (Math.Max(0, -from) * values[0]) + (Math.Max(0, to - values.Length) * values[^1]);
                smooth[i] = sum / (to - from);
            }

            values = smooth;
        }

        return values;
    }

    private double DistanceAt(double time)
    {
        var at = Math.Clamp((time - Start) / SampleStep, 0, distances.Length - 1);
        var i = Math.Min((int)at, distances.Length - 2);
        var t = at - i;
        var a = distances[Math.Max(0, i - 1)];
        var b = distances[i];
        var c = distances[i + 1];
        var d = distances[Math.Min(distances.Length - 1, i + 2)];
        return b + (0.5 * t * (c - a + (t * ((2 * a) - (5 * b) + (4 * c) - d + (t * ((3 * (b - c)) + d - a))))));
    }

    // --- The rear axle, drawn along behind the front one.
    private Vector2[] Follow()
    {
        var count = (int)(path.Length / HeadingStep) + 2;
        var result = new Vector2[count];
        var rear = path.PointAt(FrontAxle - WheelBase);
        for (var i = 0; i < count; i++)
        {
            var front = path.PointAt((i * HeadingStep) + FrontAxle);
            rear = front + ((rear - front).Normalized() * (float)WheelBase);
            result[i] = (front - rear).Normalized();
        }

        return result;
    }

    private Vector2 ForwardAt(double distance)
    {
        var at = Math.Clamp(distance / HeadingStep, 0, rears.Length - 1.001);
        var i = (int)at;
        return rears[i].Lerp(rears[i + 1], (float)(at - i)).Normalized();
    }

    // One segment driven one way, from a fraction to another; Mark is the distance driven where it starts.
    private sealed class Run(int segment, bool reverse, double from, double mark, int lane)
    {
        public int Segment { get; } = segment;

        public bool Reverse { get; } = reverse;

        public double From { get; } = from;

        public double To { get; set; } = from;

        public double Mark { get; } = mark;

        // The lanes it is in, from which distance on.
        public List<(double From, int Lane)> Lanes { get; } = [(0, lane)];
    }

    private readonly record struct Meeting(Vector2 At, float Arriving, float Leaving, bool Sharp);

    // A run's centre line, as driven.
    private sealed class Leg
    {
        private readonly Polyline line;
        private readonly RoadProfile profile;

        public Leg(Run run, RoadMap map, StreetRules streets)
        {
            Run = run;
            MapSegment segment = map.Segment(run.Segment);
            profile = RoadProfile.Of(segment, streets);
            LaneWidth = (float)streets.Roads[segment.RoadType].LaneWidth;
            Rounding = segment.RoadType == RoadType.OldTown ? 6 : 9;
            var points = map.CentreLine(run.Segment).ToArray().Select(Polygons.From);
            var whole = new Polyline(run.Reverse ? points.Reverse() : points);
            var from = (float)(run.Reverse ? 1 - run.From : run.From) * whole.Length;
            var to = (float)(run.Reverse ? 1 - run.To : run.To) * whole.Length;
            line = new Polyline(whole.Slice(from, to));
        }

        public Run Run { get; }

        public float Length => line.Length;

        public float LaneWidth { get; }

        public float Rounding { get; }

        public Vector2 Centre(float distance) => line.PointAt(distance);

        public Vector2 Direction(float distance) => line.DirectionAt(distance);

        // The point beside the centre line, positive to the right; in a bend square to the middle of its two directions.
        public Vector2 Side(float distance, float offset)
        {
            var before = line.DirectionAt(Math.Max(0, distance - 0.05f));
            var after = line.DirectionAt(Math.Min(Length, distance + 0.05f));
            var across = Right((before + after).Normalized());
            return line.PointAt(distance) + (across * (offset / Math.Max(0.5f, across.Dot(Right(after)))));
        }

        // The middle of the lane, positive to the right; a change of lane takes LaneChangeOver metres.
        public float LaneOffset(float distance)
        {
            var offset = Middle(Run.Lanes[0].Lane);
            foreach (var (from, lane) in Run.Lanes.Skip(1))
            {
                offset = Mathf.Lerp(offset, Middle(lane), Math.Clamp((distance - (float)from) / LaneChangeOver, 0, 1));
            }

            return offset;
        }

        // Where between its ends the line needs a point: at its bends, and where the lane or the swing begins or ends.
        // The bends right beside a sharp corner are left out: the corner's own curve takes them in.
        public IEnumerable<float> Marks(float clearAtStart, float clearAtEnd)
        {
            const float swing = SwingOver;
            var bends = line.Points.Skip(1).SkipLast(1).Select(line.Project);
            var lanes = Run.Lanes.Skip(1).SelectMany(l => new[] { (float)l.From, (float)l.From + LaneChangeOver });
            var ends = Length > swing * 2 ? new[] { swing, Length - swing } : [Length / 2];
            return bends.Concat(lanes).Concat(ends).Where(d => d > clearAtStart && d < Length - clearAtEnd).Order();
        }

        private float Middle(int lane) => profile.CarriageHalf - ((lane + 0.5f) * LaneWidth);
    }
}
