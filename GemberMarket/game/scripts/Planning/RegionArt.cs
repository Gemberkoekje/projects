using System.Threading.Tasks;
using GemberMarket.Core.Content;
using GemberMarket.Core.Map;
using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>
/// What the drawings of the region share, worked out once from the plan: the shapes cut into triangles, the ground and
/// the sea as pictures coloured by height, the height lines, and the hatching that marks what is only planned.
/// </summary>
public sealed class RegionArt
{
    private const int PixelsPerSample = 4;
    private const int HeightLineStep = 20;
    private const int HatchPixels = 32;

    // Ground colours by height in metres, from the polder's green through sand to the hills' brown.
    private static readonly (double Height, Color Colour)[] GroundColours =
    [
        (-4, Color.FromHtml("#cfe0d6")), (-1.5, Color.FromHtml("#d8e6d3")), (0.6, Color.FromHtml("#e7ebd6")), (3, Color.FromHtml("#eceadb")), (14, Color.FromHtml("#e6e2bd")),
        (35, Color.FromHtml("#d9d3a0")), (60, Color.FromHtml("#c8b988")), (90, Color.FromHtml("#b39b74")), (125, Color.FromHtml("#9c8163")),
    ];

    // The sea by depth, lighter towards the coast in steps, as on a chart.
    private static readonly (double Depth, Color Colour)[] SeaColours =
        [(-13.7, Palette.Sea), (-8.2, Color.FromHtml("#a9cbe4")), (-4.4, Color.FromHtml("#b6d4e8")), (0, Color.FromHtml("#c6dfec"))];

    /// <summary>Works out the drawing.</summary>
    /// <param name="plan">The region.</param>
    /// <param name="map">The map in play.</param>
    public RegionArt(RegionPlanFile plan, RoadMap map)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(map);
        Plan = plan;
        Region = new Rect2(MapView.Metres(plan.Min), MapView.Metres(plan.Max) - MapView.Metres(plan.Min));
        InPlay = InPlayOf(map);
        Land = plan.Land.Select((p, i) => new RegionShape(p, $"land {i + 1}")).ToArray();
        Beaches = plan.Beaches.Select(MapView.Metres).ToArray();
        Water = plan.Water.Select(w => new RegionShape(w.Polygon, w.Id)).ToArray();
        Places = plan.Places.Select(p => p.Outlines.Select(o => new RegionShape(o, p.Id)).ToArray()).ToArray();
        Cores = plan.Places.Where(p => p.Core.Count > 0).Select(p => new RegionShape(p.Core, $"{p.Id}'s centre")).ToArray();
        Sites = plan.Sites.Select(s => new RegionShape(s.Polygon, s.Id)).ToArray();
        Plots = plan.Plots.Select(p => new RegionShape(p.Polygon, p.Id)).ToArray();
        Runways = plan.Runways.Select(MapView.Metres).ToArray();
        Railways = plan.Railways.Select(r => MapView.Metres(r.Line)).ToArray();
        Stations = MapView.Metres(plan.Stations);
        Ferries = plan.Ferries.Select(f => MapView.Metres(f.Line)).ToArray();
        var nodes = plan.Nodes.Concat(map.File.Nodes).ToDictionary(n => n.Id, n => new Vector2((float)n.X, (float)n.Y), StringComparer.Ordinal);
        Roads = plan.Roads.Select(r => (r, (Vector2[])[nodes[r.From], .. MapView.Metres(r.Bends), nodes[r.To]])).ToArray();
        NarrowMarks = Roads.Where(r => r.Road.Narrow).Select(r => Middle(r.Line)).ToArray();

        var heights = new HeightGrid(plan.Heights.Origin, plan.Heights.Step, plan.Heights.Rows);
        Painted = new Rect2(MapView.Metres(heights.Origin), new Vector2(heights.Columns - 1, heights.Rows - 1) * (float)heights.Step);
        (Ground, Sea) = Paint(heights);
        HeightLines = Enumerable.Range(1, 6).SelectMany(k => heights.HeightLines(k * HeightLineStep, heights.Step / 2)).Select(MapView.Metres).ToArray();
        Hatching = Hatch();
    }

    /// <summary>The region.</summary>
    public RegionPlanFile Plan { get; }

    /// <summary>The region's box, in metres.</summary>
    public Rect2 Region { get; }

    /// <summary>The box of the map in play, in metres.</summary>
    public Rect2 InPlay { get; }

    /// <summary>The mainland and the island.</summary>
    public IReadOnlyList<RegionShape> Land { get; }

    /// <summary>Beaches, as lines.</summary>
    public IReadOnlyList<Vector2[]> Beaches { get; }

    /// <summary>Rivers, canals and lakes.</summary>
    public IReadOnlyList<RegionShape> Water { get; }

    /// <summary>Each place's built-up areas, in the plan's order.</summary>
    public IReadOnlyList<RegionShape[]> Places { get; }

    /// <summary>The old centres of the cities and towns.</summary>
    public IReadOnlyList<RegionShape> Cores { get; }

    /// <summary>The sites, in the plan's order.</summary>
    public IReadOnlyList<RegionShape> Sites { get; }

    /// <summary>The plots for distribution centres, in the plan's order.</summary>
    public IReadOnlyList<RegionShape> Plots { get; }

    /// <summary>Runways, as lines.</summary>
    public IReadOnlyList<Vector2[]> Runways { get; }

    /// <summary>Railways, as lines.</summary>
    public IReadOnlyList<Vector2[]> Railways { get; }

    /// <summary>Railway stations.</summary>
    public IReadOnlyList<Vector2> Stations { get; }

    /// <summary>Ferries, as lines.</summary>
    public IReadOnlyList<Vector2[]> Ferries { get; }

    /// <summary>The planned roads with their centre lines.</summary>
    public IReadOnlyList<(PlannedRoad Road, Vector2[] Line)> Roads { get; }

    /// <summary>The middle of each narrow stretch of motorway.</summary>
    public IReadOnlyList<Vector2> NarrowMarks { get; }

    /// <summary>What <see cref="Ground"/> and <see cref="Sea"/> cover, in metres.</summary>
    public Rect2 Painted { get; }

    /// <summary>The ground, coloured by height and lit from the north-west.</summary>
    public Texture2D Ground { get; }

    /// <summary>The sea, coloured by depth.</summary>
    public Texture2D Sea { get; }

    /// <summary>The height lines, one for every 20 m.</summary>
    public IReadOnlyList<Vector2[]> HeightLines { get; }

    /// <summary>Diagonal white lines on nothing, to repeat over what is planned; tint it.</summary>
    public Texture2D Hatching { get; }

    /// <summary>The side of a tile of <see cref="Hatching"/> on the screen, in pixels.</summary>
    public const float HatchSize = 8;

    /// <summary>The box of a map in play: its nodes and a little round them.</summary>
    /// <param name="map">The map.</param>
    /// <returns>The box, in metres.</returns>
    public static Rect2 InPlayOf(RoadMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var all = map.File.Nodes.Select(n => new Vector2((float)n.X, (float)n.Y)).ToList();
        var min = new Vector2(all.Min(p => p.X), all.Min(p => p.Y));
        var max = new Vector2(all.Max(p => p.X), all.Max(p => p.Y));
        return new Rect2(min, max - min).Grow(150);
    }

    private static Vector2 Middle(Vector2[] line)
    {
        var half = Enumerable.Range(1, line.Length - 1).Sum(i => line[i - 1].DistanceTo(line[i])) / 2;
        for (var i = 1; i < line.Length; i++)
        {
            var length = line[i - 1].DistanceTo(line[i]);
            if (half <= length)
            {
                return line[i - 1].Lerp(line[i], half / length);
            }

            half -= length;
        }

        return line[^1];
    }

    // Both pictures come from the one grid of heights. The coast is the land's own outline, drawn sharp over them, so
    // each is made as if the other weren't there: no depths under the edge of the land, no dunes under the sea's.
    private (Texture2D Ground, Texture2D Sea) Paint(HeightGrid heights)
    {
        var land = new double[heights.Rows][];
        var sea = new double[heights.Rows][];
        for (var row = 0; row < heights.Rows; row++)
        {
            land[row] = new double[heights.Columns];
            sea[row] = new double[heights.Columns];
            var crossings = Land.Select(shape => Crossings(shape.Points, heights.Origin.Y + (row * heights.Step))).ToArray();
            for (var column = 0; column < heights.Columns; column++)
            {
                var x = heights.Origin.X + (column * heights.Step);
                var onLand = crossings.Any(c => c.Count(at => at < x) % 2 == 1);
                var height = heights.Sample(column, row);
                land[row][column] = onLand ? height : 1;
                sea[row][column] = onLand ? 0 : height;
            }
        }

        var width = (heights.Columns - 1) * PixelsPerSample;
        var height2 = (heights.Rows - 1) * PixelsPerSample;
        var metres = heights.Step / PixelsPerSample;
        var landHeights = Sampled(new HeightGrid(heights.Origin, heights.Step, land), width + 1, height2 + 1, metres);
        var seaHeights = Sampled(new HeightGrid(heights.Origin, heights.Step, sea), width, height2, metres);
        var ground = new byte[width * height2 * 3];
        var water = new byte[width * height2 * 3];
        Parallel.For(0, height2, y =>
        {
            for (var x = 0; x < width; x++)
            {
                var at = ((y * width) + x) * 3;
                var h = landHeights[(y * (width + 1)) + x];
                var slope = (landHeights[(y * (width + 1)) + x + 1] - h + landHeights[((y + 1) * (width + 1)) + x] - h) / metres;
                Put(ground, at, Blend(GroundColours, h) * (float)Math.Clamp(1 + (slope * 1.8), 0.82, 1.12));
                Put(water, at, SeaColours.First(s => seaHeights[(y * width) + x] <= s.Depth || s.Depth == 0).Colour);
            }
        });

        return (Picture(width, height2, ground), Picture(width, height2, water));
    }

    private static double[] Sampled(HeightGrid heights, int width, int height, double metres)
    {
        var values = new double[width * height];
        Parallel.For(0, height, y =>
        {
            for (var x = 0; x < width; x++)
            {
                values[(y * width) + x] = heights.HeightAt(new MapPoint(heights.Origin.X + (x * metres), heights.Origin.Y + (y * metres)));
            }
        });

        return values;
    }

    // Where a line from west to east crosses an outline.
    private static List<double> Crossings(Vector2[] outline, double y)
    {
        var found = new List<double>();
        for (var i = 0; i < outline.Length; i++)
        {
            var a = outline[i];
            var b = outline[(i + 1) % outline.Length];
            if (a.Y > y != b.Y > y)
            {
                found.Add(a.X + ((b.X - a.X) * (y - a.Y) / (b.Y - a.Y)));
            }
        }

        return found;
    }

    private static Color Blend((double Height, Color Colour)[] stops, double height)
    {
        for (var i = 1; i < stops.Length; i++)
        {
            if (height < stops[i].Height)
            {
                var t = Math.Clamp((height - stops[i - 1].Height) / (stops[i].Height - stops[i - 1].Height), 0, 1);
                return stops[i - 1].Colour.Lerp(stops[i].Colour, (float)t);
            }
        }

        return stops[^1].Colour;
    }

    private static void Put(byte[] pixels, int at, Color colour)
    {
        pixels[at] = (byte)Math.Clamp(colour.R * 255, 0, 255);
        pixels[at + 1] = (byte)Math.Clamp(colour.G * 255, 0, 255);
        pixels[at + 2] = (byte)Math.Clamp(colour.B * 255, 0, 255);
    }

    private static ImageTexture Picture(int width, int height, byte[] pixels) =>
        ImageTexture.CreateFromImage(Image.CreateFromData(width, height, false, Image.Format.Rgb8, pixels));

    private static ImageTexture Hatch()
    {
        var pixels = new byte[HatchPixels * HatchPixels * 4];
        for (var y = 0; y < HatchPixels; y++)
        {
            for (var x = 0; x < HatchPixels; x++)
            {
                var at = ((y * HatchPixels) + x) * 4;
                var off = Math.Abs(((x + y) % HatchPixels) - (HatchPixels / 2.0));
                pixels[at] = pixels[at + 1] = pixels[at + 2] = 255;
                pixels[at + 3] = (byte)Math.Clamp((4 - off) * 80, 0, 255);
            }
        }

        var image = Image.CreateFromData(HatchPixels, HatchPixels, false, Image.Format.Rgba8, pixels);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
