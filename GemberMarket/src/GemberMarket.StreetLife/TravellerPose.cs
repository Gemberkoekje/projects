namespace GemberMarket.StreetLife;

/// <summary>Where a traveller is at one moment, and how it moves.</summary>
/// <param name="At">Its middle on the map.</param>
/// <param name="Forward">The unit direction it faces.</param>
/// <param name="Distance">How far it has come, in metres.</param>
/// <param name="Speed">In m/s.</param>
/// <param name="Acceleration">In m/s², negative when it brakes.</param>
/// <param name="Bend">How sharply its way bends there, in radians per metre, positive to the right.</param>
/// <param name="Signal">The way it signals: -1 left, 1 right, 0 straight on.</param>
/// <param name="Way">The way it is on.</param>
/// <param name="Along">How far along that way.</param>
public readonly record struct TravellerPose(Vector2 At, Vector2 Forward, double Distance, float Speed, float Acceleration, float Bend, int Signal, Way Way, float Along);
