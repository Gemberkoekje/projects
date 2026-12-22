using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Lays out the ground round the houses. A back garden has hedges or fences round a lawn, a terrace of slabs against the
/// house, and by chance a shed, a vegetable plot, a bed of flowers and bushes. A yard in the old town is paved,
/// inside brick walls, with a tub or two of green. A front garden has a low hedge and a path to the door; a shop has
/// slabs up to the pavement instead.
/// </summary>
internal sealed class GardenBuilder
{
    private readonly StreetRules rules;

    /// <summary>A builder with the street kit's rules.</summary>
    public GardenBuilder(StreetRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        this.rules = rules;
    }

    /// <summary>The outlines of the gardens, for loose bushes to keep out of.</summary>
    public List<Vector2[]> Outlines { get; } = [];

    /// <summary>Round bushes: where, how large and which green or bloom.</summary>
    public List<(Vector2 At, float Radius, Color Colour)> Bushes { get; } = [];

    /// <summary>Lays out every yard.</summary>
    public void Build(MeshBuilder ground, MeshBuilder structures, IReadOnlyList<Yard> yards)
    {
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(structures);
        ArgumentNullException.ThrowIfNull(yards);
        foreach (var yard in yards)
        {
            var random = StableRandom.For(yard.Key, yard.Index, "layout");
            switch (yard.Kind)
            {
                case YardKind.Court:
                    Pave(ground, structures, yard.Outline, random);
                    break;
                case YardKind.Garden:
                    LayOut(ground, structures, yard.Outline, random);
                    break;
                case YardKind.Front:
                    Front(ground, structures, yard, StableRandom.For(yard.Key, yard.Index, "front garden"));
                    break;
                case YardKind.Forecourt:
                    using (ground.On(SurfaceKind.Slab))
                    {
                        ground.Flat(yard.Outline, Layers.Garden, Palette.Shade(Palette.Parse(rules.Pavement), 0.94f));
                    }

                    break;
                default:
                    break;
            }

            Outlines.Add(yard.Outline);
        }
    }

    private void Pave(MeshBuilder ground, MeshBuilder structures, Vector2[] outline, StableRandom random)
    {
        Vector2 At(float a, float b) => outline[1].Lerp(outline[0], a).Lerp(outline[2].Lerp(outline[3], a), b);
        var green = random.Chance(0.3);
        using (ground.On(green ? SurfaceKind.Grass : random.Chance(0.5) ? SurfaceKind.Slab : SurfaceKind.Clinker))
        {
            var paving = Palette.Shade(Palette.Parse(rules.Pavement), random.Range(0.72, 0.98));
            ground.Flat(outline, Layers.Garden, green ? Palette.Shade(Palette.Parse(rules.Dressing.Lawn), random.Range(0.86, 1.08)) : paving);
        }

        var brick = Palette.Shade(Palette.Parse(random.Pick(YardWalls)), random.Range(0.9, 1.08));
        foreach (var (p, q) in new[] { (outline[1], outline[2]), (outline[2], outline[3]) })
        {
            var (a, b) = (Polygons.To3(p), Polygons.To3(q));
            using (structures.On(SurfaceKind.Brick))
            {
                structures.Box(((a + b) / 2) + (Vector3.Up * 0.9f), (b - a) / 2, Vector3.Up * 0.95f, (b - a).Cross(Vector3.Up).Normalized() * 0.11f, brick);
            }
        }

        for (var i = random.Between(0, 3); i > 0; i--)
        {
            var colour = Palette.Parse(random.Pick(random.Chance(0.25) ? rules.Dressing.Flowers : rules.Dressing.Hedges));
            Bushes.Add((At(random.Chance(0.5) ? 0.12f : 0.88f, random.Range(0.3, 0.92)), random.Range(0.4, 0.95), Palette.Shade(colour, random.Range(0.95, 1.25))));
        }
    }

    // A lawn or gravel behind a knee-high hedge, with a path from the door to the pavement.
    private void Front(MeshBuilder ground, MeshBuilder structures, Yard yard, StableRandom random)
    {
        var outline = yard.Outline;
        Vector2 At(float a, float b) => outline[1].Lerp(outline[0], a).Lerp(outline[2].Lerp(outline[3], a), b);
        var width = outline[2].DistanceTo(outline[3]);
        var gravel = random.Chance(0.25);
        using (ground.On(gravel ? SurfaceKind.Gravel : SurfaceKind.Grass))
        {
            ground.Flat(outline, Layers.Garden, gravel ? Palette.Shade(Palette.Parse(rules.Dressing.ParkPath), random.Range(0.9, 1.1)) : Palette.Shade(Palette.Parse(rules.Dressing.Lawn), random.Range(0.86, 1.12)));
        }

        var half = 0.62f / width;
        var door = Math.Clamp(yard.Door, half * 1.5f, 1 - (half * 1.5f));
        using (ground.On(random.Chance(0.5) ? SurfaceKind.Slab : SurfaceKind.Clinker))
        {
            ground.Flat([At(door - half, 0), At(door + half, 0), At(door + half, 1), At(door - half, 1)], Layers.GardenPath, Palette.Shade(Palette.Parse(rules.Pavement), random.Range(0.75, 1.0)));
        }

        var green = Palette.Shade(Palette.Parse(random.Pick(rules.Dressing.Hedges)), random.Range(0.9, 1.15));
        var height = random.Range(0.28, 0.5);
        using (structures.On(SurfaceKind.Hedge))
        {
            foreach (var (p, q) in new[] { (At(0.01f, 0.06f), At(0.01f, 0.97f)), (At(0.01f, 0.97f), At(door - half, 0.97f)), (At(door + half, 0.97f), At(0.99f, 0.97f)), (At(0.99f, 0.06f), At(0.99f, 0.97f)) })
            {
                var (a, b) = (Polygons.To3(p), Polygons.To3(q));
                if (a.DistanceTo(b) > 0.4f)
                {
                    structures.Box(((a + b) / 2) + (Vector3.Up * height), (b - a) / 2, Vector3.Up * height, (b - a).Cross(Vector3.Up).Normalized() * 0.2f, green, 0.08f);
                }
            }
        }

        for (var i = random.Between(1, 4); i > 0; i--)
        {
            var a = random.Range(0.1, 0.9);
            if (Math.Abs(a - door) < half * 2)
            {
                continue;
            }

            var colour = Palette.Parse(random.Pick(random.Chance(0.5) ? rules.Dressing.Flowers : rules.Dressing.Hedges));
            Bushes.Add((At(a, random.Range(0.15, 0.8)), random.Range(0.25, 0.55), Palette.Shade(colour, random.Range(0.95, 1.25))));
        }
    }

    private static readonly string[] YardWalls = ["#8d5a47", "#a5725e", "#7f5546", "#b39a80"];

    private void LayOut(MeshBuilder ground, MeshBuilder structures, Vector2[] outline, StableRandom random)
    {
        var dressing = rules.Dressing;
        var (houseRight, houseLeft, farLeft, farRight) = (outline[0], outline[1], outline[2], outline[3]);

        // A point by shares: a from the left side to the right, b from the house to the far end.
        Vector2 At(float a, float b) => houseLeft.Lerp(houseRight, a).Lerp(farLeft.Lerp(farRight, a), b);
        Vector2[] Bed(float a0, float a1, float b0, float b1) => [At(a0, b0), At(a1, b0), At(a1, b1), At(a0, b1)];
        var depth = houseLeft.DistanceTo(farLeft);
        var width = farLeft.DistanceTo(farRight);
        using (ground.On(SurfaceKind.Grass))
        {
            ground.Flat(outline, Layers.Garden, Palette.Shade(Palette.Parse(rules.Dressing.Lawn), random.Range(0.86, 1.12)));
        }

        var terrace = Math.Clamp(random.Range(2.2, 3.6) / depth, 0.1f, 0.6f);
        using (ground.On(random.Chance(0.5) ? SurfaceKind.Slab : SurfaceKind.Clinker))
        {
            ground.Flat(Bed(0.02f, 0.98f, 0, terrace), Layers.GardenPath, Palette.Shade(Palette.Parse(rules.Pavement), random.Range(0.72, 1.0)));
        }

        // The left side and the far end; the neighbour draws the right one, but for the last house in a row.
        var hedge = random.Chance(0.6);
        var green = Palette.Shade(Palette.Parse(random.Pick(dressing.Hedges)), random.Range(0.9, 1.1));
        var fence = random.Pick(Fences);
        foreach (var (p, q) in new[] { (houseLeft, farLeft), (farLeft, farRight), (farRight, houseRight) })
        {
            Boundary(structures, p, q, hedge, green, Palette.Parse(fence));
        }

        var shedRight = random.Chance(0.5);
        if (depth > 6.5f && random.Chance(dressing.ShedChance))
        {
            Shed(structures, At(shedRight ? 0.78f : 0.22f, 1 - (1.7f / depth)), (farRight - farLeft).Normalized(), Math.Min(1.4f, width * 0.2f), random);
        }

        if (depth > 7 && random.Chance(dressing.VegetableChance))
        {
            Vegetables(ground, structures, Bed(shedRight ? 0.08f : 0.52f, shedRight ? 0.48f : 0.92f, 0.62f, 0.94f), random);
        }

        // A border of flowers and bushes along one side.
        var side = random.Chance(0.5) ? 0.10f : 0.90f;
        for (var b = terrace + 0.08f; b < 0.6f; b += random.Range(0.10, 0.22))
        {
            var bloom = random.Chance(0.4);
            var colour = bloom ? Palette.Parse(random.Pick(dressing.Flowers)) : Palette.Parse(random.Pick(dressing.Hedges));
            Bushes.Add((At(side, b), random.Range(0.35, 0.75), Palette.Shade(colour, random.Range(0.95, 1.25))));
        }
    }

    private static readonly string[] Fences = ["#8a6a48", "#6e5a44", "#e7e2d6", "#54604f"];

    private static void Boundary(MeshBuilder mesh, Vector2 p, Vector2 q, bool hedge, Color green, Color fence)
    {
        var a = Polygons.To3(p);
        var b = Polygons.To3(q);
        var along = (b - a) / 2;
        var side = along.Cross(Vector3.Up).Normalized();
        if (hedge)
        {
            using (mesh.On(SurfaceKind.Hedge))
            {
                mesh.Box(((a + b) / 2) + (Vector3.Up * 0.6f), along, Vector3.Up * 0.66f, side * 0.3f, green, 0.12f);
            }

            return;
        }

        foreach (var y in new[] { 0.45f, 1.0f })
        {
            mesh.Box(((a + b) / 2) + (Vector3.Up * y), along, Vector3.Up * 0.05f, side * 0.025f, fence);
        }

        // Pickets with gaps between them, which read as a fence even from a height.
        var length = along.Length() * 2;
        var count = Math.Max(2, (int)(length / 0.34f));
        for (var i = 0; i <= count; i++)
        {
            var at = a.Lerp(b, i / (float)count);
            mesh.Box(at + (Vector3.Up * 0.62f), along.Normalized() * 0.09f, Vector3.Up * 0.62f, side * 0.02f, fence);
        }
    }

    private static void Shed(MeshBuilder mesh, Vector2 at, Vector2 along2, float half, StableRandom random)
    {
        var along = new Vector3(along2.X, 0, along2.Y);
        var side = along.Cross(Vector3.Up);
        var wall = Palette.Parse(random.Pick(SheddingWalls));
        using (mesh.On(SurfaceKind.Wood))
        {
            mesh.Box(Polygons.To3(at, 1.05f), along * half, Vector3.Up * 1.05f, side * 1.05f, wall, 0.03f);
        }

        using (mesh.On(SurfaceKind.RoofTile))
        {
            Shapes.PitchedRoof(mesh, Polygons.To3(at), along, half + 0.12f, side, 1.25f, 2.02f, 2.75f, Palette.Parse(random.Pick(ShedRoofs)), wall);
        }
    }

    private static readonly string[] SheddingWalls = ["#5a6b52", "#7a5b3e", "#3f4a4c", "#a08a68"];
    private static readonly string[] ShedRoofs = ["#a9573a", "#54504d", "#7c4434"];

    private static void Vegetables(MeshBuilder ground, MeshBuilder structures, Vector2[] bed, StableRandom random)
    {
        ground.Flat(bed, Layers.GardenPath + 0.002f, new Color(0.30f, 0.22f, 0.15f));
        const int rows = 5;
        using (structures.On(SurfaceKind.Hedge))
        {
            for (var i = 0; i < rows; i++)
            {
                var t = (i + 0.5f) / rows;
                var a = Polygons.To3(bed[0].Lerp(bed[3], t));
                var b = Polygons.To3(bed[1].Lerp(bed[2], t));
                var along = (b - a) / 2;
                if (along.Length() < 0.4f)
                {
                    continue;
                }

                var colour = new Color(random.Range(0.36, 0.52), random.Range(0.52, 0.66), random.Range(0.20, 0.34));
                structures.Box(((a + b) / 2) + (Vector3.Up * 0.12f), along * 0.9f, Vector3.Up * random.Range(0.10, 0.22), along.Cross(Vector3.Up).Normalized() * 0.16f, colour, 0.05f);
            }
        }
    }
}
