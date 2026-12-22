using Godot;

namespace GemberMarket.Presentation.World.Life;

/// <summary>
/// One mesh drawn many times, at other places every frame. The places go to the graphics card in one piece, so a
/// thousand moving people cost a handful of draw calls.
/// </summary>
internal sealed class Crowd
{
    // A place is three rows of a transform and a colour.
    private const int Numbers = 16;
    private readonly MultiMesh copies;
    private readonly MultiMeshInstance3D node;
    private float[] buffer = new float[64 * Numbers];
    private int count;
    private Vector3 low;
    private Vector3 high;

    /// <summary>A crowd of nobody yet, under <paramref name="parent"/>.</summary>
    public Crowd(Node3D parent, string name, Mesh mesh, bool castShadows)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(mesh);
        copies = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = mesh,
            InstanceCount = buffer.Length / Numbers,
            VisibleInstanceCount = 0,
        };
        node = new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = copies,
            CastShadow = castShadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        parent.AddChild(node);
    }

    /// <summary>Starts a new frame: nobody is there.</summary>
    public void Clear()
    {
        count = 0;
        low = Vector3.Inf;
        high = -Vector3.Inf;
    }

    /// <summary>Adds one copy.</summary>
    public void Add(Transform3D place, Color colour)
    {
        if ((count + 1) * Numbers > buffer.Length)
        {
            Array.Resize(ref buffer, buffer.Length * 2);
        }

        var to = buffer.AsSpan(count * Numbers, Numbers);
        var (x, y, z, at) = (place.Basis.X, place.Basis.Y, place.Basis.Z, place.Origin);
        (to[0], to[1], to[2], to[3]) = (x.X, y.X, z.X, at.X);
        (to[4], to[5], to[6], to[7]) = (x.Y, y.Y, z.Y, at.Y);
        (to[8], to[9], to[10], to[11]) = (x.Z, y.Z, z.Z, at.Z);
        (to[12], to[13], to[14], to[15]) = (colour.R, colour.G, colour.B, colour.A);
        low = low.Min(at);
        high = high.Max(at);
        count++;
    }

    /// <summary>Shows everybody added since <see cref="Clear"/>.</summary>
    /// <param name="reach">How far a copy reaches from its place, in metres.</param>
    public void Show(float reach)
    {
        node.Visible = count > 0;
        if (count == 0)
        {
            return;
        }

        if (copies.InstanceCount * Numbers != buffer.Length)
        {
            copies.InstanceCount = buffer.Length / Numbers;
        }

        copies.Buffer = buffer;
        copies.VisibleInstanceCount = count;

        // Without this Godot would work out the bounds from the buffer, every frame.
        node.CustomAabb = new Aabb(low, high - low).Grow(reach);
    }
}
