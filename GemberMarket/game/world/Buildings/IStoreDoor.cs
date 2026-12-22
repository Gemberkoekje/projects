using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>A door of a store through which goods go in.</summary>
internal interface IStoreDoor
{
    /// <summary>The middle of the threshold, at the wall's face.</summary>
    Vector3 At { get; }

    /// <summary>The direction out of the building.</summary>
    Vector3 Outward { get; }

    /// <summary>Opens the door: 0 shut, 1 open.</summary>
    void SetOpen(float share);
}
