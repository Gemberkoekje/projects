using Godot;

namespace GemberMarket.Presentation.World.Geometry;

/// <summary>
/// Smooth, repeatable noise over the map, for gentle colour variation in grass and paving: random values on a
/// square lattice, blended between lattice points. Like everything in the world, it depends only on its inputs.
/// </summary>
internal static class ValueNoise
{
    /// <summary>A value in [0, 1) that changes smoothly over about <paramref name="scale"/> metres.</summary>
    public static float At(Vector2 point, float scale, ulong seed)
    {
        var x = point.X / scale;
        var y = point.Y / scale;
        var ix = (long)Math.Floor(x);
        var iy = (long)Math.Floor(y);
        var fx = Smooth(x - ix);
        var fy = Smooth(y - iy);
        var top = Mathf.Lerp(Lattice(ix, iy, seed), Lattice(ix + 1, iy, seed), fx);
        var bottom = Mathf.Lerp(Lattice(ix, iy + 1, seed), Lattice(ix + 1, iy + 1, seed), fx);
        return Mathf.Lerp(top, bottom, fy);
    }

    private static float Smooth(float t) => t * t * (3 - (2 * t));

    private static float Lattice(long x, long y, ulong seed)
    {
        var z = seed ^ ((ulong)x * 0x9E3779B97F4A7C15UL) ^ ((ulong)y * 0xC2B2AE3D27D4EB4FUL);
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 40) * (1f / (1 << 24));
    }
}
