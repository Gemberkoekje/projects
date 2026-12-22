using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// The dunes: hills over the map's dune areas, highest in the row behind the beach and level where a road, a house or
/// the edge of the area is near, so they need no cutting. Marram grass and low thorn bushes grow where the camera comes.
/// </summary>
internal sealed class DuneBuilder
{
    // The hills' grid: fine where the town is built, coarse along the coast beyond it.
    private const float Fine = 5;
    private const float Coarse = 20;

    // A dune starts this far from a road's edge or a house and reaches its full height after so many metres more.
    private const float RoadClearance = 5;
    private const float HouseClearance = 9;
    private const float Foot = 26;
    private const float Reach = 48;

    // Nor does it start nearer to the area's edge than a tile of the grid is across, or the tiles would stick out.
    private const float EdgeClearance = 1.42f * Fine;

    private readonly MapSelection map;
    private readonly Color grass;
    private readonly List<Vector2[]> outlines;
    private readonly List<Vector2[]> beaches;
    private readonly SpatialGrid<(Vector2 A, Vector2 B, float Half)> roads = new(Reach);
    private readonly SpatialGrid<Vector2[]> taken = new(Reach);

    /// <summary>A builder for one selection.</summary>
    public DuneBuilder(MapSelection map, StreetRules rules)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        this.map = map;
        grass = rules.Areas.TryGetValue(AreaKind.Dunes, out var colour) ? Palette.Parse(colour) : Colors.White;
        outlines = map.Areas.Where(a => a.Area.Kind == AreaKind.Dunes).SelectMany(a => a.Pieces).ToList();
        beaches = map.Areas.Where(a => a.Area.Kind == AreaKind.Beach).SelectMany(a => a.Pieces).ToList();
        if (outlines.Count == 0)
        {
            return;
        }

        foreach (var segment in map.Segments.Concat(map.Outlying))
        {
            var profile = RoadProfile.Of(segment.Record, rules);
            var half = Math.Max(profile.PavementHalf, profile.OuterHalf) + RoadClearance;
            for (var i = 0; i + 1 < segment.Line.Points.Count; i++)
            {
                var (a, b) = (segment.Line.Points[i], segment.Line.Points[i + 1]);
                roads.Add(Polygons.Bounds([a, b]).Grow(half), (a, b, half));
            }
        }

        foreach (var outline in map.Lots.Select(l => l.Polygon).Concat(map.Areas.Where(a => a.Area.Kind is AreaKind.Yard or AreaKind.CarPark).SelectMany(a => a.Pieces)))
        {
            taken.Add(Polygons.Bounds(outline), outline);
        }
    }

    /// <summary>The marram grass and thorn bushes, once built: where each stands, its size and its colour.</summary>
    public List<(Vector3 At, float Size, Color Colour, bool Thorn)> Plants { get; } = [];

    /// <summary>Adds the hills to the ground.</summary>
    public void Build(MeshBuilder ground)
    {
        ArgumentNullException.ThrowIfNull(ground);
        var near = Polygons.Bounds(map.Region);
        near = new Rect2((near.Position / Coarse).Floor() * Coarse, (near.Size / Coarse).Ceil() * Coarse);
        using (ground.On(SurfaceKind.Dune))
        {
            foreach (var outline in outlines)
            {
                Raise(ground, outline, Fine, c => near.HasPoint(c));
                Raise(ground, outline, Coarse, c => !near.HasPoint(c));
                Plant(outline, near);
            }
        }
    }

    /// <summary>Adds the marram grass and the thorn bushes under <paramref name="parent"/>.</summary>
    public void Scatter(Node3D parent, WorldMaterials materials)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(materials);
        List<Transform3D> Places(bool thorn) => Plants.Where(p => p.Thorn == thorn).Select(p => new Transform3D(new Basis(Vector3.Up, p.At.X) * Basis.FromScale(Vector3.One * p.Size), p.At)).ToList();
        List<Color> Colours(bool thorn) => Plants.Where(p => p.Thorn == thorn).Select(p => p.Colour).ToList();
        Streets.Scatter.Add(parent, "Marram grass", Marram(), materials.Opaque, Places(false), Colours(false), 420);
        Streets.Scatter.Add(parent, "Thorn bushes", TreeMeshes.Bush(), materials.Foliage, Places(true), Colours(true));
    }

    /// <summary>A tuft of long blades that lean out from its middle, seen from both sides.</summary>
    public static MeshBuilder Marram()
    {
        var mesh = new MeshBuilder();
        for (var i = 0; i < 13; i++)
        {
            var random = StableRandom.For("marram", i, "blade");
            var out3 = TreeMeshes.Spoke((i / 13f) + random.Range(0, 0.05));
            var side = out3.Cross(Vector3.Up) * 0.045f;
            var foot = out3 * random.Range(0.02, 0.2);
            var tip = foot + (out3 * random.Range(0.12, 0.5)) + (Vector3.Up * random.Range(0.5, 0.95));
            var tone = random.Range(0.8, 1.0);
            foreach (var facing in new[] { out3, -out3 })
            {
                mesh.Triangle(foot - side, foot + side, tip, new Color(tone, tone, tone), facing + (Vector3.Up * 0.2f));
            }
        }

        return mesh;
    }

    // The part of an area whose cells' middles pass the test, as a grid of smooth triangles.
    private void Raise(MeshBuilder ground, Vector2[] outline, float cell, Func<Vector2, bool> wanted)
    {
        var bounds = Polygons.Bounds(outline);
        var (x0, y0) = ((int)MathF.Floor(bounds.Position.X / cell), (int)MathF.Floor(bounds.Position.Y / cell));
        var (columns, rows) = ((int)MathF.Ceiling(bounds.Size.X / cell) + 2, (int)MathF.Ceiling(bounds.Size.Y / cell) + 2);
        var heights = new float[(columns + 1) * (rows + 1)];
        Array.Fill(heights, float.NaN);
        float At(int column, int row)
        {
            ref var height = ref heights[(row * (columns + 1)) + column];
            if (float.IsNaN(height))
            {
                height = HeightAt(new Vector2(x0 + column, y0 + row) * cell, outline);
            }

            return height;
        }

        (Vector3 At, Vector3 Normal, Color Colour) Corner(int column, int row)
        {
            var at = new Vector2(x0 + column, y0 + row) * cell;
            var height = At(column, row);
            var across = At(Math.Min(column + 1, columns), row) - At(Math.Max(column - 1, 0), row);
            var down = At(column, Math.Min(row + 1, rows)) - At(column, Math.Max(row - 1, 0));
            var normal = new Vector3(-across, 2 * cell, -down).Normalized();
            return (Polygons.To3(at, Layers.Area(AreaKind.Dunes) + height), normal, grass);
        }

        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var middle = new Vector2(x0 + column + 0.5f, y0 + row + 0.5f) * cell;
                if (!bounds.HasPoint(middle) || !wanted(middle))
                {
                    continue;
                }

                if (At(column, row) + At(column + 1, row) + At(column, row + 1) + At(column + 1, row + 1) < 0.01f)
                {
                    continue;
                }

                var (a, b, c, d) = (Corner(column, row), Corner(column + 1, row), Corner(column + 1, row + 1), Corner(column, row + 1));

                // Halved along the flatter diagonal, so a ridge isn't cut into teeth.
                if (Math.Abs(a.At.Y - c.At.Y) < Math.Abs(b.At.Y - d.At.Y))
                {
                    ground.Smooth(a, b, c);
                    ground.Smooth(a, c, d);
                }
                else
                {
                    ground.Smooth(a, b, d);
                    ground.Smooth(b, c, d);
                }
            }
        }
    }

    /// <summary>How high the dunes are at a point; 0 beside them.</summary>
    public float HeightAt(Vector2 at) => outlines.Where(o => Polygons.Contains(o, at)).Select(o => HeightAt(at, o)).DefaultIfEmpty(0).Max();

    private float HeightAt(Vector2 at, Vector2[] outline)
    {
        if (!Polygons.Contains(outline, at))
        {
            return 0;
        }

        var edge = Polygons.DistanceToOutline(outline, at);
        var room = Math.Min(edge - EdgeClearance, Reach);
        var sea = beaches.Select(b => Polygons.DistanceToOutline(b, at)).DefaultIfEmpty(float.MaxValue).Min();
        if (sea <= edge + 0.5f)
        {
            // The first row rises steeply from the beach.
            room = Math.Min(Reach, room * 1.7f);
        }

        foreach (var (a, b, half) in roads.Near(at, Reach))
        {
            room = Math.Min(room, Polygons.DistanceToSegment(at, a, b) - half);
        }

        foreach (var lot in taken.Near(at, Reach))
        {
            room = Math.Min(room, Polygons.Contains(lot, at) ? 0 : Polygons.DistanceToOutline(lot, at) - HouseClearance);
        }

        if (room <= 0)
        {
            return 0;
        }

        // Long ridges with hollows between them, smaller hills on top, and the high first row along the beach.
        var ridges = 1 - Math.Abs((2 * ValueNoise.At(at, 74, 21)) - 1);
        var hills = (12.5f * ridges * ridges) + (4.2f * ValueNoise.At(at, 31, 22)) + (1.1f * ValueNoise.At(at, 13, 23));
        var first = sea < 90 ? 7.5f * MathF.Exp(-MathF.Pow((sea - 30) / 21, 2)) * (0.6f + (0.7f * ValueNoise.At(at, 46, 24))) : 0;
        return (hills + first) * Mathf.SmoothStep(0, Foot, room);
    }

    // Marram on the sand, thorn bushes in the hollows inland; only where the town is built.
    private void Plant(Vector2[] outline, Rect2 near)
    {
        const float spacing = 4.2f;
        var bounds = Polygons.Bounds(outline).Intersection(near);
        for (var y = Mathf.Floor(bounds.Position.Y / spacing); y * spacing < bounds.End.Y; y++)
        {
            for (var x = Mathf.Floor(bounds.Position.X / spacing); x * spacing < bounds.End.X; x++)
            {
                var random = StableRandom.For("dunes", ((int)y * 65536) + (int)x, "plant");
                var at = new Vector2(x + random.Range(0, 1), y + random.Range(0, 1)) * spacing;
                var thorn = ValueNoise.At(at, 34, 25) > 0.62f;
                if (!random.Chance(thorn ? 0.55 : 0.5) || !map.NearHouses(at, 170) && !random.Chance(map.IsCountry && Polygons.DistanceToOutline(map.Core, at) < 60 ? 0.8 : 0.25))
                {
                    continue;
                }

                var height = HeightAt(at, outline);
                if (height < 0.35f)
                {
                    continue;
                }

                var colour = thorn
                    ? new Color(0.40f, 0.44f, 0.27f).Lerp(new Color(0.52f, 0.44f, 0.24f), random.Range(0, 0.8))
                    : new Color(0.60f, 0.62f, 0.38f).Lerp(new Color(0.72f, 0.67f, 0.42f), random.Range(0, 1));
                Plants.Add((Polygons.To3(at, height - 0.05f), thorn ? random.Range(0.7, 1.7) : random.Range(0.7, 1.25), colour, thorn));
            }
        }
    }
}
