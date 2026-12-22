using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Props;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>A vehicle on screen: its model, put where its drive says, with rolling wheels, a body that leans and brake lights.</summary>
internal sealed class VehicleActor
{
    // Degrees of lean per m/s².
    private const float Dive = 0.55f;
    private const float Roll = 0.5f;
    private const float MostLean = 2.2f;

    // As far as the front wheels turn, in radians; the drawn line sometimes asks for more.
    private const float MostSteering = 0.7f;

    // The body turns about this height.
    private const float LeanHeight = 0.4f;

    private static readonly StandardMaterial3D Braking = new()
    {
        ResourceName = "tail-braking",
        AlbedoColor = new Color(1f, 0.16f, 0.10f),
        EmissionEnabled = true,
        Emission = new Color(1f, 0.10f, 0.05f),
        EmissionEnergyMultiplier = 3.2f,
    };

    private readonly Node3D holder;
    private readonly Node3D model;
    private readonly List<(MeshInstance3D Mesh, int Surface)> lamps = [];
    private readonly List<Unloading> unloading = [];
    private bool lit;

    /// <summary>A vehicle with a model of its own, added under <paramref name="parent"/>.</summary>
    public VehicleActor(Node3D parent, string id, Node3D model, Vector3 size, VehicleDrive drive)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(drive);
        Id = id;
        Length = size.Z;
        Width = size.X;
        Drive = drive;
        this.model = model;
        holder = new Node3D { Name = $"Vehicle {id}" };
        holder.AddChild(model);
        parent.AddChild(holder);
        VanRig.StowTailLift(model);
        if (model.FindChild(VanRig.Body, true, false) is MeshInstance3D body)
        {
            for (var s = 0; s < body.Mesh.GetSurfaceCount(); s++)
            {
                if (body.Mesh.SurfaceGetMaterial(s).ResourceName == VanRig.TailLamp)
                {
                    lamps.Add((body, s));
                }
            }
        }
    }

    /// <summary>The vehicle's id in the feed.</summary>
    public string Id { get; }

    /// <summary>Its length in metres.</summary>
    public float Length { get; }

    /// <summary>Its width in metres, the mirrors included.</summary>
    public float Width { get; }

    /// <summary>Where it is unloaded.</summary>
    public IReadOnlyList<Unloading> Stops => unloading;

    /// <summary>How it drives.</summary>
    public VehicleDrive Drive { get; }

    /// <summary>The vehicle's place in the world at a moment, facing +Z.</summary>
    public static Transform3D Place(VehiclePose pose) =>
        new(Basis.LookingAt(Polygons.To3(pose.Forward), Vector3.Up, true), Polygons.To3(pose.At, RoadHeight.Carriageway));

    /// <summary>Adds a stop at which the driver unloads.</summary>
    public void Add(Unloading stop) => unloading.Add(stop);

    /// <summary>Shows the vehicle at a moment, in the feed's seconds; it is out of sight once it has left the map.</summary>
    public void Show(double time)
    {
        holder.Visible = time <= Drive.End;
        var pose = Drive.PoseAt(time);
        holder.Transform = Place(pose);
        VanRig.SetWheels(model, (float)(pose.Distance / VanRig.WheelRadius % Mathf.Tau), Math.Clamp((float)pose.Steering, -MostSteering, MostSteering));
        if (model.FindChild(VanRig.Body, true, false) is Node3D body)
        {
            // A touch of unevenness in the road, by distance, so the same place always gives the same picture.
            var rough = (float)(Math.Clamp(pose.Speed / 8, 0, 1) * 0.16);
            var s = (float)pose.Distance;
            var dive = Math.Clamp((float)-pose.Acceleration * Dive, -MostLean, MostLean) + (rough * MathF.Sin(s * 1.9f) * MathF.Sin(s * 0.63f));
            var roll = Math.Clamp((float)pose.Sideways * Roll, -MostLean, MostLean) + (rough * MathF.Sin((s * 1.3f) + 1) * MathF.Sin(s * 0.41f));
            var lean = Basis.FromEuler(new Vector3(Mathf.DegToRad(dive), 0, Mathf.DegToRad(roll)));
            var about = new Vector3(0, LeanHeight, 0);
            body.Transform = new Transform3D(lean, about - (lean * about));
        }

        Light(pose.Acceleration * Math.Sign(pose.Speed) < -0.35 || (Math.Abs(pose.Speed) < 0.05 && Math.Abs(Drive.PoseAt(time - 2.5).Speed) > 0.05));
        foreach (var stop in unloading)
        {
            stop.Show(time, model);
        }
    }

    private void Light(bool braking)
    {
        if (braking == lit)
        {
            return;
        }

        lit = braking;
        foreach (var (mesh, surface) in lamps)
        {
            mesh.SetSurfaceOverrideMaterial(surface, braking ? Braking : null);
        }
    }
}
