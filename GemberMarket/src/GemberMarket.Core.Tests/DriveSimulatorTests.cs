using GemberMarket.Core.Causes;
using GemberMarket.Core.Routing;
using GemberMarket.Core.Traffic;
using static GemberMarket.Core.Tests.TrafficTestWorld;

namespace GemberMarket.Core.Tests;

/// <summary>
/// Driving through traffic (BUILD_BRIEF §6.4) on the synthetic fork with an accident on Main from 10:07. Lead
/// takes 216 s, so a van leaving at 10:12 reaches the fork at 10:15:36, just after the 10:15 news.
/// </summary>
public sealed class DriveSimulatorTests
{
    private readonly TrafficTestWorld world = Create(Fork(), (map, content) =>
        [Incident.Accident(map, content.Balance.Traffic, "crash", map.SegmentIndexOf("main-2"), At("10:07"), At("11:30"))]);

    [Fact]
    public void TheVeteranHearsTheNewsAndTurnsOffAtTheNextJunction()
    {
        var result = Drive("vet", "10:12");

        var heard = Single(result, DriveEventKind.HeardBulletin);
        var rerouted = Single(result, DriveEventKind.Rerouted);
        Assert.Equal(At("10:15"), heard.Time);
        Assert.Equal("Radio 10:15: accident on Main", heard.Text);
        Assert.Equal(At("10:15") + 36, rerouted.Time);
        Assert.Equal("Vera: skipping Main, there's an accident", rerouted.Text);
        Assert.Equal(["Lead", "Detour"], world.Roads(result));
        Assert.Equal(At("10:12") + 216 + 360, result.End);
        Assert.Equal(0, result.Delay.SecondsOf(CauseKind.Accident));
        Assert.DoesNotContain(result.Events, e => e.Kind == DriveEventKind.SawQueue);
    }

    [Fact]
    public void TheRookieHearsNothingUntilTheAdvisoryAndDrivesIntoTheQueue()
    {
        var result = Drive("rookie", "10:12");

        var saw = Single(result, DriveEventKind.SawQueue);
        Assert.Equal(At("10:15") + 36, saw.Time);
        Assert.Equal(world.Segment("main-1"), saw.Segment);
        Assert.Equal("crash", saw.IncidentId);
        Assert.Equal("Ruben: queue on Main, there's an accident", saw.Text);
        Assert.DoesNotContain(result.Events, e => e.Kind == DriveEventKind.HeardBulletin);
        Assert.Contains("Main", world.Roads(result));
    }

    [Fact]
    public void DelayFromAnIncidentAlreadyOnTheRadioIsTheDriversForNotListening()
    {
        var result = Drive("rookie", "10:12");

        // The queue on main-1 was on the news at 10:15, before the rookie reached it: 2 × its free flow lost
        // for not listening. Main-2's accident they knew of by then, so that part stays the accident's.
        var queue = world.Model.FreeFlowSeconds(world.Segment("main-1"));
        Assert.Equal(2 * queue, result.Delay.SecondsOf(CauseKind.DriverUninformed), 6);
        Assert.Equal(5 * world.Model.FreeFlowSeconds(world.Segment("main-2")), result.Delay.SecondsOf(CauseKind.Accident), 6);
    }

    [Fact]
    public void BeforeTheNewsHasAiredTheQueueIsTheAccidentsAlone()
    {
        var result = Drive("rookie", "10:05");

        Assert.Equal(At("10:05") + 216, Single(result, DriveEventKind.SawQueue).Time);
        Assert.Equal(0, result.Delay.SecondsOf(CauseKind.DriverUninformed));
        Assert.True(result.Delay.SecondsOf(CauseKind.Accident) > 0);
    }

    [Fact]
    public void ANewsListenerWhoLeftAfterTheBulletinMissedIt()
    {
        var result = Drive("vet", "10:20");

        Assert.Equal(world.Segment("main-1"), Single(result, DriveEventKind.SawQueue).Segment);
        Assert.True(result.Delay.SecondsOf(CauseKind.DriverUninformed) > 0);
    }

    [Fact]
    public void AfterSeeingTheQueueTheDriverReplansWithIt()
    {
        // At M the rookie knows of the accident; going back through the queue and round is slower, so they drive on.
        var result = Drive("rookie", "10:12");

        Assert.DoesNotContain(result.Events, e => e.Kind == DriveEventKind.Rerouted);
        Assert.Equal(["Lead", "Main"], world.Roads(result));
        Assert.Equal(IncidentAwareness.Active, KnowledgeAfterDriving("rookie").Awareness(0));
    }

    [Fact]
    public void ADriveStartsWithANoteAndEndsOnArrival()
    {
        var result = Drive("vet", "12:00");

        Assert.Equal(DriveEventKind.Departed, result.Events[0].Kind);
        Assert.StartsWith("Vera: via ", result.Events[0].Text, StringComparison.Ordinal);
        Assert.EndsWith("about 7 min", result.Events[0].Text, StringComparison.Ordinal);
        Assert.Equal(DriveEventKind.Arrived, result.Events[^1].Kind);
        Assert.True(result.Arrived);
        Assert.Equal(432, result.Planned.Typical, 6);
        Assert.Equal(432, result.Seconds);
    }

    [Fact]
    public void TheDelayIsTheDriveBeyondFreeFlow()
    {
        var result = Drive("rookie", "10:12");

        var driven = result.Legs.Sum(l => l.Exit - l.Enter);
        Assert.Equal(driven - result.FreeFlowSeconds, result.Delay.Total, 0);
        Assert.Equal(result.Seconds, driven);
    }

    [Fact]
    public void WithNoLegalRouteTheDriverIsStuck()
    {
        var small = new Content.SegmentAccess { MaxSize = Fleet.SizeClass.M };
        var parallel = Create(Parallel(r => r with { Access = small }, r => r with { Access = small }));

        var result = parallel.Simulator.Drive(parallel.Driver("vet", "truck"), parallel.Node("s"), parallel.Node("e"), At("12:00"), "the store");

        Assert.False(result.Arrived);
        Assert.Equal("Vera: can't get to the store from here", Single(result, DriveEventKind.Stuck).Text);
    }

    private DriveResult Drive(string driver, string depart) =>
        world.Simulator.Drive(world.Driver(driver), world.Node("s"), world.Node("e"), At(depart), "E");

    private TrafficKnowledge KnowledgeAfterDriving(string id)
    {
        var driver = world.Driver(id);
        world.Simulator.Drive(driver, world.Node("s"), world.Node("e"), At("10:12"), "E");
        return driver.Knowledge;
    }

    private static DriveEvent Single(DriveResult result, DriveEventKind kind) => Assert.Single(result.Events, e => e.Kind == kind);
}
