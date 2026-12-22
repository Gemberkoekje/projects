using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// The finishing parts of a building, the ones a model builder adds last: chimneys, ridge tiles, skylights,
/// plinths, brick lintels, stone bands, downpipes, window boxes, climbing plants and what stands on a flat roof.
/// Each building draws from its own random stream, so they never change its shape or colours.
/// </summary>
internal static class BuildingDetails
{
    private static readonly Color Pot = new(0.70f, 0.36f, 0.22f);
    private static readonly Color Zinc = new(0.50f, 0.53f, 0.55f);
    private static readonly Color Leaves = new(0.36f, 0.48f, 0.24f);

    /// <summary>Whether a wall colour is brick; pale and dark walls are painted render.</summary>
    public static SurfaceKind WallKind(Color wall) =>
        wall.R - wall.B > 0.14f && wall.Luminance < 0.62f ? SurfaceKind.Brick : SurfaceKind.Render;

    /// <summary>A brick chimney standing on a roof: <paramref name="foot"/> lies inside the roof, <paramref name="top"/> is its rim.</summary>
    public static void Chimney(MeshBuilder mesh, Vector3 foot, float top, Vector3 along, float halfAlong, float halfAcross, Color brick, int pots)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var across = along.Cross(Vector3.Up);
        var middle = new Vector3(foot.X, (foot.Y + top) / 2, foot.Z);
        using (mesh.On(SurfaceKind.Brick))
        {
            mesh.Box(middle, along * halfAlong, Vector3.Up * ((top - foot.Y) / 2), across * halfAcross, brick, 0.03f);
        }

        using (mesh.On(SurfaceKind.Stone))
        {
            mesh.Box(new Vector3(foot.X, top, foot.Z), along * (halfAlong + 0.08f), Vector3.Up * 0.07f, across * (halfAcross + 0.08f), new Color(0.72f, 0.68f, 0.61f), 0.03f);
        }

        for (var i = 0; i < pots; i++)
        {
            var at = foot + (along * (((i + 0.5f) / pots * 2) - 1) * halfAlong * 0.85f);
            mesh.Box(new Vector3(at.X, top + 0.28f, at.Z), along * 0.11f, Vector3.Up * 0.22f, across * 0.11f, Pot, 0.05f);
        }
    }

    /// <summary>Ridge tiles along the top of a roof.</summary>
    public static void Ridge(MeshBuilder mesh, Vector3 from, Vector3 to, Color roof)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var half = (to - from) / 2;
        if (half.LengthSquared() < 0.01f)
        {
            return;
        }

        var side = half.Cross(Vector3.Up).Normalized();
        mesh.Box(((from + to) / 2) + (Vector3.Up * 0.02f), half, Vector3.Up * 0.10f, side * 0.17f, Palette.Shade(roof, 0.9f), 0.06f);
    }

    /// <summary>A skylight lying in a roof slope at <paramref name="at"/>, the slope's level and rising directions given.</summary>
    public static void Skylight(MeshBuilder opaque, MeshBuilder glass, Vector3 at, Vector3 level, Vector3 rising, StableRandom random)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        ArgumentNullException.ThrowIfNull(glass);
        var normal = level.Cross(rising).Normalized();
        if (normal.Y < 0)
        {
            normal = -normal;
        }

        opaque.Box(at + (normal * 0.05f), level * 0.48f, rising * 0.70f, normal * 0.07f, new Color(0.26f, 0.26f, 0.27f), 0.02f);
        glass.Quad(
            at + (normal * 0.125f) - (level * 0.38f) - (rising * 0.60f),
            at + (normal * 0.125f) + (level * 0.38f) - (rising * 0.60f),
            at + (normal * 0.125f) + (level * 0.38f) + (rising * 0.60f),
            at + (normal * 0.125f) - (level * 0.38f) + (rising * 0.60f),
            Openings.PaneColour(Openings.PaneKind.Plain, random),
            normal);
    }

    /// <summary>A dark stone plinth along the foot of a facade, with a gap for the door.</summary>
    public static void Plinth(MeshBuilder mesh, FacadeFrame frame, float width, float height, float gapFrom, float gapTo)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var stone = new Color(0.36f, 0.34f, 0.33f);
        using (mesh.On(SurfaceKind.Stone))
        {
            if (gapFrom > 0.05f)
            {
                mesh.Box(frame, 0.02f, gapFrom, -0.1f, height, 0, 0.05f, stone, 0.02f);
            }

            if (gapTo < width - 0.05f)
            {
                mesh.Box(frame, gapTo, width - 0.02f, -0.1f, height, 0, 0.05f, stone, 0.02f);
            }
        }
    }

    /// <summary>
    /// The course over a window: upright bricks in a darker shade, or a stone lintel with a keystone for the
    /// grander houses.
    /// </summary>
    public static void Lintel(MeshBuilder mesh, FacadeFrame frame, float u, float bottom, float width, Color wall, Color trim, bool stone)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var half = (width / 2) + 0.2f;
        if (!stone)
        {
            mesh.Box(frame, u - half, u + half, bottom, bottom + 0.24f, 0, 0.035f, Palette.Shade(wall, 0.90f).Lerp(new Color(0.55f, 0.46f, 0.38f), 0.22f));
            return;
        }

        using (mesh.On(SurfaceKind.Stone))
        {
            var colour = Palette.Shade(trim, 0.92f);
            mesh.Box(frame, u - half, u - half + 0.2f, bottom, bottom + 0.24f, 0, 0.05f, colour);
            mesh.Box(frame, u + half - 0.2f, u + half, bottom, bottom + 0.24f, 0, 0.05f, colour);
            mesh.Box(frame, u - 0.1f, u + 0.1f, bottom - 0.02f, bottom + 0.30f, 0, 0.09f, colour, 0.02f);
        }

        mesh.Box(frame, u - half + 0.2f, u + half - 0.2f, bottom, bottom + 0.22f, 0, 0.03f, Palette.Shade(wall, 0.90f).Lerp(new Color(0.55f, 0.46f, 0.38f), 0.22f));
    }

    /// <summary>A zinc downpipe at one end of a facade.</summary>
    public static void Downpipe(MeshBuilder mesh, FacadeFrame frame, float u, float top)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        mesh.Box(frame, u - 0.045f, u + 0.045f, 0.05f, top, 0.02f, 0.11f, Zinc, 0.03f);
        mesh.Box(frame, u - 0.09f, u + 0.09f, top - 0.28f, top, 0.02f, 0.16f, Zinc, 0.03f);
    }

    /// <summary>A window box full of flowers under a window's sill.</summary>
    public static void WindowBox(MeshBuilder mesh, FacadeFrame frame, float u, float sill, float width, Color flower, StableRandom random)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(random);
        var half = width / 2;
        mesh.Box(frame, u - half, u + half, sill - 0.20f, sill + 0.03f, 0.13f, 0.36f, new Color(0.34f, 0.26f, 0.20f), 0.02f);
        using (mesh.On(SurfaceKind.Hedge))
        {
            mesh.Box(frame, u - half + 0.03f, u + half - 0.03f, sill - 0.04f, sill + 0.17f, 0.12f, 0.42f, Leaves, 0.07f);
        }

        var blooms = Math.Max(3, (int)(width / 0.2f));
        for (var i = 0; i < blooms; i++)
        {
            var at = u - half + (width * (i + 0.5f) / blooms);
            var v = sill + random.Range(0.02, 0.20);
            var n = random.Range(0.20, 0.40);
            mesh.Box(frame, at - 0.065f, at + 0.065f, v, v + 0.13f, n, n + 0.12f, Palette.Shade(flower, random.Range(0.85, 1.15)), 0.04f);
        }
    }

    /// <summary>A climbing plant up a wall, thickest at its foot, from u0 to u1 and up to <paramref name="top"/>.</summary>
    public static void Climber(MeshBuilder leaves, FacadeFrame frame, float u0, float u1, float top, StableRandom random)
    {
        ArgumentNullException.ThrowIfNull(leaves);
        ArgumentNullException.ThrowIfNull(random);
        var count = (int)((u1 - u0) * top * 17);
        for (var i = 0; i < count; i++)
        {
            var t = random.Range(0, 1);
            var v = top * t * random.Range(0.75, 1.0);

            // Narrower towards the top, with an uneven edge.
            var reach = (u1 - u0) / 2 * (1 - (0.62f * t * t)) * random.Range(0.55, 1.05);
            var u = ((u0 + u1) / 2) + (reach * random.Range(-1, 1));
            var at = frame.At(Math.Clamp(u, u0, u1), v, random.Range(0.05, 0.22));
            var normal = (frame.N + (frame.U * random.Range(-0.5, 0.5)) + (Vector3.Up * random.Range(0, 0.6))).Normalized();
            var a = (frame.U + (Vector3.Up * random.Range(-0.6, 0.6)) + (frame.N * random.Range(-0.3, 0.3))).Normalized() * random.Range(0.12, 0.24);
            var b = (Vector3.Up + (frame.U * random.Range(-0.6, 0.6)) + (frame.N * random.Range(-0.4, 0.4))).Normalized() * random.Range(0.10, 0.18);
            leaves.Leaf(at, a, b, normal, Palette.Shade(Leaves, random.Range(0.62, 1.25)));
        }
    }

    /// <summary>
    /// A flat roof: gravel inside a low parapet, with skylights, ventilation and, on large roofs, rows of solar
    /// panels.
    /// </summary>
    public static void FlatRoof(BuildingPlot plot, MeshBuilder opaque, MeshBuilder glass, StableRandom random)
    {
        ArgumentNullException.ThrowIfNull(plot);
        ArgumentNullException.ThrowIfNull(opaque);
        ArgumentNullException.ThrowIfNull(glass);
        ArgumentNullException.ThrowIfNull(random);
        var style = plot.Style;
        var y = style.Eaves;
        var ring = Polygons.CounterClockwise(plot.Footprint);
        var inside = Polygons.InsetConvex(ring, 0.34f);
        using (opaque.On(SurfaceKind.Gravel))
        {
            opaque.Flat(inside, y + 0.03f, style.RoofColour);
        }

        for (var i = 0; i < ring.Length; i++)
        {
            var a = Polygons.To3(ring[i], y + 0.14f);
            var b = Polygons.To3(ring[(i + 1) % ring.Length], y + 0.14f);
            var c = Polygons.To3(inside[(i + 1) % ring.Length], y + 0.14f);
            var d = Polygons.To3(inside[i], y + 0.14f);
            using (opaque.On(SurfaceKind.Stone))
            {
                opaque.Quad(a, b, c, d, Palette.Shade(style.Trim, 0.8f), Vector3.Up);
            }

            using (opaque.On(WallKind(style.Wall)))
            {
                opaque.Quad(a, b, b + (Vector3.Down * 0.4f), a + (Vector3.Down * 0.4f), style.Wall, Polygons.To3(Polygons.OutwardNormal(ring[i], ring[(i + 1) % ring.Length])));
            }

            opaque.Quad(d, c, c + (Vector3.Down * 0.14f), d + (Vector3.Down * 0.14f), Palette.Shade(style.Trim, 0.6f), -Polygons.To3(Polygons.OutwardNormal(ring[i], ring[(i + 1) % ring.Length])));
        }

        // From here on in shares of the roof: a along the front, b from front to back.
        var frame = FacadeFrame.Along(Polygons.To3(plot.FrontLeft), Polygons.To3(plot.FrontRight));
        var depth = style.Depth;
        Vector3 At(float a, float b, float up)
        {
            var p = plot.FrontLeft.Lerp(plot.FrontRight, a).Lerp(plot.BackLeft.Lerp(plot.BackRight, a), b);
            return new Vector3(p.X, y + up, p.Y);
        }

        var large = plot.Width > 16;
        if (large)
        {
            for (var a = 0.10f; a < 0.62f; a += 1.75f / plot.Width)
            {
                foreach (var b in new[] { 0.22f, 0.36f, 0.50f })
                {
                    SolarPanel(opaque, At(a, b, 0.32f), frame);
                }
            }

            for (var a = 0.12f; a < 0.95f; a += 4.6f / plot.Width)
            {
                var at = At(a, 0.76f, 0.20f);
                opaque.Box(at, frame.U * 0.85f, Vector3.Up * 0.2f, frame.N * 0.85f, new Color(0.83f, 0.83f, 0.80f), 0.03f);
                glass.Quad(at + (Vector3.Up * 0.205f) - ((frame.U + frame.N) * 0.7f), at + (Vector3.Up * 0.205f) + ((frame.U - frame.N) * 0.7f), at + (Vector3.Up * 0.205f) + ((frame.U + frame.N) * 0.7f), at + (Vector3.Up * 0.205f) + ((frame.N - frame.U) * 0.7f), Openings.PaneColour(Openings.PaneKind.Plain, random), Vector3.Up);
            }

            foreach (var a in new[] { 0.74f, 0.88f })
            {
                CoolingUnit(opaque, At(a, 0.36f, 0), frame);
            }

            return;
        }

        if (depth > 6)
        {
            var side = random.Chance(0.5) ? 0.18f : 0.82f;
            Chimney(opaque, At(side, 0.55f, -0.2f), y + 1.35f, frame.N, 0.42f, 0.26f, Palette.Shade(style.Wall, 0.9f), 2);
            var light = At(1 - side, random.Range(0.3, 0.7), 0.16f);
            opaque.Box(light, frame.U * 0.6f, Vector3.Up * 0.16f, frame.N * 0.75f, new Color(0.80f, 0.80f, 0.77f), 0.03f);
        }
    }

    private static void SolarPanel(MeshBuilder mesh, Vector3 at, FacadeFrame frame)
    {
        var rise = ((frame.N * -0.9f) + (Vector3.Up * 0.28f)).Normalized();
        var normal = frame.U.Cross(rise).Normalized();
        normal = normal.Y < 0 ? -normal : normal;
        mesh.Box(at, frame.U * 0.80f, rise * 0.88f, normal * 0.03f, new Color(0.62f, 0.65f, 0.68f));
        mesh.Box(at + (normal * 0.035f), frame.U * 0.75f, rise * 0.83f, normal * 0.01f, new Color(0.10f, 0.14f, 0.24f));
    }

    private static void CoolingUnit(MeshBuilder mesh, Vector3 at, FacadeFrame frame)
    {
        var casing = new Color(0.74f, 0.76f, 0.76f);
        mesh.Box(at + (Vector3.Up * 0.85f), frame.U * 1.5f, Vector3.Up * 0.65f, frame.N * 0.95f, casing, 0.05f);
        foreach (var s in new[] { -0.72f, 0.72f })
        {
            var fan = at + (frame.U * s) + (Vector3.Up * 1.5f);
            var ring = Enumerable.Range(0, 12).Select(i => new Vector2(fan.X, fan.Z) + (Vector2.FromAngle(i * Mathf.Tau / 12) * 0.52f)).ToArray();
            mesh.Prism(ring, fan.Y, fan.Y + 0.12f, 0.02f, new Color(0.30f, 0.32f, 0.33f), new Color(0.16f, 0.17f, 0.18f));
        }
    }
}
