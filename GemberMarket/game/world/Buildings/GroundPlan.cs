using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World.Buildings;

/// <summary>
/// What already stands where, so that yards, annexes and back houses only take ground that is still free: not a
/// street, water, a square, a park or anything taken before.
/// </summary>
internal sealed class GroundPlan
{
    private readonly MapSelection map;
    private readonly SpatialGrid<(Polyline Line, float Half, Rect2 Bounds)> streets = new(0);
    private readonly SpatialGrid<(Vector2[] Outline, Rect2 Bounds)> taken = new(0);

    /// <summary>A plan with only the map's streets, squares, parks and water on it.</summary>
    public GroundPlan(MapSelection map, StreetRules rules)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        this.map = map;
        foreach (var segment in map.Segments)
        {
            var half = RoadProfile.Of(segment.Record, rules).PavementHalf + 0.5f;
            var bounds = Polygons.Bounds(segment.Line.Points).Grow(half);
            streets.Add(bounds, (segment.Line, half, bounds));
        }

        foreach (var piece in map.Areas.Where(a => a.Area.Kind is AreaKind.Square or AreaKind.Park or AreaKind.Yard or AreaKind.CarPark or AreaKind.Dunes).SelectMany(a => a.Pieces))
        {
            Take(piece);
        }
    }

    /// <summary>Marks an outline as taken.</summary>
    public void Take(Vector2[] outline)
    {
        ArgumentNullException.ThrowIfNull(outline);
        var bounds = Polygons.Bounds(outline);
        taken.Add(bounds, (outline, bounds));
    }

    /// <summary>
    /// Whether a four-cornered piece of ground is free, tested on a grid of points a little inside its edges, so
    /// that it may share an edge with a neighbour. Corners: near right, near left, far left, far right.
    /// </summary>
    public bool IsFree(Vector2[] quad)
    {
        ArgumentNullException.ThrowIfNull(quad);
        const int steps = 5;
        for (var i = 0; i <= steps; i++)
        {
            var a = 0.04f + (0.92f * i / steps);
            var near = quad[1].Lerp(quad[0], a);
            var far = quad[2].Lerp(quad[3], a);
            for (var j = 0; j <= steps; j++)
            {
                if (!IsFree(near.Lerp(far, 0.04f + (0.94f * j / steps))))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Whether a point is free.</summary>
    public bool IsFree(Vector2 at)
    {
        return !taken.Near(at, 0).Any(t => t.Bounds.HasPoint(at) && Polygons.Contains(t.Outline, at))
            && !streets.Near(at, 0).Any(s => s.Bounds.HasPoint(at) && s.Line.DistanceTo(at) < s.Half)
            && !map.InWater(at)
            && map.DistanceToWater(at, 4) >= 4;
    }
}
