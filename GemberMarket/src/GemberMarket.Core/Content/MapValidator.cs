using GemberMarket.Core.Fleet;
using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>The checks on a map file (BUILD_BRIEF §9.3), each problem located by JSON path.</summary>
internal sealed class MapValidator
{
    private const double MinimumPieceLength = 0.01;
    private const double MinimumPolygonArea = 1;
    private const int MaximumLanes = 4;
    private const int MinimumSpeedLimit = 5;
    private const int MaximumSpeedLimit = 130;
    private readonly MapFile map;
    private readonly string file;
    private readonly List<ContentProblem> problems = [];
    private readonly Dictionary<string, MapNode> nodes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MapSegment> segments = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MapLot> lots = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MapSite> sites = new(StringComparer.Ordinal);

    private MapValidator(MapFile map, string file)
    {
        this.map = map;
        this.file = file;
    }

    /// <summary>Every problem in the map.</summary>
    public static List<ContentProblem> Validate(MapFile map, string file)
    {
        var validator = new MapValidator(map, file);
        validator.Run();
        return validator.problems;
    }

    private void Run()
    {
        var expectedId = Path.GetFileNameWithoutExtension(file);
        if (!string.Equals(map.Id, expectedId, StringComparison.Ordinal))
        {
            Error("$.id", $"id '{map.Id}' doesn't match the file name '{expectedId}'");
        }

        if (string.IsNullOrWhiteSpace(map.Name))
        {
            Error("$.name", "name is empty");
        }

        Index(map.Nodes, "nodes", n => n.Id, nodes);
        Index(map.Segments, "segments", s => s.Id, segments);
        Index(map.Lots, "lots", l => l.Id, lots);
        Index(map.Sites, "sites", s => s.Id, sites);
        Index(map.Areas, "areas", a => a.Id, new Dictionary<string, MapArea>(StringComparer.Ordinal));

        if (map.Nodes.Count == 0)
        {
            Error("$.nodes", "a map needs nodes");
        }

        if (map.Segments.Count == 0)
        {
            Error("$.segments", "a map needs segments");
        }

        for (var i = 0; i < map.Segments.Count; i++)
        {
            CheckSegment(map.Segments[i], $"$.segments[{i}]");
        }

        for (var i = 0; i < map.Areas.Count; i++)
        {
            var area = map.Areas[i];
            var path = $"$.areas[{i}]";
            if (area.Kind == AreaKind.None)
            {
                Error($"{path}.kind", "kind is not set");
            }

            CheckPolygon(area.Polygon, $"{path}.polygon");
        }

        for (var i = 0; i < map.Lots.Count; i++)
        {
            CheckLot(map.Lots[i], $"$.lots[{i}]");
        }

        for (var i = 0; i < map.Sites.Count; i++)
        {
            CheckSite(map.Sites[i], $"$.sites[{i}]");
        }

        CheckConnected();
    }

    private void Index<T>(IReadOnlyList<T> items, string name, Func<T, string> id, Dictionary<string, T> index)
    {
        for (var i = 0; i < items.Count; i++)
        {
            var key = id(items[i]);
            if (!ContentReader.IsValidId(key))
            {
                Error($"$.{name}[{i}].id", $"'{key}' is not a valid id (lowercase letters and digits, parts joined by hyphens)");
            }

            if (!index.TryAdd(key, items[i]))
            {
                Error($"$.{name}[{i}].id", $"id '{key}' is used twice");
            }
        }
    }

    private void CheckSegment(MapSegment segment, string path)
    {
        if (string.IsNullOrWhiteSpace(segment.Name))
        {
            Error($"{path}.name", "name is empty");
        }

        var from = Node(segment.From, $"{path}.from");
        var to = Node(segment.To, $"{path}.to");
        if (string.Equals(segment.From, segment.To, StringComparison.Ordinal))
        {
            Error($"{path}.to", "a segment can't start and end at the same node");
        }

        if (segment.RoadType == RoadType.None)
        {
            Error($"{path}.roadType", "road type is not set");
        }

        if (segment.LanesPerDirection < 1 || segment.LanesPerDirection > MaximumLanes)
        {
            Error($"{path}.lanesPerDirection", $"lanes per direction must be 1 to {MaximumLanes}");
        }

        if (segment.SpeedLimit != 0 && (segment.SpeedLimit < MinimumSpeedLimit || segment.SpeedLimit > MaximumSpeedLimit))
        {
            Error($"{path}.speedLimit", $"a speed limit is {MinimumSpeedLimit} to {MaximumSpeedLimit} km/h, or 0 for the road type's");
        }

        if (segment.Access.MaxSize == SizeClass.None)
        {
            Error($"{path}.access.maxSize", "max size is not set");
        }

        if (from is not null && to is not null)
        {
            var line = new List<MapPoint> { new(from.X, from.Y) };
            line.AddRange(segment.Bends);
            line.Add(new MapPoint(to.X, to.Y));
            for (var i = 1; i < line.Count; i++)
            {
                if (line[i - 1].DistanceTo(line[i]) < MinimumPieceLength)
                {
                    Error($"{path}.bends", "two points of the centre line are in the same place");
                    break;
                }
            }
        }
    }

    private void CheckLot(MapLot lot, string path)
    {
        if (lot.Kind == LotKind.None)
        {
            Error($"{path}.kind", "kind is not set");
        }

        if (!segments.ContainsKey(lot.Faces))
        {
            Error($"{path}.faces", $"no segment '{lot.Faces}'");
        }

        CheckPolygon(lot.Polygon, $"{path}.polygon");
        if (lot.Site.Length > 0)
        {
            if (!sites.TryGetValue(lot.Site, out var site))
            {
                Error($"{path}.site", $"no site '{lot.Site}'");
            }
            else if (!string.Equals(site.Lot, lot.Id, StringComparison.Ordinal))
            {
                Error($"{path}.site", $"site '{lot.Site}' stands on lot '{site.Lot}', not this one");
            }
        }
        else if (lot.Kind is LotKind.Store or LotKind.Depot)
        {
            Error($"{path}.site", $"a {lot.Kind} lot needs a site");
        }
    }

    private void CheckSite(MapSite site, string path)
    {
        if (site.Kind == SiteKind.None)
        {
            Error($"{path}.kind", "kind is not set");
        }

        if (string.IsNullOrWhiteSpace(site.Name))
        {
            Error($"{path}.name", "name is empty");
        }

        Node(site.Node, $"{path}.node");
        if (!lots.TryGetValue(site.Lot, out var lot))
        {
            Error($"{path}.lot", $"no lot '{site.Lot}'");
            return;
        }

        if (!string.Equals(lot.Site, site.Id, StringComparison.Ordinal))
        {
            Error($"{path}.lot", $"lot '{lot.Id}' doesn't name this site");
        }

        var expected = site.Kind == SiteKind.Depot ? LotKind.Depot : LotKind.Store;
        if (site.Kind != SiteKind.None && lot.Kind != expected)
        {
            Error($"{path}.lot", $"a {site.Kind} site stands on a {expected} lot, not a {lot.Kind} lot");
        }

        if (segments.TryGetValue(lot.Faces, out var faced)
            && !string.Equals(faced.From, site.Node, StringComparison.Ordinal)
            && !string.Equals(faced.To, site.Node, StringComparison.Ordinal))
        {
            Error($"{path}.node", $"node '{site.Node}' is not an end of segment '{faced.Id}', which the site's lot faces");
        }
    }

    private void CheckPolygon(IReadOnlyList<MapPoint> polygon, string path)
    {
        if (polygon.Count < 3)
        {
            Error(path, "a polygon needs at least three points");
            return;
        }

        var twiceArea = 0.0;
        for (var i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            twiceArea += (a.X * b.Y) - (b.X * a.Y);
        }

        if (Math.Abs(twiceArea) / 2 < MinimumPolygonArea)
        {
            Error(path, "the polygon has no area");
        }
    }

    // Every node must be on a segment, and every node must reach every other along the segments'
    // allowed directions (access rules aside), so no part of the road network is cut off.
    private void CheckConnected()
    {
        var count = map.Nodes.Count;
        if (count == 0 || problems.Any(p => p.Severity == ProblemSeverity.Error))
        {
            return;
        }

        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            index[map.Nodes[i].Id] = i;
        }

        var forward = new List<int>[count];
        var backward = new List<int>[count];
        for (var i = 0; i < count; i++)
        {
            forward[i] = [];
            backward[i] = [];
        }

        foreach (var segment in map.Segments)
        {
            var from = index[segment.From];
            var to = index[segment.To];
            forward[from].Add(to);
            backward[to].Add(from);
            if (!segment.OneWay)
            {
                forward[to].Add(from);
                backward[from].Add(to);
            }
        }

        for (var i = 0; i < count; i++)
        {
            if (forward[i].Count == 0 && backward[i].Count == 0)
            {
                Error($"$.nodes[{i}]", $"node '{map.Nodes[i].Id}' is not on any segment");
            }
        }

        if (problems.Count > 0)
        {
            return;
        }

        var first = map.Nodes[0].Id;
        var reached = Reach(forward);
        var reaching = Reach(backward);
        for (var i = 0; i < count; i++)
        {
            if (!reached[i])
            {
                Error($"$.nodes[{i}]", $"node '{map.Nodes[i].Id}' can't be reached from node '{first}' (check the one-way streets)");
            }
            else if (!reaching[i])
            {
                Error($"$.nodes[{i}]", $"node '{first}' can't be reached from node '{map.Nodes[i].Id}' (check the one-way streets)");
            }
        }
    }

    private static bool[] Reach(List<int>[] edges)
    {
        var seen = new bool[edges.Length];
        var queue = new Queue<int>();
        seen[0] = true;
        queue.Enqueue(0);
        while (queue.Count > 0)
        {
            foreach (var next in edges[queue.Dequeue()])
            {
                if (!seen[next])
                {
                    seen[next] = true;
                    queue.Enqueue(next);
                }
            }
        }

        return seen;
    }

    // The nullable result is the one case with no node: an id that doesn't resolve.
    private MapNode? Node(string id, string path)
    {
        if (nodes.TryGetValue(id, out var node))
        {
            return node;
        }

        Error(path, $"no node '{id}'");
        return null;
    }

    private void Error(string path, string message) =>
        problems.Add(new ContentProblem(ProblemSeverity.Error, file, path, message));
}
