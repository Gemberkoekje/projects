using GemberMarket.Presentation.World.Geometry;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// The repeated street props, each built once and drawn many times through a MultiMesh: a tree's trunk, its
/// branches and its crown of clump foliage (white, tinted per instance), a lamp post and a bollard.
/// </summary>
internal static class PropMeshes
{
    /// <summary>How many crown shapes there are; each tree takes one.</summary>
    public const int CrownVariants = 3;

    private static readonly int[] Icosahedron =
    [
        0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
        3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
    ];

    /// <summary>A six-sided trunk, 1 m across and 1 m tall from the ground; instances scale it.</summary>
    public static MeshBuilder Trunk(Color colour)
    {
        var mesh = new MeshBuilder();
        mesh.Prism(Ring(6, 0.5f, 0), 0, 1, 0, colour, colour);
        return mesh;
    }

    /// <summary>
    /// A crown of clump foliage about 1 m in radius around the origin, as a modeller builds a foam tree (W3b): a core
    /// clump with clumps round it and on top, each a lumpy, smooth-shaded ball in its own tone of white, so each
    /// instance's green tints it. <paramref name="variant"/> picks one of <see cref="CrownVariants"/> arrangements.
    /// The <paramref name="coarse"/> version, each clump an unsplit icosahedron (20 faces instead of 80) that lies just
    /// inside the fine one, casts the crowns' shadows: the shadow passes draw a quarter of the triangles.
    /// </summary>
    public static MeshBuilder Crown(int variant, bool coarse)
    {
        var mesh = new MeshBuilder();
        var random = StableRandom.For("crown", variant, "tone");
        var index = 0;
        foreach (var (centre, radius) in Clumps(variant))
        {
            var tone = random.Range(0.84, 1.1);
            Clump(mesh, centre, radius, new Color(tone, tone, tone), (variant * 64) + index++, coarse);
        }

        return mesh;
    }

    /// <summary>
    /// The branches of a crown variant: one from the top of the trunk (the crown's origin, a little below it) out to
    /// each of the lower clumps, so the tree's frame shows beneath its foliage.
    /// </summary>
    public static MeshBuilder Branches(int variant, Color bark)
    {
        var mesh = new MeshBuilder();
        var from = new Vector3(0, -0.3f, 0);
        foreach (var (centre, radius) in Clumps(variant).Where(c => c.Centre.Y < 0.3f && c.Centre.Length() > 0.2f))
        {
            var to = centre * 0.78f;
            var along = to - from;
            var side = along.Cross(Vector3.Up).Normalized() * 0.032f;
            var depth = along.Cross(side).Normalized() * 0.032f;
            mesh.Box((from + to) / 2, side, along / 2, depth, bark);
        }

        return mesh;
    }

    // The clumps of a crown variant: a core, a ring round it at different heights, a few on top, one or two hanging low.
    private static List<(Vector3 Centre, float Radius)> Clumps(int variant)
    {
        var random = StableRandom.For("crown", variant, "clumps");
        var clumps = new List<(Vector3, float)> { (new Vector3(0, 0.05f, 0), 0.6f) };
        var turn = random.Range(0, Mathf.Tau);
        var ring = random.Between(5, 7);
        for (var k = 0; k < ring; k++)
        {
            var angle = turn + (k * Mathf.Tau / ring) + random.Range(-0.3, 0.3);
            var reach = random.Range(0.46, 0.6);
            clumps.Add((new Vector3(Mathf.Cos(angle) * reach, random.Range(-0.28, 0.18), Mathf.Sin(angle) * reach), random.Range(0.34, 0.47)));
        }

        for (var k = 0; k < 3; k++)
        {
            var angle = turn + 0.5f + (k * Mathf.Tau / 3) + random.Range(-0.4, 0.4);
            var reach = random.Range(0.18, 0.34);
            clumps.Add((new Vector3(Mathf.Cos(angle) * reach, random.Range(0.38, 0.52), Mathf.Sin(angle) * reach), random.Range(0.3, 0.4)));
        }

        var low = random.Between(1, 2);
        for (var k = 0; k < low; k++)
        {
            var angle = turn + 2.1f + (k * 2.6f);
            clumps.Add((new Vector3(Mathf.Cos(angle) * 0.56f, -0.42f, Mathf.Sin(angle) * 0.56f), random.Range(0.26, 0.33)));
        }

        return clumps;
    }

    // One clump: an icosahedron split once (or not, when coarse), its corners pushed in and out by smooth noise so it
    // is lumpy, with smooth normals averaged over the faces round each corner.
    private static void Clump(MeshBuilder mesh, Vector3 centre, float radius, Color colour, int seed, bool coarse)
    {
        var (corners, triangles) = Icosphere(coarse ? 0 : 1);
        var points = corners.Select(d => centre + (d * radius * (0.8f + (0.36f * Lumps(d * 2.3f, seed))))).ToArray();
        var normals = new Vector3[points.Length];
        for (var i = 0; i < triangles.Count; i += 3)
        {
            var (a, b, c) = (triangles[i], triangles[i + 1], triangles[i + 2]);
            var face = (points[b] - points[a]).Cross(points[c] - points[a]);
            if (face.Dot(points[a] - centre) < 0)
            {
                face = -face;
            }

            normals[a] += face;
            normals[b] += face;
            normals[c] += face;
        }

        for (var i = 0; i < triangles.Count; i += 3)
        {
            var (a, b, c) = (triangles[i], triangles[i + 1], triangles[i + 2]);
            mesh.SmoothTriangle(points[a], points[b], points[c], normals[a], normals[b], normals[c], colour);
        }
    }

    // Smooth noise in [0, 1) in space, for the clumps' lumps.
    private static float Lumps(Vector3 p, int seed)
    {
        var ix = (int)Math.Floor(p.X);
        var iy = (int)Math.Floor(p.Y);
        var iz = (int)Math.Floor(p.Z);
        var f = new Vector3(p.X - ix, p.Y - iy, p.Z - iz);
        f = f * f * (Vector3.One * 3 - (f * 2));
        float L(int x, int y, int z) => (float)StableRandom.For("lump", seed, $"{x},{y},{z}").NextDouble();
        var x00 = Mathf.Lerp(L(ix, iy, iz), L(ix + 1, iy, iz), f.X);
        var x10 = Mathf.Lerp(L(ix, iy + 1, iz), L(ix + 1, iy + 1, iz), f.X);
        var x01 = Mathf.Lerp(L(ix, iy, iz + 1), L(ix + 1, iy, iz + 1), f.X);
        var x11 = Mathf.Lerp(L(ix, iy + 1, iz + 1), L(ix + 1, iy + 1, iz + 1), f.X);
        return Mathf.Lerp(Mathf.Lerp(x00, x10, f.Y), Mathf.Lerp(x01, x11, f.Y), f.Z);
    }

    // The unit icosahedron, split once (42 shared corners and 80 faces) or not at all (12 and 20).
    private static (List<Vector3> Corners, List<int> Triangles) Icosphere(int splits)
    {
        var t = (1 + Mathf.Sqrt(5)) / 2;
        var corners = new List<Vector3>
        {
            new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
            new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
            new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
        };
        var middles = new Dictionary<(int, int), int>();
        int Middle(int a, int b)
        {
            var key = a < b ? (a, b) : (b, a);
            if (!middles.TryGetValue(key, out var index))
            {
                index = corners.Count;
                corners.Add((corners[a] + corners[b]) / 2);
                middles[key] = index;
            }

            return index;
        }

        var split = new List<int>(Icosahedron);
        for (var round = 0; round < splits; round++)
        {
            var faces = split.ToArray();
            split.Clear();
            for (var i = 0; i < faces.Length; i += 3)
            {
                var (a, b, c) = (faces[i], faces[i + 1], faces[i + 2]);
                var (ab, bc, ca) = (Middle(a, b), Middle(b, c), Middle(c, a));
                split.AddRange([a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca]);
            }
        }

        return (corners.Select(p => p.Normalized()).ToList(), split);
    }

    /// <summary>An old-town street lamp: a dark post on a plinth with a lantern on top, about 4 m tall.</summary>
    public static MeshBuilder Lamp(Color post)
    {
        var mesh = new MeshBuilder();
        var light = new Color(0.98f, 0.9f, 0.68f);
        mesh.Box(new Vector3(0, 0.3f, 0), new Vector3(0.14f, 0, 0), new Vector3(0, 0.3f, 0), new Vector3(0, 0, 0.14f), post, 0.03f);
        mesh.Box(new Vector3(0, 1.95f, 0), new Vector3(0.055f, 0, 0), new Vector3(0, 1.4f, 0), new Vector3(0, 0, 0.055f), post, 0.015f);
        mesh.Box(new Vector3(0, 3.38f, 0), new Vector3(0.13f, 0, 0), new Vector3(0, 0.04f, 0), new Vector3(0, 0, 0.13f), post, 0.01f);
        mesh.Prism(Ring(4, 0.2f, Mathf.Pi / 4), 3.42f, 3.86f, 0, light, light);
        Shapes.Pyramid(mesh, new Vector3(0, 3.86f, 0), Vector3.Right, Vector3.Back, 0.25f, 0.3f, post);
        mesh.Box(new Vector3(0, 4.2f, 0), new Vector3(0.03f, 0, 0), new Vector3(0, 0.05f, 0), new Vector3(0, 0, 0.03f), post);
        return mesh;
    }

    /// <summary>A cast-iron bollard about 0.9 m tall, with a knob on top.</summary>
    public static MeshBuilder Bollard(Color colour)
    {
        var mesh = new MeshBuilder();
        mesh.Prism(Ring(8, 0.095f, Mathf.Pi / 8), 0, 0.78f, 0.02f, colour, colour);
        mesh.Prism(Ring(8, 0.07f, Mathf.Pi / 8), 0.78f, 0.9f, 0.03f, colour, colour);
        return mesh;
    }

    private static Vector2[] Ring(int sides, float radius, float turn) =>
        Enumerable.Range(0, sides).Select(i => Vector2.FromAngle(turn + (i * Mathf.Tau / sides)) * radius).ToArray();
}
