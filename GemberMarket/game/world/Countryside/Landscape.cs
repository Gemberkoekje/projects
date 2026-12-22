using GemberMarket.Core.Content;
using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Streets;
using Godot;

namespace GemberMarket.Presentation.World.Countryside;

/// <summary>
/// How high the land lies and what takes up room on it, for everything that is placed in the country. The land is level
/// but for its low parts (a river's bed between the dikes); the roads are at 0, on banks where the land is lower. Round a
/// town the land is at 0 and only the fields ask.
/// </summary>
internal sealed class Landscape
{
    /// <summary>The width of a motorway's hard shoulder, and of the asphalt on its other side.</summary>
    public const float HardShoulder = 3.2f;

    /// <summary>From the middle of a motorway's carriageway to the middle between the two.</summary>
    public const float ToMedian = 8.8f;

    // The grass beside a road, before its bank goes down.
    private const float Verge = 1.7f;

    /// <summary>How many metres a road's bank goes out for every metre down.</summary>
    public const float RoadSlope = 2.1f;

    /// <summary>How many metres a railway's bank goes out for every metre down.</summary>
    public const float RailSlope = 1.7f;

    /// <summary>Half the width of the top of a railway's bank.</summary>
    public const float RailHalf = 5.4f;

    /// <summary>Half the width of a lane to a farm.</summary>
    public const float TrackHalf = 1.6f;

    private const float Reach = 40;

    private readonly MapSelection map;
    private readonly List<(Vector2[] Outline, Rect2 Bounds, float Level)> low = [];
    private readonly SpatialGrid<(Vector2 A, Vector2 B, float Half)> lines = new(Reach, 24);
    private readonly SpatialGrid<(Vector2[] Outline, float Room)> places = new(Reach, 24);

    /// <summary>The landscape of a selection.</summary>
    /// <param name="map">The selection.</param>
    /// <param name="rules">The street rules.</param>
    /// <param name="country">What the country has; <see cref="CountryRule.None"/> round a town.</param>
    public Landscape(MapSelection map, StreetRules rules, CountryRule country)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(country);
        this.map = map;
        Rule = country;
        Level = (float)country.Land;
        IsCountry = !ReferenceEquals(country, CountryRule.None);
        if (!IsCountry)
        {
            return;
        }

        foreach (var basin in country.Basins)
        {
            var outline = Polygons.CounterClockwise(ToPoints(basin.Outline));
            low.Add((outline, Polygons.Bounds(outline), (float)basin.Level));
        }

        Lowest = Math.Min(Level, low.Select(b => b.Level).DefaultIfEmpty(Level).Min());
        Railways = country.Railways.Select(r => HeightLine.Through(r.Line)).ToList();
        Tracks = country.Tracks.Select(t => Descending(new Polyline(ToPoints(t)))).ToList();
        Ponds = country.Ponds.Select(p => Polygons.CounterClockwise(ToPoints(p))).Select(p => (p, LevelAt(Polygons.Centre(p)))).ToList();
        foreach (var segment in map.Segments.Concat(map.Outlying))
        {
            Take(segment.Line, RoadRoom(segment.Record, RoadProfile.Of(segment.Record, rules)));
        }

        foreach (var (rail, k) in Railways.Select((r, k) => (r, k)))
        {
            for (var at = 0f; at < rail.Length; at += 20)
            {
                var half = RailHalf + (Math.Max(0, rail.HeightAt(at) - Level) * RailSlope);
                var piece = rail.Line.Slice(at, Math.Min(rail.Length, at + 20));
                Take(new Polyline(piece), half);
                RailwayOutlines.AddRange(Outline(piece, half + 3));
            }
        }

        foreach (var track in Tracks)
        {
            Take(track.Line, TrackHalf + 1.5f);
        }

        foreach (var bank in country.Banks)
        {
            Take(new Polyline(ToPoints(bank.Line)), (float)(bank.Half + ((bank.Top - Level) * bank.Slope)));
        }

        foreach (var lot in map.Lots)
        {
            places.Add(Polygons.Bounds(lot.Polygon), (lot.Polygon, 7));
        }

        foreach (var car in map.Areas.Where(a => a.Area.Kind is AreaKind.CarPark or AreaKind.Yard).SelectMany(a => a.Pieces))
        {
            places.Add(Polygons.Bounds(car), (car, 2));
        }

        country.Farms.ToList().ForEach(f => Stand(f.At, 27));
        country.Mills.ToList().ForEach(m => Stand(m.At, 17));
        country.Turbines.ToList().ForEach(t => Stand(t.At, 9));
        country.Lighthouses.ToList().ForEach(l => Stand(l.At, 15));
        foreach (var orchard in country.Orchards)
        {
            var outline = Rectangle(ToPoint(orchard.At), Mathf.DegToRad((float)orchard.Turn), (float)orchard.Width, (float)orchard.Length);
            Orchards.Add(outline);
            places.Add(Polygons.Bounds(outline), (outline, 3));
        }
    }

    /// <summary>What the country has.</summary>
    public CountryRule Rule { get; }

    /// <summary>Whether this is a stretch of country and not a town.</summary>
    public bool IsCountry { get; }

    /// <summary>The height of the land.</summary>
    public float Level { get; }

    /// <summary>The height of the lowest land.</summary>
    public float Lowest { get; }

    /// <summary>The railways, at the height of their rails.</summary>
    public IReadOnlyList<HeightLine> Railways { get; } = [];

    /// <summary>The ground that the railways and their banks take.</summary>
    public List<Vector2[]> RailwayOutlines { get; } = [];

    /// <summary>The lanes, from the height of the road where they start to that of the land.</summary>
    public IReadOnlyList<HeightLine> Tracks { get; } = [];

    /// <summary>The pools, with the height of the land round each.</summary>
    public IReadOnlyList<(Vector2[] Outline, float Level)> Ponds { get; } = [];

    /// <summary>The orchards' outlines.</summary>
    public List<Vector2[]> Orchards { get; } = [];

    /// <summary>The low parts of the land.</summary>
    public IEnumerable<(Vector2[] Outline, float Level)> Basins => low.Select(b => (b.Outline, b.Level));

    /// <summary>Points on the map from the file's pairs of numbers.</summary>
    public static Vector2[] ToPoints(IReadOnlyList<IReadOnlyList<double>> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        return points.Select(ToPoint).ToArray();
    }

    /// <summary>A point on the map from a pair of numbers.</summary>
    public static Vector2 ToPoint(IReadOnlyList<double> point)
    {
        ArgumentNullException.ThrowIfNull(point);
        return new Vector2((float)point[0], (float)point[1]);
    }

    /// <summary>A rectangle round a point, its width along the direction it is turned to.</summary>
    public static Vector2[] Rectangle(Vector2 middle, float turn, float width, float length)
    {
        var u = Vector2.FromAngle(turn) * (width / 2);
        var v = Vector2.FromAngle(turn).Orthogonal() * (-length / 2);
        return Polygons.CounterClockwise([middle - u - v, middle + u - v, middle + u + v, middle - u + v]);
    }

    /// <summary>The ground that a line takes with so much room on either side.</summary>
    public static IEnumerable<Vector2[]> Outline(IReadOnlyList<Vector2> line, float half) =>
        Geometry2D.OffsetPolyline([.. line], half, Geometry2D.PolyJoinType.Miter, Geometry2D.PolyEndType.Butt);

    /// <summary>How far the top of a road's bank reaches to the left and to the right of its middle.</summary>
    /// <param name="road">The road.</param>
    /// <param name="profile">Its cross-section.</param>
    public static (float Left, float Right) Crest(MapSegment road, RoadProfile profile)
    {
        ArgumentNullException.ThrowIfNull(road);
        var side = profile.OuterHalf + Verge;
        return IsMotorway(road) ? (ToMedian, side + HardShoulder) : (side, side);
    }

    /// <summary>Whether a road is one carriageway of a motorway.</summary>
    public static bool IsMotorway(MapSegment road)
    {
        ArgumentNullException.ThrowIfNull(road);
        return road.RoadType == RoadType.Motorway && road.OneWay;
    }

    /// <summary>How far from its middle a road with its bank needs the ground.</summary>
    /// <param name="road">The road.</param>
    /// <param name="profile">Its cross-section.</param>
    public float RoadRoom(MapSegment road, RoadProfile profile)
    {
        var (left, right) = Crest(road, profile);
        return Math.Max(profile.PavementHalf, Math.Max(left, right)) + 2 + (-Level * RoadSlope);
    }

    /// <summary>The height of the land at a point, without the banks on it.</summary>
    public float LevelAt(Vector2 at)
    {
        foreach (var (outline, bounds, level) in low)
        {
            if (bounds.HasPoint(at) && Polygons.Contains(outline, at))
            {
                return level;
            }
        }

        return Level;
    }

    /// <summary>Whether a point is on open land: off the roads, railways, banks, lanes, houses and water by so many metres.</summary>
    /// <param name="at">The point.</param>
    /// <param name="clearance">How many metres; at most 12.</param>
    public bool IsOpen(Vector2 at, float clearance)
    {
        foreach (var (a, b, half) in lines.Near(at, Reach))
        {
            if (Polygons.DistanceToSegment(at, a, b) < half + clearance)
            {
                return false;
            }
        }

        foreach (var (outline, room) in places.Near(at, Reach))
        {
            if (Polygons.Contains(outline, at) || Polygons.DistanceToOutline(outline, at) < room + clearance)
            {
                return false;
            }
        }

        return !map.InWater(at)
            && map.DistanceToWater(at, clearance + 3) >= clearance + 3
            && !Ponds.Any(p => Polygons.Contains(p.Outline, at) || Polygons.DistanceToOutline(p.Outline, at) < clearance + 1);
    }

    // A lane leaves its road at the road's height and is down at the land's after a few dozen metres.
    private HeightLine Descending(Polyline line)
    {
        const float flat = 9;
        var ramp = Math.Max(1, -Level * 11);
        return new HeightLine(line, at => Level * Mathf.SmoothStep(flat, flat + ramp, at));
    }

    private void Take(Polyline line, float half)
    {
        for (var i = 0; i + 1 < line.Points.Count; i++)
        {
            var (a, b) = (line.Points[i], line.Points[i + 1]);
            lines.Add(Polygons.Bounds([a, b]).Grow(half), (a, b, half));
        }
    }

    private void Stand(IReadOnlyList<double> at, float room)
    {
        var middle = ToPoint(at);
        var outline = Rectangle(middle, 0, 1, 1);
        places.Add(Polygons.Bounds(outline), (outline, room));
    }
}
