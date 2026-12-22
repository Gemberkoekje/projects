using Godot;

namespace GemberMarket.Presentation.World.Geometry;

/// <summary>A doorway in one wall of a building, from the ground up. The default value is no doorway.</summary>
/// <param name="Frame">The wall it is in: the hole lies in the wall that faces the same way.</param>
/// <param name="From">Where it starts, along the frame.</param>
/// <param name="To">Where it ends.</param>
/// <param name="Top">How high it is.</param>
internal readonly record struct WallHole(FacadeFrame Frame, float From, float To, float Top)
{
    /// <summary>The upright pieces a wall is built from: the whole wall, or what is left and right of the hole and above it.</summary>
    /// <param name="p">One end of the wall on the map.</param>
    /// <param name="q">Its other end.</param>
    /// <param name="facing">Which way it faces.</param>
    /// <param name="bottom">Where the wall starts.</param>
    /// <returns>Each piece's ends and its lowest point; every piece reaches the wall's top.</returns>
    public IEnumerable<(Vector2 From, Vector2 To, float Bottom)> WallPieces(Vector2 p, Vector2 q, Vector3 facing, float bottom)
    {
        if (To <= From || facing.Dot(Frame.N) < 0.999f)
        {
            return [(p, q, bottom)];
        }

        var u = new Vector2(Frame.U.X, Frame.U.Z);
        var origin = new Vector2(Frame.Origin.X, Frame.Origin.Z);
        var (a, b) = (p - origin).Dot(u) <= (q - origin).Dot(u) ? (p, q) : (q, p);
        var left = origin + (u * From);
        var right = origin + (u * To);
        return (left - a).Dot(u) <= 0 || (b - right).Dot(u) <= 0
            ? [(p, q, bottom)]
            : [(a, left, bottom), (left, right, Top), (right, b, bottom)];
    }
}
