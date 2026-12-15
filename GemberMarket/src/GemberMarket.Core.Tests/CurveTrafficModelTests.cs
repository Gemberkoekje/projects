using GemberMarket.Core.Causes;
using GemberMarket.Core.Traffic;
using static GemberMarket.Core.Tests.TrafficTestWorld;

namespace GemberMarket.Core.Tests;

/// <summary>The curve model (BUILD_BRIEF §6.3) on the synthetic fork: free flow, curves, incidents, variation and the delay split.</summary>
public sealed class CurveTrafficModelTests
{
    [Fact]
    public void FreeFlowIsLengthOverSpeedWithTheSegmentsSpeedLimitFirst()
    {
        var world = Create(Fork());

        Assert.Equal(3000 / (50 / 3.6), world.Model.FreeFlowSeconds(world.Segment("lead")), 9);
        Assert.Equal(1000 / (50 / 3.6), world.Model.FreeFlowSeconds(world.Segment("detour-1")), 9);
    }

    [Fact]
    public void TheRushHourCurveIsPiecewiseLinearAndASegmentCanOverrideIt()
    {
        var world = Create(Fork());
        var main = world.Segment("main-1");

        Assert.Equal(1, world.Model.RushHourFactor(main, At("06:00")), 9);
        Assert.Equal(1 + ((PeakFactor - 1) / 2), world.Model.RushHourFactor(main, At("07:15")), 9);
        Assert.Equal(PeakFactor, world.Model.RushHourFactor(main, At("08:00")), 9);
        Assert.Equal(1, world.Model.RushHourFactor(main, At("10:00")), 9);
        Assert.Equal(1, world.Model.RushHourFactor(world.Segment("lead"), At("08:00")), 9);
    }

    [Fact]
    public void TheCurveRepeatsEveryDay()
    {
        var world = Create(Fork());
        var main = world.Segment("main-1");

        Assert.Equal(world.Model.RushHourFactor(main, At("08:00")), world.Model.RushHourFactor(main, At("08:00") + 86_400), 9);
    }

    [Fact]
    public void ARoadWithoutSpreadTakesExactlyFreeFlowTimesTheCurve()
    {
        var world = Create(Fork());
        var main = world.Segment("main-1");

        Assert.Equal(world.Model.FreeFlowSeconds(main) * PeakFactor, world.Model.TravelSeconds(main, At("08:00")), 9);
    }

    [Fact]
    public void TheVariationIsTheSameForEveryoneInABlockAndDiffersBetweenBlocks()
    {
        var world = Create(Parallel(r => r with { RoadType = Map.RoadType.OldTown }));
        var road = world.Segment("short");
        var draws = Enumerable.Range(0, 96).Select(block => world.Model.Variation(road, block * 900)).ToList();

        Assert.Equal(world.Model.Variation(road, At("08:00")), world.Model.Variation(road, At("08:14")));
        Assert.True(draws.Distinct().Count() > 90);
        Assert.All(draws, v => Assert.InRange(v, 1 - (0.25 * 0.4), 1 + (0.25 * 2)));
    }

    [Fact]
    public void TheVariationIsSkewedRight()
    {
        var world = Create(Parallel(r => r with { RoadType = Map.RoadType.OldTown }));
        var road = world.Segment("short");
        var draws = Enumerable.Range(0, 96 * 30).Select(block => world.Model.Variation(road, block * 900)).Order().ToList();

        // The median trip is typical; the slow tail is longer than the fast one.
        Assert.InRange(draws[draws.Count / 2], 0.98, 1.02);
        Assert.True(draws[^1] - 1 > 2 * (1 - draws[0]));
    }

    [Fact]
    public void ADifferentSeedGivesDifferentTraffic()
    {
        var map = Parallel(r => r with { RoadType = Map.RoadType.OldTown });
        var a = Create(map, seed: 1);
        var b = Create(map, seed: 2);
        var road = a.Segment("short");

        Assert.NotEqual(a.Model.Variation(road, At("08:00")), b.Model.Variation(road, At("08:00")));
        Assert.Equal(a.Model.Variation(road, At("08:00")), Create(map, seed: 1).Model.Variation(road, At("08:00")));
    }

    [Fact]
    public void AnAccidentSlowsItsSegmentAndItsQueueOnlyWhileItLasts()
    {
        var world = Create(Fork(), (map, content) => [Accident(map, content, "main-2", "10:07", "11:00")]);
        var accident = world.Segment("main-2");
        var queue = world.Segment("main-1");
        var free = world.Model.FreeFlowSeconds(accident);

        Assert.Equal(free, world.Model.TravelSeconds(accident, At("10:06")), 9);
        Assert.Equal(free * 6, world.Model.TravelSeconds(accident, At("10:07")), 9);
        Assert.Equal(world.Model.FreeFlowSeconds(queue) * 3, world.Model.TravelSeconds(queue, At("10:30")), 9);
        Assert.Equal(free, world.Model.TravelSeconds(accident, At("11:00")), 9);
    }

    [Fact]
    public void TheQueueSpillsBackAlongTheSameRoadOnly()
    {
        var world = Create(Fork(), (map, content) => [Accident(map, content, "main-2", "10:07", "11:00")]);
        var incident = world.Model.Incidents[0];

        Assert.True(incident.Affects(world.Segment("main-1")));
        Assert.False(incident.Affects(world.Segment("lead")));
        Assert.False(incident.Affects(world.Segment("detour-3")));
    }

    [Fact]
    public void TheQueueReachesOnlyAsFarAsTheSpillbackDistance()
    {
        var content = TestContent();
        var map = Fork();
        var shortQueue = content with { Balance = content.Balance with { Traffic = content.Balance.Traffic with { SpillbackMetres = 0 } } };

        var incident = Incident.Accident(map, shortQueue.Balance.Traffic, "crash", map.SegmentIndexOf("main-2"), At("10:00"), At("11:00"));

        Assert.False(incident.Affects(map.SegmentIndexOf("main-1")));
    }

    [Fact]
    public void CongestionLevelsComeFromTheCurveAndIncidents()
    {
        var world = Create(Fork(), (map, content) => [Accident(map, content, "main-2", "10:07", "11:00")]);

        Assert.Equal(0, world.Model.CongestionLevel(world.Segment("main-1"), At("06:00")));
        Assert.Equal(3, world.Model.CongestionLevel(world.Segment("main-1"), At("08:00")));
        Assert.Equal(1, world.Model.CongestionLevel(world.Segment("main-1"), At("07:10")));
        Assert.Equal(3, world.Model.CongestionLevel(world.Segment("main-2"), At("10:30")));
    }

    [Theory]
    [InlineData("08:00")]
    [InlineData("10:30")]
    [InlineData("12:00")]
    public void TheDelaySharesAddUpToTheDelay(string time)
    {
        var world = Create(
            Parallel(r => r with { RoadType = Map.RoadType.OldTown, Curve = "peak" }),
            (map, content) => [Incident.Accident(map, content.Balance.Traffic, "crash", map.SegmentIndexOf("short"), At("07:00"), At("11:00"))]);
        var road = world.Segment("short");

        var split = world.Model.SplitDelay(road, At(time));

        Assert.Equal(world.Model.TravelSeconds(road, At(time)) - world.Model.FreeFlowSeconds(road), split.Total, 9);
    }

    [Fact]
    public void TheDelaySplitDoesNotDependOnTheOrderOfIncidents()
    {
        static IReadOnlyList<Incident> Incidents(Map.RoadMap map, Content.TrafficContent content, bool reversed)
        {
            var road = map.SegmentIndexOf("short");
            var traffic = content.Balance.Traffic;
            Incident[] both =
            [
                Incident.Accident(map, traffic, "crash", road, At("07:00"), At("11:00")),
                Incident.Announced(map, traffic, "works", IncidentKind.Roadworks, [road], At("06:00"), At("12:00"), At("06:00")),
            ];
            return reversed ? [.. both.Reverse()] : both;
        }

        var map = Parallel(r => r with { Curve = "peak" });
        var forward = Create(map, (m, c) => Incidents(m, c, false)).Model.SplitDelay(map.SegmentIndexOf("short"), At("08:00"));
        var backward = Create(map, (m, c) => Incidents(m, c, true)).Model.SplitDelay(map.SegmentIndexOf("short"), At("08:00"));

        foreach (var cause in new[] { CauseKind.RushHour, CauseKind.Accident, CauseKind.Roadworks, CauseKind.TripVariation })
        {
            Assert.Equal(forward.SecondsOf(cause), backward.SecondsOf(cause), 9);
        }
    }

    [Fact]
    public void TwoEqualFactorsGetEqualShares()
    {
        // Rush hour 2.4 and roadworks 2.4 on the same free-flow time: neither goes first.
        var content = TestContent();
        content = content with { Balance = content.Balance with { Traffic = content.Balance.Traffic with { RoadworksFactor = PeakFactor } } };
        var map = Parallel(r => r with { Curve = "peak" });
        var road = map.SegmentIndexOf("short");
        var model = new CurveTrafficModel(map, content, 1, [Incident.Announced(map, content.Balance.Traffic, "works", IncidentKind.Roadworks, [road], 0, At("23:00"), 0)]);

        var split = model.SplitDelay(road, At("08:00"));

        Assert.Equal(split.SecondsOf(CauseKind.RushHour), split.SecondsOf(CauseKind.Roadworks), 9);
        Assert.Equal(model.FreeFlowSeconds(road) * ((PeakFactor * PeakFactor) - 1), split.Total, 9);
    }

    [Fact]
    public void SplittingADelayDoesNotAllocate()
    {
        var world = Create(Fork(), (map, content) => [Accident(map, content, "main-2", "07:00", "11:00")]);
        var road = world.Segment("main-2");
        _ = world.Model.SplitDelay(road, At("08:00"));

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            _ = world.Model.SplitDelay(road, At("08:00") + i);
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    private static Incident Accident(Map.RoadMap map, Content.TrafficContent content, string segment, string start, string end) =>
        Incident.Accident(map, content.Balance.Traffic, "crash", map.SegmentIndexOf(segment), At(start), At(end));
}
