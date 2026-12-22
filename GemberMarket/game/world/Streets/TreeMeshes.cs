using GemberMarket.Presentation.World.Geometry;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Trees as a model railway has them: a trunk and a crown of foam clumps, each clump covered in small leaves.
/// Crowns are about 1 m in radius around the origin and nearly white, with the shade between and under the clumps
/// baked in, so each instance's colour tints them. A few shapes are built once and drawn many times.
/// </summary>
internal static class TreeMeshes
{
    /// <summary>How many shapes of broad crown there are.</summary>
    public const int Crowns = 4;

    // Up close every leaf; in the middle distance fewer and bigger ones; from an overview only the clumps.
    private static readonly Look[] Looks =
    [
        new(170, 1, 1, 0.86f, 0.62f, 7, [-1, -0.55f, 0.1f, 0.65f, 1]),
        new(520, 0.30f, 1.75f, 0.88f, 0.66f, 5, [-0.95f, -0.3f, 0.45f, 0.95f]),
        new(0, 0, 1, 1.05f, 0.92f, 5, [-0.95f, -0.3f, 0.45f, 0.95f]),
    ];

    /// <summary>A trunk 1 m across and 1 m tall from the ground, flared at the foot and narrower at the top.</summary>
    public static MeshBuilder Trunk(Color colour)
    {
        var mesh = new MeshBuilder();
        using (mesh.On(SurfaceKind.Wood))
        {
            (float Y, float Radius)[] rings = [(0, 0.78f), (0.06f, 0.54f), (0.5f, 0.44f), (1, 0.32f)];
            for (var r = 0; r + 1 < rings.Length; r++)
            {
                for (var i = 0; i < 7; i++)
                {
                    var a = Spoke(i / 7f);
                    var b = Spoke((i + 1) / 7f);
                    mesh.Quad(
                        (a * rings[r].Radius) + (Vector3.Up * rings[r].Y),
                        (b * rings[r].Radius) + (Vector3.Up * rings[r].Y),
                        (b * rings[r + 1].Radius) + (Vector3.Up * rings[r + 1].Y),
                        (a * rings[r + 1].Radius) + (Vector3.Up * rings[r + 1].Y),
                        colour,
                        a + b);
                }
            }
        }

        return mesh;
    }

    /// <summary>One of the crowns, finest version first: the broad shapes, then the evergreen.</summary>
    public static List<Scatter.Detail> Crown(int shape) => Looks.Select(l => new Scatter.Detail(shape == Crowns ? Conifer(l) : Crown(shape, l), l.UpTo)).ToList();

    /// <summary>
    /// The same crowns for a tree deep in a wood, where only the tops show and thousands stand together: never the
    /// finest version, and from a distance a single lump.
    /// </summary>
    public static List<Scatter.Detail> WoodCrown(int shape) =>
    [
        new(shape == Crowns ? Conifer(Looks[1]) : Crown(shape, Looks[1]), 150),
        new(shape == Crowns ? Conifer(Looks[2]) : Crown(shape, Looks[2]), 330),
        new(shape == Crowns ? Cone() : Lump(shape), 0),
    ];

    /// <summary>A low bush about 1 m in radius, sitting on the ground, finest version first.</summary>
    public static List<Scatter.Detail> Bush() => Looks.Select(l => new Scatter.Detail(Bush(l), l.UpTo)).ToList();

    /// <summary>The unit vector over the ground at a share of a full turn.</summary>
    public static Vector3 Spoke(float turn) => new(MathF.Cos(turn * Mathf.Tau), 0, MathF.Sin(turn * Mathf.Tau));

    // A broad crown from far away.
    private static MeshBuilder Lump(int shape)
    {
        var mesh = new MeshBuilder();
        var random = StableRandom.For("crown", shape, "lump");
        var look = new Look(0, 0, 1, 1, 0.92f, 6, [-0.75f, -0.1f, 0.5f, 0.98f]);
        Core(mesh, new Vector3(random.Range(-0.08, 0.08), 0, random.Range(-0.08, 0.08)), 0.94f, look, -1, 1);
        return mesh;
    }

    // An evergreen from far away: two skirts, the upper one over the lower.
    private static MeshBuilder Cone()
    {
        var mesh = new MeshBuilder();
        using var solid = mesh.On(SurfaceKind.Wood);
        foreach (var (low, high, radius, top) in new[] { (-0.95f, 0.25f, 0.42f, 0.16f), (-0.1f, 1f, 0.29f, 0.02f) })
        {
            for (var i = 0; i < 6; i++)
            {
                var (a, b) = (Spoke(i / 6f), Spoke((i + 1) / 6f));
                var shade = Shade((low + high) / 2, 0.35f, -1, 1) * 0.92f;
                mesh.Quad((a * radius) + (Vector3.Up * low), (b * radius) + (Vector3.Up * low), (b * top) + (Vector3.Up * high), (a * top) + (Vector3.Up * high), new Color(shade, shade, shade), a + b + (Vector3.Up * 0.5f));
            }
        }

        return mesh;
    }

    // One of the broad crowns: a ring of clumps round a middle, with a few on top.
    private static MeshBuilder Crown(int shape, Look look)
    {
        var random = StableRandom.For("crown", shape, "clumps");
        var clumps = new List<(Vector3 Centre, float Radius)> { (new Vector3(0, -0.05f, 0), 0.60f) };
        var around = 5 + (shape % 3);
        for (var i = 0; i < around; i++)
        {
            var spoke = Spoke((i + random.Range(-0.22, 0.22)) / around);
            clumps.Add(((spoke * random.Range(0.46, 0.62)) + (Vector3.Up * random.Range(-0.42, 0.08)), random.Range(0.32, 0.46)));
        }

        for (var i = 0; i < 4; i++)
        {
            var spoke = Spoke((i + random.Range(-0.3, 0.3)) / 4);
            clumps.Add(((spoke * random.Range(0.22, 0.40)) + (Vector3.Up * random.Range(0.30, 0.52)), random.Range(0.30, 0.42)));
        }

        clumps.Add((new Vector3(random.Range(-0.12, 0.12), 0.70f, random.Range(-0.12, 0.12)), 0.32f));
        return Clumps(clumps, random, look, 118, 0.105f);
    }

    // A tall, narrow evergreen, from -1 to 1 in height and about 0.4 m in radius.
    private static MeshBuilder Conifer(Look look)
    {
        var random = StableRandom.For("conifer", 0, "clumps");
        var clumps = new List<(Vector3 Centre, float Radius)>();
        for (var i = 0; i < 9; i++)
        {
            var t = i / 8f;
            var radius = Mathf.Lerp(0.38f, 0.12f, t * t);
            clumps.Add((new Vector3(random.Range(-0.05, 0.05), Mathf.Lerp(-0.72f, 0.92f, t), random.Range(-0.05, 0.05)), radius));
        }

        return Clumps(clumps, random, look, 90, 0.085f);
    }

    private static MeshBuilder Bush(Look look)
    {
        var random = StableRandom.For("bush", 0, "clumps");
        var clumps = new List<(Vector3 Centre, float Radius)> { (new Vector3(0, 0.35f, 0), 0.58f) };
        for (var i = 0; i < 5; i++)
        {
            clumps.Add(((Spoke((i + random.Range(-0.2, 0.2)) / 5) * random.Range(0.4, 0.6)) + (Vector3.Up * random.Range(0.14, 0.4)), random.Range(0.3, 0.42)));
        }

        return Clumps(clumps, random, look, 80, 0.12f);
    }

    // Clumps of leaves: each clump a dark core that stops light and a shell of leaves spread evenly over it,
    // leaving out what lies deep inside another clump.
    private static MeshBuilder Clumps(List<(Vector3 Centre, float Radius)> clumps, StableRandom random, Look look, int leavesPerClump, float leaf)
    {
        var mesh = new MeshBuilder();
        var bottom = clumps.Min(c => c.Centre.Y - c.Radius);
        var top = clumps.Max(c => c.Centre.Y + c.Radius);
        var middle = clumps.Aggregate(Vector3.Zero, (sum, c) => sum + c.Centre) / clumps.Count;
        foreach (var (centre, radius) in clumps)
        {
            Core(mesh, centre, radius, look, bottom, top);
            var count = (int)(leavesPerClump * look.Leaves * MathF.Sqrt(radius / 0.4f));
            for (var i = 0; i < count; i++)
            {
                // Points on a sunflower spiral cover the sphere evenly.
                var y = 1 - (2 * (i + 0.5f) / count);
                var ring = MathF.Sqrt(1 - (y * y));
                var angle = i * 2.399963f;
                var out3 = new Vector3(MathF.Cos(angle) * ring, y, MathF.Sin(angle) * ring);
                var at = centre + (out3 * radius * random.Range(0.90, 1.10));
                if (clumps.Any(c => c.Radius != radius && at.DistanceTo(c.Centre) < c.Radius * 0.84f))
                {
                    continue;
                }

                var normal = ((out3 * 0.75f) + ((at - middle).Normalized() * 0.45f)).Normalized();
                var tilt = (out3 + (new Vector3(random.Range(-1, 1), random.Range(-1, 1), random.Range(-1, 1)) * 0.75f)).Normalized();
                var a = tilt.Cross(Math.Abs(tilt.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
                var b = tilt.Cross(a);
                var size = leaf * look.LeafSize * random.Range(0.75, 1.3);
                var shade = Shade(at.Y, out3.Y, bottom, top) * random.Range(0.88, 1.10);
                mesh.Leaf(at, a * size, b * size * 0.9f, normal, new Color(shade, shade, shade * 0.97f));
            }
        }

        return mesh;
    }

    // Lighter towards the top of the crown and of each clump, dark underneath: the shade foam trees have.
    private static float Shade(float y, float up, float bottom, float top) =>
        Math.Clamp(0.50f + (0.30f * (y - bottom) / (top - bottom)) + (0.20f * up), 0.28f, 0.92f);

    private static void Core(MeshBuilder mesh, Vector3 centre, float clump, Look look, float bottom, float top)
    {
        // Any surface kind tells the foliage shader not to cut leaves out of the cores.
        using var solid = mesh.On(SurfaceKind.Wood);
        var radius = clump * look.Core;
        var (around, levels) = (look.Around, look.Levels);
        for (var r = 0; r + 1 < levels.Length; r++)
        {
            var low = MathF.Sqrt(1 - (levels[r] * levels[r]));
            var high = MathF.Sqrt(1 - (levels[r + 1] * levels[r + 1]));
            var y = (levels[r] + levels[r + 1]) / 2;
            var shade = Shade(centre.Y + (radius * y), y, bottom, top) * look.CoreShade;
            for (var i = 0; i < around; i++)
            {
                var a = Spoke(i / (float)around);
                var b = Spoke((i + 1) / (float)around);
                mesh.Quad(
                    centre + (((a * low) + (Vector3.Up * levels[r])) * radius),
                    centre + (((b * low) + (Vector3.Up * levels[r])) * radius),
                    centre + (((b * high) + (Vector3.Up * levels[r + 1])) * radius),
                    centre + (((a * high) + (Vector3.Up * levels[r + 1])) * radius),
                    new Color(shade, shade, shade),
                    a + b + (Vector3.Up * y * 2));
            }
        }
    }

    // How a crown is made for a distance: up to which distance, the share of its leaves and how much bigger they are,
    // and the clumps' solid cores: their share of the clump's radius, their shade, and their facets round and up.
    private sealed record Look(float UpTo, float Leaves, float LeafSize, float Core, float CoreShade, int Around, float[] Levels);
}
