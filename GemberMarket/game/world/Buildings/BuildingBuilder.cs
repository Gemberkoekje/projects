using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// Builds every selected lot with the kit: one mesh per lot row (a surface for the walls and one for the glass),
/// and the store's lettering as a Label3D.
/// </summary>
internal sealed class BuildingBuilder
{
    /// <summary>The footprints of every building built; furniture keeps off them.</summary>
    public List<Vector2[]> Footprints { get; } = [];

    /// <summary>Builds the lots under <paramref name="parent"/>.</summary>
    public void Build(Node3D parent, MapSelection map, BuildingRules rules, WorldMaterials materials)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(materials);
        var signs = new List<StoreSign>();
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
            foreach (var plot in LotSplitter.Split(lot, street, lotRules))
            {
                BuildingKit.Build(plot, lotRules, rules, opaque, glass, signs);
                Footprints.Add(plot.Footprint);
            }

            Neighbourhood.AddMesh(parent, $"Lot {lot.Lot.Id}", [(opaque, materials.Opaque), (glass, materials.Glass)], true);
        }

        foreach (var sign in signs)
        {
            const float pixel = 0.01f;
            parent.AddChild(new Label3D
            {
                Name = $"Sign {sign.Text}",
                Text = sign.Text,
                PixelSize = pixel,
                FontSize = (int)Math.Round(sign.Height / pixel / 0.72f),
                Modulate = sign.Colour,
                OutlineSize = 0,
                AlphaCut = Label3D.AlphaCutMode.OpaquePrepass,
                Transform = new Transform3D(Basis.LookingAt(-sign.Normal, Vector3.Up), sign.Position),
            });
        }
    }
}
