using GemberMarket.Core.Map;
using Godot;

namespace GemberMarket.Presentation.World.Geometry;

/// <summary>
/// 2D helpers on the map plane (x east, y south, metres). Polygons are arrays of points, not closed.
/// Boolean operations go through Godot's Clipper; everything called per point is plain C#, so nothing is
/// marshalled in loops.
/// </summary>
internal static class Polygons
{
    /// <summary>Map points as Godot vectors.</summary>
    public static Vector2[] From(IEnumerable<MapPoint> points) => points.Select(p => new Vector2((float)p.X, (float)p.Y)).ToArray();

    /// <summary>A map point as a Godot vector.</summary>
    public static Vector2 From(MapPoint point) => new((float)point.X, (float)point.Y);

    /// <summary>A map position on the ground in 3D: (x, y) goes to (x, height, y).</summary>
    public static Vector3 To3(Vector2 point, float height = 0) => new(point.X, height, point.Y);

    /// <summary>The signed (shoelace) area: positive when the interior is left of each edge, reading x right and y up.</summary>
    public static float SignedArea(IReadOnlyList<Vector2> polygon)
    {
        ArgumentNullException.ThrowIfNull(polygon);
        var sum = 0.0;
        for (var i = 0; i < polygon.Count; i++)
        {
            var p = polygon[i];
            var q = polygon[(i + 1) % polygon.Count];
            sum += ((double)p.X * q.Y) - ((double)q.X * p.Y);
        }

        return (float)(sum / 2);
    }

    /// <summary>The polygon with positive signed area, so its interior is left of each edge.</summary>
    public static Vector2[] CounterClockwise(IReadOnlyList<Vector2> polygon)
    {
        var copy = polygon.ToArray();
        if (SignedArea(copy) < 0)
        {
            Array.Reverse(copy);
        }

        return copy;
    }

    /// <summary>The outward normal of an edge of a polygon with positive signed area.</summary>
    public static Vector2 OutwardNormal(Vector2 from, Vector2 to)
    {
        var d = (to - from).Normalized();
        return new Vector2(d.Y, -d.X);
    }

    /// <summary>A convex polygon with positive signed area moved inward by <paramref name="distance"/> on every edge.</summary>
    public static Vector2[] InsetConvex(Vector2[] ring, float distance)
    {
        ArgumentNullException.ThrowIfNull(ring);
        var inset = new Vector2[ring.Length];
        for (var i = 0; i < ring.Length; i++)
        {
            var previous = ring[(i + ring.Length - 1) % ring.Length];
            var p = ring[i];
            var next = ring[(i + 1) % ring.Length];
            var d0 = (p - previous).Normalized();
            var d1 = (next - p).Normalized();
            var n0 = new Vector2(-d0.Y, d0.X);
            var n1 = new Vector2(-d1.Y, d1.X);
            var a = p + (n0 * distance);
            var b = p + (n1 * distance);
            var cross = d0.Cross(d1);
            inset[i] = Math.Abs(cross) < 1e-5f ? b : a + (d0 * ((b - a).Cross(d1) / cross));
        }

        return inset;
    }

    /// <summary>The average of the vertices: inside any convex polygon, near the middle of most others.</summary>
    public static Vector2 Centre(IReadOnlyList<Vector2> polygon)
    {
        ArgumentNullException.ThrowIfNull(polygon);
        var sum = Vector2.Zero;
        foreach (var p in polygon)
        {
            sum += p;
        }

        return sum / Math.Max(1, polygon.Count);
    }

    /// <summary>The bounding rectangle.</summary>
    public static Rect2 Bounds(IReadOnlyList<Vector2> polygon)
    {
        ArgumentNullException.ThrowIfNull(polygon);
        var rect = new Rect2(polygon[0], Vector2.Zero);
        foreach (var p in polygon)
        {
            rect = rect.Expand(p);
        }

        return rect;
    }

    /// <summary>Whether a point is inside a polygon (even-odd rule).</summary>
    public static bool Contains(IReadOnlyList<Vector2> polygon, Vector2 point)
    {
        ArgumentNullException.ThrowIfNull(polygon);
        var inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var a = polygon[i];
            var b = polygon[j];
            if ((a.Y > point.Y) != (b.Y > point.Y) && point.X < ((b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y)) + a.X)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    /// <summary>The distance from a point to a line segment.</summary>
    public static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var lengthSquared = ab.LengthSquared();
        var t = lengthSquared < 1e-12f ? 0 : Math.Clamp((point - a).Dot(ab) / lengthSquared, 0, 1);
        return point.DistanceTo(a + (ab * t));
    }

    /// <summary>The distance from a point to a polygon's outline.</summary>
    public static float DistanceToOutline(IReadOnlyList<Vector2> polygon, Vector2 point)
    {
        ArgumentNullException.ThrowIfNull(polygon);
        var best = float.MaxValue;
        for (var i = 0; i < polygon.Count; i++)
        {
            best = Math.Min(best, DistanceToSegment(point, polygon[i], polygon[(i + 1) % polygon.Count]));
        }

        return best;
    }

    /// <summary>Where two polygons overlap; may be several pieces.</summary>
    public static List<Vector2[]> Intersect(Vector2[] a, Vector2[] b) =>
        Geometry2D.IntersectPolygons(a, b).Where(p => p.Length >= 3).ToList();

    /// <summary>A polygon grown (positive) or shrunk (negative) by a distance, with round corners; the largest piece.</summary>
    public static Vector2[] Offset(Vector2[] polygon, float distance)
    {
        var pieces = Geometry2D.OffsetPolygon(polygon, distance, Geometry2D.PolyJoinType.Round);
        return pieces.Count == 0 ? [] : pieces.OrderByDescending(p => Math.Abs(SignedArea(p))).First();
    }

    /// <summary>
    /// A region with holes cut out, as simple polygons only, so each can be triangulated. Where a hole would end
    /// up wholly inside a piece, the piece is halved first, so the cut always reaches the piece's edge.
    /// </summary>
    public static List<Vector2[]> Subtract(Vector2[] region, IEnumerable<Vector2[]> holes)
    {
        ArgumentNullException.ThrowIfNull(holes);
        var pieces = new List<Vector2[]> { region };
        foreach (var hole in holes)
        {
            var holeBounds = Bounds(hole);
            var next = new List<Vector2[]>(pieces.Count + 2);
            foreach (var piece in pieces)
            {
                Cut(piece, hole, holeBounds, next, 0);
            }

            pieces = next;
        }

        return pieces;
    }

    private static void Cut(Vector2[] piece, Vector2[] hole, Rect2 holeBounds, List<Vector2[]> into, int depth)
    {
        var bounds = Bounds(piece);
        if (!bounds.Intersects(holeBounds))
        {
            into.Add(piece);
            return;
        }

        var result = Geometry2D.ClipPolygons(piece, hole);
        var orientations = result.Select(p => SignedArea(p) > 0).Distinct().Count();
        if (orientations <= 1 || depth > 12)
        {
            into.AddRange(result.Where(p => p.Length >= 3 && Math.Abs(SignedArea(p)) > 0.01f));
            return;
        }

        // The hole fell wholly inside: halve the piece across its longer side and cut each half.
        foreach (var part in Halves(piece))
        {
            Cut(part, hole, holeBounds, into, depth + 1);
        }
    }

    /// <summary>A polygon cut in two across the longer side of its bounds.</summary>
    public static List<Vector2[]> Halves(Vector2[] piece)
    {
        var bounds = Bounds(piece);
        var half = bounds.Size.X >= bounds.Size.Y
            ? new Vector2(bounds.Size.X / 2, bounds.Size.Y)
            : new Vector2(bounds.Size.X, bounds.Size.Y / 2);
        var first = new Rect2(bounds.Position, half).Grow(0.01f);
        var second = new Rect2(bounds.Position + (bounds.Size - half), half).Grow(0.01f);
        return [.. Intersect(piece, Corners(first)), .. Intersect(piece, Corners(second))];
    }

    /// <summary>A rectangle's corners as a polygon.</summary>
    public static Vector2[] Corners(Rect2 rect) =>
    [
        rect.Position,
        new Vector2(rect.End.X, rect.Position.Y),
        rect.End,
        new Vector2(rect.Position.X, rect.End.Y),
    ];
}
