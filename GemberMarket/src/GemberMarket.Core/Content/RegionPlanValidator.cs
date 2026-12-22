using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>
/// The checks on the region round a map, each problem located by JSON path: ids that don't clash with the map's, roads
/// that join, every place and plot within reach of the map, and nothing planned on top of the map that is in play.
/// </summary>
internal sealed class RegionPlanValidator
{
    private const int MaximumLanes = 4;
    private readonly RegionPlanFile plan;
    private readonly RoadMap map;
    private readonly string file;
    private readonly List<ContentProblem> problems = [];
    private readonly Dictionary<string, MapPoint> nodes = new(StringComparer.Ordinal);

    private RegionPlanValidator(RegionPlanFile plan, RoadMap map, string file)
    {
        this.plan = plan;
        this.map = map;
        this.file = file;
    }

    /// <summary>Every problem in the plan.</summary>
    public static List<ContentProblem> Validate(RegionPlanFile plan, RoadMap map, string file)
    {
        var validator = new RegionPlanValidator(plan, map, file);
        validator.Run();
        return validator.problems;
    }

    private void Run()
    {
        if (!string.Equals(plan.Id, Path.GetFileNameWithoutExtension(file), StringComparison.Ordinal))
        {
            Error("$.id", $"id '{plan.Id}' doesn't match the file name");
        }

        if (!string.Equals(plan.Map, map.File.Id, StringComparison.Ordinal))
        {
            Error("$.map", $"the plan is for map '{plan.Map}', not '{map.File.Id}'");
        }

        CheckFrame();
        CheckIds();
        CheckRoads();
        CheckShapes();
        CheckHeights();
        if (problems.Count == 0)
        {
            CheckReach();
        }
    }

    private void CheckFrame()
    {
        if (plan.Max.X <= plan.Min.X || plan.Max.Y <= plan.Min.Y)
        {
            Error("$.max", "the region has no size");
        }
        else if (map.File.Nodes.Any(n => n.X < plan.Min.X || n.X > plan.Max.X || n.Y < plan.Min.Y || n.Y > plan.Max.Y))
        {
            Error("$.min", $"map '{map.File.Id}' lies partly outside the region");
        }
    }

    private void CheckIds()
    {
        foreach (var node in map.File.Nodes)
        {
            nodes[node.Id] = new MapPoint(node.X, node.Y);
        }

        for (var i = 0; i < plan.Nodes.Count; i++)
        {
            var node = plan.Nodes[i];
            CheckId(node.Id, $"$.nodes[{i}].id");
            if (!nodes.TryAdd(node.Id, new MapPoint(node.X, node.Y)))
            {
                Error($"$.nodes[{i}].id", $"id '{node.Id}' is used twice, in the plan or on the map");
            }
        }

        CheckUnique(plan.Roads.Select(r => r.Id), "roads", map.File.Segments.Select(s => s.Id));
        CheckUnique(plan.Places.Select(p => p.Id), "places", []);
        CheckUnique(plan.Sites.Select(s => s.Id), "sites", map.File.Sites.Select(s => s.Id));
        CheckUnique(plan.Plots.Select(p => p.Id), "plots", []);
        CheckUnique(plan.Water.Select(w => w.Id), "water", []);
        CheckUnique(plan.Railways.Select(r => r.Id), "railways", []);
        CheckUnique(plan.Ferries.Select(f => f.Id), "ferries", []);
    }

    private void CheckUnique(IEnumerable<string> ids, string name, IEnumerable<string> onMap)
    {
        var seen = new HashSet<string>(onMap, StringComparer.Ordinal);
        var i = 0;
        foreach (var id in ids)
        {
            var path = $"$.{name}[{i++}].id";
            CheckId(id, path);
            if (!seen.Add(id))
            {
                Error(path, $"id '{id}' is used twice, in the plan or on the map");
            }
        }
    }

    private void CheckRoads()
    {
        for (var i = 0; i < plan.Roads.Count; i++)
        {
            var road = plan.Roads[i];
            var path = $"$.roads[{i}]";
            CheckNode(road.From, $"{path}.from");
            CheckNode(road.To, $"{path}.to");
            if (string.Equals(road.From, road.To, StringComparison.Ordinal))
            {
                Error($"{path}.to", "a road can't start and end at the same node");
            }

            if (road.RoadType == RoadType.None)
            {
                Error($"{path}.roadType", "road type is not set");
            }

            if (road.LanesPerDirection is < 1 or > MaximumLanes)
            {
                Error($"{path}.lanesPerDirection", $"lanes per direction must be 1 to {MaximumLanes}");
            }

            if (road.SpeedLimit < 0)
            {
                Error($"{path}.speedLimit", "a speed limit is not negative");
            }
        }

        for (var i = 0; i < plan.Ferries.Count; i++)
        {
            CheckNode(plan.Ferries[i].From, $"$.ferries[{i}].from");
            CheckNode(plan.Ferries[i].To, $"$.ferries[{i}].to");
            CheckLine(plan.Ferries[i].Line, $"$.ferries[{i}].line");
        }

        for (var i = 0; i < plan.Railways.Count; i++)
        {
            CheckLine(plan.Railways[i].Line, $"$.railways[{i}].line");
        }
    }

    private void CheckShapes()
    {
        CheckAll(plan.Land, "$.land", CheckPolygon);
        CheckAll(plan.Beaches, "$.beaches", CheckLine);
        CheckAll(plan.Runways, "$.runways", CheckLine);
        for (var i = 0; i < plan.Water.Count; i++)
        {
            CheckPolygon(plan.Water[i].Polygon, $"$.water[{i}].polygon");
        }

        for (var i = 0; i < plan.Places.Count; i++)
        {
            var place = plan.Places[i];
            var path = $"$.places[{i}]";
            if (place.Kind == PlannedPlaceKind.None)
            {
                Error($"{path}.kind", "kind is not set");
            }

            CheckNode(place.Node, $"{path}.node");
            if (place.Outlines.Count == 0)
            {
                Error($"{path}.outlines", "a place needs an outline");
            }

            CheckAll(place.Outlines, $"{path}.outlines", CheckNewGround);
            if (place.Core.Count > 0)
            {
                CheckNewGround(place.Core, $"{path}.core");
            }
        }

        for (var i = 0; i < plan.Sites.Count; i++)
        {
            if (plan.Sites[i].Kind == PlannedSiteKind.None)
            {
                Error($"$.sites[{i}].kind", "kind is not set");
            }

            CheckNewGround(plan.Sites[i].Polygon, $"$.sites[{i}].polygon");
        }

        for (var i = 0; i < plan.Plots.Count; i++)
        {
            CheckNode(plan.Plots[i].Node, $"$.plots[{i}].node");
            CheckNewGround(plan.Plots[i].Polygon, $"$.plots[{i}].polygon");
        }
    }

    private void CheckHeights()
    {
        var heights = plan.Heights;
        if (heights.Step <= 0)
        {
            Error("$.heights.step", "the step between heights must be more than zero");
        }

        if (heights.Rows.Count == 0 || heights.Rows[0].Count == 0)
        {
            Error("$.heights.rows", "there are no heights");
            return;
        }

        for (var i = 1; i < heights.Rows.Count; i++)
        {
            if (heights.Rows[i].Count != heights.Rows[0].Count)
            {
                Error($"$.heights.rows[{i}]", $"the row has {heights.Rows[i].Count} heights, the first has {heights.Rows[0].Count}");
            }
        }
    }

    // Every place and plot can be reached from the map over planned roads and ferries, the map's own roads being joined.
    private void CheckReach()
    {
        var neighbours = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var (from, to) in plan.Roads.Select(r => (r.From, r.To)).Concat(plan.Ferries.Select(f => (f.From, f.To))))
        {
            Of(from).Add(to);
            Of(to).Add(from);
        }

        var reached = new HashSet<string>(map.File.Nodes.Select(n => n.Id), StringComparer.Ordinal);
        var queue = new Queue<string>(reached);
        while (queue.Count > 0)
        {
            foreach (var next in Of(queue.Dequeue()).Where(reached.Add))
            {
                queue.Enqueue(next);
            }
        }

        for (var i = 0; i < plan.Nodes.Count; i++)
        {
            if (!reached.Contains(plan.Nodes[i].Id))
            {
                Error($"$.nodes[{i}]", $"node '{plan.Nodes[i].Id}' can't be reached from map '{map.File.Id}'");
            }
        }

        List<string> Of(string node)
        {
            if (!neighbours.TryGetValue(node, out var list))
            {
                neighbours[node] = list = [];
            }

            return list;
        }
    }

    // A planned area: a proper polygon that leaves the map in play alone.
    private void CheckNewGround(IReadOnlyList<MapPoint> polygon, string path)
    {
        CheckPolygon(polygon, path);
        if (polygon.Any(InPlay))
        {
            Error(path, $"the area lies on map '{map.File.Id}', which is in play");
        }
    }

    private bool InPlay(MapPoint p) =>
        p.X > map.File.Nodes.Min(n => n.X) && p.X < map.File.Nodes.Max(n => n.X)
        && p.Y > map.File.Nodes.Min(n => n.Y) && p.Y < map.File.Nodes.Max(n => n.Y);

    private void CheckPolygon(IReadOnlyList<MapPoint> polygon, string path)
    {
        if (polygon.Count < 3)
        {
            Error(path, "a polygon needs at least three points");
        }
    }

    private void CheckLine(IReadOnlyList<MapPoint> line, string path)
    {
        if (line.Count < 2)
        {
            Error(path, "a line needs at least two points");
        }
    }

    private void CheckId(string id, string path)
    {
        if (!ContentReader.IsValidId(id))
        {
            Error(path, $"'{id}' is not a valid id (lowercase letters and digits, parts joined by hyphens)");
        }
    }

    private void CheckNode(string id, string path)
    {
        if (!nodes.ContainsKey(id))
        {
            Error(path, $"no node '{id}' in the plan or on the map");
        }
    }

    private static void CheckAll(IReadOnlyList<IReadOnlyList<MapPoint>> shapes, string path, Action<IReadOnlyList<MapPoint>, string> check)
    {
        for (var i = 0; i < shapes.Count; i++)
        {
            check(shapes[i], $"{path}[{i}]");
        }
    }

    private void Error(string path, string message) =>
        problems.Add(new ContentProblem(ProblemSeverity.Error, file, path, message));
}
