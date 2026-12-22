using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;
using Tree = GemberMarket.Presentation.World.Streets.Tree;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>
/// Plants a stretch of country: its woods, rows of trees and orchards, the heather, the undergrowth at the roadside, reeds
/// along the water and the flowers of the bulb fields nearest to the road. Trees stand closest together near the road.
/// </summary>
internal sealed class CountryPlanter
{
    // Up to so far from the strip along the road a wood is planted densely, and up to so far less so.
    private const float Dense = 70;
    private const float Middling = 260;

    // Trees further than this from the road stand among others and are drawn more simply.
    private const float Fine = 24;
    private const float TreeSquare = 100;

    private const float FlowersFrom = 2.5f;
    private const float FlowersUpTo = 60;
    private const float BedWidth = 1.9f;
    private const float PatchLength = 1.0f;

    private static readonly Color Blossom = new(0.98f, 0.90f, 0.91f);
    private static readonly Color Pine = new(0.36f, 0.47f, 0.33f);
    private static readonly Color Willow = new(0.50f, 0.58f, 0.34f);

    private readonly MapSelection map;
    private readonly StreetRules rules;
    private readonly FurnitureRules furniture;
    private readonly Landscape land;
    private readonly StreetBuilder streets;
    private readonly List<Vector2[]> paved;
    private readonly TreeStand trees = new();
    private readonly List<(Transform3D Place, Color Colour)> shrubs = [];
    private readonly List<(Transform3D Place, Color Colour)> heather = [];
    private readonly List<(Transform3D Place, Color Colour)> tufts = [];

    /// <summary>A planter for one stretch.</summary>
    /// <param name="map">The selection.</param>
    /// <param name="rules">The street rules.</param>
    /// <param name="land">The land.</param>
    /// <param name="streets">The street builder, once it has built.</param>
    public CountryPlanter(MapSelection map, StreetRules rules, Landscape land, StreetBuilder streets)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(land);
        ArgumentNullException.ThrowIfNull(streets);
        this.map = map;
        this.rules = rules;
        this.land = land;
        this.streets = streets;
        furniture = rules.Furniture;
        paved = [.. map.Areas.Where(a => a.Area.Kind is AreaKind.CarPark or AreaKind.Yard).SelectMany(a => a.Pieces), .. streets.Driveways.Select(d => d.Outline)];
    }

    /// <summary>Plants everything under <paramref name="parent"/>.</summary>
    /// <param name="parent">The node to add to.</param>
    /// <param name="materials">The shared materials.</param>
    /// <param name="farmTrees">Where the trees round the farms stand.</param>
    public void Build(Node3D parent, WorldMaterials materials, IEnumerable<Vector2> farmTrees)
    {
        ArgumentNullException.ThrowIfNull(materials);
        ArgumentNullException.ThrowIfNull(farmTrees);
        PlantWoods();
        PlantRows();
        PlantOrchards();
        PlantHeather();
        PlantReeds();
        PlantVerges(parent, materials);
        PlantFerns();
        PlantDuneGrass();
        foreach (var at in farmTrees.Where(a => map.DistanceToWater(a, 4) >= 4 && !map.InWater(a) && map.Segments.All(s => s.Line.DistanceTo(a) > 9)))
        {
            Plant(at, StableRandom.For("farm tree", 0, Key(at)), WoodKind.Mixed, 1, 0.03, false);
        }

        trees.Build(parent, materials, Palette.Parse(furniture.Trunk), TreeSquare);
        Scatter.Add(parent, "Undergrowth", TreeMeshes.Bush().Take(2).Select((d, i) => i == 0 ? d with { UpTo = 45 } : d with { UpTo = 420 }).ToList(), materials.Foliage, shrubs.Select(s => s.Place).ToList(), shrubs.Select(s => s.Colour).ToList(), TreeSquare);

        // Heather lies so low and close together that its shadows don't show.
        Scatter.Add(parent, "Heather", TreeMeshes.Bush().Skip(1).Select((d, i) => d with { UpTo = i == 0 ? 60 : 380 }).ToList(), materials.Foliage, heather.Select(s => s.Place).ToList(), heather.Select(s => s.Colour).ToList(), 40, false);
        Scatter.Add(parent, "Reeds and rough grass", [new Scatter.Detail(DuneBuilder.Marram(), 260)], materials.Opaque, tufts.Select(s => s.Place).ToList(), tufts.Select(s => s.Colour).ToList(), 80, false);
        PlantFlowers(parent, materials);
        GD.Print($"GemberMarket world: planted {trees.Trees.Count} trees, {shrubs.Count} shrubs, {heather.Count} heather and {tufts.Count} tufts.");
    }

    private static string Key(Vector2 at) => $"{at.X:F1},{at.Y:F1}";

    // How far a point is from the strip along the road; 0 in it.
    private float FromStrip(Vector2 at) => Polygons.Contains(map.Core, at) ? 0 : Polygons.DistanceToOutline(map.Core, at);

    private float GroundAt(Vector2 at) => land.LevelAt(at) + streets.Dunes.HeightAt(at);

    private void PlantWoods()
    {
        var woods = land.Rule.Woods.Select(w => (Outline: Landscape.ToPoints(w.Outline), w.Kind)).Select(w => (w.Outline, w.Kind, Bounds: Polygons.Bounds(w.Outline))).ToList();
        var open = land.Rule.Heaths.Concat(land.Rule.Clearings).Select(Landscape.ToPoints).ToList();
        for (var i = 0; i < woods.Count; i++)
        {
            var (outline, kind, bounds) = woods[i];
            var later = woods.Skip(i + 1).ToList();
            bool Mine(Vector2 at) => Polygons.Contains(outline, at) && !later.Any(w => w.Bounds.HasPoint(at) && Polygons.Contains(w.Outline, at)) && !open.Any(o => Polygons.Contains(o, at));
            foreach (var (spacing, from, to) in new[] { (6.6f, 0f, Dense), (8.2f, Dense, Middling), (10.5f, Middling, float.MaxValue) })
            {
                foreach (var (at, random) in Grid(bounds, spacing, $"wood {i} {spacing}"))
                {
                    if (!bounds.HasPoint(at) || !Mine(at))
                    {
                        continue;
                    }

                    var away = FromStrip(at);
                    if (away < from || away >= to || random.Chance(0.06) || !land.IsOpen(at, 1.2f))
                    {
                        continue;
                    }

                    Plant(at, random, kind, spacing > 10 ? 1.32f : 1, 0, map.Segments.All(s => s.Line.DistanceTo(at) > Fine));
                }
            }

            // Bracken and young trees where the wood meets the road.
            foreach (var (at, random) in Grid(bounds, 4.2f, $"undergrowth {i}"))
            {
                if (random.Chance(0.45) && Polygons.Contains(map.Core, at) && Mine(at) && land.IsOpen(at, 0.2f))
                {
                    var size = random.Range(0.35, 0.95);
                    var green = Palette.Shade(Palette.Parse(random.Pick(furniture.TreeGreens)), random.Range(0.95, 1.3));
                    shrubs.Add((Standing(at, size, random), green));
                }
            }
        }
    }

    // Points on a grid over an area, each moved about its cell, with a random stream of its own.
    private static IEnumerable<(Vector2 At, StableRandom Random)> Grid(Rect2 bounds, float spacing, string purpose)
    {
        for (var row = (int)MathF.Floor(bounds.Position.Y / spacing); row * spacing < bounds.End.Y; row++)
        {
            for (var column = (int)MathF.Floor(bounds.Position.X / spacing); column * spacing < bounds.End.X; column++)
            {
                var random = StableRandom.For(purpose, (row * 7919) + column);
                yield return (new Vector2(column + 0.5f + (row % 2 * 0.5f) + random.Range(-0.38, 0.38), row + 0.5f + random.Range(-0.38, 0.38)) * spacing, random);
            }
        }
    }

    private Transform3D Standing(Vector2 at, float size, StableRandom random) =>
        new(new Basis(Vector3.Up, random.Range(0, Mathf.Tau)) * Basis.FromScale(new Vector3(size, size * random.Range(0.8, 1.15), size)), Polygons.To3(at, GroundAt(at)));

    private void Plant(Vector2 at, StableRandom random, WoodKind kind, float scale, double accents, bool deep)
    {
        var evergreen = random.Chance(kind switch { WoodKind.Pine => 0.85, WoodKind.Mixed => 0.14, _ => 0 });
        var turn = random.Range(0, Mathf.Tau);
        var ground = GroundAt(at) - 0.05f;
        if (evergreen)
        {
            var dark = TreeStand.Evergreen(furniture, random);
            if (random.Chance(0.62))
            {
                // A Scots pine: a bare trunk with a flat crown at the top.
                trees.Add(new Tree(at, ground, random.Range(10.5, 16.5) * scale, random.Range(2.3, 3.5) * scale, turn, dark.Lerp(Pine, 0.45f), random.Between(0, TreeMeshes.Crowns - 1), deep));
                return;
            }

            var height = random.Range(9.5, 16) * scale;
            trees.Add(new Tree(at, ground, height, height * random.Range(0.60, 0.78), turn, dark, TreeMeshes.Crowns, deep));
            return;
        }

        var low = kind == WoodKind.Willow;
        var green = TreeStand.Green(furniture, random, accents);
        trees.Add(new Tree(
            at,
            ground,
            (low ? random.Range(5.5, 9) : random.Range(9, 14.5)) * scale,
            (low ? random.Range(2.6, 3.8) : random.Range(3.0, 4.6)) * scale,
            turn,
            low ? green.Lerp(Palette.Shade(Willow, random.Range(0.95, 1.2)), 0.7f) : green,
            random.Between(0, TreeMeshes.Crowns - 1),
            deep));
    }

    private void PlantRows()
    {
        foreach (var (row, i) in land.Rule.Rows.Select((r, i) => (r, i)))
        {
            var line = new Polyline(Landscape.ToPoints(row.Line));

            // A row is planted in one go: one kind of tree, all about as old.
            var own = StableRandom.For("row", i);
            var (green, shape, tall) = (TreeStand.Green(furniture, own, 0), own.Between(0, TreeMeshes.Crowns - 1), own.Range(10.5, 13));
            var k = 0;
            for (var at = (float)row.Step / 2; at < line.Length; at += (float)row.Step)
            {
                var random = StableRandom.For("tree row", (i * 1000) + k++);
                var point = line.PointAt(at) + new Vector2(random.Range(-0.5, 0.5), random.Range(-0.5, 0.5));
                if (!random.Chance(row.Gaps) && land.IsOpen(point, 0.3f))
                {
                    if (row.Kind == WoodKind.Mixed)
                    {
                        trees.Add(new Tree(point, GroundAt(point) - 0.05f, tall * random.Range(0.88, 1.1), random.Range(3.1, 4.0), random.Range(0, Mathf.Tau), Palette.Shade(green, random.Range(0.94, 1.07)), shape, false));
                    }
                    else
                    {
                        Plant(point, random, row.Kind, 1.05f, 0, false);
                    }
                }
            }
        }
    }

    // Low trees in rows, white and pink with blossom.
    private void PlantOrchards()
    {
        foreach (var orchard in land.Rule.Orchards)
        {
            var middle = Landscape.ToPoint(orchard.At);
            var across = Vector2.FromAngle(Mathf.DegToRad((float)orchard.Turn));
            var along = new Vector2(-across.Y, across.X);
            for (var u = -((float)orchard.Width / 2) + 3; u < orchard.Width / 2; u += 6.4f)
            {
                for (var v = -((float)orchard.Length / 2) + 2.5f; v < orchard.Length / 2; v += 4.6f)
                {
                    var at = middle + (across * u) + (along * v);
                    var random = StableRandom.For("orchard", 0, Key(at));
                    if (random.Chance(0.04) || map.InWater(at))
                    {
                        continue;
                    }

                    var pink = Palette.Shade(Blossom.Lerp(new Color(0.96f, 0.72f, 0.78f), random.Range(0, 0.5)), random.Range(1.0, 1.12));
                    trees.Add(new Tree(at, land.LevelAt(at), random.Range(3.4, 4.4), random.Range(1.7, 2.2), random.Range(0, Mathf.Tau), pink, random.Between(0, TreeMeshes.Crowns - 1), false));
                }
            }
        }
    }

    private void PlantHeather()
    {
        foreach (var (outline, i) in land.Rule.Heaths.Select((h, i) => (Landscape.ToPoints(h), i)))
        {
            foreach (var (at, random) in Grid(Polygons.Bounds(outline), 1.5f, $"heather {i}"))
            {
                if (!Polygons.Contains(outline, at) || FromStrip(at) > 40 || !land.IsOpen(at, 0) || !random.Chance(ValueNoise.At(at, 9, 21) * 1.5f))
                {
                    continue;
                }

                var purple = new Color(0.80f, 0.55f, 0.76f).Lerp(new Color(0.62f, 0.56f, 0.40f), random.Range(0, 0.75));
                var size = random.Range(0.35, 0.85);
                heather.Add((new Transform3D(new Basis(Vector3.Up, random.Range(0, Mathf.Tau)) * Basis.FromScale(new Vector3(size, size * 0.55f, size)), Polygons.To3(at, GroundAt(at))), purple));
            }

            // A few pines that seeded themselves.
            foreach (var (at, random) in Grid(Polygons.Bounds(outline), 34, $"heath pine {i}"))
            {
                if (Polygons.Contains(outline, at) && random.Chance(0.4) && land.IsOpen(at, 3))
                {
                    Plant(at, random, random.Chance(0.6) ? WoodKind.Pine : WoodKind.None, 0.62f, 0, false);
                }
            }
        }
    }

    private void PlantReeds()
    {
        var level = (float)land.Rule.Water;
        foreach (var (from, to) in map.QuayEdges)
        {
            var length = from.DistanceTo(to);
            var along = (to - from) / length;
            var inward = -Polygons.OutwardNormal(from, to);
            for (var at = 0.5f; at < length; at += 0.85f)
            {
                var random = StableRandom.For("reed", 0, $"{from.X:F1},{from.Y:F1},{at:F1}");
                var edge = from + (along * at);
                if (!random.Chance(0.5) || ValueNoise.At(edge, 23, 5) < 0.42f || FromStrip(edge) > 130)
                {
                    continue;
                }

                var top = land.LevelAt(edge - (inward * 1.5f));
                var foot = edge + (inward * ((StreetBuilder.CountryBank(top - level) * (top - level)) - random.Range(0.1, 1.1)));
                if (streets.Bridges.Any(b => b.Covers(foot, 2)) || land.Rule.Bridges.Any(b => new Polyline(Landscape.ToPoints(b.Line)).DistanceTo(foot) < b.Half + 1))
                {
                    continue;
                }

                var size = random.Range(1.2, 2.0);
                tufts.Add((new Transform3D(new Basis(Vector3.Up, random.Range(0, Mathf.Tau)) * Basis.FromScale(new Vector3(size * 0.8f, size, size * 0.8f)), Polygons.To3(foot, level - 0.1f)), new Color(0.55f, 0.56f, 0.28f).Lerp(new Color(0.68f, 0.60f, 0.38f), random.Range(0, 1))));
            }
        }
    }

    // Rough grass and cow parsley beside the roads.
    private void PlantVerges(Node3D parent, WorldMaterials materials)
    {
        var parsley = new List<Transform3D>();
        var sandy = Dunes.Count > 0;
        foreach (var segment in map.Segments.Where(s => !Landscape.IsMotorway(s.Record)))
        {
            var profile = RoadProfile.Of(segment.Record, rules);
            var (left, right) = Landscape.Crest(segment.Record, profile);
            for (var i = 0; i * 0.8f < segment.Line.Length; i++)
            {
                foreach (var side in new[] { -1, 1 })
                {
                    var random = StableRandom.For(segment.Record.Id, i * side, "verge");
                    var along = (i * 0.8f) + random.Range(0, 0.8);
                    var away = profile.OuterHalf + random.Range(1.1, 4.2);
                    var direction = segment.Line.DirectionAt(along);
                    var at = segment.Line.PointAt(along) + (new Vector2(-direction.Y, direction.X) * (away * side));
                    var level = Math.Max(land.LevelAt(at), -Math.Max(0, away - (side < 0 ? left : right)) / Landscape.RoadSlope);
                    if (FromStrip(at) > 260 || ValueNoise.At(at, 31, 8) < 0.38f || !IsVerge(at, segment))
                    {
                        continue;
                    }

                    var size = random.Range(0.35, 0.7);
                    var place = new Transform3D(new Basis(Vector3.Up, random.Range(0, Mathf.Tau)) * Basis.FromScale(Vector3.One * size), Polygons.To3(at, level));
                    tufts.Add((place, new Color(0.62f, 0.72f, 0.33f).Lerp(new Color(0.76f, 0.76f, 0.42f), random.Range(0, 1))));
                    if (!sandy && random.Chance(0.35) && ValueNoise.At(at, 60, 9) > 0.55f)
                    {
                        parsley.Add(place.ScaledLocal(Vector3.One * (random.Range(0.8, 1.15) / size)));
                    }
                }
            }
        }

        Scatter.Add(parent, "Cow parsley", [new Scatter.Detail(CowParsley(), 200)], materials.Opaque, parsley, [], 80, false);
    }

    private List<Vector2[]> Dunes => map.Map.File.Areas.Where(a => a.Kind == AreaKind.Dunes).Select(a => Polygons.From(a.Polygon)).ToList();

    // Ferns and long grass where the light of the road falls into a wood.
    private void PlantFerns()
    {
        var woods = land.Rule.Woods.Select(w => Landscape.ToPoints(w.Outline)).ToList();
        if (woods.Count == 0)
        {
            return;
        }

        foreach (var segment in map.Segments.Where(s => !Landscape.IsMotorway(s.Record)))
        {
            var from = RoadProfile.Of(segment.Record, rules).OuterHalf + 4;
            for (var i = 0; i * 0.35f < segment.Line.Length; i++)
            {
                var random = StableRandom.For(segment.Record.Id, i, "fern");
                var along = segment.Line.PointAt(i * 0.35f);
                var direction = segment.Line.DirectionAt(i * 0.35f);
                var away = (from + (random.Range(0, 1) * random.Range(0, 1) * 16)) * (random.Chance(0.5) ? 1 : -1);
                var at = along + (new Vector2(-direction.Y, direction.X) * away);
                if (FromStrip(at) > 200 || !woods.Any(w => Polygons.Contains(w, at)) || !IsVerge(at, segment))
                {
                    continue;
                }

                var size = random.Range(0.45, 0.95);
                tufts.Add((new Transform3D(new Basis(Vector3.Up, random.Range(0, Mathf.Tau)) * Basis.FromScale(new Vector3(size * 1.2f, size * 0.8f, size * 1.2f)), Polygons.To3(at, GroundAt(at))), new Color(0.50f, 0.68f, 0.28f).Lerp(new Color(0.66f, 0.72f, 0.36f), random.Range(0, 1))));
            }
        }
    }

    // Between a road and the dunes the marram grass stands in the meadow too, thicker towards the sand.
    private void PlantDuneGrass()
    {
        const float reach = 30;
        foreach (var dune in Dunes)
        {
            foreach (var (at, random) in Grid(Polygons.Bounds(map.Core), 1.25f, "dune grass"))
            {
                if (Polygons.Contains(dune, at) || FromStrip(at) > 0)
                {
                    continue;
                }

                var away = Polygons.DistanceToOutline(dune, at);
                if (away > reach || !random.Chance((1 - (away / reach)) * (ValueNoise.At(at, 14, 12) - 0.12f) * 1.5f) || !map.Segments.All(s => IsVerge(at, s) && s.Line.DistanceTo(at) > RoadProfile.Of(s.Record, rules).OuterHalf + 1.2f))
                {
                    continue;
                }

                var size = random.Range(0.5, 1.05);
                tufts.Add((new Transform3D(new Basis(Vector3.Up, random.Range(0, Mathf.Tau)) * Basis.FromScale(Vector3.One * size), Polygons.To3(at, GroundAt(at))), new Color(0.66f, 0.70f, 0.40f).Lerp(new Color(0.84f, 0.78f, 0.52f), random.Range(0, 1))));
            }
        }
    }

    private bool IsVerge(Vector2 at, SelectedSegment beside) =>
        map.DistanceToWater(at, 3) >= 3
        && !map.InWater(at)
        && !paved.Any(p => Polygons.Contains(p, at) || Polygons.DistanceToOutline(p, at) < 0.5f)
        && map.Segments.All(s => s == beside || s.Line.DistanceTo(at) > RoadProfile.Of(s.Record, rules).PavementHalf + RoadProfile.Of(s.Record, rules).OuterHalf + 1)
        && land.Tracks.All(t => t.Line.DistanceTo(at) > Landscape.TrackHalf + 0.6f)
        && land.Railways.All(r => r.Line.DistanceTo(at) > 9)
        && land.Rule.Bridges.All(b => new Polyline(Landscape.ToPoints(b.Line)).DistanceTo(at) > b.Half + 1)
        && land.Rule.Banks.All(b => !b.Path || new Polyline(Landscape.ToPoints(b.Line)).DistanceTo(at) > 2);

    // A metre high: thin stems, each with a flat white head.
    private static MeshBuilder CowParsley()
    {
        var mesh = new MeshBuilder();
        var stem = new Color(0.36f, 0.46f, 0.20f);
        for (var i = 0; i < 7; i++)
        {
            var random = StableRandom.For("parsley", i);
            var way = TreeMeshes.Spoke((i / 7f) + random.Range(0, 0.1));
            var top = (way * random.Range(0.08, 0.36)) + (Vector3.Up * random.Range(0.62, 1.0));
            var side = way.Cross(Vector3.Up) * 0.014f;
            mesh.Triangle(-side, side, top, stem, way);
            mesh.Triangle(-side, side, top, stem, -way);

            // A head is a few small ones close together.
            for (var h = 0; h < 4; h++)
            {
                var head = top + (h == 0 ? Vector3.Zero : (TreeMeshes.Spoke((h / 3f) + random.Range(-0.08, 0.08)) * random.Range(0.07, 0.11)) + (Vector3.Down * random.Range(0.01, 0.04)));
                var radius = random.Range(0.025, 0.045);
                for (var k = 0; k < 4; k++)
                {
                    var (a, b) = (TreeMeshes.Spoke(k / 4f) * radius, TreeMeshes.Spoke((k + 1) / 4f) * radius);
                    mesh.Triangle(head + (Vector3.Up * 0.02f), head + a, head + b, new Color(0.86f, 0.87f, 0.78f), Vector3.Up);
                }
            }
        }

        return mesh;
    }

    // Tulips in the beds nearest to the road; beyond them the surface's own pattern will do.
    private void PlantFlowers(Node3D parent, WorldMaterials materials)
    {
        if (streets.Fields.Beds.Count == 0)
        {
            return;
        }

        var turn = streets.Fields.Turn;
        var across = Vector2.FromAngle(turn);
        var along = new Vector2(-across.Y, across.X);
        var posts = map.Segments.SelectMany(s => HeightLine.Stations(0, s.Line.Length, 4).Select(s.Line.PointAt)).ToList();
        var places = new List<Transform3D>();
        var colours = new List<Color>();
        foreach (var (outline, colour) in streets.Fields.Beds)
        {
            var bounds = Polygons.Bounds(outline);
            var reach = bounds.Grow(FlowersUpTo + 8);
            var near = posts.Where(reach.HasPoint).ToList();
            if (near.Count == 0 || near.Min(p => Polygons.DistanceToOutline(outline, p)) > FlowersUpTo + 8)
            {
                continue;
            }

            // The beds lie where the surface draws them: every 1.9 m across the fields.
            var corners = outline.Select(p => new Vector2(p.Dot(across), p.Dot(along))).ToArray();
            var own = Polygons.Bounds(corners);
            for (var bed = MathF.Floor(own.Position.X / BedWidth); bed * BedWidth < own.End.X; bed++)
            {
                for (var v = MathF.Floor(own.Position.Y / PatchLength); v * PatchLength < own.End.Y; v++)
                {
                    var at = (across * ((bed + 0.5f) * BedWidth)) + (along * ((v + 0.5f) * PatchLength));
                    if (!Polygons.Contains(outline, at) || Polygons.DistanceToOutline(outline, at) < 0.3f)
                    {
                        continue;
                    }

                    // Fewer and fewer towards the end, so that it doesn't show where they stop.
                    var away = near.Min(p => p.DistanceTo(at));
                    var random = StableRandom.For("flowers", 0, Key(at));
                    if (away is < FlowersFrom or > FlowersUpTo || random.Chance((away - (FlowersUpTo * 0.75f)) / (FlowersUpTo * 0.25f)))
                    {
                        continue;
                    }

                    places.Add(new Transform3D(new Basis(Vector3.Up, -turn + (random.Chance(0.5) ? Mathf.Pi : 0)), Polygons.To3(at, land.Level + Layers.Field)));
                    colours.Add(Palette.Shade(colour, random.Range(1.12, 1.32)));
                }
            }
        }

        var (leaves, cups) = Patch();
        Scatter.Add(parent, "Flowers", [new Scatter.Detail(cups, 140)], materials.Opaque, places, colours, 40, false);
        Scatter.Add(parent, "Flowers' leaves", [new Scatter.Detail(leaves, 100)], materials.Opaque, places, [], 40, false);
    }

    // A metre of a bed: rows of tulips, their leaves apart so that the flowers alone take the bed's colour.
    private static (MeshBuilder Leaves, MeshBuilder Cups) Patch()
    {
        var (leaves, cups) = (new MeshBuilder(), new MeshBuilder());
        var leaf = new Color(0.32f, 0.45f, 0.20f);
        for (var i = 0; i < 7; i++)
        {
            for (var k = 0; k < 6; k++)
            {
                var random = StableRandom.For("tulip", (i * 10) + k);
                var foot = new Vector3(-0.57f + (i * 0.19f) + random.Range(-0.04, 0.04), 0, -0.42f + (k * 0.167f) + random.Range(-0.05, 0.05));
                var height = random.Range(0.36, 0.46);
                var top = foot + (Vector3.Up * height);
                var tone = random.Range(0.88, 1.0);
                var cup = new Color(tone, tone, tone);
                foreach (var side in new[] { Vector3.Right, Vector3.Back })
                {
                    leaves.Triangle(foot - (side * 0.05f), foot + (side * 0.05f), foot + (Vector3.Up * height * 0.6f), leaf, side.Cross(Vector3.Up) + Vector3.Up);
                    leaves.Triangle(foot - (side * 0.05f), foot + (side * 0.05f), foot + (Vector3.Up * height * 0.6f), leaf, Vector3.Up - side.Cross(Vector3.Up));
                }

                for (var c = 0; c < 4; c++)
                {
                    var (a, b) = (TreeMeshes.Spoke(c / 4f) * 0.07f, TreeMeshes.Spoke((c + 1) / 4f) * 0.07f);
                    cups.Triangle(top + (Vector3.Down * 0.06f), top + a + (Vector3.Up * 0.02f), top + b + (Vector3.Up * 0.02f), Palette.Shade(cup, 0.88f), a + b + (Vector3.Up * 0.12f));
                    cups.Triangle(top + a + (Vector3.Up * 0.02f), top + b + (Vector3.Up * 0.02f), top + (Vector3.Up * 0.10f), cup, a + b + (Vector3.Up * 0.22f));
                }
            }
        }

        return (leaves, cups);
    }
}
