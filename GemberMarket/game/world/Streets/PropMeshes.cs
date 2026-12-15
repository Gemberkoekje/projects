using GemberMarket.Presentation.World.Geometry;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// The repeated street props, each built once and drawn many times through a MultiMesh: a tree's trunk and
/// its faceted crown (white, tinted per instance), a lamp post and a bollard.
/// </summary>
internal static class PropMeshes
{
    /// <summary>A six-sided trunk, 1 m across and 1 m tall from the ground; instances scale it.</summary>
    public static MeshBuilder Trunk(Color colour)
    {
        var mesh = new MeshBuilder();
        mesh.Prism(Ring(6, 0.5f, 0), 0, 1, 0, colour, colour);
        return mesh;
    }

    /// <summary>
    /// A lumpy crown about 1 m in radius around the origin: three faceted spheres with a little jitter, white so
    /// each instance's colour tints it.
    /// </summary>
    public static MeshBuilder Crown()
    {
        var mesh = new MeshBuilder();
        Sphere(mesh, Vector3.Zero, 0.86f, 1);
        Sphere(mesh, new Vector3(0.38f, -0.2f, 0.22f), 0.62f, 2);
        Sphere(mesh, new Vector3(-0.34f, 0.08f, -0.3f), 0.64f, 3);
        Sphere(mesh, new Vector3(0.02f, 0.38f, -0.06f), 0.55f, 4);
        return mesh;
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

    // An icosahedron split once (80 faces), its corners pushed in or out a little so the facets look hand-cut.
    private static void Sphere(MeshBuilder mesh, Vector3 centre, float radius, int seed)
    {
        var t = (1 + Mathf.Sqrt(5)) / 2;
        var corners = new List<Vector3>
        {
            new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
            new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
            new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
        };
        int[] faces =
        [
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        ];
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

        var split = new List<int>();
        for (var i = 0; i < faces.Length; i += 3)
        {
            var (a, b, c) = (faces[i], faces[i + 1], faces[i + 2]);
            var (ab, bc, ca) = (Middle(a, b), Middle(b, c), Middle(c, a));
            split.AddRange([a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca]);
        }

        var random = StableRandom.For("crown", seed);
        var points = corners.Select(p => centre + (p.Normalized() * radius * random.Range(0.88, 1.1))).ToArray();
        for (var i = 0; i < split.Count; i += 3)
        {
            var a = points[split[i]];
            var b = points[split[i + 1]];
            var c = points[split[i + 2]];
            mesh.Triangle(a, b, c, Colors.White, ((a + b + c) / 3) - centre);
        }
    }
}
