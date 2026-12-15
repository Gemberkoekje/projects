using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// One building's footprint on its lot, seen from the street: the front runs from <see cref="FrontLeft"/> to
/// <see cref="FrontRight"/>, and the facade faces the segment the lot faces.
/// </summary>
internal sealed record BuildingPlot(
    string LotId,
    int Index,
    Vector2 FrontLeft,
    Vector2 FrontRight,
    Vector2 BackRight,
    Vector2 BackLeft,
    bool RowStart,
    bool RowEnd,
    bool Mirrored,
    BuildingStyle Style)
{
    /// <summary>The footprint as a polygon.</summary>
    public Vector2[] Footprint => [FrontLeft, FrontRight, BackRight, BackLeft];

    /// <summary>The front's width.</summary>
    public float Width => FrontLeft.DistanceTo(FrontRight);
}
