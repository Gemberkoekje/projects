using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>The roller door at the back of a store: it rolls up into its box above the doorway.</summary>
internal sealed class RollerDoor : IStoreDoor
{
    // What still hangs out of the box when the door is open.
    private const float Rest = 0.06f;
    private readonly Node3D curtain;

    /// <summary>A door that is shut.</summary>
    /// <param name="at">The middle of the threshold, at the wall's face.</param>
    /// <param name="outward">The direction out of the building.</param>
    /// <param name="curtain">The door itself: a node at the top of the doorway, with the slats hanging down from it.</param>
    public RollerDoor(Vector3 at, Vector3 outward, Node3D curtain)
    {
        ArgumentNullException.ThrowIfNull(curtain);
        At = at;
        Outward = outward;
        this.curtain = curtain;
    }

    /// <inheritdoc/>
    public Vector3 At { get; }

    /// <inheritdoc/>
    public Vector3 Outward { get; }

    /// <inheritdoc/>
    public void SetOpen(float share) => curtain.Scale = new Vector3(1, Mathf.Lerp(1, Rest, share), 1);
}
