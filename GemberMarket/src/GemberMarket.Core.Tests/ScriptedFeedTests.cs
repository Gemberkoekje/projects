using GemberMarket.Core.Content;
using GemberMarket.Core.Game;
using GemberMarket.Core.Map;
using GemberMarket.Core.Visual;

namespace GemberMarket.Core.Tests;

/// <summary>The scripted feed fills the frame buffer from a script of moves (BUILD_BRIEF §5.7).</summary>
public sealed class ScriptedFeedTests
{
    private const string File = "feeds/test-feed.json";
    private static readonly int Eight = ClockTime.Parse("08:00").Seconds;

    [Fact]
    public void AVehicleIsOnTheMapFromItsFirstMoveToTheEndOfItsLast()
    {
        var (feed, buffer) = Fill(Script(Delivery()), Eight - 1);
        Assert.False(buffer.Vehicles[0].OnMap);

        feed.Fill(buffer, Eight + 46);
        Assert.True(buffer.Vehicles[0].OnMap);

        feed.Fill(buffer, Eight + 46.5);
        Assert.False(buffer.Vehicles[0].OnMap);
    }

    /// <summary>The feeds the 3D world plays: on the game's own map, and on those of the places and the country on the tour (Q66).</summary>
    public static TheoryData<string, string> WorldFeeds => new()
    {
        { "centrum-morning", "region" },
        { "centrum-delivery", "region" },
        { "noordijk-delivery", "noordijk" },
        { "outlet-delivery", "outlet" },
        { "zeeduin-delivery", "zeeduin" },
        { "gembermond-delivery", "gembermond" },
        { "hogedijk-delivery", "hogedijk" },
        { "city-delivery", "city" },
        { "old-river-drive", "old-river" },
        { "wood-drive", "wood" },
        { "motorway-drive", "motorway" },
        { "bulb-fields-drive", "bulb-fields" },
        { "dunes-drive", "dunes" },
        { "level-crossing-drive", "level-crossing" },
        { "big-river-drive", "big-river" },
    };

    /// <summary>Every feed fits its map, so a change to the map can't quietly strand it.</summary>
    /// <param name="id">The feed.</param>
    /// <param name="on">Its map.</param>
    [Theory]
    [MemberData(nameof(WorldFeeds))]
    public void TheWorldsOwnFeedsFitTheirMaps(string id, string on)
    {
        var map = LoadMap(on);

        var feed = FeedLoader.Load(new DirectoryContentSource(RepoPaths.GameWorld), id, map);

        Assert.NotEmpty(feed.Vehicles);
        Assert.True(feed.End > feed.Start);
    }

    /// <summary>Nothing in the 3D world drives faster than the road's own speed, or else its road type's (Q73).</summary>
    /// <param name="id">The feed.</param>
    /// <param name="on">Its map.</param>
    [Theory]
    [MemberData(nameof(WorldFeeds))]
    public void TheWorldsOwnFeedsKeepToTheMaximumSpeeds(string id, string on)
    {
        const double step = 0.25;
        var content = GameContentLoader.Load(new DirectoryContentSource(RepoPaths.GameContent));
        var map = LoadMap(on);
        var feed = FeedLoader.Load(new DirectoryContentSource(RepoPaths.GameWorld), id, map);
        var before = feed.CreateBuffer();
        var after = feed.CreateBuffer();
        for (double time = feed.Start; time + step <= feed.End; time += step)
        {
            feed.Fill(before, time);
            feed.Fill(after, time + step);
            for (var v = 0; v < feed.Vehicles.Count; v++)
            {
                var (from, to) = (before.Vehicles[v], after.Vehicles[v]);
                if (!from.OnMap || !to.OnMap || from.Segment != to.Segment)
                {
                    continue;
                }

                var road = map.Segment(from.Segment);
                var maximum = road.SpeedLimit > 0 ? road.SpeedLimit : content.Traffic.RoadType(road.RoadType).Speed;
                var speed = Math.Abs(to.Fraction - from.Fraction) * map.SegmentLength(from.Segment) / step * 3.6;
                Assert.True(speed <= maximum + 0.1, $"{feed.Vehicles[v].Id} drives {speed:0.0} km/h on {road.Id}, where {maximum} is the maximum (at {time:0} s)");
            }
        }
    }

    private static RoadMap LoadMap(string id) =>
        MapLoader.Load(new DirectoryContentSource(id == "region" ? RepoPaths.GameContent : RepoPaths.GameWorld), id);

    [Fact]
    public void AVehicleMovesAtASteadyPaceWithinAMove()
    {
        var (_, buffer) = Fill(Script(Delivery()), Eight + 5);

        var van = buffer.Vehicles[0];
        Assert.Equal(Segment("bent"), van.Segment);
        Assert.Equal(0.5, van.Fraction, 9);
        Assert.False(van.Reverse);
        Assert.Equal(VehicleMotion.Driving, van.Motion);
    }

    [Fact]
    public void AtTheJoinBetweenTwoMovesTheLaterOneCounts()
    {
        var (_, buffer) = Fill(Script(Delivery()), Eight + 10);

        var van = buffer.Vehicles[0];
        Assert.Equal(Segment("down"), van.Segment);
        Assert.Equal(0, van.Fraction, 9);
        Assert.Equal(1, van.Lane);
    }

    [Fact]
    public void UnloadingStandsStillWithTheDoorsOpen()
    {
        var (_, buffer) = Fill(Script(Delivery()), Eight + 26);

        var van = buffer.Vehicles[0];
        Assert.Equal(VehicleMotion.Unloading, van.Motion);
        Assert.True(van.DoorsOpen);
        Assert.Equal(1, van.Fraction, 9);
    }

    [Fact]
    public void DrivingFromOneToZeroFacesBackwardsAndStandingStillKeepsTheWayItFaced()
    {
        var moves = new[]
        {
            Move("bent", 1, 0, 10),
            Move("bent", 0, 0, 10, VehicleMotion.Stopped),
        };

        var (feed, buffer) = Fill(Script(Vehicle("van", moves)), Eight + 5);
        Assert.True(buffer.Vehicles[0].Reverse);
        Assert.Equal(0.5, buffer.Vehicles[0].Fraction, 9);

        feed.Fill(buffer, Eight + 15);
        Assert.True(buffer.Vehicles[0].Reverse);
        Assert.Equal(VehicleMotion.Stopped, buffer.Vehicles[0].Motion);
    }

    [Fact]
    public void TrafficHoldsInItsWindowAndTheRoadIsFreeOutsideIt()
    {
        var script = Script(Delivery()) with
        {
            Traffic = [new FeedTraffic { Segment = "back", Start = ClockTime.Parse("08:00"), End = ClockTime.Parse("08:01"), Density = 0.6, SpeedFactor = 0.5, Congestion = 2 }],
        };

        var (feed, buffer) = Fill(script, Eight + 30);
        Assert.Equal(new SegmentFrame(0.6, 0.5, 2), buffer.Segments[Segment("back")]);
        Assert.Equal(SegmentFrame.Free, buffer.Segments[Segment("bent")]);
        Assert.Equal(Eight + 30, buffer.Time);

        feed.Fill(buffer, Eight + 60);
        Assert.Equal(SegmentFrame.Free, buffer.Segments[Segment("back")]);
    }

    [Fact]
    public void ALoopingScriptRepeatsFromItsFirstStartToItsLastEnd()
    {
        var feed = FeedLoader.Build(Script(Delivery()) with { Loop = true }, TestMaps.Bent(), File);
        var first = feed.CreateBuffer();
        var later = feed.CreateBuffer();

        feed.Fill(first, Eight + 5);
        feed.Fill(later, Eight + (46 * 3) + 5);

        Assert.Equal(46, feed.End - feed.Start);
        Assert.Equal(first.Vehicles[0], later.Vehicles[0]);
    }

    [Fact]
    public void FillingDoesNotAllocate()
    {
        var script = Script(Delivery(), Vehicle("second", [Move("back", 0, 1, 30)])) with
        {
            Loop = true,
            Traffic = [new FeedTraffic { Segment = "back", Start = ClockTime.Parse("08:00"), End = ClockTime.Parse("08:01"), Density = 0.6 }],
        };
        var (feed, buffer) = Fill(script, Eight);

        Allocations.AssertNone(() =>
        {
            for (var i = 0; i < 1000; i++)
            {
                feed.Fill(buffer, Eight + (i * 0.37));
            }
        });
    }

    [Fact]
    public void ABufferFromAnotherSourceIsRefused()
    {
        var feed = FeedLoader.Build(Script(Delivery()), TestMaps.Bent(), File);
        var other = new FrameBuffer([], 3);

        Assert.Throws<ArgumentException>(() => feed.Fill(other, Eight));
    }

    [Fact]
    public void TheIdMatchesTheFileNameAndTheMapMatches()
    {
        AssertProblem(Script(Delivery()) with { Id = "other" }, "$.id", "file name");
        AssertProblem(Script(Delivery()) with { Map = "region" }, "$.map", "not 'test'");
    }

    [Fact]
    public void MovesUseExistingSegmentsAndLanes()
    {
        AssertProblem(Script(Vehicle("van", [Move("nowhere", 0, 1, 10)])), "$.vehicles[0].moves[0].segment", "no segment");
        AssertProblem(Script(Vehicle("van", [Move("bent", 0, 1, 10) with { Lane = 1 }])), "$.vehicles[0].moves[0].lane", "1 lane");
    }

    [Fact]
    public void MovesHaveFractionsADurationAndAMotion()
    {
        AssertProblem(Script(Vehicle("van", [Move("bent", -0.1, 1, 10)])), "$.vehicles[0].moves[0].from", "0 to 1");
        AssertProblem(Script(Vehicle("van", [Move("bent", 0, 1.5, 10)])), "$.vehicles[0].moves[0].to", "0 to 1");
        AssertProblem(Script(Vehicle("van", [Move("bent", 0, 1, 0)])), "$.vehicles[0].moves[0].seconds", "more than 0");
        AssertProblem(Script(Vehicle("van", [Move("bent", 0, 1, 10, VehicleMotion.None)])), "$.vehicles[0].moves[0].motion", "not set");
        AssertProblem(Script(Vehicle("van", [])), "$.vehicles[0].moves", "at least one move");
    }

    [Fact]
    public void DoorsOpenOnlyWhileStandingStill() =>
        AssertProblem(Script(Vehicle("van", [Move("bent", 0, 1, 10) with { DoorsOpen = true }])), "$.vehicles[0].moves[0].doorsOpen", "standing still");

    [Fact]
    public void NoVehicleDrivesTheWrongWayDownAOneWayStreet() =>
        AssertProblem(Script(Vehicle("van", [Move("down", 1, 0, 10)])), "$.vehicles[0].moves[0].to", "one-way");

    [Fact]
    public void EachMoveStartsWhereTheOneBeforeEnded()
    {
        AssertProblem(Script(Vehicle("van", [Move("bent", 0, 0.5, 10), Move("bent", 0.6, 1, 10)])), "$.vehicles[0].moves[1].from", "ended at 0.5");
        AssertProblem(Script(Vehicle("van", [Move("bent", 0, 0.5, 10), Move("down", 0, 1, 10)])), "$.vehicles[0].moves[1].segment", "part-way");
        AssertProblem(Script(Vehicle("van", [Move("bent", 0, 1, 10), Move("down", 0.5, 1, 10)])), "$.vehicles[0].moves[1].from", "one of its ends");
        AssertProblem(Script(Vehicle("van", [Move("bent", 0, 1, 10), Move("back", 0, 1, 10)])), "$.vehicles[0].moves[1].segment", "doesn't start where");
    }

    [Fact]
    public void VehicleIdsAreValidAndUnique()
    {
        AssertProblem(Script(Vehicle("Van", [Move("bent", 0, 1, 10)])), "$.vehicles[0].id", "not a valid id");
        AssertProblem(Script(Delivery(), Delivery()), "$.vehicles[1].id", "used twice");
    }

    [Fact]
    public void TrafficWindowsAreInRangeAndDontOverlap()
    {
        var window = new FeedTraffic { Segment = "back", Start = ClockTime.Parse("08:00"), End = ClockTime.Parse("08:10"), Density = 0.5 };
        AssertProblem(Script(Delivery()) with { Traffic = [window with { Segment = "nowhere" }] }, "$.traffic[0].segment", "no segment");
        AssertProblem(Script(Delivery()) with { Traffic = [window with { End = ClockTime.Parse("07:00") }] }, "$.traffic[0].end", "after start");
        AssertProblem(Script(Delivery()) with { Traffic = [window with { Density = 1.5 }] }, "$.traffic[0].density", "0 to 1");
        AssertProblem(Script(Delivery()) with { Traffic = [window with { SpeedFactor = 0 }] }, "$.traffic[0].speedFactor", "above 0");
        AssertProblem(Script(Delivery()) with { Traffic = [window with { Congestion = 4 }] }, "$.traffic[0].congestion", "0 to 3");
        AssertProblem(Script(Delivery()) with { Traffic = [window, window with { Start = ClockTime.Parse("08:05"), End = ClockTime.Parse("08:20") }] }, "$.traffic[1].start", "overlaps");
    }

    [Fact]
    public void TheRealCentrumFeedShowsTomUnloadingAtTheStore()
    {
        var map = MapLoader.Load(new DirectoryContentSource(RepoPaths.GameContent), "region");
        var feed = FeedLoader.Load(new DirectoryContentSource(RepoPaths.GameWorld), "centrum-morning", map);
        var buffer = feed.CreateBuffer();

        feed.Fill(buffer, ClockTime.Parse("07:44").Seconds);

        var tom = buffer.Vehicles[0];
        Assert.Equal("tom", buffer.VehicleInfos[0].Id);
        Assert.Equal(VehicleMotion.Unloading, tom.Motion);
        Assert.True(tom.DoorsOpen);
        Assert.Equal(map.SegmentIndexOf(map.File.Lots.Single(l => l.Site == "centrum").Faces), tom.Segment);
        Assert.Equal(1, tom.Fraction, 9);
    }

    private static (ScriptedFeed Feed, FrameBuffer Buffer) Fill(FeedScript script, double time)
    {
        var feed = FeedLoader.Build(script, TestMaps.Bent(), File);
        var buffer = feed.CreateBuffer();
        feed.Fill(buffer, time);
        return (feed, buffer);
    }

    private static void AssertProblem(FeedScript script, string path, string message)
    {
        var ex = Assert.Throws<ContentLoadException>(() => FeedLoader.Build(script, TestMaps.Bent(), File));

        Assert.Contains(ex.Problems, p => p.JsonPath == path && p.Message.Contains(message, StringComparison.Ordinal));
    }

    private static int Segment(string id) => TestMaps.Bent().SegmentIndexOf(id);

    // From a round bent (10 s), down b to c in lane 1 (6 s), unload at c (20 s), back to a (10 s): 46 s from 08:00.
    private static FeedVehicle Delivery() => Vehicle(
        "van",
        [
            Move("bent", 0, 1, 10),
            Move("down", 0, 1, 6) with { Lane = 1 },
            Move("down", 1, 1, 20, VehicleMotion.Unloading) with { DoorsOpen = true },
            Move("back", 0, 1, 10),
        ]);

    private static FeedScript Script(params FeedVehicle[] vehicles) => new()
    {
        Id = "test-feed",
        Map = "test",
        Vehicles = vehicles,
    };

    private static FeedVehicle Vehicle(string id, FeedMove[] moves) => new()
    {
        Id = id,
        Name = id,
        Livery = "gemberMarketEVan",
        Start = ClockTime.Parse("08:00"),
        Moves = moves,
    };

    private static FeedMove Move(string segment, double from, double to, double seconds, VehicleMotion motion = VehicleMotion.Driving) => new()
    {
        Segment = segment,
        From = from,
        To = to,
        Seconds = seconds,
        Motion = motion,
    };
}
