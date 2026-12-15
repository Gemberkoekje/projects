using GemberMarket.Core.Visual;
using GemberMarket.Presentation.World.Props;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// A feed vehicle on screen: its livery's model on its path (<see cref="FeedRoute"/>), wheels turning with the
/// distance driven, brake lights while it slows, queues or stands, hazard lights while it stands at a stop,
/// and its rear doors swinging open for the time the feed has them open (Q49).
/// </summary>
internal sealed class VanView
{
    // Height of the van's wheels' contact patch: the carriageway is drawn a few centimetres up (Streets/Layers.cs).
    private const float Ground = 0.045f;

    private readonly Node3D model;
    private readonly bool doors;
    private readonly List<(MeshInstance3D Mesh, int Surface, Material Lit)> tails = [];
    private readonly List<(MeshInstance3D Mesh, int Surface, Material Lit)> indicators = [];
    private readonly DeliveryRules delivery;
    private readonly double pace;
    private bool braking;
    private bool blinking;

    /// <summary>Makes the vehicle's model under <paramref name="parent"/>.</summary>
    public VanView(Node3D parent, FeedRoute route, Node3D model, DeliveryRules delivery, double pace)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(delivery);
        Route = route;
        this.model = model;
        this.delivery = delivery;
        this.pace = pace;
        Holder = new Node3D { Name = $"Feed {route.Id}", Visible = false };
        Holder.AddChild(model);
        parent.AddChild(Holder);
        doors = VanRig.HasRearDoors(model);
        var size = Bounds(model, Transform3D.Identity);
        Length = Math.Max(1, size.Size.Z);
        Width = Math.Max(1, size.Size.X);
        var brake = Palette.Parse(delivery.BrakeLight);
        var hazard = Palette.Parse(delivery.Hazard);
        foreach (var mesh in model.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>().Where(m => m.Mesh is not null))
        {
            for (var s = 0; s < mesh.Mesh.GetSurfaceCount(); s++)
            {
                var material = mesh.Mesh.SurfaceGetMaterial(s);
                switch (material?.ResourceName)
                {
                    case "tail":
                        tails.Add((mesh, s, Lit(material, brake, 3.0f)));
                        break;
                    case "indicator":
                        indicators.Add((mesh, s, Lit(material, hazard, 2.6f)));
                        break;
                }
            }
        }
    }

    /// <summary>The vehicle's path and schedule.</summary>
    public FeedRoute Route { get; }

    /// <summary>The node that carries the model, placed and turned on the path; the delivery hangs its cages here.</summary>
    public Node3D Holder { get; }

    /// <summary>The model's length, front to back, in metres.</summary>
    public float Length { get; }

    /// <summary>The model's width in metres.</summary>
    public float Width { get; }

    /// <summary>Where the vehicle stands on the map now, and which way it faces.</summary>
    public (Vector2 Position, Vector2 Facing) Pose { get; private set; }

    /// <summary>Places the vehicle for a time of the feed's script, with the feed's frame for it.</summary>
    /// <param name="time">The feed's script time.</param>
    /// <param name="frame">The frame buffer's entry for this vehicle.</param>
    public void Show(double time, VehicleFrame frame)
    {
        Holder.Visible = frame.OnMap;
        if (!frame.OnMap)
        {
            return;
        }

        var distance = Route.DistanceAt(time);
        var lateral = Route.LateralAt(distance);
        var (position, facing) = Route.PoseAt(distance, lateral);

        // Turn the body to the line between its axles' points, so it follows the curve of a junction.
        var half = Length * 0.32f;
        var (front, _) = Route.PoseAt(distance + half, Route.LateralAt(distance + half));
        var (back, _) = Route.PoseAt(distance - half, Route.LateralAt(distance - half));
        if (front.DistanceSquaredTo(back) > 0.01f)
        {
            facing = (front - back).Normalized();
        }

        Pose = (position, facing);
        var forward = new Vector3(facing.X, 0, facing.Y);
        Holder.Transform = new Transform3D(Basis.LookingAt(forward, Vector3.Up, true), new Vector3(position.X, Ground, position.Y));
        VanRig.SetWheelTurn(model, (float)(distance / VanRig.WheelRadius));
        if (doors)
        {
            // The door on the kerb side stands open; the one on the traffic side folds back along the van (Q49).
            // Pulled in to the left, the kerb is on the left; otherwise on the right, as traffic keeps right.
            var open = DoorOpening(time);
            var kerb = (float)delivery.DoorAngle * open;
            var fold = (float)delivery.DoorFold * open;
            var leftOnKerb = lateral < 0;
            VanRig.SetRearDoors(model, leftOnKerb ? kerb : fold, leftOnKerb ? fold : kerb);
        }

        SetBrake(frame.Motion is VehicleMotion.Slowing or VehicleMotion.Queuing or VehicleMotion.Stopped);
        var standing = frame.Motion is VehicleMotion.Stopped or VehicleMotion.Unloading;
        var blink = (time / pace / delivery.Blink) % 1 < 0.5;
        SetHazard(standing && blink);
    }

    // How far open the doors are, 0 to 1: they swing open over a few seconds once the feed opens them, and shut
    // before it closes them.
    private float DoorOpening(double time)
    {
        foreach (var window in DoorWindows())
        {
            if (time < window.Start || time > window.End)
            {
                continue;
            }

            var open = Math.Min((time - window.Start) / delivery.DoorSeconds, (window.End - time) / delivery.DoorSeconds);
            var t = (float)Math.Clamp(open, 0, 1);
            return t * t * (3 - (2 * t));
        }

        return 0;
    }

    /// <summary>The stretches of time the feed has the doors open, back-to-back moves joined.</summary>
    public IEnumerable<(double Start, double End)> DoorWindows()
    {
        var start = -1.0;
        var end = -1.0;
        foreach (var move in Route.Moves)
        {
            if (move.DoorsOpen)
            {
                if (start < 0)
                {
                    start = move.Start;
                }

                end = move.End;
            }
            else if (start >= 0)
            {
                yield return (start, end);
                start = -1;
            }
        }

        if (start >= 0)
        {
            yield return (start, end);
        }
    }

    private void SetBrake(bool on)
    {
        if (on == braking)
        {
            return;
        }

        braking = on;
        foreach (var (mesh, surface, lit) in tails)
        {
            mesh.SetSurfaceOverrideMaterial(surface, on ? lit : null);
        }
    }

    private void SetHazard(bool on)
    {
        if (on == blinking)
        {
            return;
        }

        blinking = on;
        foreach (var (mesh, surface, lit) in indicators)
        {
            mesh.SetSurfaceOverrideMaterial(surface, on ? lit : null);
        }
    }

    private static Material Lit(Material material, Color colour, float energy)
    {
        if (material.Duplicate() is not BaseMaterial3D lit)
        {
            return material;
        }

        lit.AlbedoColor = colour;
        lit.EmissionEnabled = true;
        lit.Emission = colour;
        lit.EmissionEnergyMultiplier = energy;
        return lit;
    }

    // The box round a node's meshes, in the space of its parent.
    private static Aabb Bounds(Node3D node, Transform3D parent)
    {
        var transform = parent * node.Transform;
        var box = new Aabb();
        var any = false;
        if (node is MeshInstance3D mesh && mesh.Mesh is not null)
        {
            box = transform * mesh.Mesh.GetAabb();
            any = true;
        }

        foreach (var child in node.GetChildren().OfType<Node3D>())
        {
            var inner = Bounds(child, transform);
            if (inner.Size.LengthSquared() > 0)
            {
                box = any ? box.Merge(inner) : inner;
                any = true;
            }
        }

        return box;
    }
}
