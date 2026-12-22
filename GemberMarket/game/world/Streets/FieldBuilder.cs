using System.Threading.Tasks;
using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// The polder round the town: a turned grid of long fields between ditches, grass or crops, cut back from the
/// town, the roads and every other area of the map. Some grass fields hold cows or a farm with a pyramid roof;
/// some ditches have a row of trees.
/// </summary>
internal sealed class FieldBuilder
{
    /// <summary>How far the grid is turned, in radians; surface.gdshader draws the crops' rows by the same angle.</summary>
    public const float Turn = 0.42f;

    // Smaller corners than this, in square metres, are left as meadow.
    private const float SmallestField = 200;

    // How far the fields run on past the last houses, in metres.
    private const float FieldsBeyond = 900;
    private readonly MapSelection map;
    private readonly StreetRules rules;

    /// <summary>A builder for one selection.</summary>
    public FieldBuilder(MapSelection map, StreetRules rules)
    {
        this.map = map;
        this.rules = rules;
    }

    /// <summary>Where cows stand, and which way they look.</summary>
    public List<(Vector2 At, float Turn)> Cows { get; } = [];

    /// <summary>Trees in rows along ditches and round farms.</summary>
    public List<Vector2> Trees { get; } = [];

    /// <summary>Adds the fields to the ground, and the farms to the structures.</summary>
    public void Build(MeshBuilder ground, MeshBuilder structures, MeshBuilder glass)
    {
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(structures);
        ArgumentNullException.ThrowIfNull(glass);
        var fields = rules.Fields;
        var along = new Vector2(-MathF.Sin(Turn), MathF.Cos(Turn));
        var across = new Vector2(MathF.Cos(Turn), MathF.Sin(Turn));
        var town = Polygons.Bounds(map.Core);
        var centre = town.GetCenter();
        var reach = (MathF.Max(town.Size.X, town.Size.Y) / 2) + MathF.Max((float)fields.Reach, (float)map.Size.Margin + FieldsBeyond);
        var width = (float)fields.Width;
        var length = (float)fields.Length;
        var holes = Holes((float)map.Size.FieldClearance).Select(h => (Outline: h, Bounds: Polygons.Bounds(h))).ToList();
        var ditch = Palette.Parse(fields.DitchColour);
        var columns = (int)Math.Ceiling(reach / width);
        var rows = (int)Math.Ceiling(reach / length);
        var gap = (float)fields.Ditch / 2;

        // Cutting the town, the roads and the houses out of every field takes the time, so that goes side by side.
        var plots = new Plot[((2 * rows) + 1) * ((2 * columns) + 1)];
        Parallel.For(0, plots.Length, i =>
        {
            var (row, column) = ((i / ((2 * columns) + 1)) - rows, (i % ((2 * columns) + 1)) - columns);

            // Every column starts a little further along, so the ditches across don't line up.
            var shift = StableRandom.For("field column", column).Range(-0.4, 0.4) * length;
            var corner = centre + (across * column * width) + (along * ((row * length) + shift));
            var middle = corner + (across * width / 2) + (along * length / 2);
            if (middle.DistanceTo(centre) > reach)
            {
                return;
            }

            var outer = Rectangle(corner, across, along, 0, width, 0, length);
            var bounds = Polygons.Bounds(outer);
            var near = holes.Where(h => h.Bounds.Intersects(bounds)).Select(h => h.Outline).ToList();
            var pieces = Polygons.Subtract(Rectangle(corner, across, along, gap, width - gap, gap, length - gap), near).Where(p => Math.Abs(Polygons.SignedArea(p)) > SmallestField).ToList();
            var ditches = Polygons.Subtract(outer, near).Where(o => pieces.Any(p => Polygons.Contains(o, Polygons.Centre(p)) || Polygons.Contains(o, p[0]))).ToList();
            plots[i] = new Plot(StableRandom.For("field", (row * 4096) + column, "crop"), corner, middle, pieces, ditches);
        });

        foreach (var plot in plots)
        {
            if (plot is not null)
            {
                var (random, corner, middle, pieces, ditches) = plot;
                var grass = random.Chance(fields.GrassChance);
                var colour = Palette.Shade(Palette.Parse(random.Pick(grass ? fields.Grass : fields.Crops)), random.Range(0.92, 1.08));
                foreach (var piece in ditches)
                {
                    StreetBuilder.Fill(ground, piece, Layers.Ditch, ditch, "ditch");
                }

                using (ground.On(grass ? SurfaceKind.Grass : SurfaceKind.Field))
                {
                    foreach (var piece in pieces)
                    {
                        StreetBuilder.Fill(ground, piece, Layers.Field, colour, "field");
                    }
                }

                var whole = pieces.Count == 1 && Math.Abs(Polygons.SignedArea(pieces[0])) > width * length * 0.8f;
                Dress(structures, glass, random, grass, whole, middle, across, along);
                if (random.Chance(fields.TreeRowChance))
                {
                    for (var s = 6f; s < length - 6; s += random.Range(9, 14))
                    {
                        var at = corner + (across * (gap + 1.5f)) + (along * s);
                        if (pieces.Any(p => Polygons.Contains(p, at)))
                        {
                            Trees.Add(at);
                        }
                    }
                }
            }
        }
    }

    private void Dress(MeshBuilder structures, MeshBuilder glass, StableRandom random, bool grass, bool whole, Vector2 middle, Vector2 across, Vector2 along)
    {
        if (!grass || !whole)
        {
            return;
        }

        var fields = rules.Fields;
        if (random.Chance(fields.FarmChance))
        {
            Farm(structures, glass, random, middle, across, along);
        }
        else if (random.Chance(fields.CowChance))
        {
            var herd = random.Between(4, 9);
            for (var i = 0; i < herd; i++)
            {
                var at = middle
                    + (across * random.Range(-0.36, 0.36) * (float)fields.Width)
                    + (along * random.Range(-0.3, 0.3) * (float)fields.Length);
                Cows.Add((at, random.Range(0, Mathf.Tau)));
            }
        }
    }

    // A stolp farm: a low square of brick under one great pyramid roof, a barn beside it, trees for shelter.
    private void Farm(MeshBuilder structures, MeshBuilder glass, StableRandom random, Vector2 middle, Vector2 across, Vector2 along)
    {
        const float half = 8;
        var brick = Palette.Parse(random.Pick(FarmBricks));
        var roof = Palette.Parse(random.Pick(FarmRoofs));
        var trim = new Color(0.94f, 0.92f, 0.87f);
        var x = new Vector3(across.X, 0, across.Y);
        var z = new Vector3(along.X, 0, along.Y);
        using (structures.On(SurfaceKind.Brick))
        {
            structures.Prism(Rectangle(middle, across, along, -half, half, -half, half), -0.2f, 2.9f, 0.1f, brick, brick);
        }

        using (structures.On(SurfaceKind.RoofTile))
        {
            Shapes.Pyramid(structures, Polygons.To3(middle, 2.75f), x, z, half + 0.7f, 9.2f, roof);
        }

        structures.Box(Polygons.To3(middle, 12.0f), x * 0.45f, Vector3.Up * 0.7f, z * 0.45f, brick, 0.05f);
        foreach (var normal in new[] { x, -x, z, -z })
        {
            var frame = FacadeFrame.Facing(Polygons.To3(middle) + (normal * half), normal, 2 * half);
            for (var i = 0; i < 4; i++)
            {
                Openings.Window(structures, glass, frame, 2.4f + (i * 3.7f), 0.9f, 1.1f, 1.3f, trim, true);
            }
        }

        var barn = middle + (along * 24);
        using (structures.On(SurfaceKind.Wood))
        {
            structures.Prism(Rectangle(barn, across, along, -5, 5, -9, 9), -0.2f, 3.2f, 0.05f, new Color(0.24f, 0.26f, 0.23f), brick);
        }

        using (structures.On(SurfaceKind.RoofTile))
        {
            Shapes.PitchedRoof(structures, Polygons.To3(barn), z, 9.3f, x, 5.5f, 3.1f, 6.6f, roof, new Color(0.24f, 0.26f, 0.23f));
        }

        foreach (var (u, v) in new[] { (-14f, -13f), (-15f, -4f), (-14f, 6f), (-13f, 16f), (13f, -14f), (3f, -15f), (-5f, -16f) })
        {
            Trees.Add(middle + (across * u) + (along * v));
        }
    }

    private static readonly string[] FarmBricks = ["#8d4a36", "#a1604a", "#94765a"];
    private static readonly string[] FarmRoofs = ["#a5533a", "#4d4a48", "#8f7a58"];

    // What the fields keep clear of: the town and its moat, every road and house, and the map's other areas.
    private List<Vector2[]> Holes(float clearance)
    {
        var holes = new List<Vector2[]> { Polygons.Offset(map.Core, clearance) };
        foreach (var area in map.Map.File.Areas.Where(a => a.Kind is not (AreaKind.Rural or AreaKind.OldTown)))
        {
            // A neighbourhood without a house built in it is still polder.
            var outline = Polygons.CounterClockwise(Polygons.From(area.Polygon));
            if (area.Kind is not (AreaKind.Suburb or AreaKind.Village or AreaKind.BusinessPark) || map.Lots.Any(l => Polygons.Contains(outline, Polygons.Centre(l.Polygon))))
            {
                // The farmers stay well away from the sand.
                holes.Add(Polygons.Offset(outline, area.Kind is AreaKind.Dunes or AreaKind.Beach ? 70 : 3));
            }
        }

        // The houses beside the roads, with their gardens.
        holes.AddRange(map.Lots.Select(l => Polygons.Offset(Polygons.CounterClockwise(l.Polygon), (float)rules.Dressing.GardenDepth + 3)));
        foreach (var segment in map.Segments.Concat(map.Outlying))
        {
            var profile = RoadProfile.Of(segment.Record, rules);
            var outlines = Geometry2D.OffsetPolyline(segment.Line.Points.ToArray(), MathF.Max(profile.PavementHalf, profile.OuterHalf) + 4, Geometry2D.PolyJoinType.Miter, Geometry2D.PolyEndType.Square);
            holes.AddRange(outlines);
        }

        return holes;
    }

    // One field: its random stream, first corner and middle, what is left of it, and what is left of its ditches.
    private sealed record Plot(StableRandom Random, Vector2 Corner, Vector2 Middle, List<Vector2[]> Pieces, List<Vector2[]> Ditches);

    private static Vector2[] Rectangle(Vector2 origin, Vector2 x, Vector2 y, float x0, float x1, float y0, float y1) =>
    [
        origin + (x * x0) + (y * y0),
        origin + (x * x1) + (y * y0),
        origin + (x * x1) + (y * y1),
        origin + (x * x0) + (y * y1),
    ];
}
