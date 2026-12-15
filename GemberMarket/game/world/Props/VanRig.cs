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

    /// <summary>The wheel radius, in metres, for turning distance into wheel spin.</summary>
    public const float WheelRadius = 0.34f;

    /// <summary>The wheels; each turns about its own X axis, a positive angle rolling the van forwards.</summary>
    public static readonly IReadOnlyList<string> Wheels = ["WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"];

    /// <summary>Whether a model has the e-van's rear doors.</summary>
    public static bool HasRearDoors(Node3D van) => TryPart(van, LeftDoor, out _) && TryPart(van, RightDoor, out _);

    /// <summary>Opens both rear doors to an angle: 0 shut, about 100 standing out behind, 260 folded along the sides.</summary>
    /// <exception cref="InvalidDataException">The model has no rear doors.</exception>
    public static void SetRearDoors(Node3D van, float degrees) => SetRearDoors(van, degrees, degrees);

    /// <summary>Opens the left and right rear doors to their own angles (0 shut, 260 folded along the side).</summary>
    /// <exception cref="InvalidDataException">The model has no rear doors.</exception>
    public static void SetRearDoors(Node3D van, float leftDegrees, float rightDegrees)
    {
        if (!TryPart(van, LeftDoor, out var left) || !TryPart(van, RightDoor, out var right))
        {
            throw new InvalidDataException($"Model '{van.Name}' has no rear doors ({LeftDoor}, {RightDoor}).");
        }

        left.Rotation = new Vector3(0, -Mathf.DegToRad(leftDegrees), 0);
        right.Rotation = new Vector3(0, Mathf.DegToRad(rightDegrees), 0);
    }

    /// <summary>Turns every wheel to an angle about its axle, e.g. the distance driven divided by <see cref="WheelRadius"/>.</summary>
    public static void SetWheelTurn(Node3D van, float radians)
    {
        foreach (var name in Wheels)
        {
            if (TryPart(van, name, out var wheel))
            {
                wheel.Rotation = new Vector3(radians, 0, 0);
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
