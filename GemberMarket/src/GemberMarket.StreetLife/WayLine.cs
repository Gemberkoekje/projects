namespace GemberMarket.StreetLife;

/// <summary>A line to move along, measured along its length: a row of points on the map, x east and y south in metres.</summary>
public sealed class WayLine
{
    private readonly Vector2[] points;
    private readonly float[] along;

    /// <summary>Creates a line; points closer than a millimetre to the one before are left out.</summary>
    /// <param name="points">At least two points apart.</param>
    /// <exception cref="ArgumentException">There are no two points apart.</exception>
    public WayLine(IEnumerable<Vector2> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        var kept = new List<Vector2>();
        foreach (var point in points)
        {
            if (kept.Count == 0 || Vector2.Distance(kept[^1], point) > 1e-3f)
            {
                kept.Add(point);
            }
        }

        if (kept.Count < 2)
        {
            throw new ArgumentException("A line needs two points apart.", nameof(points));
        }

        this.points = [.. kept];
        along = new float[kept.Count];
        for (var i = 1; i < kept.Count; i++)
        {
            along[i] = along[i - 1] + Vector2.Distance(kept[i - 1], kept[i]);
        }
    }

    /// <summary>The length in metres.</summary>
    public float Length => along[^1];

    /// <summary>The points.</summary>
    public IReadOnlyList<Vector2> Points => points;

    /// <summary>The unit vector to the right of a direction: y runs south.</summary>
    public static Vector2 Right(Vector2 forward) => new(-forward.Y, forward.X);

    /// <summary>The point at a distance along the line; before its start and past its end it runs straight on.</summary>
    public Vector2 PointAt(float distance)
    {
        var i = PieceAt(distance);
        return points[i] + ((points[i + 1] - points[i]) * ((distance - along[i]) / (along[i + 1] - along[i])));
    }

    /// <summary>The unit direction at a distance along the line.</summary>
    public Vector2 DirectionAt(float distance)
    {
        var i = PieceAt(distance);
        return Vector2.Normalize(points[i + 1] - points[i]);
    }

    /// <summary>The place on the line nearest to a point, as a distance along it, and how far the point is from there.</summary>
    public (float Along, float Away) Project(Vector2 point)
    {
        var best = float.MaxValue;
        var at = 0f;
        for (var i = 0; i + 1 < points.Length; i++)
        {
            var piece = points[i + 1] - points[i];
            var t = Math.Clamp(Vector2.Dot(point - points[i], piece) / piece.LengthSquared(), 0, 1);
            var away = Vector2.DistanceSquared(point, points[i] + (piece * t));
            if (away < best)
            {
                best = away;
                at = along[i] + (piece.Length() * t);
            }
        }

        return (at, MathF.Sqrt(best));
    }

    /// <summary>The points of a stretch of the line, its ends included; none so close to an end that its direction there is a fluke.</summary>
    public Vector2[] Slice(float from, float to)
    {
        var result = new List<Vector2> { PointAt(from) };
        for (var i = 0; i < points.Length; i++)
        {
            if (along[i] > from + 0.8f && along[i] < to - 0.8f)
            {
                result.Add(points[i]);
            }
        }

        result.Add(PointAt(to));
        return [.. result];
    }

    /// <summary>A row of points beside another, at a distance to its right (negative: to its left), mitred in its bends.</summary>
    public static Vector2[] Beside(IReadOnlyList<Vector2> line, float right)
    {
        ArgumentNullException.ThrowIfNull(line);
        var result = new Vector2[line.Count];
        for (var i = 0; i < line.Count; i++)
        {
            var before = Vector2.Normalize(i > 0 ? line[i] - line[i - 1] : line[1] - line[0]);
            var after = Vector2.Normalize(i + 1 < line.Count ? line[i + 1] - line[i] : line[i] - line[i - 1]);
            var across = Right(Vector2.Normalize(before + after));
            result[i] = line[i] + (across * (right / Math.Max(0.5f, Vector2.Dot(across, Right(after)))));
        }

        return result;
    }

    /// <summary>
    /// A row of points with its bends rounded: a curve from <paramref name="cut"/> metres before each to as far after it,
    /// or less where it would come further than <paramref name="off"/> metres from the bend.
    /// </summary>
    public static Vector2[] Rounded(IReadOnlyList<Vector2> line, float cut, float off)
    {
        ArgumentNullException.ThrowIfNull(line);
        var result = new List<Vector2> { line[0] };
        for (var i = 1; i + 1 < line.Count; i++)
        {
            var into = line[i] - line[i - 1];
            var from = line[i + 1] - line[i];
            var turn = Math.Abs(MathF.Atan2((into.X * from.Y) - (into.Y * from.X), Vector2.Dot(into, from)));
            var reach = Math.Min(Math.Min(cut, 2 * off / MathF.Max(1e-3f, MathF.Sin(turn / 2))), 0.48f * Math.Min(into.Length(), from.Length()));
            if (turn < 0.01f || reach < 0.05f)
            {
                result.Add(line[i]);
                continue;
            }

            var start = line[i] - (Vector2.Normalize(into) * reach);
            var end = line[i] + (Vector2.Normalize(from) * reach);
            var steps = Math.Max(3, (int)(turn / 0.10f));
            for (var k = 0; k <= steps; k++)
            {
                var t = k / (float)steps;
                result.Add(Vector2.Lerp(Vector2.Lerp(start, line[i], t), Vector2.Lerp(line[i], end, t), t));
            }
        }

        result.Add(line[^1]);
        return [.. result];
    }

    /// <summary>A smooth curve from one point and direction to another: as wide an arc as fits, with straight ends.</summary>
    public static Vector2[] Curve(Vector2 from, Vector2 leaving, Vector2 to, Vector2 arriving)
    {
        // Where the two directions meet between the points, the longer leg starts or ends straight.
        var sharp = (leaving.X * arriving.Y) - (leaving.Y * arriving.X);
        var gap = to - from;
        if (Math.Abs(sharp) > 0.15f)
        {
            var before = ((gap.X * arriving.Y) - (gap.Y * arriving.X)) / sharp;
            var after = ((leaving.X * gap.Y) - (leaving.Y * gap.X)) / sharp;
            var both = Math.Min(before, after);
            if (both > 1 && Math.Max(before, after) > both + 0.3f)
            {
                var arc = Curve(from + (leaving * (before - both)), leaving, to - (arriving * (after - both)), arriving);
                return before > after ? [from, .. arc] : [.. arc, to];
            }
        }

        var turn = Math.Abs(MathF.Atan2((leaving.X * arriving.Y) - (leaving.Y * arriving.X), Vector2.Dot(leaving, arriving)));
        var half = Math.Max(turn / 2, 1e-3f);
        var handle = Vector2.Distance(from, to) * (2f / 3) * MathF.Tan(half / 2) / MathF.Sin(half);
        var a = from + (leaving * handle);
        var b = to - (arriving * handle);
        var steps = Math.Clamp((int)(Vector2.Distance(from, to) / 0.8f), 4, 40);
        var result = new Vector2[steps + 1];
        for (var k = 0; k <= steps; k++)
        {
            var t = k / (float)steps;
            var u = 1 - t;
            result[k] = (from * (u * u * u)) + (a * (3 * u * u * t)) + (b * (3 * u * t * t)) + (to * (t * t * t));
        }

        return result;
    }

    // The last piece that starts at or before a distance, within the line.
    private int PieceAt(float distance)
    {
        var low = 0;
        var high = points.Length - 2;
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (along[middle] <= distance)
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
