using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>A point of a drive before its corners are rounded.</summary>
/// <param name="At">Where it is on the map.</param>
/// <param name="Mark">How far along the drive it is as the feed counts, in metres along the segments' centre lines.</param>
/// <param name="Rounding">How many metres before and after it a sharp corner is rounded.</param>
internal readonly record struct DrivePoint(Vector2 At, double Mark, float Rounding);
