using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// A camera view of the neighbourhood: the point looked at, the camera's turn and pitch in degrees (the
/// canvas's street camera is turned −20° and pitched 46°) and its distance from the point in metres.
/// </summary>
internal sealed record ShotView(string Id, Vector3 Target, float Yaw, float Pitch, float Distance);
