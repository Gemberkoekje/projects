using System.Diagnostics.CodeAnalysis;
using Godot;

namespace GemberMarket.Presentation.World.Props;

/// <summary>
/// The moving parts of the e-van (tools/blender/e_van.py), by node name: its rear doors, hinged at the rear
/// corners, and its wheels. W3 animates them through this.
/// </summary>
internal static class VanRig
{
    /// <summary>The left rear door (the driver's left, the model's +X side); opens with a negative turn about its up axis.</summary>
    public const string LeftDoor = "DoorRearLeft";

    /// <summary>The right rear door; opens with a positive turn about its up axis.</summary>
    public const string RightDoor = "DoorRearRight";

    /// <summary>The tail lift's platform; it lies in place at the height of the hold's floor in the model.</summary>
    public const string TailLift = "TailLift";

    /// <summary>The van's body: the wheels are beside it, so it can lean while they stay on the road.</summary>
    public const string Body = "Body";

    /// <summary>The material of the rear lamps, in the body's mesh.</summary>
    public const string TailLamp = "tail";

    /// <summary>The height of the hold's floor, in metres.</summary>
    public const float HoldFloor = 0.55f;

    /// <summary>How far behind the van's middle the tail lift starts, and how long it is.</summary>
    public const float LiftEdge = 2.58f;

    /// <summary>The tail lift's length.</summary>
    public const float LiftLength = 1.35f;

    // Stowed, the lift lies this far forward, under the body.
    private const float LiftStowed = 1.46f;

    /// <summary>The height of the lift's platform when it is stowed or slides in and out.</summary>
    public const float LiftStowedHeight = 0.27f;

    /// <summary>The wheel radius, in metres, for turning distance into wheel spin.</summary>
    public const float WheelRadius = 0.34f;

    /// <summary>The wheels; each turns about its own X axis, a positive angle rolling the van forwards.</summary>
    public static readonly IReadOnlyList<string> Wheels = ["WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"];

    /// <summary>Whether a model has the e-van's rear doors.</summary>
    public static bool HasRearDoors(Node3D van) => TryPart(van, LeftDoor, out _) && TryPart(van, RightDoor, out _);

    /// <summary>Opens both rear doors to an angle: 0 shut, about 100 standing out behind, 260 folded along the sides.</summary>
    /// <exception cref="InvalidDataException">The model has no rear doors.</exception>
    public static void SetRearDoors(Node3D van, float degrees)
    {
        if (!TryPart(van, LeftDoor, out var left) || !TryPart(van, RightDoor, out var right))
        {
            throw new InvalidDataException($"Model '{van.Name}' has no rear doors ({LeftDoor}, {RightDoor}).");
        }

        var angle = Mathf.DegToRad(degrees);
        left.Rotation = new Vector3(0, -angle, 0);
        right.Rotation = new Vector3(0, angle, 0);
    }

    /// <summary>Puts the tail lift somewhere: slid out from under the van (0 stowed, 1 out) and at a height.</summary>
    public static void SetTailLift(Node3D van, float share, float height)
    {
        if (TryPart(van, TailLift, out var lift))
        {
            lift.Visible = share > 0.001f;
            lift.Position = new Vector3(0, height, -LiftEdge + (LiftStowed * (1 - share)));
        }
    }

    /// <summary>Puts the tail lift away under the van. The model comes with it out, so every van needs this once.</summary>
    public static void StowTailLift(Node3D van) => SetTailLift(van, 0, LiftStowedHeight);

    /// <summary>Turns the front wheels into a bend, to the left for a positive angle, and rolls all four.</summary>
    /// <param name="van">The van.</param>
    /// <param name="radians">How far the wheels have rolled.</param>
    /// <param name="steering">The front wheels' angle, in radians.</param>
    public static void SetWheels(Node3D van, float radians, float steering)
    {
        for (var i = 0; i < Wheels.Count; i++)
        {
            if (TryPart(van, Wheels[i], out var wheel))
            {
                wheel.Rotation = new Vector3(radians, i < 2 ? steering : 0, 0);
            }
        }
    }

    private static bool TryPart(Node3D van, string name, [MaybeNullWhen(false)] out Node3D part)
    {
        ArgumentNullException.ThrowIfNull(van);
        part = van.FindChild(name, true, false) as Node3D;
        return part is not null;
    }
}
