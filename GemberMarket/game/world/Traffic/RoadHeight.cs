using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World.Traffic;

/// <summary>The height of the ground round one stop: the carriageway, up over the kerb, and the pavement behind it.</summary>
internal sealed class RoadHeight
{
    /// <summary>The height vehicles drive at: the roads' surfaces differ by millimetres (<see cref="Layers"/>).</summary>
    public const float Carriageway = 0.046f;

    // A cage or a foot is this far from the kerb when it starts to go up or has come down again.
    private const float Ramp = 0.35f;
    private readonly List<(Polyline Line, float Edge)> roads;
    private readonly float kerbWidth;
    private readonly float kerbHeight;

    /// <summary>The ground within 60 m of a stop.</summary>
    public RoadHeight(MapSelection selection, StreetRules rules, Vector2 stop)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(rules);
        roads = selection.Segments.Where(s => s.Line.DistanceTo(stop) < 60).Select(s => (s.Line, RoadProfile.Of(s.Record, rules).OuterHalf)).ToList();
        kerbWidth = (float)rules.Kerb.Width;
        kerbHeight = (float)rules.Kerb.Height;
    }

    /// <summary>The height at a point of the map.</summary>
    public float At(Vector2 point)
    {
        // How far outside the nearest road's edge the point is; negative on the road.
        var outside = float.MaxValue;
        foreach (var (line, edge) in roads)
        {
            outside = Math.Min(outside, line.DistanceTo(point) - edge);
        }

        return outside < 0
            ? Mathf.Lerp(Carriageway, kerbHeight, Mathf.SmoothStep(-Ramp, 0, outside))
            : Mathf.Lerp(Layers.Pavement, kerbHeight, Mathf.SmoothStep(kerbWidth + Ramp, kerbWidth, outside));
    }
}
