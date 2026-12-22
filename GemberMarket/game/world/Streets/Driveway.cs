using GemberMarket.Presentation.World.Geometry;
using Godot;

namespace GemberMarket.Presentation.World.Streets;

/// <summary>Where vehicles cross a pavement into a yard or a car park: the kerb is cut there and nothing stands in the way.</summary>
/// <param name="Segment">The street.</param>
/// <param name="Profile">Its cross-section.</param>
/// <param name="Along">How far along the street the driveway's middle is.</param>
/// <param name="Side">Which side of the street: 1 right of its direction, -1 left.</param>
/// <param name="Half">Half its width.</param>
/// <param name="Reach">How far from the street's middle it reaches.</param>
/// <param name="ToCarPark">Whether it leads to a car park and not to a loading bay.</param>
internal sealed record Driveway(SelectedSegment Segment, RoadProfile Profile, float Along, float Side, float Half, float Reach, bool ToCarPark)
{
    // How far a street may be from what it leads to, beyond its pavement.
    private const float Farthest = 8;

    /// <summary>Its outline on the map, from the carriageway's edge inwards.</summary>
    public Vector2[] Outline
    {
        get
        {
            var line = Segment.Line.Slice(Math.Max(0, Along - Half), Math.Min(Segment.Line.Length, Along + Half));
            return [.. Polyline.Offset(line, Side * (Profile.OuterHalf - 0.02f)), .. Polyline.Offset(line, Side * Reach).Reverse()];
        }
    }

    /// <summary>The driveway that leads to a point behind a pavement.</summary>
    /// <param name="map">The selection.</param>
    /// <param name="rules">The street rules.</param>
    /// <param name="at">A point at the edge of what it leads to.</param>
    /// <param name="half">Half its width.</param>
    /// <param name="toCarPark">Whether that is a car park.</param>
    /// <param name="driveway">The driveway.</param>
    /// <returns>False when no street is near enough.</returns>
    public static bool TryFind(MapSelection map, Rules.StreetRules rules, Vector2 at, float half, bool toCarPark, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Driveway driveway)
    {
        ArgumentNullException.ThrowIfNull(map);
        driveway = null!;
        var best = float.MaxValue;
        foreach (var segment in map.Segments)
        {
            var distance = segment.Line.DistanceTo(at);
            var profile = RoadProfile.Of(segment.Record, rules);
            var edge = Math.Max(profile.PavementHalf, profile.OuterHalf);
            if (distance - edge > Farthest || distance >= best)
            {
                continue;
            }

            var along = segment.Line.Project(at);
            if (along < half + 1 || along > segment.Line.Length - half - 1)
            {
                continue;
            }

            best = distance;
            var side = segment.Line.DirectionAt(along).Cross(at - segment.Line.PointAt(along)) > 0 ? 1 : -1;
            driveway = new Driveway(segment, profile, along, side, half, Math.Max(distance, edge) + 0.6f, toCarPark);
        }

        return best < float.MaxValue;
    }
}
