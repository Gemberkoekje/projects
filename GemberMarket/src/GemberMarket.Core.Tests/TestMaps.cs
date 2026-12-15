using GemberMarket.Core.Content;
using GemberMarket.Core.Map;

namespace GemberMarket.Core.Tests;

/// <summary>Small maps built in code for geometry and feed tests.</summary>
internal static class TestMaps
{
    /// <summary>
    /// a (0,0) to b (30,40) by "bent", 70 m with a bend at (30,0); b to c (30,100) by one-way "down",
    /// 60 m, two lanes; c back to a by "back", straight.
    /// </summary>
    public static MapFile BentFile() => new()
    {
        Id = "test",
        Name = "Test",
        Nodes =
        [
            new MapNode { Id = "a", X = 0, Y = 0 },
            new MapNode { Id = "b", X = 30, Y = 40 },
            new MapNode { Id = "c", X = 30, Y = 100 },
        ],
        Segments =
        [
            new MapSegment { Id = "bent", Name = "Bent", From = "a", To = "b", RoadType = RoadType.CityStreet, Bends = [new MapPoint(30, 0)] },
            new MapSegment { Id = "down", Name = "Down", From = "b", To = "c", RoadType = RoadType.MainRoad, OneWay = true, LanesPerDirection = 2 },
            new MapSegment { Id = "back", Name = "Back", From = "c", To = "a", RoadType = RoadType.CityStreet },
        ],
    };

    public static RoadMap Bent() => MapLoader.Build(BentFile(), "maps/test.json");
}
