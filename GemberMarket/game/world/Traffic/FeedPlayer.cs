using GemberMarket.Core.Visual;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Props;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// Shows a scripted feed in the built world (W3): every vehicle drives its route, comes out of the depot's yard, and
/// is unloaded where the feed says. It only looks at the feed, through the frame buffer; nothing here can change it.
/// Any moment can be shown, in any order.
/// </summary>
internal sealed class FeedPlayer
{
    private readonly BuiltWorld world;
    private readonly DeliveryRules rules;
    private readonly List<VehicleActor> vehicles = [];
    private readonly double[] densities;

    /// <summary>Works out the feed's drives and adds its vehicles to the world.</summary>
    /// <param name="world">The built world.</param>
    /// <param name="feed">The feed, for the world's map.</param>
    /// <exception cref="InvalidDataException">The rules lack something the feed or the map needs.</exception>
    public FeedPlayer(BuiltWorld world, ScriptedFeed feed)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(feed);
        this.world = world;
        rules = world.Deliveries;
        Root = new Node3D { Name = "Feed" };
        world.Root.AddChild(Root);
        for (var i = 0; i < feed.Vehicles.Count; i++)
        {
            var info = feed.Vehicles[i];
            if (!rules.Liveries.TryGetValue(info.Livery, out var modelId))
            {
                throw new InvalidDataException($"Feed '{feed.Id}', vehicle '{info.Id}': world/{KitLoader.DeliveriesFile} has no model for livery '{info.Livery}'.");
            }

            var drive = VehicleDrive.Create(feed, feed.Start, feed.End, i, world.Map, world.Kit.Streets, YardTo);
            var actor = new VehicleActor(Root, info.Id, world.Models.Instance(modelId), world.Models.Size(modelId), drive);
            foreach (var (from, to) in drive.Unloading)
            {
                var point = Nearest(info, drive.PoseAt(from));
                if (point.Kind != DeliveryPointKind.FrontDoor)
                {
                    var back = world.Backs[point.Lot];
                    drive.BackInto((from, to), back.VanAt, back.VanFacing);
                }

                actor.Add(Unload(info, point.Point, drive.PoseAt(from), from, to));
            }

            vehicles.Add(actor);
        }

        foreach (var model in world.StandIns)
        {
            model.Visible = false;
        }

        // As busy as each road gets while the feed plays.
        var frame = feed.CreateBuffer();
        densities = new double[frame.Segments.Length];
        for (var time = feed.Start; time <= feed.End; time += 10)
        {
            feed.Fill(frame, time);
            for (var s = 0; s < densities.Length; s++)
            {
                densities[s] = Math.Max(densities[s], frame.Segments[s].Density);
            }
        }
    }

    /// <summary>The node that holds the feed's vehicles and people.</summary>
    public Node3D Root { get; }

    /// <summary>The vehicles, in the feed's order.</summary>
    public IReadOnlyList<VehicleActor> Vehicles => vehicles;

    /// <summary>When the first vehicle sets off, in the feed's seconds.</summary>
    public double Start => vehicles.Min(v => v.Drive.Start);

    /// <summary>When the last one is done.</summary>
    public double End => vehicles.Max(v => v.Drive.End);

    /// <summary>How full a segment is, 0 to 1; negative where the feed doesn't say.</summary>
    /// <param name="segment">The segment's index.</param>
    /// <returns>The density.</returns>
    public double DensityOf(int segment) => densities[segment] > 0 ? densities[segment] : -1;

    /// <summary>Shows a moment.</summary>
    /// <param name="time">In the feed's seconds.</param>
    public void Show(double time)
    {
        foreach (var vehicle in vehicles)
        {
            vehicle.Show(time);
        }
    }

    /// <summary>Takes the feed out of the world again and puts the stand-ins back.</summary>
    public void Remove()
    {
        foreach (var vehicle in vehicles)
        {
            // Shuts the stores' doors.
            vehicle.Show(vehicle.Drive.Start - 1);
        }

        Root.GetParent()?.RemoveChild(Root);
        Root.QueueFree();
        foreach (var model in world.StandIns)
        {
            model.Visible = true;
        }
    }

    // The nearest delivery point: a stop is only a place on the street, so far.
    private (DeliveryPointKind Kind, string Lot, DeliveryPoint Point) Nearest(VehicleInfo info, VehiclePose pose)
    {
        var points = rules.Stores.Where(s => s.Map == world.Map.Id).Select(s => (s.Kind, s.Lot, Point: Point(s))).OrderBy(p => p.Point.At.DistanceTo(Polygons.To3(pose.At))).ToList();
        return points.Count > 0
            ? points[0]
            : throw new InvalidDataException($"Vehicle '{info.Id}' unloads, but world/{KitLoader.DeliveriesFile} has no delivery point on map '{world.Map.Id}'.");
    }

    private Unloading Unload(VehicleInfo info, DeliveryPoint point, VehiclePose pose, double from, double to)
    {
        var brand = world.Kit.Buildings.Brand;
        var driver = new WalkingFigure($"Driver {info.Id}", Palette.Parse(brand.Orange), new Color(0.20f, 0.24f, 0.30f), Palette.Parse(brand.Green), world.Materials.Opaque);
        var stop = new Unloading(Root, VehicleActor.Place(pose), point, from, to, new RoadHeight(world.Selection, world.Kit.Streets, pose.At).At, driver, world.Models);
        GD.Print($"GemberMarket world: '{info.Id}' takes {stop.Cages} roll cage(s) into a store.");
        return stop;
    }

    private DeliveryPoint Point(DeliveryPointRule rule)
    {
        if (world.Backs.TryGetValue(rule.Lot, out var back))
        {
            var door = world.BackDoors[rule.Lot];
            return new DeliveryPoint(rule.Kind, door.At, door.Outward, door, back.Inside);
        }

        if (!world.Entrances.TryGetValue(rule.Lot, out var entrance))
        {
            throw new InvalidDataException($"world/{KitLoader.DeliveriesFile}: no store is built on lot '{rule.Lot}'.");
        }

        return new DeliveryPoint(rule.Kind, entrance.At, entrance.Outward, entrance, []);
    }

    // The way out of a depot's yard to the segment the depot faces.
    private IReadOnlyList<Vector2> YardTo(string segment)
    {
        foreach (var dock in rules.Docks.Where(d => d.Map == world.Map.Id))
        {
            var lot = world.Map.File.Lots.FirstOrDefault(l => l.Id == dock.Lot)
                ?? throw new InvalidDataException($"world/{KitLoader.DeliveriesFile}: the map has no lot '{dock.Lot}'.");
            if (lot.Faces == segment)
            {
                var place = LotFrame.Of(world.Map, lot);
                return dock.Way.Select(p => place.At((float)p[0], (float)p[1])).ToList();
            }
        }

        return [];
    }
}
