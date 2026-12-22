using System.Threading.Tasks;
using GemberMarket.Core.Map;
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

    /// <summary>The stores' entrances, by lot.</summary>
    public Dictionary<string, StoreEntrance> Entrances { get; } = new(StringComparer.Ordinal);

    /// <summary>The doors through which stores take their goods in at the back, by lot.</summary>
    public Dictionary<string, RollerDoor> BackDoors { get; } = new(StringComparer.Ordinal);

    /// <summary>The backs of those stores, by lot.</summary>
    public Dictionary<string, StoreBackPlan> Backs { get; } = new(StringComparer.Ordinal);

    /// <summary>The yards and gardens behind the houses.</summary>
    public List<Yard> Yards { get; } = [];

    /// <summary>
    /// Builds the lots under <paramref name="parent"/>: the street fronts, the landmarks in place of some of them, and
    /// what fills the blocks behind.
    /// </summary>
    public void Build(Node3D parent, MapSelection map, BuildingRules rules, StreetRules streets, DeliveryRules deliveries, WorldMaterials materials)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(streets);
        ArgumentNullException.ThrowIfNull(deliveries);
        ArgumentNullException.ThrowIfNull(materials);
        // Every lot is built by itself, so they can be built side by side; what they make is taken in map order, so the
        // same map still gives the same town.
        var rows = new LotRow[map.Lots.Count];
        Parallel.For(0, rows.Length, i => rows[i] = BuildRow(map, map.Lots[i], rules, deliveries));

        var plan = new GroundPlan(map, streets);
        var houses = new List<(BuildingPlot Plot, LotKind Kind, bool Dense)>();
        var stores = new List<StoreFrontPlan>();
        for (var i = 0; i < rows.Length; i++)
        {
            var (lot, row) = (map.Lots[i].Lot, rows[i]);
            foreach (var outline in row.Landmarks.Concat(row.Plots.Select(p => p.Footprint)))
            {
                Footprints.Add(outline);
                plan.Take(outline);
            }

            houses.AddRange(row.Plots.Select(p => (p, lot.Kind, map.InOldTown(Polygons.Centre(p.Footprint)))));
            stores.AddRange(row.Stores);
            foreach (var back in row.Backs)
            {
                Backs[back.LotId] = back;
                BackDoors[back.LotId] = StoreBackBuilder.Door(parent, back, materials.Opaque);
            }

            Neighbourhood.AddMesh(parent, $"Lot {lot.Id}", [(row.Opaque, materials.Opaque), (row.Glass, materials.Glass), (row.Leaves, materials.Foliage)], true);
        }

        var courts = new CourtBuilder(plan, rules, (float)streets.Dressing.GardenDepth);
        courts.Build(houses);
        Yards.AddRange(courts.Yards);
        Footprints.AddRange(courts.Footprints);
        for (var i = 0; i < courts.Meshes.Count; i++)
        {
            var (walls, windows, climbers) = courts.Meshes[i];
            Neighbourhood.AddMesh(parent, $"Courts {i + 1}", [(walls, materials.Opaque), (windows, materials.Glass), (climbers, materials.Foliage)], true);
        }

        foreach (var store in stores)
        {
            Entrances[store.LotId] = StoreFrontBuilder.Build(parent, store, models, rules.Brand);
        }
    }

    private static LotRow BuildRow(MapSelection map, SelectedLot lot, BuildingRules rules, DeliveryRules deliveries)
    {
        var row = new LotRow();
        var lotRules = rules.Lots.FirstOrDefault(r => r.Kind == lot.Lot.Kind);
        if (lotRules is null)
        {
            GD.PushWarning($"GemberMarket world: no building rules for lot kind '{lot.Lot.Kind}' (lot '{lot.Lot.Id}'); not built.");
            return row;
        }

        if (map.InBuiltUpArea(Polygons.Centre(lot.Polygon)) && map.Size.Floors.TryGetValue(lot.Lot.Kind, out var floors))
        {
            lotRules = lotRules with { Floors = floors };
        }

        if (!map.Map.TryGetSegment(lot.Lot.Faces, out var faced))
        {
            return row;
        }

        var street = new Polyline(map.Map.CentreLine(faced).ToArray().Select(Polygons.From));
        row.Plots.AddRange(LotSplitter.Split(lot, street, lotRules));
        foreach (var landmark in map.Size.Landmarks.Where(l => l.Lot == lot.Lot.Id))
        {
            row.Landmarks.AddRange(LandmarkBuilder.Build(landmark, row.Plots, rules, row.Opaque, row.Glass, row.Leaves));
        }

        var delivery = deliveries.At(map.Map.Id, lot.Lot.Id);
        foreach (var plot in row.Plots)
        {
            BuildingKit.Build(plot, lotRules, rules, row.Opaque, row.Glass, row.Leaves, row.Stores, delivery, row.Backs);
        }

        return row;
    }

    // What one lot's row of buildings comes to.
    private sealed class LotRow
    {
        public MeshBuilder Opaque { get; } = new();

        public MeshBuilder Glass { get; } = new();

        public MeshBuilder Leaves { get; } = new();

        public List<BuildingPlot> Plots { get; } = [];

        public List<Vector2[]> Landmarks { get; } = [];

        public List<StoreFrontPlan> Stores { get; } = [];

        public List<StoreBackPlan> Backs { get; } = [];
    }
}
