using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>
/// Draws the living street's decorative road users: one MultiMesh per car model, one for the cyclists and one
/// for the people on foot (the delivery driver among them), all with materials/decor.gdshader. Each frame writes
/// the instances' transforms and colours straight into the MultiMeshes' buffers.
/// </summary>
internal sealed class DecorRenderer
{
    // Floats per instance: a 3×4 transform, then the shader's custom data.
    private const int Stride = 16;

    // Heights above the ground: carriageways and pavements are drawn a few centimetres up (Streets/Layers.cs).
    private const float RoadHeight = 0.05f;
    private const float PavementHeight = 0.035f;

    private readonly Batch[] cars;
    private readonly Batch bikes;
    private readonly Batch people;
    private readonly Rect2 bounds;

    /// <summary>Makes the MultiMeshes under <paramref name="parent"/>.</summary>
    public DecorRenderer(Node3D parent, TrafficRules rules, DecorPalette palette, Rect2 bounds)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(palette);
        this.bounds = bounds;
        Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://world/materials/decor.gdshader") };
        palette.Apply(Material);
        var root = new Node3D { Name = "Decor" };
        parent.AddChild(root);
        cars = rules.Models.Select(m => new Batch(root, $"Cars {m.Id}", DecorModels.Car(m), Material, bounds)).ToArray();
        bikes = new Batch(root, "Cyclists", DecorModels.Bicycle(), Material, bounds);
        people = new Batch(root, "Pedestrians", DecorModels.Person(), Material, bounds);
    }

    /// <summary>The shader material every decorative model uses.</summary>
    public ShaderMaterial Material { get; }

    /// <summary>Writes this frame's instances.</summary>
    /// <param name="sim">The cars and cyclists.</param>
    /// <param name="walkers">The people on the pavements.</param>
    /// <param name="extras">More people to draw, such as the delivery driver: where, which way, stride phase and clothes.</param>
    public void Draw(TrafficSim sim, IReadOnlyList<Walker> walkers, IReadOnlyList<(Vector2 Position, Vector2 Facing, float Phase, (int Shirt, int Trousers, int Skin, int Hair) Clothes)> extras)
    {
        ArgumentNullException.ThrowIfNull(sim);
        ArgumentNullException.ThrowIfNull(walkers);
        ArgumentNullException.ThrowIfNull(extras);
        foreach (var batch in cars)
        {
            batch.Begin();
        }

        bikes.Begin();
        people.Begin();
        var edges = sim.Network.Edges;
        foreach (var m in sim.Movers)
        {
            var edge = edges[m.Edge];
            var front = Offset(edge, m.Position, m.Lateral);
            Vector2 back;
            var rear = m.Position - m.Length;
            if (rear >= 0 || m.PreviousEdge < 0)
            {
                back = Offset(edge, Math.Max(0, rear), m.Lateral);
                if (rear < 0)
                {
                    back -= edge.Path.DirectionAt(0) * -rear;
                }
            }
            else
            {
                var previous = edges[m.PreviousEdge];
                back = Offset(previous, previous.Length + rear, m.Lateral);
            }

            var centre = (front + back) / 2;
            var facing = front - back;
            if (facing.LengthSquared() < 1e-6f)
            {
                facing = edge.Path.DirectionAt(m.Position);
            }

            if (!bounds.Grow(30).HasPoint(centre))
            {
                continue;
            }

            if (m.Kind == DecorKind.Car)
            {
                cars[m.Model].Add(centre, facing.Normalized(), RoadHeight, m.Paint, 0, 0, m.Braking ? 1 : 0);
            }
            else
            {
                var (shirt, trousers, skin, hair) = m.Clothes;
                bikes.Add(centre, facing.Normalized(), RoadHeight, m.Paint, shirt + (16 * trousers), skin + (16 * hair), m.Phase);
            }
        }

        foreach (var w in walkers)
        {
            var (shirt, trousers, skin, hair) = w.Clothes;
            people.Add(w.Position, w.Facing, PavementHeight, 0, shirt + (16 * trousers), skin + (16 * hair), w.Phase);
        }

        foreach (var (position, facing, phase, (shirt, trousers, skin, hair)) in extras)
        {
            people.Add(position, facing, PavementHeight, 0, shirt + (16 * trousers), skin + (16 * hair), phase);
        }

        foreach (var batch in cars)
        {
            batch.End();
        }

        bikes.End();
        people.End();
    }

    private static Vector2 Offset(Edge edge, float along, float lateral)
    {
        var point = edge.Path.PointAt(along);
        if (Math.Abs(lateral) < 1e-3f)
        {
            return point;
        }

        var direction = edge.Path.DirectionAt(along);
        return point + (new Vector2(-direction.Y, direction.X) * lateral);
    }

    // One MultiMesh, grown as needed; its buffer rewritten each frame.
    private sealed class Batch
    {
        private readonly MultiMesh multimesh;
        private float[] buffer = [];
        private int count;

        public Batch(Node3D parent, string name, Mesh mesh, Material material, Rect2 bounds)
        {
            multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData = true,
                Mesh = mesh,
                CustomAabb = new Aabb(new Vector3(bounds.Position.X - 40, -1, bounds.Position.Y - 40), new Vector3(bounds.Size.X + 80, 8, bounds.Size.Y + 80)),
            };
            parent.AddChild(new MultiMeshInstance3D
            {
                Name = name,
                Multimesh = multimesh,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });
        }

        public void Begin() => count = 0;

        public void Add(Vector2 position, Vector2 facing, float height, float x, float y, float z, float w)
        {
            if ((count + 1) * Stride > buffer.Length)
            {
                Array.Resize(ref buffer, Math.Max(64, buffer.Length * 2));
            }

            // Model +Z along the facing, +Y up, +X = Y × Z; the buffer holds the basis by rows, then the origin.
            var o = count * Stride;
            var zx = facing.X;
            var zz = facing.Y;
            buffer[o] = zz;
            buffer[o + 1] = 0;
            buffer[o + 2] = zx;
            buffer[o + 3] = position.X;
            buffer[o + 4] = 0;
            buffer[o + 5] = 1;
            buffer[o + 6] = 0;
            buffer[o + 7] = height;
            buffer[o + 8] = -zx;
            buffer[o + 9] = 0;
            buffer[o + 10] = zz;
            buffer[o + 11] = position.Y;
            buffer[o + 12] = x;
            buffer[o + 13] = y;
            buffer[o + 14] = z;
            buffer[o + 15] = w;
            count++;
        }

        public void End()
        {
            var capacity = buffer.Length / Stride;
            if (multimesh.InstanceCount != capacity)
            {
                multimesh.InstanceCount = capacity;
            }

            multimesh.VisibleInstanceCount = count;
            if (capacity > 0)
            {
                RenderingServer.MultimeshSetBuffer(multimesh.GetRid(), buffer);
            }
        }
    }
}
