using Godot;

namespace GemberMarket.Presentation.World.Geometry;

/// <summary>An open line on the map (a segment's centre line, a lot's front) measured along its length.</summary>
internal sealed class Polyline
{
    private readonly Vector2[] points;
    private readonly float[] distances;

    /// <summary>A line through the points, in order; repeated points are dropped.</summary>
    public Polyline(IEnumerable<Vector2> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        var kept = new List<Vector2>();
        foreach (var p in points)
        {
            if (kept.Count == 0 || kept[^1].DistanceTo(p) > 1e-3f)
            {
                kept.Add(p);
            }
        }

        this.points = kept.ToArray();
        distances = new float[this.points.Length];
        for (var i = 1; i < this.points.Length; i++)
        {
            distances[i] = distances[i - 1] + this.points[i - 1].DistanceTo(this.points[i]);
        }
    }

    /// <summary>The points, without copying.</summary>
    public IReadOnlyList<Vector2> Points => points;

    /// <summary>The length in metres.</summary>
    public float Length => distances.Length == 0 ? 0 : distances[^1];

    /// <summary>The first point.</summary>
    public Vector2 Start => points[0];

    /// <summary>The last point.</summary>
    public Vector2 End => points[^1];

    /// <summary>The point at a distance along the line, clamped to its ends.</summary>
    public Vector2 PointAt(float distance)
    {
        var i = PieceAt(distance);
        var length = distances[i + 1] - distances[i];
        var t = length > 0 ? Math.Clamp((distance - distances[i]) / length, 0, 1) : 0;
        return points[i].Lerp(points[i + 1], t);
    }

    /// <summary>The unit direction of the line at a distance along it.</summary>
    public Vector2 DirectionAt(float distance)
    {
        var i = PieceAt(distance);
        return (points[i + 1] - points[i]).Normalized();
    }

    /// <summary>The part of the line between two distances, ends included.</summary>
    public Vector2[] Slice(float from, float to)
    {
        from = Math.Clamp(from, 0, Length);
        to = Math.Clamp(to, from, Length);
        var slice = new List<Vector2> { PointAt(from) };
        for (var i = 1; i < points.Length - 1; i++)
        {
            if (distances[i] > from + 1e-3f && distances[i] < to - 1e-3f)
            {
                slice.Add(points[i]);
            }
        }

        slice.Add(PointAt(to));
        return slice.ToArray();
    }

    /// <summary>The shortest distance from a point to the line.</summary>
    public float DistanceTo(Vector2 point)
    {
        var best = float.MaxValue;
        for (var i = 0; i + 1 < points.Length; i++)
        {
            best = Math.Min(best, Polygons.DistanceToSegment(point, points[i], points[i + 1]));
        }

        return best;
    }

    /// <summary>The distance along the line of the point on it nearest to <paramref name="point"/>.</summary>
    public float Project(Vector2 point)
    {
        var best = float.MaxValue;
        var along = 0f;
        for (var i = 0; i + 1 < points.Length; i++)
        {
            var ab = points[i + 1] - points[i];
            var lengthSquared = ab.LengthSquared();
            var t = lengthSquared < 1e-12f ? 0 : Math.Clamp((point - points[i]).Dot(ab) / lengthSquared, 0, 1);
            var distance = point.DistanceTo(points[i] + (ab * t));
            if (distance < best)
            {
                best = distance;
                along = distances[i] + (t * (distances[i + 1] - distances[i]));
            }
        }

        return along;
    }

    /// <summary>
    /// A line moved sideways by <paramref name="offset"/>: positive to the side of (-dy, dx), which is the right
    /// of the direction of travel on the map (y runs south). Corners are mitred, the mitre capped at twice the offset.
    /// </summary>
    public static Vector2[] Offset(IReadOnlyList<Vector2> line, float offset)
    {
        ArgumentNullException.ThrowIfNull(line);
        var result = new Vector2[line.Count];
        for (var i = 0; i < line.Count; i++)
        {
            var before = i > 0 ? (line[i] - line[i - 1]).Normalized() : (line[i + 1] - line[i]).Normalized();
            var after = i + 1 < line.Count ? (line[i + 1] - line[i]).Normalized() : before;
            var n0 = new Vector2(-before.Y, before.X);
            var n1 = new Vector2(-after.Y, after.X);
            var mitre = (n0 + n1).Normalized();
            var scale = mitre.Dot(n1);
            var length = Math.Abs(scale) < 0.5f ? 2 * offset : offset / scale;
            result[i] = line[i] + (mitre * length);
        }

        return result;
    }

    private int PieceAt(float distance)
    {
        var i = 0;
        while (i < points.Length - 2 && distances[i + 1] < distance)
        {
            i++;
        }

        return i;
    }
}
