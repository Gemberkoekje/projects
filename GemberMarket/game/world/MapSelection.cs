using System.Diagnostics.CodeAnalysis;
using GemberMarket.Core.Map;
using GemberMarket.Presentation.World.Geometry;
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

    private MapSelection(RoadMap map, Vector2[] core, Vector2[] region)
    {
        Map = map;
        Core = core;
        Region = region;
        degree = new int[map.NodeCount];
        var regionBounds = Polygons.Bounds(region);
        for (var s = 0; s < map.SegmentCount; s++)
        {
            var line = new Polyline(map.CentreLine(s).ToArray().Select(Polygons.From));
            if (!line.Points.Any(p => regionBounds.HasPoint(p) && Polygons.Contains(region, p)))
            {
                continue;
            }

            Segments.Add(new SelectedSegment(s, map.Segment(s), line, map.SegmentFrom(s), map.SegmentTo(s)));
            degree[map.SegmentFrom(s)]++;
            degree[map.SegmentTo(s)]++;
        }

        foreach (var area in map.File.Areas)
        {
            var pieces = Clip(Polygons.From(area.Polygon), region);
            if (pieces.Count == 0)
            {
                continue;
            }

            if (area.Kind == AreaKind.Water)
            {
                Water.AddRange(pieces);
            }
            else
            {
                Areas.Add(new SelectedArea(area, pieces));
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
        QuayEdges = FindQuayEdges(Water);
    }

    /// <summary>The compiled map.</summary>
    public RoadMap Map { get; }

    /// <summary>The chosen area's outline: for Centrum, the moat's outer edge.</summary>
    public Vector2[] Core { get; }

    /// <summary>The core grown by the margin; what lies inside is built.</summary>
    public Vector2[] Region { get; }

    /// <summary>Segments with any part of their centre line inside the region.</summary>
    public List<SelectedSegment> Segments { get; } = [];

    /// <summary>Areas other than water, cut to the region.</summary>
    public List<SelectedArea> Areas { get; } = [];

    /// <summary>Water polygons cut to the region.</summary>
    public List<Vector2[]> Water { get; } = [];

    /// <summary>Lots whose middle is inside the region.</summary>
    public List<SelectedLot> Lots { get; } = [];

    /// <summary>
    /// The water's edges that meet land, each with the water on its left (counter-clockwise rings): every edge
    /// but those two water pieces share where the map cuts a canal at a bridge.
    /// </summary>
    public List<(Vector2 From, Vector2 To)> QuayEdges { get; }

    private List<Rect2> WaterBounds { get; }

    /// <summary>Chooses what to build around an area.</summary>
    /// <param name="map">The compiled map.</param>
    /// <param name="areaId">The area to build, e.g. "centrum".</param>
    /// <param name="margin">How far around it to build, in metres.</param>
    /// <returns>The selection.</returns>
    /// <exception cref="InvalidDataException">The map has no such area.</exception>
    public static MapSelection Create(RoadMap map, string areaId, float margin)
    {
        ArgumentNullException.ThrowIfNull(map);
        var area = map.File.Areas.FirstOrDefault(a => a.Id == areaId)
            ?? throw new InvalidDataException($"Map '{map.Id}' has no area '{areaId}' to build.");
        var core = Polygons.CounterClockwise(Polygons.From(area.Polygon));
        return new MapSelection(map, core, Polygons.CounterClockwise(Polygons.Offset(core, margin)));
    }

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
        for (var i = 0; i < Water.Count; i++)
        {
            if (WaterBounds[i].Grow(limit).HasPoint(point))
            {
                best = Math.Min(best, Polygons.DistanceToOutline(Water[i], point));
            }
        }

        return best;
    }

    /// <summary>A selected segment by its id.</summary>
    public bool TryGetSegment(string id, [MaybeNullWhen(false)] out SelectedSegment segment)
    {
        segment = Segments.Find(s => s.Record.Id == id);
        return segment is not null;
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
