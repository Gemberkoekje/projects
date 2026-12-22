using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Where a beach meets the sea: sand that slopes under the water, a wet strip and two lines of foam, rows of poles out
/// into the waves, and, near the town, what stands on a beach in summer.
/// </summary>
internal sealed class ShoreBuilder
{
    // How far out the sand goes on, and how deep below the ground it is there.
    private static readonly (float Out, float Depth)[] Slope = [(0, 0), (7, 0.32f), (16, 0.92f), (27, 1.62f), (46, 2.4f)];

    private readonly MapSelection map;
    private readonly float level;
    private readonly Color sand;
    private readonly List<Vector2[]> beaches;
    private readonly List<Vector2[]> lines;

    /// <summary>A builder for one selection.</summary>
    public ShoreBuilder(MapSelection map, StreetRules rules)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        this.map = map;
        level = (float)rules.Water.Level;
        sand = rules.Areas.TryGetValue(AreaKind.Beach, out var colour) ? Palette.Parse(colour) : Colors.White;
        beaches = map.Areas.Where(a => a.Area.Kind == AreaKind.Beach).SelectMany(a => a.Pieces).ToList();
        lines = Chains(map.ShoreEdges);
    }

    /// <summary>People, parasols and beach huts placed on the sand near the town, once built.</summary>
    public BeachDressing Dressing { get; } = new();

    /// <summary>Whether a piece of water is the sea: water with a beach on it.</summary>
    public bool IsSea(Vector2[] water)
    {
        ArgumentNullException.ThrowIfNull(water);
        return lines.Any(l => Polygons.DistanceToOutline(water, l[l.Length / 2]) < 1);
    }

    /// <summary>Adds the sand under the water, the foam and the rows of poles, and places what stands on the beach.</summary>
    public void Build(MeshBuilder ground, MeshBuilder structures, MeshBuilder glass)
    {
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(structures);
        ArgumentNullException.ThrowIfNull(glass);
        foreach (var line in lines)
        {
            // The water lies on the side that Polyline.Offset counts as positive.
            var rows = Slope.Select(s => Polyline.Offset(line, s.Out)).ToArray();
            using (ground.On(SurfaceKind.Sand))
            {
                for (var r = 0; r + 1 < rows.Length; r++)
                {
                    var wet = Palette.Shade(sand, r == 0 ? 0.94f : 0.74f);
                    for (var i = 0; i + 1 < line.Length; i++)
                    {
                        ground.Quad(
                            Polygons.To3(rows[r][i], -Slope[r].Depth),
                            Polygons.To3(rows[r][i + 1], -Slope[r].Depth),
                            Polygons.To3(rows[r + 1][i + 1], -Slope[r + 1].Depth),
                            Polygons.To3(rows[r + 1][i], -Slope[r + 1].Depth),
                            wet,
                            Vector3.Up);
                    }
                }
            }

            var shore = new Polyline(line);
            Foam(ground, shore, 21.2f, 1.0f, 61);
            Foam(ground, shore, 31.5f, 0.7f, 62);
            Foam(ground, shore, 44f, 0.55f, 63);
            Poles(structures, shore);
            Dressing.Build(structures, glass, map, shore, beaches, Near);
        }
    }

    /// <summary>Adds the parasols and the people on the sand under <paramref name="parent"/>.</summary>
    public void Scatter(Node3D parent, WorldMaterials materials)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(materials);
        Transform3D Stand(Vector2 at, float turn) => new(new Basis(Vector3.Up, turn), Polygons.To3(at, Layers.Area(AreaKind.Beach)));
        var people = Dressing.People.Select(p => Stand(p.At, p.Turn)).ToList();
        Streets.Scatter.Add(parent, "Beach parasols", DressingMeshes.Parasol(), materials.Opaque, Dressing.Parasols.Select(p => Stand(p.At, p.At.X)).ToList(), Dressing.Parasols.Select(p => p.Colour).ToList());
        Streets.Scatter.Add(parent, "People on the beach", DressingMeshes.FigureBody(false), materials.Opaque, people, []);
        Streets.Scatter.Add(parent, "Their coats", DressingMeshes.FigureCoat(false), materials.Opaque, people, Dressing.People.Select(p => p.Colour).ToList());
    }

    // A thin, broken white line on the water, wandering in and out.
    private void Foam(MeshBuilder mesh, Polyline shore, float out2, float width, ulong seed)
    {
        const float step = 3;
        var white = new Color(0.90f, 0.93f, 0.91f);
        Vector2 At(float along, float extra)
        {
            var direction = shore.DirectionAt(along);
            var at = shore.PointAt(along);
            return at + (new Vector2(-direction.Y, direction.X) * (out2 + extra + (5.5f * (ValueNoise.At(at, 24, seed) - 0.5f)) + (1.6f * (ValueNoise.At(at, 7, seed + 9) - 0.5f))));
        }

        float Wide(float along) => width * Math.Max(0, (1.9f * ValueNoise.At(shore.PointAt(along), 19, seed + 5)) - 0.35f);
        for (var s = 0f; s + step < shore.Length; s += step)
        {
            var (a, b) = (Wide(s), Wide(s + step));
            if (a + b < 0.05f || !Polygons.Bounds(map.Region).Grow(500).HasPoint(shore.PointAt(s)))
            {
                continue;
            }

            var y = level + 0.03f;
            mesh.Quad(Polygons.To3(At(s, -a / 2), y), Polygons.To3(At(s + step, -b / 2), y), Polygons.To3(At(s + step, b / 2), y), Polygons.To3(At(s, a / 2), y), white, Vector3.Up);
        }
    }

    // Rows of poles that break the waves, as on the Dutch coast: two by two, each pole its own height.
    private void Poles(MeshBuilder mesh, Polyline shore)
    {
        const float apart = 150;
        for (var s = apart / 2; s < shore.Length; s += apart)
        {
            var at = shore.PointAt(s);
            if (!Polygons.Bounds(map.Region).Grow(300).HasPoint(at))
            {
                continue;
            }

            var along = shore.DirectionAt(s);
            var out2 = new Vector2(-along.Y, along.X);
            var random = StableRandom.For("poles", (int)s, "row");
            using var wood = mesh.On(SurfaceKind.Wood);
            for (var d = -14f; d < 52; d += 1.05f)
            {
                foreach (var side in new[] { -0.55f, 0.55f })
                {
                    var p = at + (out2 * d) + (along * (side + random.Range(-0.08, 0.08)));
                    var top = Mathf.Lerp(1.0f, level + 0.55f, Math.Clamp((d + 14) / 60, 0, 1)) + random.Range(-0.12, 0.12);
                    var dark = d > 14 ? 0.62f : 0.9f;
                    mesh.Box(Polygons.To3(p, (top - 3) / 2), new Vector3(0.14f, 0, 0), Vector3.Up * ((top + 3) / 2), new Vector3(0, 0, 0.14f), Palette.Shade(new Color(0.42f, 0.35f, 0.28f), dark * random.Range(0.85, 1.12)), 0.03f);
                }
            }
        }
    }

    private bool Near(Vector2 at) => map.NearHouses(at, 260) || map.Lots.Any(l => Polygons.DistanceToOutline(l.Polygon, at) < 170);

    // Edges end to end, in the order they were found.
    private static List<Vector2[]> Chains(List<(Vector2 From, Vector2 To)> edges)
    {
        var chains = new List<List<Vector2>>();
        foreach (var (from, to) in edges)
        {
            if (chains.Count > 0 && chains[^1][^1].DistanceTo(from) < 0.05f)
            {
                chains[^1].Add(to);
            }
            else
            {
                chains.Add([from, to]);
            }
        }

        // A ring that starts halfway along the shore gives its last chain and its first as two halves of one.
        if (chains.Count > 1 && chains[^1][^1].DistanceTo(chains[0][0]) < 0.05f)
        {
            chains[^1].AddRange(chains[0].Skip(1));
            chains.RemoveAt(0);
        }

        return chains.Where(c => c.Count > 1).Select(c => c.ToArray()).ToList();
    }
}
