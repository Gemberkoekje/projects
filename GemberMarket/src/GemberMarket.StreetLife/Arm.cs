namespace GemberMarket.StreetLife;

/// <summary>One road at a junction, seen from the junction outwards.</summary>
/// <param name="Segment">The map's segment.</param>
/// <param name="AtStart">Whether the segment starts here.</param>
/// <param name="Line">The road's centre line, outwards.</param>
/// <param name="Shape">Its cross-section.</param>
/// <param name="Angle">Its direction in radians, clockwise from east.</param>
/// <param name="Trim">How far from the node the corner with the next roads reaches, in metres.</param>
/// <param name="StopLine">How far from the node vehicles wait before they drive into the junction.</param>
/// <param name="LeaveAt">How far from the node they are out of it again.</param>
/// <param name="CrossingAt">How far from the node people walk over it.</param>
public sealed record Arm(int Segment, bool AtStart, WayLine Line, StreetShape Shape, float Angle, float Trim, float StopLine, float LeaveAt, float CrossingAt)
{
    /// <summary>Whether it has pavements that people walk.</summary>
    public bool Walked => Shape.Walked && Shape.PavementHalf > Shape.OuterHalf + 1.2f;
}
