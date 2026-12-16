using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;
using ShadowCasting = Godot.GeometryInstance3D.ShadowCastingSetting;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// Places the street furniture: trees along the quays and the moat's banks, in the gardens inside the blocks,
/// in the park and scattered over the meadows; lamps along every street; bollards along old-town kerbs. Every
/// kind is one MultiMesh. Spots come from the map's geometry and a stable hash, so the town never changes.
/// </summary>
internal sealed class FurniturePlacer
{
    private readonly MapSelection map;
    private readonly StreetRules rules;
    private readonly FurnitureRules furniture;
    private readonly List<BridgeSpan> bridges;
    private readonly List<Vector2[]> gates;
    private readonly List<(Vector2[] Outline, Rect2 Bounds)> footprints;
    private readonly List<Vector2[]> clear;
    private readonly List<(Polyline Line, RoadProfile Profile, Rect2 Bounds)> roads;
    private readonly List<Tree> trees = [];
    private readonly List<Vector2> lamps = [];
    private readonly List<Vector2> bollards = [];

    /// <summary>
    /// A placer that keeps off the given buildings, bridges and gates, and keeps trees out of the
    /// <paramref name="clear"/> zones (the store's delivery bay).
    /// </summary>
    public FurniturePlacer(MapSelection map, StreetRules rules, IEnumerable<Vector2[]> footprints, List<BridgeSpan> bridges, List<Vector2[]> gates, List<Vector2[]> clear)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(footprints);
        this.map = map;
        this.rules = rules;
        furniture = rules.Furniture;
        this.bridges = bridges;
        this.gates = gates;
        this.clear = clear;
        this.footprints = footprints.Select(f => (f, Polygons.Bounds(f))).ToList();
        roads = map.Segments.Select(s => (s.Line, RoadProfile.Of(s.Record, rules), Polygons.Bounds(s.Line.Points))).ToList();
    }

    /// <summary>Places everything and adds the MultiMeshes under <paramref name="parent"/>.</summary>
    public void Build(Node3D parent, WorldMaterials materials)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(materials);
        PlaceBankTrees();
        PlaceSquareTrees();
        PlaceGridTrees("garden", map.Core, (float)furniture.GardenTreeSpacing, furniture.GardenTreeChance, (float)furniture.GardenTreeScale, InGarden);
        foreach (var park in map.Areas.Where(a => a.Area.Kind == AreaKind.Park))
        {
            foreach (var piece in park.Pieces)
            {
                PlaceGridTrees(park.Area.Id, piece, (float)furniture.ParkTreeSpacing, furniture.ParkTreeChance, 1, p => Polygons.Contains(piece, p));
            }
        }

        PlaceGridTrees("meadow", map.Region, (float)furniture.MeadowTreeSpacing, furniture.MeadowTreeChance, 1, InMeadow);
        PlaceLamps();
        PlaceBollards();

        var trunks = new List<Transform3D>();
        var crowns = Enumerable.Range(0, PropMeshes.CrownVariants).Select(_ => new List<Transform3D>()).ToArray();
        var greens = Enumerable.Range(0, PropMeshes.CrownVariants).Select(_ => new List<Color>()).ToArray();
        foreach (var tree in trees)
        {
            var trunkRadius = 0.13f + (0.012f * tree.Height);
            var crownTop = tree.Height;
            var crownCentre = crownTop - tree.Crown;
            trunks.Add(new Transform3D(Basis.FromScale(new Vector3(trunkRadius * 2, crownCentre, trunkRadius * 2)), Polygons.To3(tree.At)));
            var turn = new Basis(Vector3.Up, tree.Turn) * Basis.FromScale(new Vector3(tree.Crown, tree.Crown, tree.Crown));
            crowns[tree.Variant].Add(new Transform3D(turn, Polygons.To3(tree.At, crownCentre)));
            greens[tree.Variant].Add(tree.Green);
        }

        var ground = Vector3.Up * Layers.Pavement;
        var bark = FinishTag.With(Palette.Parse(furniture.Trunk), Finish.Wood);
        AddInstances(parent, "Tree trunks", PropMeshes.Trunk(bark), materials.Opaque, trunks, []);
        for (var variant = 0; variant < PropMeshes.CrownVariants; variant++)
        {
            AddInstances(parent, $"Tree crowns {variant}", PropMeshes.Crown(variant, coarse: false), materials.Foliage, crowns[variant], greens[variant], ShadowCasting.Off);
            AddInstances(parent, $"Tree crown shadows {variant}", PropMeshes.Crown(variant, coarse: true), materials.Foliage, crowns[variant], [], ShadowCasting.ShadowsOnly);
            AddInstances(parent, $"Tree branches {variant}", PropMeshes.Branches(variant, bark), materials.Opaque, crowns[variant], []);
        }

        AddInstances(parent, "Lamps", PropMeshes.Lamp(FinishTag.With(Palette.Parse(furniture.Lamp), Finish.Metal)), materials.Opaque, lamps.Select(p => new Transform3D(Basis.Identity, Polygons.To3(p) + ground)).ToList(), []);
        AddInstances(parent, "Bollards", PropMeshes.Bollard(FinishTag.With(Palette.Parse(furniture.Bollard), Finish.Metal)), materials.Opaque, bollards.Select(p => new Transform3D(Basis.Identity, Polygons.To3(p) + ground)).ToList(), []);
        GD.Print($"GemberMarket world: {trees.Count} trees, {lamps.Count} lamps, {bollards.Count} bollards.");
    }

    private static void AddInstances(Node3D parent, string name, MeshBuilder builder, Material material, List<Transform3D> transforms, List<Color> colours, ShadowCasting shadows = ShadowCasting.On)
    {
        if (transforms.Count == 0)
        {
            return;
        }

        var mesh = new ArrayMesh();
        builder.CommitTo(mesh, material);
        var multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = colours.Count > 0,
            Mesh = mesh,
            InstanceCount = transforms.Count,
        };
        for (var i = 0; i < transforms.Count; i++)
        {
            multimesh.SetInstanceTransform(i, transforms[i]);
            if (colours.Count > 0)
            {
                multimesh.SetInstanceColor(i, colours[i]);
            }
        }

        parent.AddChild(new MultiMeshInstance3D { Name = name, Multimesh = multimesh, CastShadow = shadows });
    }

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
                TryTree(at, random, 1, 1.9f);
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
                    TryTree(at, StableRandom.For(square.Area.Id, k, "tree"), (float)furniture.GardenTreeScale, 2.2f);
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
                    TryTree(at, random, scale, 2.2f);
                }
            }
        }
    }

    private void TryTree(Vector2 at, StableRandom random, float scale, float waterClearance)
    {
        var crown = random.Range(furniture.CrownRadius.Min, furniture.CrownRadius.Max) * scale;
        if (!Polygons.Contains(map.Region, at)
            || map.InWater(at)
            || map.DistanceToWater(at, waterClearance) < waterClearance
            || NearRoad(at, 0.9f, onPavement: true)
            || NearBuilding(at, 0.4f + (crown * 0.45f))
            || NearBridgeOrGate(at, 2.5f)
            || clear.Any(c => Polygons.Contains(c, at))
            || trees.Any(t => t.At.DistanceTo(at) < (t.Crown + crown) * 0.75f))
        {
            return;
        }

        var height = random.Range(furniture.TreeHeight.Min, furniture.TreeHeight.Max) * scale;
        var green = Palette.Shade(Palette.Parse(random.Pick(furniture.TreeGreens)), random.Range(0.9, 1.08));
        trees.Add(new Tree(at, height, crown, random.Range(0, Mathf.Tau), green, random.Between(0, PropMeshes.CrownVariants - 1)));
    }

    private bool InGarden(Vector2 at) =>
        !map.Areas.Any(a => a.Area.Kind is AreaKind.Square or AreaKind.Park && a.Pieces.Any(p => Polygons.Contains(p, at)))
        && !NearRoad(at, 1.6f, onPavement: false);

    private bool InMeadow(Vector2 at) =>
        !Polygons.Contains(map.Core, at)
        && !map.Areas.Any(a => a.Area.Kind is not (AreaKind.Rural or AreaKind.OldTown) && a.Pieces.Any(p => Polygons.Contains(p, at)))
        && !NearRoad(at, 3f, onPavement: false);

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
                if (map.InWater(at)
                    || map.DistanceToWater(at, 0.7f) < 0.7f
                    || NearRoad(at, 0.3f, onPavement: true)
                    || NearBuilding(at, 0.5f)
                    || NearGate(at, 1.5f)
                    || trees.Any(t => t.At.DistanceTo(at) < 2.2f)
                    || lamps.Any(l => l.DistanceTo(at) < spacing * 0.4f))
                {
                    continue;
                }

                lamps.Add(at);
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
                        || trees.Any(t => t.At.DistanceTo(at) < 0.9f)
                        || lamps.Any(l => l.DistanceTo(at) < 1.2f))
                    {
                        continue;
                    }

                    bollards.Add(at);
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
        foreach (var (line, profile, bounds) in roads)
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
        foreach (var (outline, bounds) in footprints)
        {
            if (bounds.Grow(clearance).HasPoint(at) && (Polygons.Contains(outline, at) || Polygons.DistanceToOutline(outline, at) < clearance))
            {
                return true;
            }
        }

        return false;
    }

    private bool NearBridgeOrGate(Vector2 at, float clearance) =>
        bridges.Any(b => b.Covers(at, clearance)) || NearGate(at, clearance);

    private bool NearGate(Vector2 at, float clearance) =>
        gates.Any(g => Polygons.Contains(g, at) || Polygons.DistanceToOutline(g, at) < clearance);

    private readonly record struct Tree(Vector2 At, float Height, float Crown, float Turn, Color Green, int Variant);
}
