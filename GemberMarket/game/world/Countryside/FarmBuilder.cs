using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>
/// Farms: one under a great pyramid roof with a barn beside it, or a long house with the cowshed behind it and a silo.
/// Each says where the trees round it stand.
/// </summary>
internal static class FarmBuilder
{
    private static readonly string[] Bricks = ["#8d4a36", "#a1604a", "#94765a"];
    private static readonly string[] Roofs = ["#a5533a", "#4d4a48", "#8f7a58"];
    private static readonly Color Trim = new(0.94f, 0.92f, 0.87f);
    private static readonly Color Tarred = new(0.24f, 0.26f, 0.23f);

    /// <summary>A low square of brick under one great pyramid roof, a barn beside it, trees for shelter.</summary>
    /// <param name="structures">Where its walls and roofs are added.</param>
    /// <param name="glass">Where its windows are added.</param>
    /// <param name="random">The farm's own random stream.</param>
    /// <param name="middle">The middle of the house.</param>
    /// <param name="across">The way its front looks along.</param>
    /// <param name="along">The way to the barn.</param>
    /// <param name="level">The height of the land.</param>
    /// <returns>Where its trees stand.</returns>
    public static IEnumerable<Vector2> Pyramid(MeshBuilder structures, MeshBuilder glass, StableRandom random, Vector2 middle, Vector2 across, Vector2 along, float level)
    {
        ArgumentNullException.ThrowIfNull(structures);
        ArgumentNullException.ThrowIfNull(random);
        const float half = 8;
        var brick = Palette.Parse(random.Pick(Bricks));
        var roof = Palette.Parse(random.Pick(Roofs));
        var x = new Vector3(across.X, 0, across.Y);
        var z = new Vector3(along.X, 0, along.Y);
        using (structures.On(SurfaceKind.Brick))
        {
            structures.Prism(Footprint(middle, across, along, half, half), level - 0.2f, level + 2.9f, 0.1f, brick, brick);
        }

        using (structures.On(SurfaceKind.RoofTile))
        {
            Shapes.Pyramid(structures, Polygons.To3(middle, level + 2.75f), x, z, half + 0.7f, 9.2f, roof);
        }

        structures.Box(Polygons.To3(middle, level + 12.0f), x * 0.45f, Vector3.Up * 0.7f, z * 0.45f, brick, 0.05f);
        foreach (var normal in new[] { x, -x, z, -z })
        {
            var frame = FacadeFrame.Facing(Polygons.To3(middle, level) + (normal * half), normal, 2 * half);
            for (var i = 0; i < 4; i++)
            {
                Openings.Window(structures, glass, frame, 2.4f + (i * 3.7f), 0.9f, 1.1f, 1.3f, Trim, true);
            }
        }

        Barn(structures, middle + (along * 24), x, z, 5, 9, level, 3.2f, 6.6f, roof, brick);
        return Trees(middle, across, along, [(-14f, -13f), (-15f, -4f), (-14f, 6f), (-13f, 16f), (13f, -14f), (3f, -15f), (-5f, -16f)]);
    }

    /// <summary>A long house, its front under the same roof as the stable, with a cowshed and a silo behind it.</summary>
    /// <param name="structures">Where its walls and roofs are added.</param>
    /// <param name="glass">Where its windows are added.</param>
    /// <param name="random">The farm's own random stream.</param>
    /// <param name="middle">The middle of the house.</param>
    /// <param name="across">The way its long sides look.</param>
    /// <param name="along">The way to the cowshed, away from its front.</param>
    /// <param name="level">The height of the land.</param>
    /// <returns>Where its trees stand.</returns>
    public static IEnumerable<Vector2> Longhouse(MeshBuilder structures, MeshBuilder glass, StableRandom random, Vector2 middle, Vector2 across, Vector2 along, float level)
    {
        ArgumentNullException.ThrowIfNull(structures);
        ArgumentNullException.ThrowIfNull(random);
        var brick = Palette.Parse(random.Pick(Bricks));
        var roof = Palette.Parse(random.Pick(Roofs));
        var x = new Vector3(across.X, 0, across.Y);
        var z = new Vector3(along.X, 0, along.Y);
        const float wide = 5.2f;
        const float deep = 12;
        using (structures.On(SurfaceKind.Brick))
        {
            structures.Prism(Footprint(middle, across, along, wide, deep), level - 0.2f, level + 3.0f, 0.1f, brick, brick);
            Shapes.PitchedRoof(structures, Polygons.To3(middle), z, deep, x, wide, level + 3.0f, level + 8.0f, brick, brick);
        }

        using (structures.On(SurfaceKind.RoofTile))
        {
            Shapes.PitchedRoof(structures, Polygons.To3(middle), z, deep + 0.3f, x, wide + 0.6f, level + 2.85f, level + 8.25f, roof, brick, false);
        }

        foreach (var away in new[] { -deep + 3.4f, 1.5f })
        {
            structures.Box(Polygons.To3(middle + (along * away), level + 8.3f), x * 0.4f, Vector3.Up * 0.8f, z * 0.4f, brick, 0.05f);
        }

        var front = FacadeFrame.Facing(Polygons.To3(middle, level) - (z * deep), -z, 2 * wide);
        foreach (var u in new[] { 1.3f, 3.1f, 6.2f, 8.0f })
        {
            Openings.Window(structures, glass, front, u, 0.8f, 1.05f, 1.5f, Trim, true);
        }

        Openings.Window(structures, glass, front, 2.6f, 3.6f, 1.0f, 1.2f, Trim, true);
        Openings.Window(structures, glass, front, 6.8f, 3.6f, 1.0f, 1.2f, Trim, true);
        foreach (var side in new[] { x, -x })
        {
            var frame = FacadeFrame.Facing(Polygons.To3(middle, level) + (side * wide), side, 2 * deep);
            for (var i = 0; i < 6; i++)
            {
                Openings.Window(structures, glass, frame, 2.2f + (i * 3.6f), 1.0f, 1.0f, 1.2f, Trim, true);
            }
        }

        Barn(structures, middle + (along * 31) + (across * 9), x, z, 9, 15, level, 3.0f, 6.4f, new Color(0.47f, 0.47f, 0.45f), new Color(0.35f, 0.42f, 0.36f));
        Silo(structures, middle + (along * 24) - (across * 9), level);
        Silo(structures, middle + (along * 29) - (across * 9), level);
        return Trees(middle, across, along, [(-11f, -14f), (-13f, -4f), (11f, -15f), (13f, -6f), (12f, 4f), (-15f, 38f), (-15f, 46f), (0f, 50f), (10f, 51f), (21f, 48f)]);
    }

    private static void Barn(MeshBuilder structures, Vector2 middle, Vector3 x, Vector3 z, float wide, float deep, float level, float eaves, float ridge, Color roof, Color inside)
    {
        using (structures.On(SurfaceKind.Wood))
        {
            structures.Prism(Footprint(middle, new Vector2(x.X, x.Z), new Vector2(z.X, z.Z), wide, deep), level - 0.2f, level + eaves, 0.05f, Tarred, inside);
        }

        using (structures.On(SurfaceKind.RoofTile))
        {
            Shapes.PitchedRoof(structures, Polygons.To3(middle), z, deep + 0.3f, x, wide + 0.5f, level + eaves - 0.1f, level + ridge, roof, Tarred);
        }
    }

    private static void Silo(MeshBuilder structures, Vector2 middle, float level)
    {
        var tin = new Color(0.72f, 0.74f, 0.72f);
        Vector3[] Ring(float radius, float height) => Enumerable.Range(0, 12).Select(i => Polygons.To3(middle + (Vector2.FromAngle(i * Mathf.Tau / 12) * radius), level + height)).ToArray();
        EarthWorks.Loft(structures, [Ring(1.9f, -0.2f), Ring(1.9f, 7.5f), Ring(1.2f, 8.5f), Ring(0.2f, 8.9f)], (_, _) => tin);
    }

    private static Vector2[] Footprint(Vector2 middle, Vector2 across, Vector2 along, float wide, float deep) =>
    [
        middle - (across * wide) - (along * deep),
        middle + (across * wide) - (along * deep),
        middle + (across * wide) + (along * deep),
        middle - (across * wide) + (along * deep),
    ];

    private static IEnumerable<Vector2> Trees(Vector2 middle, Vector2 across, Vector2 along, (float U, float V)[] places) =>
        places.Select(p => middle + (across * p.U) + (along * p.V));
}
