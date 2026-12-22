using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// The line a vehicle or a roll cage follows: a row of points with its corners rounded, measured along its length.
/// It also knows the marks of the points it was made from, so a distance along the map's centre lines can be turned
/// into a distance along the line.
/// </summary>
internal sealed class DrivePath
{
    private readonly List<Vector2> points = [];
    private readonly List<double> along = [];
    private readonly List<double> marks = [];

    /// <summary>Rounds the corners of a row of points.</summary>
    /// <param name="corners">At least two points, in driving order.</param>
    public DrivePath(IReadOnlyList<DrivePoint> corners)
    {
        ArgumentNullException.ThrowIfNull(corners);
        var kept = new List<DrivePoint>();
        foreach (var corner in corners)
        {
            if (kept.Count == 0 || kept[^1].At.DistanceTo(corner.At) > 0.05f)
            {
                kept.Add(corner);
            }
        }

        if (kept.Count < 2)
        {
            throw new ArgumentException("A path needs two points apart.", nameof(corners));
        }

        Add(kept[0].At, kept[0].Mark);
        for (var i = 1; i + 1 < kept.Count; i++)
        {
            Round(kept[i - 1], kept[i], kept[i + 1]);
        }

        Add(kept[^1].At, kept[^1].Mark);
    }

    /// <summary>The length in metres.</summary>
    public double Length => along[^1];

    /// <summary>The point at a distance along the line; before its start and past its end the line runs straight on.</summary>
    public Vector2 PointAt(double distance)
    {
        var i = PieceAt(along, distance);
        var length = along[i + 1] - along[i];
        return points[i] + ((points[i + 1] - points[i]) * (float)((distance - along[i]) / length));
    }

    /// <summary>The unit direction at a distance along the line.</summary>
    public Vector2 DirectionAt(double distance)
    {
        var i = PieceAt(along, distance);
        return (points[i + 1] - points[i]).Normalized();
    }

    /// <summary>The distance along the line of a mark, within the line.</summary>
    public double AtMark(double mark)
    {
        var i = PieceAt(marks, mark);
        var length = marks[i + 1] - marks[i];
        var share = length > 1e-9 ? Math.Clamp((mark - marks[i]) / length, 0, 1) : 0;
        return along[i] + ((along[i + 1] - along[i]) * share);
    }

    // A quadratic curve over the corner; slight bends are rounded over more metres than they need, so they look steered.
    private void Round(DrivePoint before, DrivePoint corner, DrivePoint after)
    {
        var into = corner.At - before.At;
        var out2 = after.At - corner.At;
        var turn = Math.Abs(into.AngleTo(out2));
        var cut = Math.Min(corner.Rounding, 0.46f * Math.Min(into.Length(), out2.Length()));
        if (turn < 0.01f || cut < 0.05f)
        {
            Add(corner.At, corner.Mark);
            return;
        }

        var start = corner.At - (into.Normalized() * cut);
        var end = corner.At + (out2.Normalized() * cut);
        var startMark = corner.Mark - ((corner.Mark - before.Mark) * cut / into.Length());
        var endMark = corner.Mark + ((after.Mark - corner.Mark) * cut / out2.Length());
        var steps = Math.Max(6, (int)(turn / 0.06f));
        for (var k = 0; k <= steps; k++)
        {
            var t = k / (float)steps;
            Add(start.Lerp(corner.At, t).Lerp(corner.At.Lerp(end, t), t), startMark + ((endMark - startMark) * t));
        }
    }

    private void Add(Vector2 at, double mark)
    {
        if (points.Count > 0)
        {
            var step = points[^1].DistanceTo(at);
            if (step < 1e-3f)
            {
                return;
            }

            along.Add(along[^1] + step);
        }
        else
        {
            along.Add(0);
        }

        points.Add(at);
        marks.Add(mark);
    }

    // The piece a value lies in: the last i with values[i] <= value, within the list.
    private static int PieceAt(List<double> values, double value)
    {
        var low = 0;
        var high = values.Count - 2;
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (values[middle] <= value)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }
}
