using GemberMarket.Core.Content;
using GemberMarket.Core.Map;

namespace GemberMarket.Core.Visual;

/// <summary>
/// Fills the frame buffer from a <see cref="FeedScript"/> instead of the simulation, so Track W can build
/// the world before the simulation exists (BUILD_BRIEF §2). Vehicles move at a steady pace within each
/// move. Built by <see cref="FeedLoader"/>; filling doesn't allocate.
/// </summary>
public sealed class ScriptedFeed : IFrameSource
{
    // As FeedValidator: a move shorter than this stands still and keeps the way the vehicle faced.
    private const double StandingTolerance = 1e-9;
    private readonly VehicleInfo[] infos;
    private readonly int segmentCount;
    private readonly int[] firstMove;
    private readonly int[] moveCount;
    private readonly int[] moveSegment;
    private readonly double[] moveFrom;
    private readonly double[] moveTo;
    private readonly double[] moveStart;
    private readonly double[] moveEnd;
    private readonly bool[] moveReverse;
    private readonly int[] moveLane;
    private readonly VehicleMotion[] moveMotion;
    private readonly bool[] moveDoors;
    private readonly int[] trafficSegment;
    private readonly double[] trafficStart;
    private readonly double[] trafficEnd;
    private readonly SegmentFrame[] trafficFrame;

    internal ScriptedFeed(FeedScript script, RoadMap map)
    {
        Id = script.Id;
        Loop = script.Loop;
        segmentCount = map.SegmentCount;
        infos = script.Vehicles.Select(v => new VehicleInfo(v.Id, v.Name, v.Livery)).ToArray();
        firstMove = new int[infos.Length];
        moveCount = new int[infos.Length];
        var total = script.Vehicles.Sum(v => v.Moves.Count);
        moveSegment = new int[total];
        moveFrom = new double[total];
        moveTo = new double[total];
        moveStart = new double[total];
        moveEnd = new double[total];
        moveReverse = new bool[total];
        moveLane = new int[total];
        moveMotion = new VehicleMotion[total];
        moveDoors = new bool[total];

        var next = 0;
        for (var v = 0; v < infos.Length; v++)
        {
            var vehicle = script.Vehicles[v];
            firstMove[v] = next;
            moveCount[v] = vehicle.Moves.Count;
            double time = vehicle.Start.Seconds;
            var reverse = false;
            foreach (var move in vehicle.Moves)
            {
                if (Math.Abs(move.To - move.From) > StandingTolerance)
                {
                    reverse = move.To < move.From;
                }

                moveSegment[next] = map.SegmentIndexOf(move.Segment);
                moveFrom[next] = move.From;
                moveTo[next] = move.To;
                moveStart[next] = time;
                time += move.Seconds;
                moveEnd[next] = time;
                moveReverse[next] = reverse;
                moveLane[next] = move.Lane;
                moveMotion[next] = move.Motion;
                moveDoors[next] = move.DoorsOpen;
                next++;
            }
        }

        var traffic = script.Traffic;
        trafficSegment = traffic.Select(t => map.SegmentIndexOf(t.Segment)).ToArray();
        trafficStart = traffic.Select(t => (double)t.Start.Seconds).ToArray();
        trafficEnd = traffic.Select(t => (double)t.End.Seconds).ToArray();
        trafficFrame = traffic.Select(t => new SegmentFrame(t.Density, t.SpeedFactor, t.Congestion)).ToArray();

        var starts = trafficStart.Concat(infos.Select((_, v) => moveStart[firstMove[v]])).ToList();
        var ends = trafficEnd.Concat(infos.Select((_, v) => moveEnd[firstMove[v] + moveCount[v] - 1])).ToList();
        Start = starts.Count > 0 ? starts.Min() : 0;
        End = ends.Count > 0 ? ends.Max() : 0;
    }

    /// <summary>The script's id.</summary>
    public string Id { get; }

    /// <summary>Whether the script repeats from <see cref="Start"/> to <see cref="End"/>.</summary>
    public bool Loop { get; }

    /// <summary>When the script's first vehicle or traffic window starts, in game seconds.</summary>
    public double Start { get; }

    /// <summary>When its last one ends, in game seconds.</summary>
    public double End { get; }

    /// <summary>The vehicles, in buffer order.</summary>
    public IReadOnlyList<VehicleInfo> Vehicles => infos;

    /// <inheritdoc />
    public FrameBuffer CreateBuffer() => new(infos, segmentCount);

    /// <inheritdoc />
    public void Fill(FrameBuffer buffer, double time)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (buffer.Vehicles.Length != infos.Length || buffer.Segments.Length != segmentCount)
        {
            throw new ArgumentException("The buffer wasn't made by this feed's CreateBuffer.", nameof(buffer));
        }

        buffer.Time = time;
        var t = ScriptTime(time);
        var segments = buffer.Segments;
        segments.Fill(SegmentFrame.Free);
        for (var i = 0; i < trafficSegment.Length; i++)
        {
            if (t >= trafficStart[i] && t < trafficEnd[i])
            {
                segments[trafficSegment[i]] = trafficFrame[i];
            }
        }

        var vehicles = buffer.Vehicles;
        for (var v = 0; v < infos.Length; v++)
        {
            vehicles[v] = VehicleAt(v, t);
        }
    }

    private double ScriptTime(double time)
    {
        var period = End - Start;
        if (!Loop || period <= 0 || time < Start)
        {
            return time;
        }

        return Start + ((time - Start) % period);
    }

    private VehicleFrame VehicleAt(int vehicle, double t)
    {
        var m = firstMove[vehicle];
        var last = m + moveCount[vehicle] - 1;
        if (t < moveStart[m] || t > moveEnd[last])
        {
            return default;
        }

        while (m < last && moveEnd[m] <= t)
        {
            m++;
        }

        var progress = Math.Clamp((t - moveStart[m]) / (moveEnd[m] - moveStart[m]), 0, 1);
        var fraction = moveFrom[m] + ((moveTo[m] - moveFrom[m]) * progress);
        return new VehicleFrame(true, moveSegment[m], fraction, moveReverse[m], moveLane[m], moveMotion[m], moveDoors[m]);
    }
}
