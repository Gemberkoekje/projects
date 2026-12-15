namespace GemberMarket.Core.Visual;

/// <summary>
/// One vehicle in one frame. <c>default</c> is a vehicle that isn't on the map (not yet out, or back
/// inside the depot).
/// </summary>
/// <param name="OnMap">Whether the vehicle is on a segment this frame.</param>
/// <param name="Segment">The segment's index in the <see cref="Map.RoadMap"/>.</param>
/// <param name="Fraction">How far along the segment, 0 at its start node and 1 at its end node, whichever way the vehicle faces.</param>
/// <param name="Reverse">True when the vehicle faces from the segment's end node to its start node.</param>
/// <param name="Lane">0 is the kerb-side lane in the direction the vehicle faces.</param>
/// <param name="Motion">What it's doing.</param>
/// <param name="DoorsOpen">Whether the rear doors are open (unloading).</param>
public readonly record struct VehicleFrame(
    bool OnMap,
    int Segment,
    double Fraction,
    bool Reverse,
    int Lane,
    VehicleMotion Motion,
    bool DoorsOpen);
