using System.Collections.Concurrent;
using System.Text.Json;
using GemberMarket.Core.Content;
using GemberMarket.Core.Map;

namespace GemberMarket.StreetLife.Tests;

/// <summary>The real maps and rules, and the networks made from them; made once, because they are only looked at.</summary>
internal static class Towns
{
    private static readonly Lazy<string> Root = new(FindRoot);
    private static readonly ConcurrentDictionary<string, Lazy<StreetNetwork>> Networks = new();

    public static LifeRules Rules { get; } = Read<LifeRules>("kit", "life.json");

    public static string World => Path.Combine(Root.Value, "game", "world");

    /// <summary>The network of a whole map, with the cross-sections the world draws.</summary>
    public static StreetNetwork Network(string id) => Networks.GetOrAdd(id, _ => new Lazy<StreetNetwork>(() =>
    {
        var map = Map(id);
        return StreetNetwork.Create(map, Enumerable.Range(0, map.SegmentCount), s => Shape(map, s), (_, _) => true);
    })).Value;

    /// <summary>The network of the part of a map within a distance of a point.</summary>
    public static StreetNetwork Network(string id, Vector2 at, float distance)
    {
        var map = Map(id);
        var near = Enumerable.Range(0, map.SegmentCount).Where(s => map.CentreLine(s).ToArray().Any(p => Vector2.Distance(at, new Vector2((float)p.X, (float)p.Y)) < distance));
        return StreetNetwork.Create(map, near, s => Shape(map, s), (_, _) => true);
    }

    /// <summary>The street life of a whole map, with nothing scripted in it.</summary>
    public static TownLife Life(string id, ulong seed) => new(Network(id), Rules, _ => -1, [], seed, 0, new HashSet<ulong>());

    public static RoadMap Map(string id) =>
        MapLoader.Load(new DirectoryContentSource(id == "region" ? Path.Combine(Root.Value, "game", "content") : World), id);

    /// <summary>A segment's cross-section, as RoadProfile in the Godot project works it out.</summary>
    public static StreetShape Shape(RoadMap map, int segment)
    {
        using var streets = JsonDocument.Parse(File.ReadAllText(Path.Combine(World, "kit", "streets.json")));
        using var speeds = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root.Value, "game", "content", "roadTypes.json")));
        var record = map.Segment(segment);
        var type = JsonNamingPolicy.CamelCase.ConvertName(record.RoadType.ToString());
        var road = streets.RootElement.GetProperty("roads").GetProperty(type);
        var laneWidth = road.GetProperty("laneWidth").GetSingle();
        var half = record.LanesPerDirection * (record.OneWay ? 1 : 2) * laneWidth / 2;
        var outer = half + (record.BikeLane ? streets.RootElement.GetProperty("bikeLane").GetProperty("width").GetSingle() : 0);
        var speed = record.SpeedLimit > 0 ? record.SpeedLimit : speeds.RootElement.GetProperty("roadTypes").EnumerateArray().First(r => r.GetProperty("type").GetString() == type).GetProperty("speed").GetSingle();
        return new StreetShape(half, outer, road.GetProperty("halfWidth").GetSingle(), laneWidth, speed, record.RoadType != RoadType.Motorway, true);
    }

    private static T Read<T>(params string[] path) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine([World, .. path])), ContentJson.Options)!;

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GemberMarket.sln")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException($"GemberMarket.sln not found above {AppContext.BaseDirectory}.");
    }
}
