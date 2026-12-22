using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Boats for the canals and the moat: open sloops, canal tour boats with a glass roof, and houseboats. Each is
/// built where it lies, in a frame whose origin is the middle of the boat at the water line, bow along +X.
/// </summary>
internal static class BoatMeshes
{
    /// <summary>An open wooden sloop.</summary>
    public static void Sloop(MeshBuilder opaque, Transform3D at, float length, Color hull, Color trim, StableRandom random)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        ArgumentNullException.ThrowIfNull(random);
        var beam = length * 0.31f;
        var wood = new Color(0.55f, 0.38f, 0.22f);
        Hull(opaque, at, length, beam, 0.62f, 0.28f, hull, trim, wood);
        if (random.Chance(0.35))
        {
            // Under a canvas cover.
            var canvas = Palette.Shade(random.Pick(new[] { new Color(0.20f, 0.30f, 0.38f), new Color(0.26f, 0.36f, 0.28f), new Color(0.62f, 0.60f, 0.54f) }), random.Range(0.9, 1.1));
            Shapes.PitchedRoof(opaque, at * new Vector3(-0.04f * length, 0, 0), at.Basis.X, length * 0.36f, at.Basis.Z, beam * 0.46f, 0.66f + at.Origin.Y, 0.98f + at.Origin.Y, canvas, canvas);
            return;
        }

        foreach (var x in new[] { -0.26f, 0.02f, 0.24f })
        {
            Part(opaque, at, new Vector3(x * length, 0.42f, 0), new Vector3(0.14f, 0.03f, beam * 0.40f), wood);
        }

        Part(opaque, at, new Vector3(-0.38f * length, 0.50f, 0), new Vector3(0.26f, 0.22f, 0.24f), Palette.Shade(trim, 0.9f), 0.04f);
    }

    /// <summary>A long, low tour boat with a glazed cabin.</summary>
    public static void TourBoat(MeshBuilder opaque, MeshBuilder glass, Transform3D at, Color hull, StableRandom random)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        ArgumentNullException.ThrowIfNull(glass);
        ArgumentNullException.ThrowIfNull(random);
        const float length = 17.5f;
        const float beam = 3.7f;
        var white = new Color(0.93f, 0.92f, 0.88f);
        Hull(opaque, at, length, beam, 0.75f, 0.30f, hull, white, new Color(0.45f, 0.36f, 0.27f));
        const float from = -6.6f;
        const float to = 4.6f;
        const float half = 1.45f;
        foreach (var side in new[] { -1f, 1f })
        {
            var normal = at.Basis.Z * side;
            var frame = FacadeFrame.Facing(at * new Vector3((from + to) / 2, 0.72f, half * side), normal, to - from);
            Openings.Pane(glass, frame, 0, to - from, 0, 0.85f, 0, Openings.PaneKind.Plain, random);
            for (var i = 0; i <= 8; i++)
            {
                var u = (to - from) * i / 8;
                opaque.Box(frame, u - 0.04f, u + 0.04f, 0, 0.9f, -0.03f, 0.03f, white);
            }
        }

        foreach (var end in new[] { -1f, 1f })
        {
            var frame = FacadeFrame.Facing(at * new Vector3(end > 0 ? to : from, 0.72f, 0), at.Basis.X * end, 2 * half);
            Openings.Pane(glass, frame, 0, 2 * half, 0, 0.85f, 0, Openings.PaneKind.Plain, random);
        }

        // A low roof of glass between white ribs.
        Part(opaque, at, new Vector3((from + to) / 2, 1.62f, 0), new Vector3((to - from + 0.3f) / 2, 0.05f, half + 0.08f), white, 0.03f);
        for (var i = 0; i < 8; i++)
        {
            var x = from + ((to - from) * (i + 0.5f) / 8);
            Part(opaque, at, new Vector3(x, 1.68f, 0), new Vector3(0.52f, 0.02f, half - 0.22f), new Color(0.36f, 0.48f, 0.54f), 0.01f);
        }

        Part(opaque, at, new Vector3(-7.4f, 0.72f, 0), new Vector3(0.5f, 0.06f, 1.1f), white, 0.03f);
    }

    /// <summary>A houseboat: a box of a home on a concrete hull, with a flat roof and plants on it.</summary>
    public static void HouseBoat(MeshBuilder opaque, MeshBuilder glass, Transform3D at, float length, Color wall, StableRandom random)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        ArgumentNullException.ThrowIfNull(glass);
        ArgumentNullException.ThrowIfNull(random);
        const float beam = 4.4f;
        var white = new Color(0.92f, 0.90f, 0.85f);
        using (opaque.On(SurfaceKind.Stone))
        {
            Part(opaque, at, new Vector3(0, 0.15f, 0), new Vector3(length / 2, 0.5f, beam / 2), new Color(0.38f, 0.38f, 0.37f), 0.06f);
        }

        var homeHalf = (length / 2) - 1.5f;
        const float wide = (beam / 2) - 0.45f;
        const float height = 2.35f;
        using (opaque.On(SurfaceKind.Wood))
        {
            Part(opaque, at, new Vector3(-0.4f, 0.65f + (height / 2), 0), new Vector3(homeHalf, height / 2, wide), wall, 0.03f);
            Part(opaque, at, new Vector3((length / 2) - 1.0f, 0.68f, 0), new Vector3(0.95f, 0.04f, (beam / 2) - 0.15f), new Color(0.58f, 0.43f, 0.28f));
        }

        using (opaque.On(SurfaceKind.Gravel))
        {
            Part(opaque, at, new Vector3(-0.4f, 0.65f + height + 0.06f, 0), new Vector3(homeHalf + 0.22f, 0.07f, wide + 0.22f), new Color(0.42f, 0.42f, 0.40f));
        }

        foreach (var side in new[] { -1f, 1f })
        {
            var frame = FacadeFrame.Facing(at * new Vector3(-0.4f, 0.65f, wide * side), at.Basis.Z * side, 2 * homeHalf);
            var windows = Math.Max(2, (int)(homeHalf * 2 / 2.4f));
            for (var i = 0; i < windows; i++)
            {
                Openings.Window(opaque, glass, frame, 2 * homeHalf * (i + 0.5f) / windows, 0.8f, 1.3f, 0.95f, white, false);
            }
        }

        for (var i = 0; i < 5; i++)
        {
            var x = random.Range(-homeHalf, homeHalf - 0.8);
            using (opaque.On(SurfaceKind.Hedge))
            {
                Part(opaque, at, new Vector3(x, 0.65f + height + 0.42f, random.Range(-1.3, 1.3)), new Vector3(random.Range(0.25, 0.5), random.Range(0.22, 0.36), 0.28f), new Color(0.32f, 0.44f, 0.22f), 0.1f);
            }
        }

        Part(opaque, at, new Vector3(homeHalf * 0.5f, 0.65f + height + 0.5f, 0.6f), new Vector3(0.12f, 0.45f, 0.12f), new Color(0.35f, 0.36f, 0.37f));
    }

    private static void Part(MeshBuilder mesh, Transform3D at, Vector3 centre, Vector3 half, Color colour, float bevel = 0) =>
        mesh.Box(at * centre, at.Basis.X * half.X, at.Basis.Y * half.Y, at.Basis.Z * half.Z, colour, bevel);

    // An open hull: its half width swells from the stern and closes at the bow, where the gunwale rises.
    private static void Hull(MeshBuilder mesh, Transform3D at, float length, float beam, float side, float floor, Color hull, Color trim, Color inside)
    {
        const int stations = 14;
        var points = new (float X, float Half, float Top)[stations + 1];
        for (var i = 0; i <= stations; i++)
        {
            var t = i / (float)stations;
            var stern = 0.74f + (0.26f * MathF.Sin(MathF.Min(1, t / 0.4f) * Mathf.Pi / 2));
            var bow = t < 0.55f ? 1 : MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow((t - 0.55f) / 0.45f, 2.2f)));
            points[i] = ((t - 0.5f) * length, beam / 2 * stern * bow, side + (0.32f * t * t * t));
        }

        const float edge = 0.10f;
        for (var i = 0; i < stations; i++)
        {
            var p = points[i];
            var q = points[i + 1];
            foreach (var s in new[] { -1f, 1f })
            {
                var out3 = at.Basis.Z * s;
                Vector3 P(float x, float y, float z) => at * new Vector3(x, y, z * s);
                mesh.Quad(P(p.X, -0.4f, p.Half * 0.7f), P(q.X, -0.4f, q.Half * 0.7f), P(q.X, q.Top, q.Half), P(p.X, p.Top, p.Half), hull, out3 + (at.Basis.X * 0.01f));
                var pIn = MathF.Max(0, p.Half - edge);
                var qIn = MathF.Max(0, q.Half - edge);
                mesh.Quad(P(p.X, p.Top, p.Half + 0.03f), P(q.X, q.Top, q.Half + 0.03f), P(q.X, q.Top, qIn), P(p.X, p.Top, pIn), trim, Vector3.Up);
                mesh.Quad(P(p.X, p.Top, p.Half + 0.03f), P(q.X, q.Top, q.Half + 0.03f), P(q.X, q.Top - 0.12f, q.Half + 0.03f), P(p.X, p.Top - 0.12f, p.Half + 0.03f), trim, out3);
                mesh.Quad(P(p.X, floor, pIn * 0.9f), P(q.X, floor, qIn * 0.9f), P(q.X, q.Top, qIn), P(p.X, p.Top, pIn), inside, -out3);
                mesh.Quad(P(p.X, floor, 0), P(q.X, floor, 0), P(q.X, floor, qIn * 0.9f), P(p.X, floor, pIn * 0.9f), Palette.Shade(inside, 0.8f), Vector3.Up);
            }
        }

        var stern0 = points[0];
        mesh.Quad(at * new Vector3(stern0.X, -0.4f, -stern0.Half * 0.7f), at * new Vector3(stern0.X, -0.4f, stern0.Half * 0.7f), at * new Vector3(stern0.X, stern0.Top, stern0.Half), at * new Vector3(stern0.X, stern0.Top, -stern0.Half), hull, -at.Basis.X);
        mesh.Quad(at * new Vector3(stern0.X + 0.02f, floor, -stern0.Half * 0.8f), at * new Vector3(stern0.X + 0.02f, floor, stern0.Half * 0.8f), at * new Vector3(stern0.X + 0.02f, stern0.Top, stern0.Half), at * new Vector3(stern0.X + 0.02f, stern0.Top, -stern0.Half), inside, at.Basis.X);
    }
}
