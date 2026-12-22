using Godot;

namespace GemberMarket.Presentation.World.Geometry;

/// <summary>
/// A line over the map with a height at every point of it, such as a railway that climbs over a road: a
/// <see cref="Polyline"/> for where it goes and a function of the distance along it for how high it is there.
/// </summary>
internal sealed class HeightLine
{
    private readonly Func<float, float> height;

    /// <summary>A line with the height that a function gives.</summary>
    /// <param name="line">The line on the map.</param>
    /// <param name="height">The height at a distance along it.</param>
    public HeightLine(Polyline line, Func<float, float> height)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(height);
        Line = line;
        this.height = height;
    }

    /// <summary>The line on the map.</summary>
    public Polyline Line { get; }

    /// <summary>The length on the map, in metres.</summary>
    public float Length => Line.Length;

    /// <summary>A line through points of [x, y, height], the height even between them.</summary>
    /// <param name="points">The points.</param>
    /// <returns>The line.</returns>
    public static HeightLine Through(IReadOnlyList<IReadOnlyList<double>> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        var line = new Polyline(points.Select(p => new Vector2((float)p[0], (float)p[1])));
        var marks = new (float Along, float Height)[points.Count];
        for (var i = 1; i < points.Count; i++)
        {
            var step = new Vector2((float)(points[i][0] - points[i - 1][0]), (float)(points[i][1] - points[i - 1][1])).Length();
            marks[i].Along = marks[i - 1].Along + step;
        }

        for (var i = 0; i < points.Count; i++)
        {
            marks[i].Height = (float)points[i][2];
        }

        return new HeightLine(line, at =>
        {
            var i = Array.FindIndex(marks, m => m.Along >= at);
            if (i <= 0)
            {
                return i < 0 ? marks[^1].Height : marks[0].Height;
            }

            var (a, b) = (marks[i - 1], marks[i]);
            return Mathf.Lerp(a.Height, b.Height, (at - a.Along) / Math.Max(b.Along - a.Along, 1e-4f));
        });
    }

    /// <summary>The height at a distance along the line.</summary>
    public float HeightAt(float along) => height(along);

    /// <summary>The point at a distance along the line, so far to the right of it and so far above it.</summary>
    public Vector3 At(float along, float right = 0, float up = 0)
    {
        var at = Line.PointAt(along);
        if (right != 0)
        {
            at += RightAt(along) * right;
        }

        return Polygons.To3(at, height(along) + up);
    }

    /// <summary>The way to the right of the line's direction, turning evenly through its bends.</summary>
    public Vector2 RightAt(float along)
    {
        const float reach = 4;
        var chord = Line.PointAt(along + reach) - Line.PointAt(along - reach);
        var direction = chord.LengthSquared() > 1e-6f ? chord.Normalized() : Line.DirectionAt(along);
        return new Vector2(-direction.Y, direction.X);
    }

    /// <summary>The direction of the line in space at a distance along it, a unit vector.</summary>
    public Vector3 DirectionAt(float along)
    {
        const float reach = 1;
        var (from, to) = (Math.Max(0, along - reach), Math.Min(Length, along + reach));
        return (At(to) - At(from)).Normalized();
    }

    /// <summary>Distances along the line from one to another, both included, no further apart than <paramref name="step"/>.</summary>
    public static IReadOnlyList<float> Stations(float from, float to, float step)
    {
        var count = Math.Max(1, (int)MathF.Ceiling((to - from) / step));
        return Enumerable.Range(0, count + 1).Select(i => from + ((to - from) * i / count)).ToArray();
    }
}
