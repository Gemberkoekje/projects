using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Countryside;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Props;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The 3D neighbourhood (W1): builds one area of the map and its surroundings from the kit's rules
/// (game/world/kit/) — ground, water, streets, bridges, gates, buildings with the store fronts, and street
/// furniture — places the size's models (W2's hero assets and placeholders) under the scene's light and camera, and
/// frames the camera for its named views. What differs between a village, a town and a city is in game/world/sizes.json.
/// </summary>
public partial class Neighbourhood : Node3D
{
    // The side of the squares the ground and the streets are cut into, in metres.
    private const float MeshSquare = 200;

    private readonly List<ShotView> views = [];

    /// <summary>The size's named views, in file order; filled by <see cref="Build"/>.</summary>
    internal IReadOnlyList<ShotView> Views => views;

    /// <summary>What the last build left for the traffic (Traffic/); set by <see cref="Build"/>.</summary>
    internal BuiltWorld Built { get; private set; } = null!;

    /// <summary>Builds the neighbourhood from the map and the kit, replacing anything built before.</summary>
    /// <param name="map">The size's compiled map, loaded through Core.</param>
    /// <param name="size">The size of place to build.</param>
    /// <exception cref="InvalidDataException">The kit or the size's files are invalid, or the map lacks something they name.</exception>
    internal void Build(RoadMap map, SizeRule size)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(size);
        ApplyRenderQuality();
        var started = Time.GetTicksMsec();
        var source = new GodotContentSource("res://world/");
        var kit = KitLoader.Load(source, size);
        var deliveries = KitLoader.LoadDeliveries(source, kit.Models);
        var selection = MapSelection.Create(map, size);
        if (selection.IsCountry)
        {
            kit = kit with { Streets = CountryRoads.Adapt(kit.Streets, kit.Country) };
        }

        var land = new Landscape(selection, kit.Streets, kit.Country);
        var materials = WorldMaterials.Load();
        var models = new ModelLibrary(kit.Models);

        var old = GetNodeOrNull("Generated");
        if (old is not null)
        {
            RemoveChild(old);
            old.QueueFree();
        }

        var generated = new Node3D { Name = "Generated" };
        AddChild(generated);

        var buildings = new BuildingBuilder(models);
        buildings.Build(generated, selection, kit.Buildings, kit.Streets, deliveries, materials);
        var streets = new StreetBuilder(selection, kit.Streets, land, buildings.Backs.Values);
        (materials.Opaque as ShaderMaterial)?.SetShaderParameter("field_turn", streets.Fields.Turn);
        streets.Build(generated, materials, buildings.Yards);
        if (land.IsCountry)
        {
            new CountryPlanter(selection, kit.Streets, land, streets).Build(generated, materials, streets.Country.FarmTrees);
        }

        // Keep the store's delivery bay clear of trees, so vans can stop there and the front shows.
        var bays = selection.Lots.Where(l => l.Lot.Kind == LotKind.Store).Select(l => Polygons.Offset(l.Polygon, 12)).ToList();
        var furniture = new FurniturePlacer(selection, kit.Streets, buildings.Footprints, streets.Bridges, streets.Gates, bays, streets.Gardens.Outlines, streets.Driveways.Select(d => d.Outline));
        furniture.Build(generated, materials, [.. streets.Fields.Trees, .. streets.CarParks.Trees], [.. streets.Gardens.Bushes, .. streets.Parks.Flowers], streets.Parks.IsLawn);
        var dressing = new DressingPlacer(selection, kit.Streets, furniture, streets.Bridges);
        dressing.Build(generated, materials, streets.Fields.Cows, land.LevelAt);
        streets.Dunes.Scatter(generated, materials);
        streets.Shore.Scatter(generated, materials);
        var parked = ParkedCars.Build(generated, streets.CarParks.Bays, KitLoader.LoadLife(source, kit.Models).Cars, kit.Streets.Dressing.ParkedChance, models);
        YardDressing.Build(generated, buildings.Backs.Values, selection.Areas.Where(a => a.Area.Kind == AreaKind.Yard).SelectMany(a => a.Pieces).ToList(), models, materials.Opaque);
        var props = new PropPlacer();
        props.Build(generated, map, kit.Placements, kit.Streets, models, materials);

        Built = new BuiltWorld(generated, map, selection, kit, models, materials, deliveries, buildings.Entrances, buildings.BackDoors, buildings.Backs, props.StandIns, props.Standing, dressing.IsFree, land.IsCountry ? streets.Country.Moving : new MovingScenery());
        Camera.Sight = land.IsCountry ? 3200 : 800;
        views.Clear();
        views.AddRange(kit.Shots.Shots.Select(s => Resolve(s, selection, props.Positions)));
        GD.Print(
            $"GemberMarket world: built the {size.Id} '{size.Area}' with {selection.Segments.Count} segments, {selection.Lots.Count} lots "
            + $"({buildings.Footprints.Count} buildings), {streets.Bridges.Count} bridges, {streets.Gates.Count} gates, "
            + $"{parked} parked cars and {props.Positions.Count} placed models in {Time.GetTicksMsec() - started} ms.");
        if (views.Count > 0)
        {
            Show(views[0]);
        }
    }

    /// <summary>Holds the water and the leaves still, so screenshots are the same on every run.</summary>
    internal static void HoldStill()
    {
        var materials = WorldMaterials.Load();
        foreach (var material in new[] { materials.Water, materials.Foliage }.OfType<ShaderMaterial>())
        {
            material.SetShaderParameter("motion", 0.0f);
        }
    }

    /// <summary>Frames the street camera for a view, and fits the sun's shadows to it.</summary>
    internal void Show(ShotView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        Camera.Frame(view.Target, view.Yaw, view.Pitch, view.Distance);
        FitShadows(view.Distance);
    }

    /// <summary>The camera, for a film to move.</summary>
    internal StreetCamera Camera => GetNode<StreetCamera>("StreetCamera");

    /// <summary>Fits the sun's shadows to how far away the camera looks: the nearer, the sharper.</summary>
    internal void FitShadows(float distance) =>
        GetNode<DirectionalLight3D>("Sun").DirectionalShadowMaxDistance = Math.Max(90, distance * 2.6f);

    /// <summary>
    /// Adds one generated mesh: a surface per (builder, material) pair, skipping empty builders. One node per
    /// lot row or per street layer keeps draw calls few.
    /// </summary>
    internal static void AddMesh(Node3D parent, string name, IEnumerable<(MeshBuilder Builder, Material Material)> surfaces, bool castShadows)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(surfaces);
        var mesh = new ArrayMesh();
        foreach (var (builder, material) in surfaces)
        {
            builder.CommitTo(mesh, material);
        }

        if (mesh.GetSurfaceCount() == 0)
        {
            return;
        }

        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            CastShadow = castShadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    /// <summary>Adds a mesh that covers the map as one mesh per square, so squares out of the picture cost nothing.</summary>
    internal static void AddMeshInSquares(Node3D parent, string name, IEnumerable<(MeshBuilder Builder, Material Material)> surfaces, bool castShadows)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(surfaces);
        var all = new Node3D { Name = name };
        parent.AddChild(all);
        foreach (var square in surfaces.SelectMany(s => s.Builder.InSquares(MeshSquare).Select(q => (q.Key, Surface: (q.Value, s.Material)))).GroupBy(q => q.Key, q => q.Surface))
        {
            AddMesh(all, $"{square.Key.X},{square.Key.Z}", square, castShadows);
        }
    }

    // Quality the look depends on, set here because project.godot belongs to the whole game: smooth edges
    // and soft shadows.
    private void ApplyRenderQuality()
    {
        var viewport = GetViewport();
        viewport.Msaa3D = Viewport.Msaa.Msaa4X;
        // The finest filter only while recording: with the other one, soft shadows on a moving van are grainy.
        RenderingServer.DirectionalSoftShadowFilterSetQuality(
            OS.HasFeature("movie") ? RenderingServer.ShadowQuality.SoftUltra : RenderingServer.ShadowQuality.SoftHigh);
        RenderingServer.DirectionalShadowAtlasSetSize(8192, true);
    }

    private static ShotView Resolve(ShotRule shot, MapSelection selection, IReadOnlyDictionary<string, Vector3> placements)
    {
        var map = selection.Map;
        Vector2 target;
        if (shot.Placement.Length > 0)
        {
            if (!placements.TryGetValue(shot.Placement, out var placed))
            {
                throw new InvalidDataException($"Shot '{shot.Id}': nothing placed as '{shot.Placement}'.");
            }

            return new ShotView(shot.Id, placed, (float)shot.Yaw, (float)shot.Pitch, (float)shot.Distance);
        }

        if (shot.Site.Length > 0)
        {
            var site = map.File.Sites.FirstOrDefault(s => s.Id == shot.Site)
                ?? throw new InvalidDataException($"Shot '{shot.Id}': the map has no site '{shot.Site}'.");
            var lot = selection.Lots.FirstOrDefault(l => l.Lot.Id == site.Lot)
                ?? throw new InvalidDataException($"Shot '{shot.Id}': site '{shot.Site}' has no lot in the built area.");
            target = Polygons.Centre(lot.Polygon);
            if (selection.TryGetSegment(lot.Lot.Faces, out var street))
            {
                // Halfway between the lot's middle and its street, so the picture holds the front and the street.
                var along = street.Line.Project(target);
                target = (target + street.Line.PointAt(along)) / 2;
            }
        }
        else if (shot.Area.Length > 0)
        {
            var area = map.File.Areas.FirstOrDefault(a => a.Id == shot.Area)
                ?? throw new InvalidDataException($"Shot '{shot.Id}': the map has no area '{shot.Area}'.");
            target = Polygons.Centre(Polygons.From(area.Polygon));
        }
        else
        {
            if (!map.TryGetSegment(shot.Segment, out var segment))
            {
                throw new InvalidDataException($"Shot '{shot.Id}': the map has no segment '{shot.Segment}'.");
            }

            target = Polygons.From(map.PoseAt(segment, shot.At).Position);
        }

        return new ShotView(shot.Id, Polygons.To3(target), (float)shot.Yaw, (float)shot.Pitch, (float)shot.Distance);
    }
}
