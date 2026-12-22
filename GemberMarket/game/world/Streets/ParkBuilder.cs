using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Lays out the parks inside the old town: a path round the edge, a pond with a path round it, paths between the
/// two, a bandstand and beds of flowers. Trees keep off all of it.
/// </summary>
internal sealed class ParkBuilder
{
    private const float PathHalf = 1.3f;
    private readonly MapSelection map;
    private readonly StreetRules rules;
    private readonly List<Polyline> paths = [];
    private readonly List<Vector2[]> kept = [];

    /// <summary>A builder for one selection.</summary>
    public ParkBuilder(MapSelection map, StreetRules rules)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        this.map = map;
        this.rules = rules;
    }

    /// <summary>The flowers in the beds.</summary>
    public List<(Vector2 At, float Radius, Color Colour)> Flowers { get; } = [];

    /// <summary>Whether a point is on neither a path, the pond, a bed nor the bandstand.</summary>
    public bool IsLawn(Vector2 at) =>
        !paths.Any(p => p.DistanceTo(at) < PathHalf + 0.9f)
        && !kept.Any(k => Polygons.Contains(k, at) || Polygons.DistanceToOutline(k, at) < 1.4f);

    /// <summary>Adds the parks to the ground, the water and the structures.</summary>
    public void Build(MeshBuilder ground, MeshBuilder water, MeshBuilder structures)
    {
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(water);
        ArgumentNullException.ThrowIfNull(structures);
        foreach (var area in map.Areas.Where(a => a.Area.Kind == AreaKind.Park))
        {
            foreach (var piece in area.Pieces.Where(_ => Polygons.From(area.Area.Polygon).All(v => Polygons.Contains(map.Region, v))))
            {
                LayOut(Polygons.CounterClockwise(piece), StableRandom.For(area.Area.Id, 0, "park"), ground, water, structures);
            }
        }
    }

    private void LayOut(Vector2[] park, StableRandom random, MeshBuilder ground, MeshBuilder water, MeshBuilder structures)
    {
        var (centre, room) = Widest(park);
        if (room < 14)
        {
            return;
        }

        var edge = Polygons.Offset(park, -6.5f);
        if (edge.Length >= 3)
        {
            Path(ground, [.. edge, edge[0]]);
        }

        // A pond of no particular shape, longer one way than the other.
        var turn = random.Range(0, Mathf.Tau);
        var size = Math.Min(room * 0.52f, 19);
        var pond = Enumerable.Range(0, 40).Select(i =>
        {
            var t = i * Mathf.Tau / 40;
            var radius = size * (1 + (0.16f * MathF.Sin((2 * t) + turn)) + (0.10f * MathF.Sin((3 * t) + (2 * turn))));
            return centre + (new Vector2(MathF.Cos(t) * radius, MathF.Sin(t) * radius * 0.74f)).Rotated(turn);
        }).ToArray();
        water.Flat(pond, Layers.Pond, Colors.White);
        kept.Add(pond);
        for (var i = 0; i < pond.Length; i++)
        {
            var (a, b) = (Polygons.To3(pond[i], 0.05f), Polygons.To3(pond[(i + 1) % pond.Length], 0.05f));
            using (structures.On(SurfaceKind.Stone))
            {
                structures.Box((a + b) / 2, (b - a) * 0.52f, Vector3.Up * 0.09f, (b - a).Cross(Vector3.Up).Normalized() * 0.22f, Palette.Parse(rules.Water.Coping), 0.03f);
            }
        }

        var round = Polygons.Offset(Polygons.CounterClockwise(pond), 3.4f);
        Path(ground, [.. round, round[0]]);
        for (var i = 0; i < 4; i++)
        {
            // Out from the pond to the edge, bending a little on the way.
            var angle = turn + (i * Mathf.Tau / 4) + random.Range(-0.3, 0.3);
            var from = round.MaxBy(p => (p - centre).Normalized().Dot(Vector2.FromAngle(angle)));
            var to = edge.MaxBy(p => (p - centre).Normalized().Dot(Vector2.FromAngle(angle + random.Range(-0.35, 0.35))));
            var bend = (to - from).Orthogonal() * random.Range(-0.18, 0.18);
            Path(ground, Enumerable.Range(0, 13).Select(k => k / 12f).Select(t => from.Lerp(to, t) + (bend * 4 * t * (1 - t))).ToArray());
        }

        for (var i = 0; i < 5; i++)
        {
            Bed(ground, centre + (Vector2.FromAngle(turn + 0.6f + (i * Mathf.Tau / 5)) * (size + 8.5f)), random);
        }

        // The bandstand stands on the longest stretch of lawn beside the pond.
        var stand = Enumerable.Range(0, 24)
            .Select(i => centre + (Vector2.FromAngle(i * Mathf.Tau / 24) * (size + 13)))
            .Where(p => Polygons.Contains(park, p))
            .OrderByDescending(p => MathF.Min(paths.Min(l => l.DistanceTo(p)), Polygons.DistanceToOutline(park, p)))
            .FirstOrDefault(centre);
        if (stand != centre)
        {
            Bandstand(structures, stand);
        }
    }

    private void Path(MeshBuilder ground, Vector2[] line)
    {
        paths.Add(new Polyline(line));
        using (ground.On(SurfaceKind.Gravel))
        {
            StreetBuilder.Ribbon(ground, line, -PathHalf, PathHalf, Layers.GardenPath, Palette.Parse(rules.Dressing.ParkPath));
        }
    }

    private void Bed(MeshBuilder ground, Vector2 at, StableRandom random)
    {
        const float radius = 2.3f;
        var bed = Enumerable.Range(0, 14).Select(i => at + (Vector2.FromAngle(i * Mathf.Tau / 14) * radius)).ToArray();
        if (!IsLawn(at))
        {
            return;
        }

        ground.Flat(bed, Layers.GardenPath - 0.001f, new Color(0.30f, 0.22f, 0.15f));
        kept.Add(bed);
        var (inner, outer) = (random.Pick(rules.Dressing.Flowers), random.Pick(rules.Dressing.Flowers));
        for (var i = 0; i < 12; i++)
        {
            Flowers.Add((at + (Vector2.FromAngle(i * Mathf.Tau / 12) * 1.75f), 0.42f, Palette.Parse(outer)));
        }

        for (var i = 0; i < 6; i++)
        {
            Flowers.Add((at + (Vector2.FromAngle(i * Mathf.Tau / 6) * 0.85f), 0.5f, Palette.Parse(inner)));
        }
    }

    private void Bandstand(MeshBuilder structures, Vector2 at)
    {
        Vector2[] Eight(float radius) => Enumerable.Range(0, 8).Select(i => at + (Vector2.FromAngle((i + 0.5f) * Mathf.Tau / 8) * radius)).ToArray();
        var white = new Color(0.94f, 0.92f, 0.86f);
        var green = new Color(0.27f, 0.42f, 0.36f);
        kept.Add(Eight(3.6f));
        using (structures.On(SurfaceKind.Brick))
        {
            structures.Prism(Eight(3.2f), -0.1f, 0.8f, 0.05f, new Color(0.58f, 0.36f, 0.28f), new Color(0.62f, 0.50f, 0.38f));
        }

        var roof = Eight(3.6f);
        var posts = Eight(2.95f);
        for (var i = 0; i < 8; i++)
        {
            var next = (i + 1) % 8;
            structures.Bar(Polygons.To3(posts[i], 0.8f), Polygons.To3(posts[i], 3.7f), 0.07f, white);
            structures.Bar(Polygons.To3(posts[i], 1.7f), Polygons.To3(posts[next], 1.7f), 0.04f, white);
            var facing = Polygons.To3((roof[i] + roof[next]) / 2) - Polygons.To3(at) + (Vector3.Up * 3);
            structures.Triangle(Polygons.To3(roof[i], 3.7f), Polygons.To3(roof[next], 3.7f), Polygons.To3(at, 5.5f), green, facing);
            structures.Quad(Polygons.To3(roof[i], 3.7f), Polygons.To3(roof[next], 3.7f), Polygons.To3(roof[next], 3.45f), Polygons.To3(roof[i], 3.45f), white, facing);
        }
    }

    // The point farthest from the outline, on a grid of 4 m.
    private static (Vector2 At, float Room) Widest(Vector2[] park)
    {
        var bounds = Polygons.Bounds(park);
        var best = (At: Polygons.Centre(park), Room: 0f);
        for (var y = bounds.Position.Y; y < bounds.End.Y; y += 4)
        {
            for (var x = bounds.Position.X; x < bounds.End.X; x += 4)
            {
                var at = new Vector2(x, y);
                if (Polygons.Contains(park, at) && Polygons.DistanceToOutline(park, at) is var room && room > best.Room)
                {
                    best = (at, room);
                }
            }
        }

        return best;
    }
}
