using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// The small things that make a model town lived in, each built once from boxes and bars and drawn many times:
/// bicycles, benches, café tables, painted figures and cows. White parts take the instance's colour.
/// </summary>
internal static class DressingMeshes
{
    private static readonly Color Rubber = new(0.10f, 0.10f, 0.11f);
    private static readonly Color Steel = new(0.55f, 0.57f, 0.58f);
    private static readonly Color Plank = new(0.52f, 0.37f, 0.22f);
    private static readonly Color Skin = new(0.86f, 0.66f, 0.52f);

    /// <summary>A Dutch bicycle about 1.8 m long, along X, standing on the ground.</summary>
    public static MeshBuilder Bicycle()
    {
        var mesh = new MeshBuilder();
        foreach (var x in new[] { -0.55f, 0.55f })
        {
            Wheel(mesh, new Vector3(x, 0.35f, 0), 0.35f, 0.045f);
        }

        var bracket = new Vector3(-0.08f, 0.32f, 0);
        var seat = new Vector3(-0.24f, 0.86f, 0);
        var head = new Vector3(0.38f, 0.84f, 0);
        mesh.Bar(bracket, seat, 0.022f, Colors.White);
        mesh.Bar(bracket, head, 0.022f, Colors.White);
        mesh.Bar(new Vector3(-0.55f, 0.35f, 0), bracket, 0.018f, Colors.White);
        mesh.Bar(new Vector3(-0.55f, 0.35f, 0), seat, 0.016f, Colors.White);
        mesh.Bar(new Vector3(0.55f, 0.35f, 0), new Vector3(0.34f, 1.02f, 0), 0.022f, Colors.White);
        mesh.Bar(new Vector3(0.32f, 1.04f, -0.28f), new Vector3(0.32f, 1.04f, 0.28f), 0.018f, Steel);
        mesh.Box(new Vector3(-0.27f, 0.93f, 0), new Vector3(0.13f, 0, 0), new Vector3(0, 0.035f, 0), new Vector3(0, 0, 0.08f), Rubber, 0.02f);
        mesh.Box(new Vector3(-0.60f, 0.74f, 0), new Vector3(0.20f, 0, 0), new Vector3(0, 0.015f, 0), new Vector3(0, 0, 0.07f), Steel);
        return mesh;
    }

    /// <summary>A park bench 1.8 m long, along X, looking along +Z.</summary>
    public static MeshBuilder Bench()
    {
        var mesh = new MeshBuilder();
        foreach (var x in new[] { -0.7f, 0.7f })
        {
            mesh.Bar(new Vector3(x, 0, 0.18f), new Vector3(x, 0.44f, 0.18f), 0.03f, Rubber);
            mesh.Bar(new Vector3(x, 0, -0.2f), new Vector3(x, 0.92f, -0.3f), 0.03f, Rubber);
        }

        foreach (var z in new[] { 0.17f, 0.02f, -0.13f })
        {
            mesh.Box(new Vector3(0, 0.46f, z), new Vector3(0.9f, 0, 0), new Vector3(0, 0.022f, 0), new Vector3(0, 0, 0.06f), Plank);
        }

        foreach (var y in new[] { 0.66f, 0.84f })
        {
            mesh.Box(new Vector3(0, y, -0.25f), new Vector3(0.9f, 0, 0), new Vector3(0, 0.06f, 0), new Vector3(0, 0, 0.022f), Plank);
        }

        return mesh;
    }

    /// <summary>A parasol about 3 m across, in the instance's colour; it stands in a <see cref="CafeTable"/>.</summary>
    public static MeshBuilder Parasol()
    {
        var mesh = new MeshBuilder();
        const int sides = 8;
        for (var i = 0; i < sides; i++)
        {
            var a = TreeMeshes.Spoke(i / (float)sides) * 1.55f;
            var b = TreeMeshes.Spoke((i + 1) / (float)sides) * 1.55f;
            var colour = i % 2 == 0 ? Colors.White : new Color(0.86f, 0.86f, 0.86f);
            var rim = Vector3.Up * 2.15f;
            mesh.Triangle(a + rim, b + rim, Vector3.Up * 2.65f, colour, a + b + (Vector3.Up * 4));
            mesh.Triangle(a + rim, b + rim, Vector3.Up * 2.65f, Palette.Shade(colour, 0.6f), Vector3.Down);
            mesh.Quad(a + rim, b + rim, b + rim + (Vector3.Down * 0.16f), a + rim + (Vector3.Down * 0.16f), colour, a + b);
        }

        return mesh;
    }

    /// <summary>A café table with a parasol's pole and four chairs.</summary>
    public static MeshBuilder CafeTable()
    {
        var mesh = new MeshBuilder();
        mesh.Bar(Vector3.Zero, new Vector3(0, 2.6f, 0), 0.03f, Plank);
        mesh.Prism(Ring(10, 0.45f), 0.70f, 0.76f, 0.01f, Plank, Plank);
        for (var i = 0; i < 4; i++)
        {
            var out3 = TreeMeshes.Spoke((i / 4f) + 0.125f);
            var side = out3.Cross(Vector3.Up);
            var at = out3 * 0.85f;
            mesh.Box(at + (Vector3.Up * 0.45f), side * 0.2f, Vector3.Up * 0.02f, out3 * 0.2f, Plank);
            mesh.Box(at + (out3 * 0.2f) + (Vector3.Up * 0.68f), side * 0.2f, Vector3.Up * 0.2f, out3 * 0.015f, Plank);
            foreach (var s in new[] { -0.17f, 0.17f })
            {
                mesh.Bar(at + (side * s) + (out3 * 0.17f), at + (side * s) + (out3 * 0.17f) + (Vector3.Up * 0.45f), 0.015f, Rubber);
                mesh.Bar(at + (side * s) - (out3 * 0.17f), at + (side * s) - (out3 * 0.17f) + (Vector3.Up * 0.45f), 0.015f, Rubber);
            }
        }

        return mesh;
    }

    /// <summary>
    /// The coat of a painted figure 1.75 m tall looking along +Z, in the instance's colour; <see cref="FigureBody"/>
    /// is the rest of it. <paramref name="walking"/> swings the arms.
    /// </summary>
    public static MeshBuilder FigureCoat(bool walking)
    {
        var mesh = new MeshBuilder();
        foreach (var s in new[] { -1f, 1f })
        {
            mesh.Bar(new Vector3(0.25f * s, 1.38f, 0), new Vector3(0.28f * s, 0.88f, (walking ? -0.16f : 0.08f) * s), 0.055f, Colors.White);
        }

        mesh.Box(new Vector3(0, 1.13f, 0), new Vector3(0.21f, 0, 0), new Vector3(0, 0.33f, 0), new Vector3(0, 0, 0.13f), Colors.White, 0.06f);
        return mesh;
    }

    /// <summary>A figure's legs, shoes, hands, face and hair; <paramref name="walking"/> puts one leg forward.</summary>
    public static MeshBuilder FigureBody(bool walking)
    {
        var mesh = new MeshBuilder();
        var trousers = new Color(0.24f, 0.27f, 0.35f);
        var stride = walking ? 0.2f : 0.03f;
        foreach (var s in new[] { -1f, 1f })
        {
            mesh.Bar(new Vector3(0.09f * s, 0, stride * s), new Vector3(0.08f * s, 0.86f, 0), 0.075f, trousers);
            mesh.Box(new Vector3(0.09f * s, 0.035f, (stride * s) + 0.05f), new Vector3(0.06f, 0, 0), new Vector3(0, 0.04f, 0), new Vector3(0, 0, 0.13f), Rubber);
            mesh.Box(new Vector3(0.28f * s, 0.84f, (walking ? -0.17f : 0.09f) * s), new Vector3(0.04f, 0, 0), new Vector3(0, 0.05f, 0), new Vector3(0, 0, 0.04f), Skin);
        }

        mesh.Box(new Vector3(0, 1.60f, 0.01f), new Vector3(0.10f, 0, 0), new Vector3(0, 0.13f, 0), new Vector3(0, 0, 0.11f), Skin, 0.05f);
        mesh.Box(new Vector3(0, 1.69f, -0.02f), new Vector3(0.11f, 0, 0), new Vector3(0, 0.07f, 0), new Vector3(0, 0, 0.12f), new Color(0.27f, 0.18f, 0.11f), 0.04f);
        return mesh;
    }

    /// <summary>A black-and-white cow about 2.3 m long, along X.</summary>
    public static MeshBuilder Cow()
    {
        var mesh = new MeshBuilder();
        var white = new Color(0.93f, 0.91f, 0.86f);
        var black = new Color(0.13f, 0.12f, 0.12f);
        mesh.Box(new Vector3(0, 1.05f, 0), new Vector3(0.85f, 0, 0), new Vector3(0, 0.38f, 0), new Vector3(0, 0, 0.33f), white, 0.14f);
        mesh.Box(new Vector3(0.35f, 1.13f, 0), new Vector3(0.36f, 0, 0), new Vector3(0, 0.32f, 0), new Vector3(0, 0, 0.345f), black, 0.12f);
        mesh.Box(new Vector3(-0.52f, 1.10f, 0), new Vector3(0.24f, 0, 0), new Vector3(0, 0.35f, 0), new Vector3(0, 0, 0.345f), black, 0.12f);
        mesh.Box(new Vector3(1.15f, 0.95f, 0), new Vector3(0.30f, 0, 0), new Vector3(0, 0.17f, 0), new Vector3(0, 0, 0.15f), black, 0.07f);
        foreach (var x in new[] { -0.65f, 0.62f })
        {
            foreach (var z in new[] { -0.2f, 0.2f })
            {
                mesh.Bar(new Vector3(x, 0, z), new Vector3(x, 0.75f, z), 0.075f, white);
            }
        }

        return mesh;
    }

    /// <summary>A regular polygon round the origin, on the map plane.</summary>
    public static Vector2[] Ring(int sides, float radius) =>
        Enumerable.Range(0, sides).Select(i => Vector2.FromAngle(i * Mathf.Tau / sides) * radius).ToArray();

    // A thin tyre in the XY plane, seen from both sides.
    private static void Wheel(MeshBuilder mesh, Vector3 centre, float radius, float tyre)
    {
        const int sides = 14;
        for (var i = 0; i < sides; i++)
        {
            var a = new Vector3(MathF.Cos(i * Mathf.Tau / sides), MathF.Sin(i * Mathf.Tau / sides), 0);
            var b = new Vector3(MathF.Cos((i + 1) * Mathf.Tau / sides), MathF.Sin((i + 1) * Mathf.Tau / sides), 0);
            foreach (var z in new[] { -0.018f, 0.018f })
            {
                var out3 = Vector3.Back * z;
                mesh.Quad(centre + (a * radius) + out3, centre + (b * radius) + out3, centre + (b * (radius - tyre)) + out3, centre + (a * (radius - tyre)) + out3, Rubber, out3);
            }

            mesh.Quad(centre + (a * radius) + (Vector3.Back * 0.018f), centre + (b * radius) + (Vector3.Back * 0.018f), centre + (b * radius) - (Vector3.Back * 0.018f), centre + (a * radius) - (Vector3.Back * 0.018f), Rubber, a + b);
        }

        foreach (var turn in new[] { 0f, 0.25f, 0.125f, 0.375f })
        {
            var spoke = new Vector3(MathF.Cos(turn * Mathf.Tau), MathF.Sin(turn * Mathf.Tau), 0) * (radius - tyre);
            mesh.Bar(centre - spoke, centre + spoke, 0.006f, Steel);
        }
    }
}
