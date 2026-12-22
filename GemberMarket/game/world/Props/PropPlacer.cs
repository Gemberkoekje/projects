using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World.Props;

/// <summary>
/// Puts the models in world/placements.json where they stand still: on a segment, beside its centre line, or on
/// a lot, from its middle; opens the e-van's rear doors and loads the roll cages as asked; paves a lot as a
/// yard. For screenshots; the ones that stand in for a van or its roll cages are hidden while a feed plays
/// (Traffic/). Placements may lie outside the built area (the depot): they stand on the meadow there.
/// </summary>
internal sealed class PropPlacer
{
    private readonly Dictionary<string, Vector3> positions = new(StringComparer.Ordinal);

    private readonly List<Node3D> standIns = [];
    private readonly List<StandingModel> standing = [];

    /// <summary>The models that stand in for what a scripted feed shows; they go out of sight while one plays.</summary>
    public IReadOnlyList<Node3D> StandIns => standIns;

    /// <summary>What stands where, stand-ins included.</summary>
    public IReadOnlyList<StandingModel> Standing => standing;

    /// <summary>Where each placement stands, by its id; filled by <see cref="Build"/>.</summary>
    public IReadOnlyDictionary<string, Vector3> Positions => positions;

    /// <summary>Places every model under <paramref name="parent"/>.</summary>
    /// <exception cref="InvalidDataException">A placement names a segment or lot the map lacks, or asks a model for doors or a load it doesn't have.</exception>
    public void Build(Node3D parent, RoadMap map, PlacementList list, StreetRules streets, ModelLibrary models, WorldMaterials materials)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(streets);
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(materials);
        var props = new Node3D { Name = "Props" };
        parent.AddChild(props);
        var yards = new MeshBuilder();
        foreach (var placement in list.Placements)
        {
            var (position, facing) = placement.Segment.Length > 0
                ? OnSegment(map, streets, placement)
                : OnLot(map, placement, yards);
            var model = models.Instance(placement.Model);
            var holder = new Node3D
            {
                Name = placement.Id,
                Transform = new Transform3D(Basis.LookingAt(facing, Vector3.Up, true), position),
            };
            holder.AddChild(model);
            props.AddChild(holder);
            Rig(placement, model);
            positions[placement.Id] = position;
            var size = models.Size(placement.Model);
            standing.Add(new StandingModel(new Vector2(position.X, position.Z), new Vector2(facing.X, facing.Z).Normalized(), size.Z, size.X, placement.StandIn));
            if (placement.StandIn)
            {
                standIns.Add(holder);
            }
        }

        Neighbourhood.AddMesh(props, "Yards", [(yards, materials.Opaque)], false);
    }

    private static (Vector3 Position, Vector3 Facing) OnSegment(RoadMap map, StreetRules streets, PlacementRule placement)
    {
        if (!map.TryGetSegment(placement.Segment, out var segment))
        {
            throw new InvalidDataException($"Placement '{placement.Id}': the map has no segment '{placement.Segment}'.");
        }

        var pose = map.PoseAt(segment, placement.At);
        var forward = new Vector2((float)pose.DirectionX, (float)pose.DirectionY).Normalized();
        var right = new Vector2(-forward.Y, forward.X);
        var at = Polygons.From(pose.Position) + (right * (float)placement.Offset);

        // On the carriageway or its bike lanes, or up on the pavement beside them.
        var profile = RoadProfile.Of(map.Segment(segment), streets);
        var height = Math.Abs(placement.Offset) <= profile.OuterHalf ? Layers.Marking : Layers.Pavement;
        return (Polygons.To3(at, height), Turned(forward, placement.Turn));
    }

    private static (Vector3 Position, Vector3 Facing) OnLot(RoadMap map, PlacementRule placement, MeshBuilder yards)
    {
        var lot = map.File.Lots.FirstOrDefault(l => l.Id == placement.Lot)
            ?? throw new InvalidDataException($"Placement '{placement.Id}': the map has no lot '{placement.Lot}'.");

        // Out of the lot: from its middle towards the nearest point of its street.
        var frame = LotFrame.Of(map, lot);
        var at = frame.At((float)placement.Along, (float)placement.Offset);
        if (placement.Pave.Length > 0)
        {
            using (yards.On(SurfaceKind.Asphalt))
            {
                yards.Flat(Polygons.From(lot.Polygon), Layers.Yard, Palette.Parse(placement.Pave));
            }
        }

        return (Polygons.To3(at, Layers.Yard), Turned(frame.Outward, placement.Turn));
    }

    // A direction on the map turned clockwise as seen from above (x east, y south), as a direction in the world.
    private static Vector3 Turned(Vector2 forward, double degrees)
    {
        var angle = Mathf.DegToRad((float)degrees);
        var right = new Vector2(-forward.Y, forward.X);
        var turned = (forward * Mathf.Cos(angle)) + (right * Mathf.Sin(angle));
        return new Vector3(turned.X, 0, turned.Y);
    }

    private static void Rig(PlacementRule placement, Node3D model)
    {
        VanRig.StowTailLift(model);
        if (placement.Doors > 0)
        {
            if (!VanRig.HasRearDoors(model))
            {
                throw new InvalidDataException($"Placement '{placement.Id}': model '{placement.Model}' has no rear doors to open.");
            }

            VanRig.SetRearDoors(model, (float)placement.Doors);
        }

        var cage = RollCageRig.IsRollCage(model);
        if (cage && placement.Load == CargoLoad.None)
        {
            throw new InvalidDataException($"Placement '{placement.Id}': a roll cage needs a load (empty, ambient or chilled).");
        }

        if (!cage && placement.Load != CargoLoad.None)
        {
            throw new InvalidDataException($"Placement '{placement.Id}': model '{placement.Model}' is not a roll cage, so it takes no load.");
        }

        if (cage)
        {
            RollCageRig.SetLoad(model, placement.Load);
        }
    }
}
