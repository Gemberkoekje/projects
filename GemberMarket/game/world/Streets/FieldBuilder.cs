using System.Threading.Tasks;
using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Countryside;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// The polder round the town: a turned grid of long fields between ditches, grass or crops, cut back from the
/// town, the roads and every other area of the map. Some grass fields hold cows or a farm with a pyramid roof;
/// some ditches have a row of trees. A stretch of country has its own grid, its farms and trees where its file has
/// them, and may have fields of flowering bulbs.
/// </summary>
internal sealed class FieldBuilder
{
    // How far a town's grid is turned, in radians.
    private const float TownTurn = 0.42f;

    // How far a stretch of country has fields; beyond that it is meadow.
    private const float CountryReach = 1700;

    // Smaller corners than this, in square metres, are left as meadow.
    private const float SmallestField = 200;

    // A piece of a bulb field smaller than this, in square metres, has no flowers.
    private const float SmallestBeds = 1500;

    // How far the fields run on past the last houses, in metres.
    private const float FieldsBeyond = 900;
    private readonly MapSelection map;
    private readonly StreetRules rules;
    private readonly Landscape land;

    /// <summary>A builder for one selection.</summary>
    public FieldBuilder(MapSelection map, StreetRules rules, Landscape land)
    {
        ArgumentNullException.ThrowIfNull(land);
        this.map = map;
        this.rules = rules;
        this.land = land;
        Turn = land.IsCountry ? Mathf.DegToRad((float)land.Rule.Fields.Turn) : TownTurn;
    }

    /// <summary>How far the grid is turned, in radians; surface.gdshader draws the crops' rows by the same angle.</summary>
    public float Turn { get; }

    /// <summary>The beds of flowering bulbs, once built: an outline, and the colour of its flowers.</summary>
    public List<(Vector2[] Outline, Color Colour)> Beds { get; } = [];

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
        var own = land.Rule.Fields;
        var along = new Vector2(-MathF.Sin(Turn), MathF.Cos(Turn));
        var across = new Vector2(MathF.Cos(Turn), MathF.Sin(Turn));
        var town = Polygons.Bounds(map.Core);
        var centre = town.GetCenter();
        var reach = land.IsCountry ? CountryReach : (MathF.Max(town.Size.X, town.Size.Y) / 2) + MathF.Max((float)fields.Reach, (float)map.Size.Margin + FieldsBeyond);
        var width = (float)(land.IsCountry ? own.Width : fields.Width);
        var length = (float)(land.IsCountry ? own.Length : fields.Length);
        var wild = land.IsCountry ? own.Wild : 0.4;
        var chanceOfGrass = land.IsCountry ? 1 - own.Crops - own.Bulbs : fields.GrassChance;
        var holes = Holes((float)map.Size.FieldClearance).Select(h => (Outline: h, Bounds: Polygons.Bounds(h))).ToList();
        var banks = Banks((float)own.Ditch).Select(h => (Outline: h, Bounds: Polygons.Bounds(h))).ToList();
        var ditch = Palette.Parse(fields.DitchColour);
        var columns = (int)Math.Ceiling(reach / width);
        var rows = (int)Math.Ceiling(reach / length);
        var gap = (float)(land.IsCountry ? own.Ditch : fields.Ditch) / 2;

        // Cutting the town, the roads and the houses out of every field takes the time, so that goes side by side.
        var plots = new Plot[((2 * rows) + 1) * ((2 * columns) + 1)];
        Parallel.For(0, plots.Length, i =>
        {
            var (row, column) = ((i / ((2 * columns) + 1)) - rows, (i % ((2 * columns) + 1)) - columns);

            // Every column starts a little further along, so the ditches across don't line up.
            var shift = StableRandom.For("field column", column).Range(-wild, wild) * length;
            var corner = centre + (across * column * width) + (along * ((row * length) + shift));
            var middle = corner + (across * width / 2) + (along * length / 2);
            if (middle.DistanceTo(centre) > reach)
            {
                return;
            }

            var outer = Rectangle(corner, across, along, 0, width, 0, length);
            var bounds = Polygons.Bounds(outer);
            var near = holes.Where(h => h.Bounds.Intersects(bounds)).Select(h => h.Outline).ToList();
            var pieces = Polygons.Subtract(Rectangle(corner, across, along, gap, width - gap, gap, length - gap), [.. near, .. banks.Where(h => h.Bounds.Intersects(bounds)).Select(h => h.Outline)]).Where(p => Math.Abs(Polygons.SignedArea(p)) > SmallestField).ToList();
            var ditches = gap <= 0 ? [] : Polygons.Subtract(outer, near).Where(o => pieces.Any(p => Polygons.Contains(o, Polygons.Centre(p)) || Polygons.Contains(o, p[0]))).ToList();
            plots[i] = new Plot(StableRandom.For("field", (row * 4096) + column, "crop"), corner, middle, pieces, ditches);
        });

        foreach (var plot in plots)
        {
            if (plot is not null)
            {
                var (random, corner, middle, pieces, ditches) = plot;
                var grass = random.Chance(chanceOfGrass);
                var bulbs = !grass && land.IsCountry && random.Chance(own.Bulbs / Math.Max(own.Bulbs + own.Crops, 1e-6));
                var colour = Palette.Shade(Palette.Parse(random.Pick(grass ? fields.Grass : land.IsCountry ? Arable : fields.Crops)), random.Range(0.92, 1.08));
                foreach (var piece in ditches)
                {
                    StreetBuilder.Fill(ground, piece, land.Level + Layers.Ditch, ditch, "ditch");
                }

                if (bulbs)
                {
                    PlantBulbs(ground, random, corner, across, along, width, length, pieces);
                    continue;
                }

                using (ground.On(grass ? SurfaceKind.Grass : SurfaceKind.Field))
                {
                    foreach (var piece in pieces)
                    {
                        StreetBuilder.Fill(ground, piece, land.Level + Layers.Field, colour, "field");
                    }
                }

                var whole = pieces.Count == 1 && Math.Abs(Polygons.SignedArea(pieces[0])) > width * length * 0.8f;
                Dress(structures, glass, random, grass, whole, middle, across, along);
                if (!land.IsCountry && random.Chance(fields.TreeRowChance))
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
        if (!land.IsCountry && random.Chance(fields.FarmChance))
        {
            Trees.AddRange(FarmBuilder.Pyramid(structures, glass, random, middle, across, along, 0));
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

    // What the fields keep clear of: the town and its moat, every road and house, and the map's other areas.
    private List<Vector2[]> Holes(float clearance)
    {
        var holes = new List<Vector2[]>();
        if (land.IsCountry)
        {
            holes.AddRange(CountryHoles());
        }
        else
        {
            holes.Add(Polygons.Offset(map.Core, clearance));
        }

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
            var outlines = Geometry2D.OffsetPolyline(segment.Line.Points.ToArray(), land.IsCountry ? land.RoadRoom(segment.Record, profile) : MathF.Max(profile.PavementHalf, profile.OuterHalf) + 4, Geometry2D.PolyJoinType.Miter, Geometry2D.PolyEndType.Square);
            holes.AddRange(outlines);
        }

        return holes;
    }

    // In the country a ditch also runs along both sides of every road and railway: there the fields end that much earlier.
    private IEnumerable<Vector2[]> Banks(float ditch) =>
        !land.IsCountry || ditch <= 0
            ? []
            :
            [
                .. map.Segments.Concat(map.Outlying).SelectMany(s => Landscape.Outline(s.Line.Points, land.RoadRoom(s.Record, RoadProfile.Of(s.Record, rules)) + ditch)),
                .. land.RailwayOutlines.Select(o => Polygons.Offset(o, ditch)),
            ];

    // What else a stretch of country has between its fields.
    private IEnumerable<Vector2[]> CountryHoles() =>
    [
        .. land.Rule.Woods.Select(w => Polygons.Offset(Polygons.CounterClockwise(Landscape.ToPoints(w.Outline)), 5)),
        .. land.Rule.Heaths.Select(h => Polygons.CounterClockwise(Landscape.ToPoints(h))),
        .. land.Ponds.Select(p => Polygons.Offset(p.Outline, 4)),
        .. land.Orchards.Select(o => Polygons.Offset(o, 3)),
        .. land.Rule.Basins.Select(b => Polygons.Offset(Polygons.CounterClockwise(Landscape.ToPoints(b.Outline)), 16)),
        .. land.Rule.Farms.Select(f => Landscape.Rectangle(Landscape.ToPoint(f.At), Mathf.DegToRad((float)f.Turn), 62, 84)),
        .. land.Rule.Mills.Select(m => Landscape.Rectangle(Landscape.ToPoint(m.At), Mathf.DegToRad((float)m.Turn), 34, 34)),
        .. land.Rule.Turbines.Select(t => Landscape.Rectangle(Landscape.ToPoint(t.At), Turn, 18, 18)),
        .. land.Tracks.SelectMany(t => Landscape.Outline(t.Line.Points, Landscape.TrackHalf + 2)),
        .. land.RailwayOutlines,
    ];

    // Beds of one colour each, side by side along the field, with its flowers in rows.
    private void PlantBulbs(MeshBuilder ground, StableRandom random, Vector2 corner, Vector2 across, Vector2 along, float width, float length, List<Vector2[]> pieces)
    {
        // A corner too small for a grower is left as grass.
        foreach (var corners in pieces.Where(p => Math.Abs(Polygons.SignedArea(p)) < SmallestBeds))
        {
            using var grass = ground.On(SurfaceKind.Grass);
            StreetBuilder.Fill(ground, corners, land.Level + Layers.Field, Palette.Parse(random.Pick(rules.Fields.Grass)), "field");
        }

        var beds = random.Between(3, 6);
        var last = -1;
        for (var i = 0; i < beds; i++)
        {
            var pick = random.Between(0, Flowers.Length - 1);
            pick = pick == last ? (pick + 1) % Flowers.Length : pick;
            last = pick;
            var colour = Palette.Shade(Palette.Parse(Flowers[pick]), random.Range(0.95, 1.05));
            var bed = Polygons.CounterClockwise(Rectangle(corner, across, along, width * i / beds, width * (i + 1) / beds, 0, length));
            foreach (var piece in pieces.Where(p => Math.Abs(Polygons.SignedArea(p)) >= SmallestBeds).SelectMany(p => Polygons.Intersect(p, bed)))
            {
                using (ground.On(SurfaceKind.Bulbs))
                {
                    StreetBuilder.Fill(ground, piece, land.Level + Layers.Field, colour, "bulbs");
                }

                Beds.Add((piece, colour));
            }
        }
    }

    // What grows in the country besides grass and bulbs: grain, potatoes, beet, maize, rape in flower and bare earth.
    private static readonly string[] Arable = ["#c2b071", "#b9a766", "#76894a", "#7f8f4e", "#6f8446", "#889656", "#8a7455", "#c9b157", "#7b6a50"];

    // Tulips, daffodils and hyacinths.
    private static readonly string[] Flowers = ["#c8342b", "#e8b52c", "#d9688f", "#efe6d2", "#7b4b94", "#e2762e", "#b32a4a", "#f2d86a", "#4f5fa8"];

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
