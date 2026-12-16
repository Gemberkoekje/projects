using GemberMarket.Core.Game;
using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Buildings;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Props;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The 3D neighbourhood (W1): builds one area of the map and its surroundings from the kit's rules
/// (game/world/kit/) — ground, water, streets, bridges, gates, buildings with the store fronts, and street
/// furniture — places the models in game/world/placements.json (W2's hero assets and placeholders) under the
/// scene's light and camera, and frames the camera for the named views in game/world/shots.json.
/// </summary>
public partial class Neighbourhood : Node3D
{
    private readonly List<ShotView> views = [];
    private readonly Dictionary<string, SunRule> suns = [];
    private Vector3 sunRotation;
    private Color sunColour;
    private float sunEnergy;

    /// <summary>The id of the area to build: its outline, grown by <see cref="Margin"/>, chooses what is built.</summary>
    [Export]
    public string AreaId { get; set; } = "centrum";

    /// <summary>How far around the area to build, in metres.</summary>
    [Export]
    public float Margin { get; set; } = 120;

    /// <summary>The named views in shots.json, in file order; filled by <see cref="Build"/>.</summary>
    internal IReadOnlyList<ShotView> Views => views;

    /// <summary>Builds the neighbourhood from the map and the kit, replacing anything built before.</summary>
    /// <param name="map">The compiled map, loaded through Core.</param>
    /// <returns>What it built from, for the living street (W3).</returns>
    /// <exception cref="InvalidDataException">The kit or the shot list is invalid, or the map lacks the area.</exception>
    internal WorldParts Build(RoadMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        ApplyRenderQuality();
        var started = Time.GetTicksMsec();
        var kit = KitLoader.Load(new GodotContentSource("res://world/"));
        var selection = MapSelection.Create(map, AreaId, Margin);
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

        var streets = new StreetBuilder(selection, kit.Streets);
        streets.Build(generated, materials);
        var buildings = new BuildingBuilder(models);
        buildings.Build(generated, selection, kit.Buildings, materials);
        // Keep the store's delivery bay clear of trees, so vans can stop there and the front shows.
        var bays = selection.Lots.Where(l => l.Lot.Kind == LotKind.Store).Select(l => Polygons.Offset(l.Polygon, 12)).ToList();
        new FurniturePlacer(selection, kit.Streets, buildings.Footprints, streets.Bridges, streets.Gates, bays).Build(generated, materials);
        var props = new PropPlacer();
        props.Build(generated, map, kit.Placements, kit.Streets, models, materials);

        views.Clear();
        views.AddRange(kit.Shots.Shots.Select(s => Resolve(s, selection, props.Positions, kit.Street.ShotTime)));
        var sun = GetNode<DirectionalLight3D>("Sun");
        (sunRotation, sunColour, sunEnergy) = (sun.RotationDegrees, sun.LightColor, sun.LightEnergy);
        suns.Clear();
        foreach (var shot in kit.Shots.Shots.Where(s => s.Sun.Elevation != 0))
        {
            suns[shot.Id] = shot.Sun;
        }

        GD.Print(
            $"GemberMarket world: built '{AreaId}' with {selection.Segments.Count} segments, {selection.Lots.Count} lots "
            + $"({buildings.Footprints.Count} buildings), {streets.Bridges.Count} bridges, {streets.Gates.Count} gates "
            + $"and {props.Positions.Count} placed models in {Time.GetTicksMsec() - started} ms.");
        if (views.Count > 0)
        {
            Show(views[0]);
        }

        return new WorldParts(kit, selection, models, streets.Bridges, buildings.StoreDoors);
    }

    /// <summary>
    /// Frames the street camera for a view, and fits the sun's shadows to it; a view with its own sun in shots.json
    /// gets that sun, every other view the scene's.
    /// </summary>
    internal void Show(ShotView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        GetNode<StreetCamera>("StreetCamera").Frame(view.Target, view.Yaw, view.Pitch, view.Distance);
        var light = GetNode<DirectionalLight3D>("Sun");
        light.DirectionalShadowMaxDistance = Math.Max(150, view.Distance * 2.6f);
        if (suns.TryGetValue(view.Id, out var sun))
        {
            light.RotationDegrees = new Vector3(-(float)sun.Elevation, (float)sun.Turn, 0);
            light.LightColor = Palette.Parse(sun.Colour);
            light.LightEnergy = (float)sun.Energy;
        }
        else if (sunEnergy > 0)
        {
            (light.RotationDegrees, light.LightColor, light.LightEnergy) = (sunRotation, sunColour, sunEnergy);
        }
    }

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

    // Quality the look depends on, set here because project.godot belongs to the whole game: smooth edges,
    // soft shadow filtering and a round, high-quality depth-of-field blur.
    private void ApplyRenderQuality()
    {
        var viewport = GetViewport();
        viewport.Msaa3D = Viewport.Msaa.Msaa4X;
        RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftHigh);
        RenderingServer.DirectionalShadowAtlasSetSize(4096, true);
        RenderingServer.CameraAttributesSetDofBlurQuality(RenderingServer.DofBlurQuality.High, true);
        RenderingServer.CameraAttributesSetDofBlurBokehShape(RenderingServer.DofBokehShape.Circle);
    }

    private static ShotView Resolve(ShotRule shot, MapSelection selection, IReadOnlyDictionary<string, Vector3> placements, string shotTime)
    {
        var map = selection.Map;
        var time = ClockTime.Parse(shot.Time.Length > 0 ? shot.Time : shotTime).Seconds;
        Vector2 target;
        if (shot.Vehicle.Length > 0)
        {
            // Found where the vehicle is at the shot's time, by the living street.
            return new ShotView(shot.Id, Vector3.Zero, (float)shot.Yaw, (float)shot.Pitch, (float)shot.Distance, shot.Vehicle, time);
        }

        if (shot.Placement.Length > 0)
        {
            if (!placements.TryGetValue(shot.Placement, out var placed))
            {
                throw new InvalidDataException($"Shot '{shot.Id}': nothing placed as '{shot.Placement}'.");
            }

            return new ShotView(shot.Id, placed, (float)shot.Yaw, (float)shot.Pitch, (float)shot.Distance, "", time);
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

        return new ShotView(shot.Id, Polygons.To3(target), (float)shot.Yaw, (float)shot.Pitch, (float)shot.Distance, "", time);
    }
}
