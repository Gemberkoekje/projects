using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// A camera view of the neighbourhood: the point looked at, the camera's turn and pitch in degrees (the
/// canvas's street camera is turned −20° and pitched 46°) and its distance from the point in metres; or, for a
/// view of a feed vehicle, the vehicle the living street finds at the view's time of day (in seconds).
/// </summary>
internal sealed record ShotView(string Id, Vector3 Target, float Yaw, float Pitch, float Distance, string Vehicle, double Time);
