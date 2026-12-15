namespace GemberMarket.Core.Map;

/// <summary>A place on a segment's centre line and the way the centre line runs there.</summary>
/// <param name="Position">The point on the centre line, in metres.</param>
/// <param name="DirectionX">The centre line's unit direction, east part, from the segment's start towards its end.</param>
/// <param name="DirectionY">The centre line's unit direction, south part.</param>
public readonly record struct MapPose(MapPoint Position, double DirectionX, double DirectionY);
