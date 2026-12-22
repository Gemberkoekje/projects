using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// How a van gets from the street to a store's back door: it backs up and round the corner to where it is unloaded, and
/// drives out again the same way. The feed has it standing in the street all that time, just past the driveway. The
/// line is that of the rear axle, which a van follows exactly, forwards and backwards.
/// </summary>
internal sealed class Backing
{
    // The corner takes this many metres of either line, and needs at least so many.
    private const double Corner = 8.5;
    private const double Tightest = 5.5;

    // From the van's middle back to its rear axle, and from there to the front one (VehicleDrive).
    private const float RearAxle = 1.55f;
    private const float WheelBase = 3.0f;

    // The most it can average in reverse, in m/s: more means that the feed gives it too little time.
    private const double Fastest = 2.2;

    // The share of the time that it takes to get going, and to stop.
    private const double Soft = 0.16;

    private readonly DrivePath line;
    private readonly double road;
    private readonly (double From, double To) inwards;
    private readonly (double From, double To) outwards;

    /// <summary>Works out the way.</summary>
    /// <param name="street">Where the van stands in the street.</param>
    /// <param name="at">Where its middle has to be to be unloaded.</param>
    /// <param name="facing">The way it looks there.</param>
    /// <param name="standing">When it stands still in the street, in the feed's seconds.</param>
    /// <param name="unloading">When it is unloaded.</param>
    /// <exception cref="InvalidDataException">The street doesn't run past there, the van stops too early in it, or there is too little time.</exception>
    public Backing(VehiclePose street, Vector2 at, Vector2 facing, (double From, double To) standing, (double From, double To) unloading)
    {
        var start = at - (facing * RearAxle);
        var end = street.At - (street.Forward * RearAxle);
        var cross = facing.Cross(street.Forward);
        if (Math.Abs(cross) < 0.35f)
        {
            throw new InvalidDataException("A van can't back into a loading bay that lies along its street.");
        }

        // The two lines cross this far from either end.
        var between = end - start;
        var first = between.Cross(street.Forward) / cross;
        var second = facing.Cross(between) / cross;
        var cut = (float)Math.Min(Corner, Math.Min(first, second));
        if (cut < Tightest)
        {
            throw new InvalidDataException($"A van needs {Tightest} m on both sides of the corner to back into a loading bay; it has {first:0.0} m and {second:0.0} m. It has to stop further on.");
        }

        var corner = start + (facing * first);
        var (from, to) = (corner - (facing * cut), corner + (street.Forward * cut));
        var points = new List<DrivePoint> { new(start, 0, 0) };
        const int steps = 48;
        for (var i = 0; i <= steps; i++)
        {
            var t = i / (float)steps;
            points.Add(new DrivePoint(from.Lerp(corner, t).Lerp(corner.Lerp(to, t), t), 0, 0));
        }

        points.Add(new DrivePoint(end, 0, 0));
        line = new DrivePath(points);
        road = street.Distance;
        inwards = (standing.From + 0.7, unloading.From - 0.3);
        outwards = (unloading.To + 0.6, standing.To - 0.3);
        var pace = line.Length / Math.Min(inwards.To - inwards.From, outwards.To - outwards.From);
        if (pace is <= 0 or > Fastest)
        {
            throw new InvalidDataException($"A van has {inwards.To - inwards.From:0} s to back {line.Length:0} m into a loading bay and {outwards.To - outwards.From:0} s to drive out; it needs at least {line.Length / Fastest:0} s for each.");
        }
    }

    /// <summary>Whether the van is off the road, or on its way there or back.</summary>
    /// <param name="time">In the feed's seconds.</param>
    /// <returns>False before it backs up and once it is in the street again.</returns>
    public bool Covers(double time) => time > inwards.From && time < outwards.To;

    /// <summary>The van at a moment.</summary>
    /// <param name="time">In the feed's seconds.</param>
    /// <returns>The pose; in reverse the speed is negative.</returns>
    public VehiclePose PoseAt(double time)
    {
        const double h = 0.15;
        var s = At(time);
        var (before, after) = (At(time - h), At(time + h));
        var speed = (after - before) / (2 * h);
        var forward = ForwardAt(s);
        var bend = ForwardAt(s - 0.7).AngleTo(ForwardAt(s + 0.7)) / 1.4;
        return new VehiclePose(
            line.PointAt(s) + (forward * RearAxle),
            forward,
            road + s - line.Length,
            speed,
            (after - (2 * s) + before) / (h * h),
            -bend * speed * speed,
            -Math.Atan(bend * WheelBase));
    }

    // How far along the line from the back door it is.
    private double At(double time)
    {
        if (time < (inwards.To + outwards.From) / 2)
        {
            return line.Length * (1 - Ease((time - inwards.From) / (inwards.To - inwards.From)));
        }

        return line.Length * Ease((time - outwards.From) / (outwards.To - outwards.From));
    }

    private Vector2 ForwardAt(double distance) => (line.PointAt(distance + 0.45) - line.PointAt(distance - 0.45)).Normalized();

    // A steady pace with an even start and stop.
    private static double Ease(double share)
    {
        var u = Math.Clamp(share, 0, 1);
        const double top = 1 / (1 - Soft);
        return u < Soft ? top * u * u / (2 * Soft)
            : u > 1 - Soft ? 1 - (top * (1 - u) * (1 - u) / (2 * Soft))
            : top * (u - (Soft / 2));
    }
}
