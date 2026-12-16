using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Props;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// Builds every selected lot with the kit: one mesh per lot row (a surface for the walls and one for the glass),
/// and each store's front from the store-front modules.
/// </summary>
internal sealed class BuildingBuilder
{
    private readonly ModelLibrary models;

    /// <summary>A builder that takes the store front's modules from <paramref name="models"/>.</summary>
    public BuildingBuilder(ModelLibrary models)
    {
        ArgumentNullException.ThrowIfNull(models);
        this.models = models;
    }

    /// <summary>The footprints of every building built; furniture keeps off them.</summary>
    public List<Vector2[]> Footprints { get; } = [];

    /// <summary>The store fronts' doors, filled by <see cref="Build"/>.</summary>
    public List<StoreDoor> StoreDoors { get; } = [];

    /// <summary>Builds the lots under <paramref name="parent"/>.</summary>
    public void Build(Node3D parent, MapSelection map, BuildingRules rules, WorldMaterials materials)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(materials);
        var stores = new List<StoreFrontPlan>();
        foreach (var lot in map.Lots)
        {
            var lotRules = rules.Lots.FirstOrDefault(r => r.Kind == lot.Lot.Kind);
            if (lotRules is null)
            {
                GD.PushWarning($"GemberMarket world: no building rules for lot kind '{lot.Lot.Kind}' (lot '{lot.Lot.Id}'); not built.");
                continue;
            }

            if (!map.Map.TryGetSegment(lot.Lot.Faces, out var faced))
            {
                continue;
            }

            var street = new Polyline(map.Map.CentreLine(faced).ToArray().Select(Polygons.From));
            var opaque = new MeshBuilder();
            var glass = new MeshBuilder();
            foreach (var plot in LotSplitter.Split(lot, street, lotRules, rules.Finishes))
            {
                BuildingKit.Build(plot, lotRules, rules, opaque, glass, stores);
                Footprints.Add(plot.Footprint);
            }

            Neighbourhood.AddMesh(parent, $"Lot {lot.Lot.Id}", [(opaque, materials.Opaque), (glass, materials.Glass)], true);
        }

        foreach (var store in stores)
        {
            StoreDoors.Add(StoreFrontBuilder.Build(parent, store, models, rules.Brand));
        }
    }
}
