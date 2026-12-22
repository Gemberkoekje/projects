using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Places the street furniture: trees along the quays and the moat's banks, in the gardens inside the blocks,
/// in the park and scattered over the meadows; lamps along every street; bollards along old-town kerbs. Every
/// kind is one MultiMesh. Spots come from the map's geometry and a stable hash, so the town never changes.
/// </summary>
internal sealed class FurniturePlacer
{
    /// <summary>How far trees keep from the middle of a bare road outside the region.</summary>
    private const float OutlyingRoad = 9;

    private readonly MapSelection map;
    private readonly StreetRules rules;
    private readonly FurnitureRules furniture;
    private readonly List<BridgeSpan> bridges;
    private readonly List<Vector2[]> gates;
    private readonly SpatialGrid<(Vector2[] Outline, Rect2 Bounds)> footprints = new(8);
    private readonly List<Vector2[]> clear;
    private readonly List<Vector2[]> driveways;
    private readonly SpatialGrid<(Vector2[] Outline, Rect2 Bounds)> gardens = new(0);
    private readonly List<(Polyline Line, RoadProfile Profile, Rect2 Bounds)> roads;
    private readonly SpatialGrid<(Polyline Line, RoadProfile Profile, Rect2 Bounds)> nearRoads = new(20);
    private readonly List<Tree> trees = [];
    private readonly List<Vector2> lamps = [];
    private readonly List<Vector2> bollards = [];
    private readonly SpatialGrid<Tree> nearTrees = new(16);
    private readonly SpatialGrid<Vector2> nearLamps = new(16);
    private readonly SpatialGrid<Vector2> nearBollards = new(4);
    private readonly List<(Vector2 At, float Radius, Color Colour)> shrubs = [];

    /// <summary>
    /// A placer that keeps off the given buildings, bridges and gates, and keeps trees out of the
    /// <paramref name="clear"/> zones (the store's delivery bay) loose bushes out of the <paramref name="gardens"/>, and everything off the <paramref name="driveways"/>.
    /// </summary>
    public FurniturePlacer(MapSelection map, StreetRules rules, IEnumerable<Vector2[]> footprints, List<BridgeSpan> bridges, List<Vector2[]> gates, List<Vector2[]> clear, IEnumerable<Vector2[]> gardens, IEnumerable<Vector2[]> driveways)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(footprints);
        ArgumentNullException.ThrowIfNull(gardens);
        ArgumentNullException.ThrowIfNull(driveways);
        this.map = map;
        this.rules = rules;
        furniture = rules.Furniture;
        this.bridges = bridges;
        this.gates = gates;
        this.clear = clear;
        this.driveways = driveways.ToList();
        foreach (var garden in gardens)
        {
            this.gardens.Add(Polygons.Bounds(garden), (garden, Polygons.Bounds(garden)));
        }

        foreach (var footprint in footprints)
        {
            this.footprints.Add(Polygons.Bounds(footprint), (footprint, Polygons.Bounds(footprint)));
        }

        roads = map.Segments.Select(s => (s.Line, RoadProfile.Of(s.Record, rules), Polygons.Bounds(s.Line.Points))).ToList();
        foreach (var road in roads)
        {
            nearRoads.Add(road.Bounds, road);
        }
    }

    /// <summary>Places everything and adds the MultiMeshes under <paramref name="parent"/>.</summary>
    /// <param name="parent">The node to add to.</param>
    /// <param name="materials">The shared materials.</param>
    /// <param name="outlying">Trees chosen elsewhere: the polder's rows and farms.</param>
    /// <param name="bushes">The gardens' bushes and flowers.</param>
    /// <param name="isLawn">Whether a point in a park is open lawn, where a tree may stand.</param>
    public void Build(
        Node3D parent,
        WorldMaterials materials,
        IReadOnlyList<Vector2> outlying,
        IReadOnlyList<(Vector2 At, float Radius, Color Colour)> bushes,
        Func<Vector2, bool> isLawn)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(outlying);
        ArgumentNullException.ThrowIfNull(bushes);
        ArgumentNullException.ThrowIfNull(isLawn);
        PlaceBankTrees();
        PlaceSquareTrees();
        PlaceGridTrees("garden", map.Core, (float)furniture.GardenTreeSpacing, furniture.GardenTreeChance, (float)furniture.GardenTreeScale, InGarden);
        foreach (var park in map.Areas.Where(a => a.Area.Kind == AreaKind.Park))
        {
            foreach (var piece in park.Pieces)
            {
                PlaceGridTrees(park.Area.Id, piece, (float)furniture.ParkTreeSpacing, furniture.ParkTreeChance, 1, isLawn);
            }
        }

        PlaceGridTrees("meadow", map.Region, (float)furniture.MeadowTreeSpacing, map.Size.MeadowTreeChance, 1, InMeadow);
        PlaceLamps();
        PlaceBollards();
        PlaceBushes();

        foreach (var at in outlying)
        {
            var random = StableRandom.For("outlying", 0, $"{at.X:F1},{at.Y:F1}");
            var crown = random.Range(furniture.CrownRadius.Min, furniture.CrownRadius.Max);
            Add(new Tree(at, random.Range(furniture.TreeHeight.Min, furniture.TreeHeight.Max), crown, random.Range(0, Mathf.Tau), Green(random, 0), random.Between(0, TreeMeshes.Crowns - 1)));
        }

        var trunks = new List<Transform3D>();
        var crowns = Enumerable.Range(0, TreeMeshes.Crowns + 1).Select(_ => (Places: new List<Transform3D>(), Greens: new List<Color>())).ToArray();
        foreach (var tree in trees)
        {
            var trunkRadius = 0.13f + (0.012f * tree.Height);
            var (places, greens) = crowns[tree.Shape];
            var conifer = tree.Shape == TreeMeshes.Crowns;

            // A broad crown is a little taller than wide and hangs low; an evergreen nearly reaches the ground.
            var halfHeight = conifer ? (tree.Height - 1.1f) / 2 : tree.Crown * 1.12f;
            var crownCentre = tree.Height - halfHeight;
            var trunkTop = conifer ? 2.2f : crownCentre;
            trunks.Add(new Transform3D(Basis.FromScale(new Vector3(trunkRadius * 2, trunkTop, trunkRadius * 2)), Polygons.To3(tree.At)));
            var spread = conifer ? tree.Crown * 0.92f : tree.Crown * 1.08f;
            var turn = new Basis(Vector3.Up, tree.Turn) * Basis.FromScale(new Vector3(spread, halfHeight, spread));
            places.Add(new Transform3D(turn, Polygons.To3(tree.At, crownCentre)));
            greens.Add(tree.Green);
        }

        var ground = Vector3.Up * Layers.Pavement;
        Scatter.Add(parent, "Tree trunks", TreeMeshes.Trunk(Palette.Parse(furniture.Trunk)), materials.Opaque, trunks, []);
        for (var shape = 0; shape < crowns.Length; shape++)
        {
            Scatter.Add(parent, $"Tree crowns {shape}", TreeMeshes.Crown(shape), materials.Foliage, crowns[shape].Places, crowns[shape].Greens);
        }

        Scatter.Add(
            parent,
            "Bushes",
            TreeMeshes.Bush(),
            materials.Foliage,
            shrubs.Concat(bushes).Select(b => new Transform3D(new Basis(Vector3.Up, b.At.X) * Basis.FromScale(Vector3.One * b.Radius), Polygons.To3(b.At))).ToList(),
            shrubs.Concat(bushes).Select(b => b.Colour).ToList());
        Scatter.Add(parent, "Lamps", PropMeshes.Lamp(Palette.Parse(furniture.Lamp)), materials.Opaque, lamps.Select(p => new Transform3D(Basis.Identity, Polygons.To3(p) + ground)).ToList(), []);
        Scatter.Add(parent, "Bollards", PropMeshes.Bollard(Palette.Parse(furniture.Bollard)), materials.Opaque, bollards.Select(p => new Transform3D(Basis.Identity, Polygons.To3(p) + ground)).ToList(), []);
        GD.Print($"GemberMarket world: {trees.Count} trees, {lamps.Count} lamps, {bollards.Count} bollards.");
    }

    /// <summary>Whether a tree's trunk, a lamp or a bollard stands within <paramref name="clearance"/> of a point.</summary>
    public bool IsNear(Vector2 at, float clearance) =>
        nearTrees.Near(at, clearance).Any(t => t.At.DistanceTo(at) < clearance)
        || nearLamps.Near(at, clearance).Any(l => l.DistanceTo(at) < clearance)
        || nearBollards.Near(at, clearance).Any(b => b.DistanceTo(at) < clearance);

    /// <summary>Whether a point lies within <paramref name="reach"/> of a store's delivery bay.</summary>
    public bool NearDeliveryBay(Vector2 at, float reach) =>
        clear.Any(c => Polygons.Contains(c, at) || Polygons.DistanceToOutline(c, at) < reach);

    /// <summary>Whether a point is off the carriageways, buildings, water, bridges' parapets and gates by <paramref name="clearance"/>.</summary>
    public bool IsClear(Vector2 at, float clearance) =>
        !map.InWater(at)
        && map.DistanceToWater(at, clearance + 0.4f) >= clearance + 0.4f
        && !NearRoad(at, clearance, onPavement: true)
        && !NearBuilding(at, clearance)
        && !NearBridgeOrGate(at, clearance);

    /// <summary>Whether somebody has <paramref name="clearance"/> to walk at a point, on a bridge too: off the buildings, gates, parapets and water.</summary>
    public bool IsWalkable(Vector2 at, float clearance)
    {
        if (NearBuilding(at, clearance) || NearGate(at, clearance))
        {
            return false;
        }

        foreach (var bridge in bridges)
        {
            if (bridge.Covers(at, 0))
            {
                return Math.Abs((at - bridge.Start).Cross((bridge.End - bridge.Start).Normalized())) < bridge.HalfWidth - (float)rules.Bridge.ParapetWidth - clearance;
            }
        }

        return !map.InWater(at) && map.DistanceToWater(at, clearance + 0.2f) >= clearance + 0.2f;
    }

    /// <summary>Whether a point is clear and on a street's pavement, not on grass beyond it.</summary>
    public bool IsPavement(Vector2 at, float clearance) =>
        IsClear(at, clearance) && !OnDriveway(at, clearance) && !clear.Any(c => Polygons.Contains(c, at)) && roads.Any(r => r.Profile.PavementHalf > r.Profile.OuterHalf && r.Line.DistanceTo(at) < r.Profile.PavementHalf);

    // Trees along every bank: quays in town and the moat's grassy banks, 2.4 m in from the water's edge.
    private void PlaceBankTrees()
    {
        var spacing = (float)furniture.QuayTreeSpacing;
        var next = spacing / 2;
        var previous = new Vector2(float.NaN, float.NaN);
        var chain = 0;
        foreach (var (from, to) in map.QuayEdges)
        {
            if (from.DistanceTo(previous) > 0.01f)
            {
                next = spacing / 2;
                chain++;
            }

            previous = to;
            var length = from.DistanceTo(to);
            var land = Polygons.OutwardNormal(from, to);
            for (; next < length; next += spacing)
            {
                var at = from + ((to - from) * (next / length)) + (land * 2.4f);
                var random = StableRandom.For("bank", (chain * 4096) + (int)(next / spacing), $"{at.X:F0},{at.Y:F0}");
                TryTree(at, random, 1, 1.9f, 0);
            }

            next -= length;
        }
    }

    // A ring of smaller trees just inside the edge of each square, as round many Dutch market squares.
    private void PlaceSquareTrees()
    {
        var spacing = (float)furniture.QuayTreeSpacing;
        foreach (var square in map.Areas.Where(a => a.Area.Kind == AreaKind.Square))
        {
            foreach (var piece in square.Pieces)
            {
                var ring = Polygons.Offset(Polygons.CounterClockwise(piece), -3.6f);
                if (ring.Length < 3)
                {
                    continue;
                }

                var line = new Polyline(ring.Append(ring[0]));
                var count = Math.Max(1, (int)Math.Round(line.Length / spacing));
                for (var k = 0; k < count; k++)
                {
                    var at = line.PointAt(line.Length * k / count);
                    TryTree(at, StableRandom.For(square.Area.Id, k, "tree"), (float)furniture.GardenTreeScale, 2.2f, 0);
                }
            }
        }
    }

    private void PlaceGridTrees(string key, Vector2[] within, float spacing, double chance, float scale, Func<Vector2, bool> allowed)
    {
        var bounds = Polygons.Bounds(within);
        var columns = (int)Math.Ceiling(bounds.Size.X / spacing);
        var rows = (int)Math.Ceiling(bounds.Size.Y / spacing);
        for (var row = 0; row <= rows; row++)
        {
            for (var column = 0; column <= columns; column++)
            {
                // Grid points sit on a world grid, so a point's tree doesn't change when the area grows.
                var cellX = (int)Math.Floor(bounds.Position.X / spacing) + column;
                var cellY = (int)Math.Floor(bounds.Position.Y / spacing) + row;
                var random = StableRandom.For(key, (cellY * 65536) + cellX, "tree");
                if (!random.Chance(chance))
                {
                    continue;
                }

                var at = new Vector2(
                    (cellX + 0.5f + random.Range(-0.38, 0.38)) * spacing,
                    (cellY + 0.5f + random.Range(-0.38, 0.38)) * spacing);
                if (Polygons.Contains(within, at) && allowed(at))
                {
                    TryTree(at, random, scale, 2.2f, furniture.ConiferChance);
                }
            }
        }
    }

    private void TryTree(Vector2 at, StableRandom random, float scale, float waterClearance, double coniferChance)
    {
        var crown = random.Range(furniture.CrownRadius.Min, furniture.CrownRadius.Max) * scale;
        if (!(Polygons.Contains(map.Region, at) || (map.InPark(at) && map.Outlying.All(o => o.Line.DistanceTo(at) > OutlyingRoad)))
            || map.InWater(at)
            || map.DistanceToWater(at, waterClearance) < waterClearance
            || NearRoad(at, 0.9f, onPavement: true)
            || NearBuilding(at, 0.4f + (crown * 0.45f))
            || NearBridgeOrGate(at, 2.5f)
            || clear.Any(c => Polygons.Contains(c, at))
            || OnDriveway(at, 1)
            || nearTrees.Near(at, 0).Any(t => t.At.DistanceTo(at) < (t.Crown + crown) * 0.75f))
        {
            return;
        }

        var height = random.Range(furniture.TreeHeight.Min, furniture.TreeHeight.Max) * scale;
        var conifer = random.Chance(coniferChance);
        var green = conifer ? Palette.Shade(Palette.Parse(furniture.Conifer), random.Range(1.2, 1.5)) : Green(random, furniture.AccentChance);
        Add(new Tree(at, height, crown, random.Range(0, Mathf.Tau), green, conifer ? TreeMeshes.Crowns : random.Between(0, TreeMeshes.Crowns - 1)));
    }

    // The baked shade darkens a crown, so its colour is lifted to come out as the kit's.
    private Color Green(StableRandom random, double accentChance) =>
        Palette.Shade(Palette.Parse(random.Pick(random.Chance(accentChance) ? furniture.TreeAccents : furniture.TreeGreens)), random.Range(1.12, 1.38));

    private bool OnDriveway(Vector2 at, float clearance) =>
        driveways.Any(d => Polygons.Contains(d, at) || Polygons.DistanceToOutline(d, at) < clearance);

    private bool InGarden(Vector2 at) =>
        !map.Areas.Any(a => a.Area.Kind is AreaKind.Square or AreaKind.Park or AreaKind.Yard or AreaKind.CarPark && a.Pieces.Any(p => Polygons.Contains(p, at)))
        && !NearRoad(at, 1.6f, onPavement: false);

    private bool InMeadow(Vector2 at) =>
        !Polygons.Contains(map.Core, at)
        && !map.Areas.Any(a => a.Area.Kind is not (AreaKind.Rural or AreaKind.OldTown or AreaKind.Suburb or AreaKind.Village) && a.Pieces.Any(p => Polygons.Contains(p, at)))
        && (InTown(at) || map.NearHouses(at, 0))
        && !NearRoad(at, 3f, onPavement: false);

    // Inside the moat or in the streets round it, before the fields begin.
    private bool InTown(Vector2 at) =>
        Polygons.Contains(map.Core, at) || Polygons.DistanceToOutline(map.Core, at) < map.Size.FieldClearance - 3;

    private void PlaceLamps()
    {
        var spacing = (float)furniture.LampSpacing;
        var reach = (float)rules.Kerb.Width + 0.45f;
        for (var s = 0; s < map.Segments.Count; s++)
        {
            var segment = map.Segments[s];
            var (line, profile, _) = roads[s];
            var count = (int)Math.Floor(line.Length / spacing);
            var start = (line.Length - (count * spacing)) / 2;
            for (var k = 0; k <= count; k++)
            {
                var along = start + (k * spacing);
                var side = (k + (int)(StableRandom.Hash(segment.Record.Id) % 2)) % 2 == 0 ? 1 : -1;
                var at = Beside(line, along, side * (profile.OuterHalf + reach));
                if (!Polygons.Contains(map.Region, at)
                    || map.InWater(at)
                    || map.DistanceToWater(at, 0.7f) < 0.7f
                    || NearRoad(at, 0.3f, onPavement: true)
                    || NearBuilding(at, 0.5f)
                    || NearGate(at, 1.5f)
                    || OnDriveway(at, 0.4f)
                    || nearTrees.Near(at, 2.2f).Any(t => t.At.DistanceTo(at) < 2.2f)
                    || nearLamps.Near(at, spacing * 0.4f).Any(l => l.DistanceTo(at) < spacing * 0.4f))
                {
                    continue;
                }

                lamps.Add(at);
                nearLamps.Add(at, at);
            }
        }
    }

    private void PlaceBollards()
    {
        var spacing = (float)furniture.BollardSpacing;
        var reach = (float)rules.Kerb.Width + 0.28f;
        var squares = map.Areas.Where(a => a.Area.Kind == AreaKind.Square).SelectMany(a => a.Pieces).ToList();
        for (var s = 0; s < map.Segments.Count; s++)
        {
            var segment = map.Segments[s];
            if (segment.Record.RoadType != RoadType.OldTown)
            {
                continue;
            }

            var (line, profile, _) = roads[s];
            foreach (var side in new[] { -1f, 1f })
            {
                for (var along = spacing; along < line.Length - spacing; along += spacing)
                {
                    var at = Beside(line, along, side * (profile.OuterHalf + reach));
                    if (!(map.DistanceToWater(at, 7) < 7 || squares.Any(q => Polygons.DistanceToOutline(q, at) < 4))
                        || map.InWater(at)
                        || map.DistanceToWater(at, 0.6f) < 0.6f
                        || NearRoad(at, 0.2f, onPavement: true)
                        || NearBuilding(at, 0.6f)
                        || NearBridgeOrGate(at, 0.8f)
                        || OnDriveway(at, 0.2f)
                        || nearTrees.Near(at, 0.9f).Any(t => t.At.DistanceTo(at) < 0.9f)
                        || nearLamps.Near(at, 1.2f).Any(l => l.DistanceTo(at) < 1.2f))
                    {
                        continue;
                    }

                    bollards.Add(at);
                    nearBollards.Add(at, at);
                }
            }
        }
    }

    // Clumps of low bushes on the open grass: in the blocks, the park and along the moat's outer bank.
    private void PlaceBushes()
    {
        var spacing = (float)furniture.BushSpacing;
        var bounds = Polygons.Bounds(map.Region);
        for (var y = Mathf.Floor(bounds.Position.Y / spacing); y * spacing < bounds.End.Y; y++)
        {
            for (var x = Mathf.Floor(bounds.Position.X / spacing); x * spacing < bounds.End.X; x++)
            {
                var random = StableRandom.For("bushes", ((int)y * 65536) + (int)x, "clump");
                if (!random.Chance(furniture.BushChance))
                {
                    continue;
                }

                var centre = new Vector2(x + random.Range(0.1, 0.9), y + random.Range(0.1, 0.9)) * spacing;
                var green = Palette.Parse(random.Pick(furniture.TreeGreens));
                for (var i = random.Between(2, 5); i > 0; i--)
                {
                    var at = centre + (Vector2.FromAngle(random.Range(0, Mathf.Tau)) * random.Range(0.2, 1.9));
                    var radius = random.Range(0.6, 1.35);
                    if (InTown(at)
                        && !map.InWater(at)
                        && map.DistanceToWater(at, 2.2f) >= 2.2f
                        && !NearRoad(at, 1.2f, onPavement: false)
                        && !NearBuilding(at, 1.5f)
                        && !NearBridgeOrGate(at, 2)
                        && !gardens.Near(at, 0).Any(g => g.Bounds.HasPoint(at) && Polygons.Contains(g.Outline, at))
                        && !map.Areas.Any(a => a.Area.Kind is AreaKind.Square or AreaKind.Yard or AreaKind.CarPark or AreaKind.Beach && a.Pieces.Any(p => Polygons.Contains(p, at))))
                    {
                        shrubs.Add((at, radius, Palette.Shade(green, random.Range(0.9, 1.25))));
                    }
                }
            }
        }
    }

    private static Vector2 Beside(Polyline line, float along, float offset)
    {
        var direction = line.DirectionAt(along);
        return line.PointAt(along) + (new Vector2(-direction.Y, direction.X) * offset);
    }

    // Within clearance of a carriageway (onPavement) or of a street's whole width, pavements included.
    private bool NearRoad(Vector2 at, float clearance, bool onPavement)
    {
        foreach (var (line, profile, bounds) in nearRoads.Near(at, clearance))
        {
            var half = (onPavement ? profile.OuterHalf : Math.Max(profile.PavementHalf, profile.OuterHalf)) + clearance;
            if (bounds.Grow(half).HasPoint(at) && line.DistanceTo(at) < half)
            {
                return true;
            }
        }

        return false;
    }

    private bool NearBuilding(Vector2 at, float clearance)
    {
        foreach (var (outline, bounds) in footprints.Near(at, clearance))
        {
            if (bounds.Grow(clearance).HasPoint(at) && (Polygons.Contains(outline, at) || Polygons.DistanceToOutline(outline, at) < clearance))
            {
                return true;
            }
        }

        return false;
    }

    private void Add(Tree tree)
    {
        trees.Add(tree);
        nearTrees.Add(tree.At, tree);
    }

    private bool NearBridgeOrGate(Vector2 at, float clearance) =>
        bridges.Any(b => b.Covers(at, clearance)) || NearGate(at, clearance);

    private bool NearGate(Vector2 at, float clearance) =>
        gates.Any(g => Polygons.Contains(g, at) || Polygons.DistanceToOutline(g, at) < clearance);

    private readonly record struct Tree(Vector2 At, float Height, float Crown, float Turn, Color Green, int Shape);
}
