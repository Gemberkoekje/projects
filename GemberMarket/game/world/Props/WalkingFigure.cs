using GemberMarket.Presentation.World.Geometry;
using Godot;

namespace GemberMarket.Presentation.World.Props;

/// <summary>
/// A painted figure that can walk: the same proportions as the ones that stand about the town
/// (<see cref="Streets.DressingMeshes"/>), with legs and arms that swing. 1.75 m tall, looking along +Z.
/// </summary>
internal sealed class WalkingFigure
{
    private const float Hip = 0.86f;
    private const float Shoulder = 1.36f;
    private const float StepLength = 0.72f;
    private static readonly Color Shoes = new(0.10f, 0.10f, 0.11f);
    private static readonly Color Skin = new(0.86f, 0.66f, 0.52f);
    private static readonly Color Hair = new(0.27f, 0.18f, 0.11f);
    private readonly Node3D[] legs;
    private readonly Node3D[] arms;
    private readonly Node3D trunk;

    /// <summary>A figure in a coat and a cap of the given colours, not yet in the tree.</summary>
    public WalkingFigure(string name, Color coat, Color trousers, Color cap, Material material)
    {
        Node = new Node3D { Name = name };
        trunk = Part("Trunk", Trunk(coat, cap), material, Vector3.Zero);
        legs = [Part("LegLeft", Leg(trousers), material, new Vector3(0.09f, Hip, 0)), Part("LegRight", Leg(trousers), material, new Vector3(-0.09f, Hip, 0))];
        arms = [Part("ArmLeft", Arm(coat), material, new Vector3(0.26f, Shoulder, 0)), Part("ArmRight", Arm(coat), material, new Vector3(-0.26f, Shoulder, 0))];
    }

    /// <summary>The figure's node, its origin between the feet.</summary>
    public Node3D Node { get; }

    /// <summary>Puts the limbs where they are in a walk.</summary>
    /// <param name="walked">The distance walked so far, in metres.</param>
    /// <param name="pace">How much of a stride: 0 standing, 1 a full walk.</param>
    /// <param name="reach">How far the arms reach forward: 0 at the sides, 1 on a roll cage's bar.</param>
    public void Pose(float walked, float pace, float reach)
    {
        var swing = MathF.Sin(walked / StepLength * Mathf.Pi) * pace;
        for (var i = 0; i < 2; i++)
        {
            var side = i == 0 ? 1f : -1f;
            legs[i].Rotation = new Vector3(-0.48f * swing * side, 0, 0);
            arms[i].Rotation = new Vector3((0.42f * swing * side * (1 - reach)) - (1.25f * reach), 0, 0);
        }

        trunk.Rotation = new Vector3((0.05f * pace) + (0.09f * reach), 0, 0);
        trunk.Position = new Vector3(0, -0.02f * swing * swing, 0);
    }

    private static MeshBuilder Trunk(Color coat, Color cap)
    {
        var mesh = new MeshBuilder();
        mesh.Box(new Vector3(0, 1.13f, 0), new Vector3(0.21f, 0, 0), new Vector3(0, 0.33f, 0), new Vector3(0, 0, 0.13f), coat, 0.06f);
        mesh.Box(new Vector3(0, 1.60f, 0.01f), new Vector3(0.10f, 0, 0), new Vector3(0, 0.13f, 0), new Vector3(0, 0, 0.11f), Skin, 0.05f);
        mesh.Box(new Vector3(0, 1.64f, -0.04f), new Vector3(0.108f, 0, 0), new Vector3(0, 0.07f, 0), new Vector3(0, 0, 0.10f), Hair, 0.04f);
        mesh.Box(new Vector3(0, 1.72f, 0), new Vector3(0.112f, 0, 0), new Vector3(0, 0.045f, 0), new Vector3(0, 0, 0.12f), cap, 0.03f);
        mesh.Box(new Vector3(0, 1.69f, 0.15f), new Vector3(0.09f, 0, 0), new Vector3(0, 0.01f, 0), new Vector3(0, 0, 0.06f), cap);
        return mesh;
    }

    private static MeshBuilder Leg(Color trousers)
    {
        var mesh = new MeshBuilder();
        mesh.Bar(new Vector3(0, 0.02f, 0), new Vector3(0, 0.05f - Hip, 0), 0.075f, trousers);
        mesh.Box(new Vector3(0, 0.045f - Hip, 0.05f), new Vector3(0.06f, 0, 0), new Vector3(0, 0.045f, 0), new Vector3(0, 0, 0.13f), Shoes);
        return mesh;
    }

    private static MeshBuilder Arm(Color coat)
    {
        var mesh = new MeshBuilder();
        mesh.Bar(new Vector3(0, 0.02f, 0), new Vector3(0, -0.50f, 0), 0.055f, coat);
        mesh.Box(new Vector3(0, -0.54f, 0), new Vector3(0.04f, 0, 0), new Vector3(0, 0.05f, 0), new Vector3(0, 0, 0.04f), Skin);
        return mesh;
    }

    private Node3D Part(string name, MeshBuilder builder, Material material, Vector3 at)
    {
        var part = new Node3D { Name = name, Position = at };
        Neighbourhood.AddMesh(part, "Mesh", [(builder, material)], true);
        Node.AddChild(part);
        return part;
    }
}
