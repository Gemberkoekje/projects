using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Fills the town the way a model village is filled: boats moored along the quays, parked bicycles, benches by
/// the water, a market with cafés round a pump on every square, and painted figures. All of it is scenery that
/// stands still; the living traffic of W3 comes from the frame buffer. Spots come from the map and a stable hash.
/// </summary>
internal sealed class DressingPlacer
{
    private readonly MapSelection map;
    private readonly DressingRules rules;
    private readonly StreetRules streets;
    private readonly FurniturePlacer furniture;
    private readonly List<BridgeSpan> bridges;
    private readonly SpatialGrid<(Vector2 At, float Radius)> occupied = new(60, 32);
    private readonly List<Transform3D> bicycles = [];
    private readonly List<Color> bicycleColours = [];
    private readonly List<Transform3D> benches = [];
    private readonly List<Transform3D> tables = [];
    private readonly List<Color> tableColours = [];
    private readonly List<Transform3D>[] figures = [[], []];
    private readonly List<Color>[] coats = [[], []];
    private int boats;
    private int stalls;

    /// <summary>A placer that keeps off the furniture already placed.</summary>
    public DressingPlacer(MapSelection map, StreetRules streets, FurniturePlacer furniture, List<BridgeSpan> bridges)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(streets);
        ArgumentNullException.ThrowIfNull(furniture);
        this.map = map;
        this.streets = streets;
        rules = streets.Dressing;
        this.furniture = furniture;
        this.bridges = bridges;
    }

    /// <summary>Places everything under <paramref name="parent"/>.</summary>
    public void Build(Node3D parent, WorldMaterials materials, IReadOnlyList<(Vector2 At, float Turn)> cows)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(cows);
        var opaque = new MeshBuilder();
        var glass = new MeshBuilder();
        MoorBoats(opaque, glass);
        SailTourBoats(opaque, glass);
        foreach (var square in map.Areas.Where(a => a.Area.Kind == AreaKind.Square))
        {
            foreach (var piece in square.Pieces)
            {
                HoldMarket(opaque, square.Area.Id, piece);
            }
        }

        PlaceBenches();
        ParkBicycles();
        PlaceFigures();

        Neighbourhood.AddMesh(parent, "Boats and market", [(opaque, materials.Opaque), (glass, materials.Glass)], true);
        Scatter.Add(parent, "Bicycles", DressingMeshes.Bicycle(), materials.Opaque, bicycles, bicycleColours);
        Scatter.Add(parent, "Benches", DressingMeshes.Bench(), materials.Opaque, benches, []);
        Scatter.Add(parent, "Cafe tables", DressingMeshes.CafeTable(), materials.Opaque, tables, []);
        Scatter.Add(parent, "Parasols", DressingMeshes.Parasol(), materials.Opaque, tables, tableColours);
        for (var kind = 0; kind < figures.Length; kind++)
        {
            Scatter.Add(parent, $"Figures {kind}", DressingMeshes.FigureBody(kind == 1), materials.Opaque, figures[kind], []);
            Scatter.Add(parent, $"Coats {kind}", DressingMeshes.FigureCoat(kind == 1), materials.Opaque, figures[kind], coats[kind]);
        }

        Scatter.Add(parent, "Cows", DressingMeshes.Cow(), materials.Opaque, cows.Select(c => Place(c.At, c.Turn, Layers.Field)).ToList(), []);
        GD.Print($"GemberMarket world: {boats} boats, {stalls} stalls, {tables.Count} cafe tables, {bicycles.Count} bicycles, {benches.Count} benches, {figures[0].Count + figures[1].Count} figures, {cows.Count} cows.");
    }

    // Moored boats lie along the quay, their inner side a step from the wall.
    private void MoorBoats(MeshBuilder opaque, MeshBuilder glass)
    {
        var spacing = (float)rules.BoatSpacing;
        foreach (var (at, along, land, key) in AlongWater(spacing, "boat"))
        {
            var random = StableRandom.For("boat", key, $"{at.X:F0},{at.Y:F0}");
            if (!random.Chance(rules.BoatChance))
            {
                continue;
            }

            var home = random.Chance(rules.HouseBoatChance);
            var length = home ? random.Range(10.5, 12) : random.Range(4.6, 7.2);
            var beam = home ? 4.4f : length * 0.31f;
            if (home && (!IsOpen(at - (land * 15), 0.5f) || furniture.NearDeliveryBay(at, 26)))
            {
                // A narrow canal, which a houseboat would block, or the quay across from a store's front.
                home = false;
                length = 5.5f;
                beam = length * 0.31f;
            }

            var middle = at - (land * ((beam / 2) + 0.45f));
            var ends = new[] { middle + (along * length / 2), middle - (along * length / 2) };
            if (ends.Any(e => !IsOpen(e, beam * 0.35f)) || bridges.Any(b => ends.Append(middle).Any(e => b.Covers(e, 2.5f))) || IsOccupied(middle, length / 2))
            {
                continue;
            }

            occupied.Add(middle, (middle, length / 2));
            var place = Afloat(middle, random.Chance(0.5) ? along : -along);
            boats++;
            if (home)
            {
                BoatMeshes.HouseBoat(opaque, glass, place, length, Palette.Parse(random.Pick(rules.HouseBoats)), random);
                continue;
            }

            var trim = random.Chance(0.6) ? new Color(0.62f, 0.44f, 0.27f) : new Color(0.92f, 0.90f, 0.84f);
            BoatMeshes.Sloop(opaque, place, length, Palette.Parse(random.Pick(rules.Boats)), trim, random);
        }
    }

    // One tour boat to a stretch of canal, in the middle of the water.
    private void SailTourBoats(MeshBuilder opaque, MeshBuilder glass)
    {
        const float half = 8.75f;
        foreach (var (at, along, land, key) in AlongWater(95, "tour"))
        {
            var width = 0f;
            for (var w = 4f; w < 60 && IsOpen(at - (land * w), 0.2f); w += 1)
            {
                width = w;
            }

            var middle = at - (land * width / 2);
            if (width < 15 || !new[] { -half, 0, half }.All(s => IsOpen(middle + (along * s), 3.2f))
                || bridges.Any(b => b.Covers(middle, half + 2))
                || IsOccupied(middle, half + 25))
            {
                continue;
            }

            var random = StableRandom.For("tour", key, "boat");
            occupied.Add(middle, (middle, half));
            BoatMeshes.TourBoat(opaque, glass, Afloat(middle, along), Palette.Parse(random.Pick(rules.Boats)), random);
            boats++;
        }
    }

    // A market: rows of stalls back to back round a pump, with cafe tables between the trees at the edge.
    private void HoldMarket(MeshBuilder opaque, string id, Vector2[] piece)
    {
        var ring = Polygons.CounterClockwise(piece);
        var centre = Polygons.Centre(ring);
        Pump(opaque, centre);
        occupied.Add(centre, (centre, 3.4f));
        var pitches = Polygons.Offset(ring, -9.0f);
        if (pitches.Length >= 3)
        {
            var bounds = Polygons.Bounds(pitches);
            const float along = 4.9f;
            const float across = 6.4f;
            var columns = (int)(bounds.Size.X / along / 2) + 1;
            var rows = (int)(bounds.Size.Y / across / 2) + 1;
            for (var row = -rows; row <= rows; row++)
            {
                for (var column = -columns; column <= columns; column++)
                {
                    var at = centre + new Vector2(column * along, (row + 0.5f) * across);
                    var random = StableRandom.For(id, (row * 512) + column, "stall");
                    if (at.DistanceTo(centre) < 6.5f
                        || !new[] { new Vector2(-2, -1.5f), new Vector2(2, -1.5f), new Vector2(2, 1.5f), new Vector2(-2, 1.5f) }.All(c => Polygons.Contains(pitches, at + c))
                        || !random.Chance(rules.StallChance))
                    {
                        continue;
                    }

                    var facing = row % 2 == 0 ? 1f : -1f;
                    Stall(opaque, at, facing, random);
                    occupied.Add(at, (at, 2.3f));
                    stalls++;
                    if (random.Chance(0.75))
                    {
                        AddFigure(at + new Vector2(random.Range(-1.2, 1.2), facing * random.Range(1.9, 2.6)), facing > 0 ? Mathf.Pi : 0, false, random);
                    }

                    if (random.Chance(0.8))
                    {
                        AddFigure(at + new Vector2(random.Range(-0.8, 0.8), facing * -1.0f), facing > 0 ? 0 : Mathf.Pi, false, random);
                    }
                }
            }
        }

        var edge = Polygons.Offset(ring, -6.6f);
        if (edge.Length < 3)
        {
            return;
        }

        var line = new Polyline(edge.Append(edge[0]));
        var parasol = StableRandom.For(id, 0, "cafe");
        for (var s = 1.5f; s < line.Length - 1.5f; s += 3.7f)
        {
            // Cafes sit together: a colour and a terrace per stretch of the edge, then a gap.
            var stretch = (int)(s / 22);
            var cafe = StableRandom.For(id, stretch, "terrace");
            var colour = Palette.Parse(cafe.Pick(rules.Awnings));
            var at = line.PointAt(s);
            if (!cafe.Chance(0.62) || s % 22 > 16 || furniture.IsNear(at, 1.6f) || IsOccupied(at, 1.4f))
            {
                continue;
            }

            tables.Add(Place(at, parasol.Range(0, Mathf.Tau), Layers.Area(AreaKind.Square)));
            tableColours.Add(colour);
            occupied.Add(at, (at, 1.5f));
            for (var i = 0; i < 4; i++)
            {
                if (parasol.Chance(0.3))
                {
                    var out2 = Vector2.FromAngle(parasol.Range(0, Mathf.Tau));
                    AddFigure(at + (out2 * 1.35f), MathF.Atan2(-out2.X, -out2.Y), false, parasol);
                }
            }
        }
    }

    private static void Pump(MeshBuilder mesh, Vector2 at)
    {
        var stone = new Color(0.80f, 0.77f, 0.70f);
        var y = Layers.Area(AreaKind.Square);
        Vector2[] Ring(int sides, float radius) => DressingMeshes.Ring(sides, radius).Select(p => at + p).ToArray();
        using (mesh.On(SurfaceKind.Stone))
        {
            mesh.Prism(Ring(8, 3.0f), y, y + 0.18f, 0.04f, stone, stone);
            mesh.Prism(Ring(8, 2.5f), y + 0.18f, y + 0.36f, 0.04f, stone, stone);
            mesh.Prism(Ring(8, 1.75f), y + 0.36f, y + 0.95f, 0.08f, Palette.Shade(stone, 0.92f), Palette.Shade(stone, 0.92f));
            mesh.Prism(Ring(4, 0.80f), y + 0.95f, y + 1.35f, 0.06f, stone, stone);
            mesh.Prism(Ring(4, 0.58f), y + 1.35f, y + 3.0f, 0.05f, stone, stone);
            mesh.Prism(Ring(4, 0.78f), y + 3.0f, y + 3.22f, 0.05f, Palette.Shade(stone, 1.08f), Palette.Shade(stone, 1.08f));
            mesh.Prism(Ring(8, 0.40f), y + 3.22f, y + 3.45f, 0.05f, stone, stone);
        }

        // Four spouts, and a lantern on top.
        var iron = new Color(0.16f, 0.21f, 0.19f);
        for (var i = 0; i < 4; i++)
        {
            var out3 = TreeMeshes.Spoke((i / 4f) + 0.125f);
            mesh.Bar(Polygons.To3(at, y + 2.0f) + (out3 * 0.35f), Polygons.To3(at, y + 1.85f) + (out3 * 0.95f), 0.05f, iron);
        }

        mesh.Bar(Polygons.To3(at, y + 3.4f), Polygons.To3(at, y + 4.3f), 0.06f, iron);
        mesh.Prism(Ring(6, 0.24f), y + 4.3f, y + 4.8f, 0, new Color(0.98f, 0.90f, 0.68f), new Color(0.98f, 0.90f, 0.68f));
        Shapes.Pyramid(mesh, Polygons.To3(at, y + 4.8f), Vector3.Right, Vector3.Back, 0.28f, 0.34f, iron);

        mesh.Prism(Ring(8, 1.5f), y + 0.95f, y + 0.97f, 0, new Color(0.20f, 0.33f, 0.36f), new Color(0.20f, 0.33f, 0.36f));
    }

    // Apples, oranges, lemons, lettuce, cabbage, aubergines, potatoes, bread, cheese.
    private static readonly Color[] Goods =
    [
        new(0.66f, 0.20f, 0.15f), new(0.80f, 0.45f, 0.16f), new(0.82f, 0.70f, 0.28f), new(0.44f, 0.55f, 0.24f), new(0.33f, 0.46f, 0.28f),
        new(0.34f, 0.20f, 0.32f), new(0.62f, 0.50f, 0.34f), new(0.70f, 0.47f, 0.26f), new(0.86f, 0.74f, 0.42f),
    ];

    // A stall 3.8 m wide under a striped awning, open towards +Z times facing, with crates of goods on its table.
    private void Stall(MeshBuilder mesh, Vector2 at, float facing, StableRandom random)
    {
        var y = Layers.Area(AreaKind.Square);
        var post = new Color(0.50f, 0.48f, 0.44f);
        var stripe = Palette.Parse(random.Pick(rules.Awnings));
        var light = new Color(0.94f, 0.91f, 0.84f);
        var back = -facing;
        Vector3 P(float x, float h, float z) => new(at.X + x, y + h, at.Y + (z * facing));
        foreach (var x in new[] { -1.85f, 1.85f })
        {
            mesh.Bar(P(x, 0, 1.1f), P(x, 2.35f, 1.1f), 0.035f, post);
            mesh.Bar(P(x, 0, -1.1f), P(x, 2.35f, -1.1f), 0.035f, post);
        }

        const int stripes = 8;
        for (var i = 0; i < stripes; i++)
        {
            var x0 = -2.0f + (4.0f * i / stripes);
            var x1 = -2.0f + (4.0f * (i + 1) / stripes);
            var colour = i % 2 == 0 ? stripe : light;
            mesh.Quad(P(x0, 2.25f, 1.65f), P(x1, 2.25f, 1.65f), P(x1, 2.95f, 0), P(x0, 2.95f, 0), colour, new Vector3(0, 1, facing * 0.4f));
            mesh.Quad(P(x0, 2.25f, -1.35f), P(x1, 2.25f, -1.35f), P(x1, 2.95f, 0), P(x0, 2.95f, 0), colour, new Vector3(0, 1, back * 0.4f));
            mesh.Quad(P(x0, 2.25f, 1.65f), P(x1, 2.25f, 1.65f), P(x1, 1.98f, 1.65f), P(x0, 1.98f, 1.65f), colour, new Vector3(0, 0, facing));
            mesh.Quad(P(x0, 2.25f, -1.35f), P(x1, 2.25f, -1.35f), P(x1, 1.75f, -1.35f), P(x0, 1.75f, -1.35f), colour, new Vector3(0, 0, back));
        }

        // The table, with a cloth to the ground at the front, reaching out from under the awning's edge.
        mesh.Box(P(0, 0.44f, 1.05f), new Vector3(1.8f, 0, 0), Vector3.Up * 0.42f, new Vector3(0, 0, 0.55f), Palette.Shade(stripe, 0.72f), 0.03f);
        for (var i = 0; i < 6; i++)
        {
            var goods = random.Pick(Goods);
            foreach (var z in new[] { 0.82f, 1.32f })
            {
                mesh.Box(P(-1.5f + (i * 0.6f), 0.93f, z), new Vector3(0.26f, 0, 0), Vector3.Up * 0.08f, new Vector3(0, 0, 0.21f), new Color(0.56f, 0.42f, 0.26f));
                mesh.Box(P(-1.5f + (i * 0.6f), 1.02f, z), new Vector3(0.22f, 0, 0), Vector3.Up * 0.06f, new Vector3(0, 0, 0.17f), Palette.Shade(goods, random.Range(0.85, 1.1)), 0.04f);
            }
        }
    }

    // Benches look over the water, with now and then somebody beside them.
    private void PlaceBenches()
    {
        foreach (var (at, _, land, key) in AlongWater((float)rules.BenchSpacing, "bench"))
        {
            var spot = at + (land * 1.7f);
            if (furniture.IsNear(spot, 1.3f) || !furniture.IsPavement(spot, 0.5f) || IsOccupied(spot, 1.2f))
            {
                continue;
            }

            occupied.Add(spot, (spot, 1.2f));
            benches.Add(Place(spot, MathF.Atan2(-land.X, -land.Y), Layers.Pavement));
            var random = StableRandom.For("bench", key, "sitter");
            if (random.Chance(0.4))
            {
                AddFigure(spot + (new Vector2(-land.Y, land.X) * 1.35f), MathF.Atan2(-land.X, -land.Y), false, random);
            }
        }
    }

    // Bicycles stand side by side against the kerb, a few at a time.
    private void ParkBicycles()
    {
        foreach (var segment in map.Segments.Where(s => s.Record.RoadType is RoadType.OldTown or RoadType.CityStreet))
        {
            var profile = RoadProfile.Of(segment.Record, streets);
            for (var s = (float)rules.BicycleSpacing; s < segment.Line.Length - 3; s += (float)rules.BicycleSpacing)
            {
                var random = StableRandom.For(segment.Record.Id, (int)(s * 10), "bicycles");
                if (!random.Chance(rules.BicycleChance))
                {
                    continue;
                }

                var side = random.Chance(0.5) ? 1f : -1f;
                var count = random.Between(1, 5);
                for (var i = 0; i < count; i++)
                {
                    var along = s + (i * 0.62f);
                    var direction = segment.Line.DirectionAt(along);
                    var outward = new Vector2(-direction.Y, direction.X) * side;
                    var at = segment.Line.PointAt(along) + (outward * (profile.OuterHalf + 1.35f));
                    if (!InTown(at) || furniture.IsNear(at, 0.9f) || !furniture.IsPavement(at, 0.55f) || IsOccupied(at, 0.25f))
                    {
                        continue;
                    }

                    // Across the pavement's edge, each leaning its own way a little.
                    var turn = MathF.Atan2(-outward.Y, outward.X) + random.Range(-0.12, 0.12);
                    var lean = new Basis(Vector3.Right, random.Range(-0.16, -0.05));
                    bicycles.Add(new Transform3D(new Basis(Vector3.Up, turn) * lean, Polygons.To3(at, Layers.Pavement)));
                    bicycleColours.Add(Palette.Parse(random.Pick(rules.Bicycles)));
                    occupied.Add(at, (at, 0.25f));
                }
            }
        }
    }

    private void PlaceFigures()
    {
        foreach (var segment in map.Segments.Where(s => s.Record.RoadType is RoadType.OldTown or RoadType.CityStreet))
        {
            var profile = RoadProfile.Of(segment.Record, streets);
            for (var s = (float)rules.FigureSpacing; s < segment.Line.Length - 2; s += (float)rules.FigureSpacing)
            {
                foreach (var side in new[] { -1f, 1f })
                {
                    var random = StableRandom.For(segment.Record.Id, (int)(s * 10), side < 0 ? "figure left" : "figure right");
                    if (!random.Chance(rules.FigureChance))
                    {
                        continue;
                    }

                    var along = s + random.Range(-2, 2);
                    var direction = segment.Line.DirectionAt(along);
                    var outward = new Vector2(-direction.Y, direction.X) * side;
                    if (!InTown(segment.Line.PointAt(along)))
                    {
                        continue;
                    }

                    var at = segment.Line.PointAt(along) + (outward * (profile.OuterHalf + random.Range(1.4, 2.7)));
                    var heading = direction * (random.Chance(0.5) ? 1 : -1);
                    var turn = MathF.Atan2(heading.X, heading.Y);
                    AddFigure(at, turn, true, random);
                    if (random.Chance(0.35))
                    {
                        AddFigure(at - (outward * 0.7f), turn, true, random);
                    }
                }
            }
        }
    }

    // People and bicycles belong between the houses, not on the roads out through the fields.
    private bool InTown(Vector2 at) =>
        map.NearHouses(at, 8) || Polygons.DistanceToOutline(map.Core, at) < Math.Min(150, map.Size.FieldClearance);

    private void AddFigure(Vector2 at, float turn, bool walking, StableRandom random)
    {
        var coat = Palette.Shade(Palette.Parse(random.Pick(rules.Coats)), random.Range(0.9, 1.1));
        var size = random.Range(0.92, 1.06);
        if (furniture.IsNear(at, 0.55f) || !furniture.IsClear(at, 0.4f) || IsOccupied(at, walking ? 0.4f : -0.9f))
        {
            return;
        }

        var kind = walking ? 1 : 0;
        figures[kind].Add(new Transform3D(new Basis(Vector3.Up, turn) * Basis.FromScale(Vector3.One * size), Polygons.To3(at, Layers.Area(AreaKind.Square))));
        coats[kind].Add(coat);
    }

    // Evenly spaced points along every bank: the point on the water's edge, the bank's direction and the way to land.
    private IEnumerable<(Vector2 At, Vector2 Along, Vector2 Land, int Key)> AlongWater(float spacing, string purpose)
    {
        var next = spacing * StableRandom.For("water", 0, purpose).Range(0.3, 0.7);
        var key = 0;
        foreach (var (from, to) in map.QuayEdges)
        {
            var length = from.DistanceTo(to);
            for (; next < length; next += spacing)
            {
                var at = from.Lerp(to, next / length);
                if (Polygons.Contains(map.Region, at))
                {
                    yield return (at, (to - from).Normalized(), Polygons.OutwardNormal(from, to), key++);
                }
            }

            next -= length;
        }
    }

    private bool IsOpen(Vector2 at, float clearance) => map.InWater(at) && map.DistanceToWaterEdge(at, clearance) >= clearance;

    private bool IsOccupied(Vector2 at, float radius) => occupied.Near(at, Math.Max(0, radius)).Any(o => o.At.DistanceTo(at) < o.Radius + radius);

    private Transform3D Afloat(Vector2 at, Vector2 bow)
    {
        var x = new Vector3(bow.X, 0, bow.Y);
        return new Transform3D(new Basis(x, Vector3.Up, x.Cross(Vector3.Up)), Polygons.To3(at, (float)streets.Water.Level));
    }

    private static Transform3D Place(Vector2 at, float turn, float height) => new(new Basis(Vector3.Up, turn), Polygons.To3(at, height));
}
