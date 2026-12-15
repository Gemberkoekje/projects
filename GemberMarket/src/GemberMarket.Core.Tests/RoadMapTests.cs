using GemberMarket.Core.Content;
using GemberMarket.Core.Map;

namespace GemberMarket.Core.Tests;

/// <summary>The compiled map's geometry: lengths and points along centre lines with bends.</summary>
public sealed class RoadMapTests
{
    [Fact]
    public void TheCentreLineRunsFromTheStartNodeThroughTheBendsToTheEndNode()
    {
        var map = TestMaps.Bent();
        var s = map.SegmentIndexOf("bent");

        var line = map.CentreLine(s).ToArray();

        Assert.Equal([new MapPoint(0, 0), new MapPoint(30, 0), new MapPoint(30, 40)], line);
        Assert.Equal(70, map.SegmentLength(s), 9);
    }

    [Theory]
    [InlineData(0, 0, 0, 1, 0)]
    [InlineData(0.2, 14, 0, 1, 0)]
    [InlineData(0.5, 30, 5, 0, 1)]
    [InlineData(1, 30, 40, 0, 1)]
    [InlineData(-1, 0, 0, 1, 0)]
    [InlineData(2, 30, 40, 0, 1)]
    public void PoseAtFollowsTheBends(double fraction, double x, double y, double dx, double dy)
    {
        var map = TestMaps.Bent();

        var pose = map.PoseAt(map.SegmentIndexOf("bent"), fraction);

        Assert.Equal(x, pose.Position.X, 9);
        Assert.Equal(y, pose.Position.Y, 9);
        Assert.Equal(dx, pose.DirectionX, 9);
        Assert.Equal(dy, pose.DirectionY, 9);
    }

    [Fact]
    public void PoseAtDoesNotAllocate()
    {
        var map = TestMaps.Bent();
        var s = map.SegmentIndexOf("bent");
        map.PoseAt(s, 0.5);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var sum = 0.0;
        for (var i = 0; i <= 1000; i++)
        {
            sum += map.PoseAt(s, i / 1000.0).Position.X;
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.True(sum > 0);
    }

    [Fact]
    public void BuildRejectsAMapWithErrors()
    {
        var map = TestMaps.BentFile() with { Id = "other" };

        var ex = Assert.Throws<ContentLoadException>(() => MapLoader.Build(map, "maps/test.json"));

        Assert.Contains(ex.Problems, p => p.JsonPath == "$.id");
    }
}
