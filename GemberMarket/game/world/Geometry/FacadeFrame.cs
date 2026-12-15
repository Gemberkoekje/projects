using Godot;

namespace GemberMarket.Presentation.World.Geometry;

/// <summary>
/// A vertical plane to place parts on, such as a facade: u runs along it to the right as seen from outside,
/// v runs up, n runs out of it (towards the street for a front).
/// </summary>
/// <param name="Origin">The point at u = 0, v = 0, n = 0, e.g. a facade's bottom-left corner.</param>
/// <param name="U">The unit direction along the plane, horizontal.</param>
/// <param name="N">The unit direction out of the plane, horizontal.</param>
internal readonly record struct FacadeFrame(Vector3 Origin, Vector3 U, Vector3 N)
{
    /// <summary>A frame on the ground from a start point towards an end point, facing to the right of that direction.</summary>
    public static FacadeFrame Along(Vector3 from, Vector3 to)
    {
        var u = new Vector3(to.X - from.X, 0, to.Z - from.Z).Normalized();
        return new FacadeFrame(from, u, u.Cross(Vector3.Up));
    }

    /// <summary>A frame on the face of a solid: <paramref name="normal"/> points out of the face, u runs along it from its left edge.</summary>
    public static FacadeFrame Facing(Vector3 bottomCentre, Vector3 normal, float width)
    {
        var u = Vector3.Up.Cross(normal).Normalized();
        return new FacadeFrame(bottomCentre - (u * (width / 2)), u, normal.Normalized());
    }

    /// <summary>The point at u along, v up and n out.</summary>
    public Vector3 At(float u, float v, float n = 0) => Origin + (U * u) + (Vector3.Up * v) + (N * n);

    /// <summary>This frame moved along, up and out.</summary>
    public FacadeFrame Moved(float u, float v, float n) => this with { Origin = At(u, v, n) };
}
