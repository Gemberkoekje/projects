using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>What stands on a beach near a town in summer: pavilions on poles, a row of huts, windbreaks, parasols and people.</summary>
internal sealed class BeachDressing
{
    private static readonly string[] Cloths = ["#c8452f", "#2f6f9f", "#e0a92e", "#efe8d8", "#3f8a6a", "#d77a8c"];
    private static readonly string[] Huts = ["#e9e4d6", "#6f9fb5", "#e3c36a", "#c9674f", "#8fb39a", "#f3efe6"];

    /// <summary>Where a parasol stands, with its colour.</summary>
    public List<(Vector2 At, Color Colour)> Parasols { get; } = [];

    /// <summary>Where somebody stands, which way they look, and their coat or swimsuit.</summary>
    public List<(Vector2 At, float Turn, Color Colour)> People { get; } = [];

    /// <summary>Dresses the beach along one shore line.</summary>
    /// <param name="opaque">Everything solid.</param>
    /// <param name="glass">Windows.</param>
    /// <param name="map">What is built.</param>
    /// <param name="shore">The water's edge, with the water on the side <see cref="Polyline.Offset"/> counts as positive.</param>
    /// <param name="beaches">The beaches' outlines.</param>
    /// <param name="near">Whether a point is near enough to the town.</param>
    public void Build(MeshBuilder opaque, MeshBuilder glass, MapSelection map, Polyline shore, IReadOnlyList<Vector2[]> beaches, Func<Vector2, bool> near)
    {
        ArgumentNullException.ThrowIfNull(opaque);
        ArgumentNullException.ThrowIfNull(glass);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(shore);
        ArgumentNullException.ThrowIfNull(beaches);
        ArgumentNullException.ThrowIfNull(near);
        bool OnBeach(Vector2 at, float room) => beaches.Any(b => Polygons.Contains(b, at) && Polygons.DistanceToOutline(b, at) > room);

        // How wide the beach is at a point of the shore.
        float Width(Vector2 at, Vector2 land)
        {
            var width = 0f;
            for (var w = 4f; w < 200 && OnBeach(at + (land * w), 0); w += 4)
            {
                width = w;
            }

            return width;
        }

        var nextPavilion = 60f;
        for (var s = 20f; s < shore.Length - 20; s += 3.4f)
        {
            var at = shore.PointAt(s);
            var along = shore.DirectionAt(s);
            var land = new Vector2(along.Y, -along.X);
            if (!Polygons.Contains(map.Region, at) || !near(at + (land * 60)))
            {
                nextPavilion = s + 60;
                continue;
            }

            var width = Width(at, land);
            var random = StableRandom.For("beach", (int)(s * 10), "dressing");
            if (width > 45 && s > nextPavilion)
            {
                Pavilion(opaque, glass, at + (land * (width - 21)), along, -land, random);
                nextPavilion = s + random.Range(170, 260);
            }

            // Huts side by side at the foot of the dunes, a dozen at a time; none beside a pavilion.
            var fromPavilion = nextPavilion - s;
            if (width > 40 && fromPavilion is > 28 and < 140 && (int)(s / 47) % 3 != 1)
            {
                Hut(opaque, at + (land * (width - 5.5f)), along, -land, random);
            }

            if (random.Chance(0.62))
            {
                var spot = at + (land * random.Range(9, Math.Max(12, width - 34))) + (along * random.Range(-1.5, 1.5));
                if (OnBeach(spot, 6))
                {
                    Settle(opaque, spot, land, random);
                }
            }
        }
    }

    // A family's spot: a windbreak or a parasol, towels, and somebody up and about.
    private void Settle(MeshBuilder mesh, Vector2 at, Vector2 land, StableRandom random)
    {
        var turn = random.Range(0, Mathf.Tau);
        var colour = Palette.Parse(random.Pick(Cloths));
        if (random.Chance(0.45))
        {
            // Four poles and three panels round a corner out of the wind.
            var from = at + (Vector2.FromAngle(turn) * 1.6f);
            var heading = turn + 1.9f;
            for (var i = 0; i < 3; i++)
            {
                var to = from + (Vector2.FromAngle(heading) * 1.5f);
                var (a, b) = (Polygons.To3(from, 0.05f), Polygons.To3(to, 0.05f));
                var normal = (b - a).Cross(Vector3.Up).Normalized();
                var cloth = i % 2 == 0 ? colour : new Color(0.93f, 0.90f, 0.82f);
                mesh.Box(((a + b) / 2) + (Vector3.Up * 0.6f), (b - a) / 2, Vector3.Up * 0.5f, normal * 0.015f, cloth);
                mesh.Bar(a, a + (Vector3.Up * 1.25f), 0.025f, new Color(0.60f, 0.47f, 0.32f));
                (from, heading) = (to, heading + 0.55f);
            }
        }
        else
        {
            Parasols.Add((at, colour));
            mesh.Bar(Polygons.To3(at), Polygons.To3(at, 2.6f), 0.025f, new Color(0.90f, 0.88f, 0.82f));
        }

        for (var i = random.Between(1, 3); i > 0; i--)
        {
            var towel = at + (Vector2.FromAngle(random.Range(0, Mathf.Tau)) * random.Range(0.8, 1.9));
            var way = Vector2.FromAngle(turn + random.Range(-0.4, 0.4));
            mesh.Box(Polygons.To3(towel, 0.03f), Polygons.To3(way) * 0.95f, Vector3.Up * 0.015f, Polygons.To3(new Vector2(-way.Y, way.X)) * 0.42f, Palette.Parse(random.Pick(Cloths)));
        }

        for (var i = random.Between(0, 2); i > 0; i--)
        {
            var who = at + (Vector2.FromAngle(random.Range(0, Mathf.Tau)) * random.Range(1.6, 5));
            People.Add((who, MathF.Atan2(-land.X, -land.Y) + random.Range(-1.4, 1.4), Palette.Parse(random.Pick(Cloths))));
        }
    }

    // A wooden hut 2 m wide with a pointed roof, its doors to the sea.
    private static void Hut(MeshBuilder mesh, Vector2 at, Vector2 along, Vector2 sea, StableRandom random)
    {
        var frame = FacadeFrame.Facing(Polygons.To3(at + (sea * 1.1f), 0.18f), Polygons.To3(sea), 2.1f);
        var wall = Palette.Parse(random.Pick(Huts));
        var u = Polygons.To3(along);
        var n = Polygons.To3(sea);
        var middle = Polygons.To3(at);
        using (mesh.On(SurfaceKind.Wood))
        {
            mesh.Box(middle + (Vector3.Up * 1.2f), u * 1.05f, Vector3.Up * 1.02f, n * 1.1f, wall, 0.02f);
            mesh.Box(frame, 0.45f, 1.65f, 0.05f, 1.75f, 0, 0.03f, Palette.Shade(wall, 0.72f));
            mesh.Box(middle + (Vector3.Up * 0.12f) + (n * 1.6f), u * 1.05f, Vector3.Up * 0.05f, n * 0.55f, new Color(0.62f, 0.52f, 0.40f));
        }

        var (left, right) = (middle - (u * 1.05f), middle + (u * 1.05f));
        foreach (var end in new[] { -1f, 1f })
        {
            mesh.Triangle(left + (Vector3.Up * 2.22f) + (n * 1.1f * end), right + (Vector3.Up * 2.22f) + (n * 1.1f * end), middle + (Vector3.Up * 2.95f) + (n * 1.1f * end), wall, n * end);
        }

        foreach (var side in new[] { -1f, 1f })
        {
            var eave = middle + (u * 1.22f * side) + (Vector3.Up * 2.12f);
            var ridge = middle + (Vector3.Up * 3.0f);
            var slope = (u * side) + Vector3.Up;
            mesh.Quad(eave - (n * 1.3f), eave + (n * 1.3f), ridge + (n * 1.3f), ridge - (n * 1.3f), new Color(0.93f, 0.91f, 0.86f), slope);
            mesh.Quad(eave - (n * 1.3f), eave + (n * 1.3f), ridge + (n * 1.3f), ridge - (n * 1.3f), new Color(0.80f, 0.78f, 0.72f), -slope);
        }
    }

    // A beach pavilion: a wooden hall with glass on three sides, on poles, with a terrace towards the sea.
    private void Pavilion(MeshBuilder opaque, MeshBuilder glass, Vector2 at, Vector2 along, Vector2 sea, StableRandom random)
    {
        var u = Polygons.To3(along);
        var n = Polygons.To3(sea);
        var middle = Polygons.To3(at);
        var deck = new Color(0.60f, 0.48f, 0.35f);
        var wall = random.Chance(0.5) ? new Color(0.88f, 0.86f, 0.79f) : new Color(0.42f, 0.33f, 0.26f);
        const float floor = 1.1f;
        foreach (var x in new[] { -14f, -7f, 0f, 7f, 14f })
        {
            foreach (var z in new[] { -6f, 0f, 6f, 13f })
            {
                opaque.Box(middle + (u * x) + (n * z) + (Vector3.Up * 0.4f), u * 0.16f, Vector3.Up * 0.8f, n * 0.16f, Palette.Shade(deck, 0.6f));
            }
        }

        using (opaque.On(SurfaceKind.Wood))
        {
            opaque.Box(middle + (n * 4) + (Vector3.Up * (floor - 0.1f)), u * 15.5f, Vector3.Up * 0.1f, n * 11.5f, deck, 0.02f);
            opaque.Box(middle + (Vector3.Up * (floor + 1.7f)), u * 12, Vector3.Up * 1.7f, n * 6, wall, 0.04f);
        }

        opaque.Box(middle + (Vector3.Up * (floor + 3.55f)) + (n * 0.6f), u * 13, Vector3.Up * 0.16f, n * 7.4f, new Color(0.90f, 0.88f, 0.83f), 0.05f);
        using (opaque.On(SurfaceKind.Gravel))
        {
            opaque.Box(middle + (Vector3.Up * (floor + 3.74f)) + (n * 0.6f), u * 12.6f, Vector3.Up * 0.03f, n * 7, new Color(0.55f, 0.54f, 0.50f));
        }

        // Glass to the sea and round both corners.
        var trim = new Color(0.95f, 0.94f, 0.90f);
        var front = FacadeFrame.Facing(middle + (n * 6) + (Vector3.Up * floor), n, 24);
        for (var i = 0; i < 8; i++)
        {
            Window(opaque, glass, front, 1.5f + (i * 3), 2.7f, trim, random);
        }

        foreach (var end in new[] { -1f, 1f })
        {
            var side = FacadeFrame.Facing(middle + (u * 12 * end) + (Vector3.Up * floor), u * end, 12);
            for (var i = 0; i < 3; i++)
            {
                Window(opaque, glass, side, 1.9f + (i * 3), 2.7f, trim, random);
            }
        }

        // The rail, steps down to the sand, tables, and two flags.
        foreach (var (a, b) in new[] { ((-15.3f, 15.3f), (-2.2f, 15.3f)), ((2.2f, 15.3f), (15.3f, 15.3f)), ((-15.3f, -7.3f), (-15.3f, 15.3f)), ((15.3f, -7.3f), (15.3f, 15.3f)) })
        {
            var from = middle + (u * a.Item1) + (n * a.Item2) + (Vector3.Up * floor);
            var to = middle + (u * b.Item1) + (n * b.Item2) + (Vector3.Up * floor);
            opaque.Bar(from + (Vector3.Up * 0.95f), to + (Vector3.Up * 0.95f), 0.035f, trim);
            opaque.Bar(from + (Vector3.Up * 0.5f), to + (Vector3.Up * 0.5f), 0.02f, trim);
            var posts = (int)(from.DistanceTo(to) / 2);
            for (var i = 0; i <= posts; i++)
            {
                var post = from.Lerp(to, i / (float)posts);
                opaque.Bar(post, post + (Vector3.Up * 0.95f), 0.03f, trim);
            }
        }

        for (var i = 0; i < 5; i++)
        {
            opaque.Box(middle + (n * (15.75f + (i * 0.32f))) + (Vector3.Up * (floor - 0.12f - (i * 0.2f))), u * 2.1f, Vector3.Up * 0.05f, n * 0.17f, deck);
        }

        foreach (var x in new[] { -15f, 15f })
        {
            var foot = middle + (u * x) + (n * 14.9f) + (Vector3.Up * floor);
            opaque.Bar(foot, foot + (Vector3.Up * 6.5f), 0.05f, trim);
            var cloth = Palette.Parse(random.Pick(Cloths));
            opaque.Box(foot + (Vector3.Up * 5.8f) + (u * 0.95f), u * 0.9f, Vector3.Up * 0.55f, n * 0.012f, cloth);
        }

        for (var x = -12.5f; x <= 12.6f; x += 4.2f)
        {
            foreach (var z in new[] { 8.8f, 12.4f })
            {
                if (Math.Abs(x) < 2 || random.Chance(0.12))
                {
                    continue;
                }

                var table = middle + (u * (x + random.Range(-0.4, 0.4))) + (n * z) + (Vector3.Up * floor);
                opaque.Box(table + (Vector3.Up * 0.72f), u * 0.45f, Vector3.Up * 0.03f, n * 0.45f, new Color(0.72f, 0.60f, 0.44f));
                opaque.Bar(table, table + (Vector3.Up * 2.35f), 0.03f, trim);
                foreach (var s in new[] { -1f, 1f })
                {
                    opaque.Box(table + (u * 0.85f * s) + (Vector3.Up * 0.4f), u * 0.22f, Vector3.Up * 0.03f, n * 0.24f, new Color(0.35f, 0.38f, 0.36f));
                }

                Shapes.Pyramid(opaque, table + (Vector3.Up * 2.1f), u, n, 1.25f, 0.45f, Palette.Parse(Cloths[(int)(Math.Abs(x) * 7) % 2 == 0 ? 3 : 2]));
            }
        }
    }

    private static void Window(MeshBuilder opaque, MeshBuilder glass, FacadeFrame frame, float u, float width, Color trim, StableRandom random)
    {
        const float bottom = 0.35f;
        const float top = 2.95f;
        Buildings.Openings.Pane(glass, frame, u - (width / 2), u + (width / 2), bottom, top, 0.03f, Buildings.Openings.PaneKind.Plain, random);
        foreach (var x in new[] { u - (width / 2), u + (width / 2) })
        {
            opaque.Box(frame, x - 0.06f, x + 0.06f, bottom - 0.06f, top + 0.06f, 0, 0.08f, trim);
        }

        opaque.Box(frame, u - (width / 2), u + (width / 2), bottom - 0.08f, bottom, 0, 0.08f, trim);
        opaque.Box(frame, u - (width / 2), u + (width / 2), top, top + 0.08f, 0, 0.08f, trim);
    }
}
