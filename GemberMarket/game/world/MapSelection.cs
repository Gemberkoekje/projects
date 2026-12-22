using System.Diagnostics.CodeAnalysis;
using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The part of the map the world builds: one area (the Centrum neighbourhood) and everything within a margin
/// around it, chosen by geometry so the map can grow around it (S1 adds the rest of the region). Lists are in
/// the map file's order, so the same map always gives the same town.
/// </summary>
internal sealed class MapSelection
{
    private readonly int[] degree;

    private const float WaterReach = 16;
    private const float QuayReach = 40;
    private readonly bool oldTown;
    private readonly List<(AreaKind Kind, Vector2[] Outline, Rect2 Bounds)> neighbourhoods;
    private readonly SpatialGrid<(Vector2 From, Vector2 To)> quays = new(WaterReach);
    private readonly SpatialGrid<(Vector2 From, Vector2 To)> shores = new(WaterReach);

    private MapSelection(RoadMap map, SizeRule size, bool oldTown, Vector2[] core, Vector2[] region)
    {
        Map = map;
        Size = size;
        this.oldTown = oldTown;
        Core = core;
        Region = region;
        degree = new int[map.NodeCount];
        var regionBounds = Polygons.Bounds(region);
        for (var s = 0; s < map.SegmentCount; s++)
        {
            var line = new Polyline(map.CentreLine(s).ToArray().Select(Polygons.From));
            if (!line.Points.Any(p => regionBounds.HasPoint(p) && Polygons.Contains(region, p)))
            {
                Outlying.Add(new SelectedSegment(s, map.Segment(s), line, map.SegmentFrom(s), map.SegmentTo(s)));
                continue;
            }

            Segments.Add(new SelectedSegment(s, map.Segment(s), line, map.SegmentFrom(s), map.SegmentTo(s)));
            degree[map.SegmentFrom(s)]++;
            degree[map.SegmentTo(s)]++;
        }

        foreach (var area in map.File.Areas)
        {
            var outline = Polygons.From(area.Polygon);
            var pieces = Clip(outline, region);
            if (pieces.Count == 0)
            {
                continue;
            }

            if (area.Kind == AreaKind.Water)
            {
                // Whole, so a river or a canal runs on through the fields.
                Water.Add(outline);
            }
            else
            {
                // A park whole too: its trees shouldn't stop halfway across the grass, nor the coast at the town's edge.
                Areas.Add(new SelectedArea(area, area.Kind is AreaKind.Park or AreaKind.Beach or AreaKind.Dunes ? [outline] : pieces));
            }
        }

        foreach (var lot in map.File.Lots)
        {
            var polygon = Polygons.From(lot.Polygon);
            if (Polygons.Contains(region, Polygons.Centre(polygon)))
            {
                Lots.Add(new SelectedLot(lot, polygon));
            }
        }

        WaterBounds = Water.Select(Polygons.Bounds).ToList();
        neighbourhoods = Areas
            .Where(a => a.Area.Kind is AreaKind.Suburb or AreaKind.Village)
            .SelectMany(a => a.Pieces.Select(p => (a.Area.Kind, p, Polygons.Bounds(p))))
            .ToList();
        // A beach runs down into the water; every other bank is a quay or grass.
        var beaches = Areas.Where(a => a.Area.Kind == AreaKind.Beach).SelectMany(a => a.Pieces).ToList();
        var banks = FindQuayEdges(Water).ToLookup(e => beaches.Any(b => Polygons.DistanceToOutline(b, (e.From + e.To) / 2) < 1.2f));
        QuayEdges = [.. banks[false]];
        ShoreEdges = [.. banks[true]];
        foreach (var (from, to) in QuayEdges)
        {
            quays.Add(Polygons.Bounds([from, to]), (from, to));
        }

        foreach (var ring in Water)
        {
            for (var i = 0; i < ring.Length; i++)
            {
                var edge = (From: ring[i], To: ring[(i + 1) % ring.Length]);
                shores.Add(Polygons.Bounds([edge.From, edge.To]), edge);
            }
        }
    }

    /// <summary>The compiled map.</summary>
    public RoadMap Map { get; }

    /// <summary>The size of place this is.</summary>
    public SizeRule Size { get; }

    /// <summary>Whether this is a stretch of country: the chosen area is then a strip to build round, with no houses in it.</summary>
    public bool IsCountry => Size.Country.Length > 0;

    /// <summary>The chosen area's outline: for Centrum, just outside the Singel and the Walstraat.</summary>
    public Vector2[] Core { get; }

    /// <summary>The core grown by the margin; what lies inside is built.</summary>
    public Vector2[] Region { get; }

    /// <summary>Segments with any part of their centre line inside the region.</summary>
    public List<SelectedSegment> Segments { get; } = [];

    /// <summary>The map's other segments: drawn as bare roads, so a road out of town doesn't stop in a field.</summary>
    public List<SelectedSegment> Outlying { get; } = [];

    /// <summary>Areas other than water, cut to the region; parks whole.</summary>
    public List<SelectedArea> Areas { get; } = [];

    /// <summary>Water polygons that touch the region, whole.</summary>
    public List<Vector2[]> Water { get; } = [];

    /// <summary>Lots whose middle is inside the region.</summary>
    public List<SelectedLot> Lots { get; } = [];

    /// <summary>
    /// The water's edges that meet land, each with the water on its left (counter-clockwise rings): every edge
    /// but those two water pieces share where the map cuts a canal at a bridge, and a beach's (<see cref="ShoreEdges"/>).
    /// </summary>
    public List<(Vector2 From, Vector2 To)> QuayEdges { get; }

    /// <summary>The water's edges where a beach runs down into it, the same way round; not among <see cref="QuayEdges"/>.</summary>
    public List<(Vector2 From, Vector2 To)> ShoreEdges { get; }

    private List<Rect2> WaterBounds { get; }

    /// <summary>Chooses what to build around an area.</summary>
    /// <param name="map">The compiled map.</param>
    /// <param name="size">The size of place: which area to build and how far around it.</param>
    /// <returns>The selection.</returns>
    /// <exception cref="InvalidDataException">The map has no such area.</exception>
    public static MapSelection Create(RoadMap map, SizeRule size)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(size);
        var area = map.File.Areas.FirstOrDefault(a => a.Id == size.Area)
            ?? throw new InvalidDataException($"Map '{map.Id}' has no area '{size.Area}' to build.");
        foreach (var landmark in size.Landmarks.Where(l => map.File.Lots.All(lot => lot.Id != l.Lot)))
        {
            throw new InvalidDataException($"Landmark '{landmark.Id}': map '{map.Id}' has no lot '{landmark.Lot}'.");
        }

        var core = Polygons.CounterClockwise(Polygons.From(area.Polygon));
        return new MapSelection(map, size, area.Kind == AreaKind.OldTown, core, Polygons.CounterClockwise(Polygons.Offset(core, (float)size.Margin)));
    }

    /// <summary>Whether a point is in an old town, whose blocks are paved and built up to the last yard.</summary>
    public bool InOldTown(Vector2 at) => oldTown && Polygons.Contains(Core, at);

    /// <summary>
    /// Whether a point is in the built-up area itself: the chosen area and its suburbs, where the size of place sets
    /// how tall the houses are. The villages round it and the houses along the roads out of town keep the kit's own.
    /// </summary>
    public bool InBuiltUpArea(Vector2 at) => (!IsCountry && Polygons.Contains(Core, at)) || InNeighbourhood(at, 0, AreaKind.Suburb);

    /// <summary>Whether a point is between houses: in the chosen area, a suburb or a village, or within a distance of one.</summary>
    public bool NearHouses(Vector2 at, float distance) =>
        (!IsCountry && Polygons.Contains(Core, at)) || InNeighbourhood(at, distance, AreaKind.Suburb) || InNeighbourhood(at, distance, AreaKind.Village);

    /// <summary>Whether a point is in one of the parks, the part beyond the region included.</summary>
    public bool InPark(Vector2 at) => Areas.Any(a => a.Area.Kind == AreaKind.Park && a.Pieces.Any(p => Polygons.Contains(p, at)));

    /// <summary>
    /// Whether the water's edge at a point is a brick quay: in and round an old town, and where its neighbourhoods
    /// lie on the water. Elsewhere it is a grassy bank.
    /// </summary>
    public bool HasQuay(Vector2 at) =>
        oldTown && Polygons.Contains(Region, at) && (Polygons.DistanceToOutline(Core, at) < Math.Max(QuayReach, Size.FieldClearance) || NearHouses(at, QuayReach));

    /// <summary>How many selected segments meet at a node.</summary>
    public int Degree(int node) => degree[node];

    /// <summary>Whether a point is on water.</summary>
    public bool InWater(Vector2 point)
    {
        for (var i = 0; i < Water.Count; i++)
        {
            if (WaterBounds[i].HasPoint(point) && Polygons.Contains(Water[i], point))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The distance from a point to the nearest water edge, up to <paramref name="limit"/>.</summary>
    public float DistanceToWater(Vector2 point, float limit)
    {
        var best = limit;
        if (limit <= WaterReach)
        {
            foreach (var (from, to) in shores.Near(point, limit))
            {
                best = Math.Min(best, Polygons.DistanceToSegment(point, from, to));
            }

            return best;
        }

        for (var i = 0; i < Water.Count; i++)
        {
            if (WaterBounds[i].Grow(limit).HasPoint(point))
            {
                best = Math.Min(best, Polygons.DistanceToOutline(Water[i], point));
            }
        }

        return best;
    }

    /// <summary>
    /// The distance from a point to the nearest bank, up to <paramref name="limit"/>; unlike
    /// <see cref="DistanceToWater"/> it ignores the edges two pieces of water share.
    /// </summary>
    public float DistanceToWaterEdge(Vector2 point, float limit)
    {
        var best = limit;
        foreach (var (from, to) in limit <= WaterReach ? quays.Near(point, limit) : QuayEdges)
        {
            best = Math.Min(best, Polygons.DistanceToSegment(point, from, to));
        }

        return best;
    }

    /// <summary>A selected segment by its id.</summary>
    public bool TryGetSegment(string id, [MaybeNullWhen(false)] out SelectedSegment segment)
    {
        segment = Segments.Find(s => s.Record.Id == id);
        return segment is not null;
    }

    private bool InNeighbourhood(Vector2 at, float distance, AreaKind kind)
    {
        foreach (var (area, outline, bounds) in neighbourhoods)
        {
            if (area == kind && bounds.Grow(distance).HasPoint(at) && (Polygons.Contains(outline, at) || (distance > 0 && Polygons.DistanceToOutline(outline, at) < distance)))
            {
                return true;
            }
        }

        return false;
    }

    private static List<(Vector2 From, Vector2 To)> FindQuayEdges(List<Vector2[]> water)
    {
        var counts = new Dictionary<(long, long), int>();
        foreach (var ring in water)
        {
            for (var i = 0; i < ring.Length; i++)
            {
                var key = EdgeKey(ring[i], ring[(i + 1) % ring.Length]);
                counts[key] = counts.GetValueOrDefault(key) + 1;
            }
        }

        var edges = new List<(Vector2, Vector2)>();
        foreach (var ring in water.Select(Polygons.CounterClockwise))
        {
            for (var i = 0; i < ring.Length; i++)
            {
                var p = ring[i];
                var q = ring[(i + 1) % ring.Length];
                if (p.DistanceTo(q) >= 0.01f && counts[EdgeKey(p, q)] == 1)
                {
                    edges.Add((p, q));
                }
            }
        }

        return edges;
    }

    // Edges keyed to the nearest 10 cm, either way round.
    private static (long, long) EdgeKey(Vector2 p, Vector2 q)
    {
        static long Key(Vector2 v) => ((long)Math.Round(v.X * 10) << 32) ^ (long)(uint)Math.Round(v.Y * 10);
        var a = Key(p);
        var b = Key(q);
        return a < b ? (a, b) : (b, a);
    }

    private static List<Vector2[]> Clip(Vector2[] polygon, Vector2[] region)
    {
        // Keep pieces wholly inside exactly as drawn, so shared edges between water pieces still match.
        if (polygon.All(p => Polygons.Contains(region, p)))
        {
            return [polygon];
        }

        return Polygons.Intersect(polygon, region);
    }
}
