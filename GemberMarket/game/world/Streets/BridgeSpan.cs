using GemberMarket.Presentation.World.Geometry;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>
/// A bridge, found where a segment's centre line crosses water. It runs straight from <see cref="Start"/> to
/// <see cref="End"/>, landings on the banks included; the water lies between <see cref="WaterFrom"/> and
/// <see cref="WaterTo"/> metres from the start.
/// </summary>
internal sealed record BridgeSpan(SelectedSegment Segment, Vector2 Start, Vector2 End, float WaterFrom, float WaterTo, float HalfWidth, RoadProfile Profile)
{
    /// <summary>The bridge's length.</summary>
    public float Length => Start.DistanceTo(End);

    /// <summary>The bridge's outline on the map, a little wider than the deck.</summary>
    public Vector2[] Footprint(float extra)
    {
        var along = (End - Start).Normalized();
        var side = new Vector2(-along.Y, along.X) * (HalfWidth + extra);
        var a = Start - (along * extra);
        var b = End + (along * extra);
        return [a - side, b - side, b + side, a + side];
    }

    /// <summary>Whether a point lies on the bridge or within <paramref name="extra"/> of it.</summary>
    public bool Covers(Vector2 point, float extra) => Polygons.Contains(Footprint(extra), point);
}
