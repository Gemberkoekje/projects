using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>Where a vehicle is at one moment and how it moves.</summary>
/// <param name="At">The middle of the vehicle on the map.</param>
/// <param name="Forward">The unit direction it faces.</param>
/// <param name="Distance">How far it has driven, in metres.</param>
/// <param name="Speed">In metres per second; negative in reverse.</param>
/// <param name="Acceleration">Positive forwards, in m/s².</param>
/// <param name="Sideways">Positive in a bend to the left, in m/s².</param>
/// <param name="Steering">The front wheels' angle, positive to the left, in radians.</param>
internal readonly record struct VehiclePose(
    Vector2 At,
    Vector2 Forward,
    double Distance,
    double Speed,
    double Acceleration,
    double Sideways,
    double Steering);
