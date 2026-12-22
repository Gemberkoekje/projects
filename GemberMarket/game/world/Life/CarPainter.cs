using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Props;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Traffic;
using GemberMarket.StreetLife;
using Godot;

namespace GemberMarket.Presentation.World.Life;

/// <summary>
/// Draws the other cars (tools/blender/cars.py): bodies in the colours of the rules, wheels that roll and steer, and
/// the lamps of those that brake or signal.
/// </summary>
internal sealed class CarPainter
{
    // The names in the models.
    private const string Body = "Body";
    private const string Wheel = "Wheel";
    private const string BrakeLights = "BrakeLights";
    private const string Paint = "paint";
    private static readonly string[] Signals = ["SignalLeft", "SignalRight"];

    // A wheel's middle is this far inside the car's side.
    private const float WheelInside = 0.105f;

    // Degrees the body dips per m/s² of braking, at most so many; and how many times a second a signal blinks.
    private const float Dive = 0.45f;
    private const float MostDive = 1.6f;
    private const double Blinks = 1.4;

    private static readonly Basis Turned = new(Vector3.Up, Mathf.Pi);
    private readonly IReadOnlyList<CarRule> rules;
    private readonly List<Kind> kinds = [];

    /// <summary>A painter for the cars of the rules, drawing under <paramref name="parent"/>.</summary>
    /// <exception cref="InvalidDataException">A model lacks a part.</exception>
    public CarPainter(Node3D parent, IReadOnlyList<CarRule> rules, ModelLibrary models)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(models);
        this.rules = rules;
        foreach (var rule in rules)
        {
            var meshes = models.Meshes(rule.Model);
            Mesh Part(string name) => meshes.TryGetValue(name, out var mesh)
                ? mesh
                : throw new InvalidDataException($"Model '{rule.Model}' has no part '{name}'.");
            Crowd Draw(string name, Mesh mesh, bool shadows) => new(parent, $"{rule.Model} {name}", mesh, shadows);
            kinds.Add(new Kind(
                Draw(Body, Painted(Part(Body)), true),
                Draw(Wheel, Part(Wheel), true),
                Draw(BrakeLights, Lit(Part(BrakeLights), new Color(1f, 0.10f, 0.05f), 3.0f), false),
                Signals.Select(s => Draw(s, Lit(Part(s), new Color(1f, 0.45f, 0.05f), 3.2f), false)).ToArray(),
                Part(Wheel).GetAabb().Size.Y / 2,
                rule.Paints.Select(Palette.Parse).ToList()));
        }
    }

    /// <summary>Starts a new frame.</summary>
    public void Clear() => kinds.ForEach(k => k.Each(c => c.Clear()));

    /// <summary>Adds a car.</summary>
    /// <param name="who">The car.</param>
    /// <param name="pose">Where it is.</param>
    /// <param name="time">The moment, for its signals.</param>
    public void Add(Traveller who, TravellerPose pose, double time)
    {
        ArgumentNullException.ThrowIfNull(who);
        var kind = kinds[who.Model];
        var rule = rules[who.Model];
        var forward = new Vector3(pose.Forward.X, 0, pose.Forward.Y);
        var facing = Basis.LookingAt(forward, Vector3.Up, true);
        var at = Polygons.To3(new Vector2(pose.At.X, pose.At.Y), RoadHeight.Carriageway);

        // The body dips on its springs; the wheels stay on the road.
        var dive = Mathf.DegToRad(Math.Clamp(-pose.Acceleration * Dive, -MostDive, MostDive));
        var body = new Transform3D(facing * new Basis(Vector3.Right, dive), at);
        kind.Bodies.Add(body, kind.Paints[(int)(who.Key % (ulong)kind.Paints.Count)]);
        if (pose.Acceleration < -0.45f || pose.Speed < 0.08f)
        {
            kind.Brakes.Add(body, Colors.White);
        }

        if (pose.Signal != 0 && ((time * Blinks) + (who.Key % 97 / 97.0)) % 1 < 0.55)
        {
            kind.Signals[pose.Signal < 0 ? 0 : 1].Add(body, Colors.White);
        }

        var roll = new Basis(Vector3.Right, (float)(pose.Distance / kind.Radius % Mathf.Tau));
        var steer = new Basis(Vector3.Up, -Math.Clamp(MathF.Atan((float)rule.WheelBase * pose.Bend), -0.6f, 0.6f));
        for (var i = 0; i < 4; i++)
        {
            var (left, front) = (i % 2 == 0, i < 2);
            var place = new Vector3((left ? 1 : -1) * ((float)(rule.Width / 2) - WheelInside), kind.Radius, (front ? 1 : -1) * (float)rule.WheelBase / 2);
            var turn = front ? facing * steer * roll : facing * roll;
            kind.Wheels.Add(new Transform3D(left ? turn : turn * Turned, at + (facing * place)), Colors.White);
        }
    }

    /// <summary>Shows everything added since <see cref="Clear"/>.</summary>
    public void Show() => kinds.ForEach(k => k.Each(c => c.Show(4)));

    // The model's paint is white, and takes the colour of each copy.
    private static ArrayMesh Painted(Mesh mesh)
    {
        var own = (ArrayMesh)mesh.Duplicate();
        for (var s = 0; s < own.GetSurfaceCount(); s++)
        {
            if (own.SurfaceGetMaterial(s) is StandardMaterial3D { ResourceName: Paint } paint)
            {
                var coloured = (StandardMaterial3D)paint.Duplicate();
                coloured.VertexColorUseAsAlbedo = true;
                coloured.VertexColorIsSrgb = true;
                own.SurfaceSetMaterial(s, coloured);
            }
        }

        return own;
    }

    private static ArrayMesh Lit(Mesh mesh, Color colour, float energy)
    {
        var own = (ArrayMesh)mesh.Duplicate();
        var material = new StandardMaterial3D { AlbedoColor = colour, EmissionEnabled = true, Emission = colour, EmissionEnergyMultiplier = energy };
        for (var s = 0; s < own.GetSurfaceCount(); s++)
        {
            own.SurfaceSetMaterial(s, material);
        }

        return own;
    }

    private sealed record Kind(Crowd Bodies, Crowd Wheels, Crowd Brakes, Crowd[] Signals, float Radius, List<Color> Paints)
    {
        public void Each(Action<Crowd> act)
        {
            act(Bodies);
            act(Wheels);
            act(Brakes);
            act(Signals[0]);
            act(Signals[1]);
        }
    }
}
