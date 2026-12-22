using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>A store's entrance: where it is, and its two sliding doors.</summary>
internal sealed class StoreEntrance : IStoreDoor
{
    // How far each door slides, most of its width (tools/blender/store_front.py: 1.20 m).
    private const float Slide = 1.12f;
    private readonly Vector3 along;
    private readonly Node3D left;
    private readonly Node3D right;
    private readonly Vector3 leftShut;
    private readonly Vector3 rightShut;

    /// <summary>An entrance with its doors shut.</summary>
    /// <param name="at">The middle of the threshold, at the wall's face.</param>
    /// <param name="along">The direction along the front, to the right as seen from the street.</param>
    /// <param name="outward">The direction out to the street.</param>
    /// <param name="left">The left door.</param>
    /// <param name="right">The right door.</param>
    public StoreEntrance(Vector3 at, Vector3 along, Vector3 outward, Node3D left, Node3D right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        At = at;
        Outward = outward;
        this.along = along;
        this.left = left;
        this.right = right;
        leftShut = left.Position;
        rightShut = right.Position;
    }

    /// <summary>The middle of the threshold, at the wall's face.</summary>
    public Vector3 At { get; }

    /// <summary>The direction out to the street.</summary>
    public Vector3 Outward { get; }

    /// <summary>Slides the doors open: 0 shut, 1 open.</summary>
    public void SetOpen(float share)
    {
        left.Position = leftShut - (along * (Slide * share));
        right.Position = rightShut + (along * (Slide * share));
    }
}
