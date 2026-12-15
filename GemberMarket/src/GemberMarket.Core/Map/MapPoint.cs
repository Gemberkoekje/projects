namespace GemberMarket.Core.Map;

/// <summary>
/// A point on the flat map in metres: x runs east, y runs south (as on screen and in the SVG preview).
/// Godot places it at (x, 0, y), so north is -Z. Written in content as [x, y].
/// </summary>
/// <param name="X">Metres east.</param>
/// <param name="Y">Metres south.</param>
public readonly record struct MapPoint(double X, double Y)
{
    /// <summary>The straight-line distance to another point.</summary>
    /// <param name="other">The other point.</param>
    /// <returns>The distance in metres.</returns>
    public double DistanceTo(MapPoint other)
    {
        var dx = other.X - X;
        var dy = other.Y - Y;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }
}
