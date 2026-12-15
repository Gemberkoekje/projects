using GemberMarket.Core.Content;
using GemberMarket.Core.Fleet;
using GemberMarket.Core.Game;
using GemberMarket.Core.Map;
using GemberMarket.Core.Routing;
using GemberMarket.Core.Traffic;
using static GemberMarket.Core.Tests.TrafficTestWorld;

namespace GemberMarket.Core.Tests;

/// <summary>Time-dependent routing with driver knowledge, archetypes and access rules (BUILD_BRIEF §6.2, §6.4).</summary>
public sealed class RouterTests
{
    [Fact]
    public void AtRushHourTheRookiePlansOnFreeFlowAndTheVeteranGoesRound()
    {
        var world = Create(Fork());

        Assert.Equal(["Lead", "Main"], Plan(world, "rookie", "08:00"));
        Assert.Equal(["Lead", "Detour"], Plan(world, "vet", "08:00"));
    }

    [Fact]
    public void OutsideRushHourEveryoneTakesTheShortWay()
    {
        var world = Create(Fork());

        Assert.Equal(["Lead", "Main"], Plan(world, "rookie", "10:00"));
        Assert.Equal(["Lead", "Main"], Plan(world, "vet", "10:00"));
    }

    [Fact]
    public void EstimatesAreTakenAtEachStepsExpectedEntryTime()
    {
        var world = Create(Fork());
        var plan = new RoutePlan(world.Graph);

        Assert.True(world.Router.TryPlan(world.Node("s"), world.Node("e"), At("07:00"), At("07:00"), world.Driver("vet"), plan));

        Assert.Equal(At("07:00"), plan.EntryTime(0));
        Assert.Equal(At("07:00") + 216, plan.EntryTime(1));
        var main = world.Segment("main-1");
        Assert.Equal(world.Model.Estimate(main, plan.EntryTime(1), At("07:00"), world.Driver("vet").Knowledge), plan.Leg(1));
        Assert.Equal(Enumerable.Range(0, plan.Count).Sum(i => plan.Leg(i).Typical), plan.Total.Typical, 9);
    }

    [Fact]
    public void RoadsADriverDoesntKnowCostMore()
    {
        // Short: 1 km of city street, 120 s. Long: 1.6 km of main road at 40 km/h, 144 s, and every driver knows main roads.
        var world = Create(Parallel(r => r, r => r with { RoadType = RoadType.MainRoad, SpeedLimit = 40 }));

        Assert.Equal(["Short"], Plan(world, "vet", "12:00"));
        Assert.Equal(["Long"], Plan(world, "rookie", "12:00"));
    }

    [Fact]
    public void TheCautiousWeighTheWorstCaseAndDaredevilsDont()
    {
        // Short: old town, 100 s typical, 125 s worst. Long: motorway, 111 s typical, 120 s worst.
        var world = Create(Parallel(r => r with { RoadType = RoadType.OldTown, SpeedLimit = 36 }, r => r with { RoadType = RoadType.Motorway, SpeedLimit = 52 }));

        Assert.Equal(["Short"], Plan(world, "dare", "12:00"));
        Assert.Equal(["Long"], Plan(world, "careful", "12:00"));
    }

    [Fact]
    public void ASizeLimitKeepsBigVehiclesOut()
    {
        var world = Create(Parallel(r => r with { Access = new SegmentAccess { MaxSize = SizeClass.S } }));

        Assert.Equal(["Long"], Plan(world, "vet", "12:00", "van"));
        Assert.Equal(["Short"], Plan(world, "vet", "12:00", "e-van"));
    }

    [Fact]
    public void AZeroEmissionZoneLetsOnlyElectricVehiclesIn()
    {
        var world = Create(Parallel(r => r with { Access = new SegmentAccess { ZeroEmissionOnly = true } }));

        Assert.Equal(["Long"], Plan(world, "vet", "12:00", "van"));
        Assert.Equal(["Short"], Plan(world, "vet", "12:00", "e-van"));
    }

    [Fact]
    public void AccessHoursAreCheckedWhenTheVehicleEnters()
    {
        var world = Create(Parallel(r => r with { Access = new SegmentAccess { Hours = [Window("07:00-11:00")] } }));

        Assert.Equal(["Short"], Plan(world, "vet", "08:00"));
        Assert.Equal(["Long"], Plan(world, "vet", "12:00"));
    }

    [Fact]
    public void QuietHoursKeepOutOnlyNoisyVehicles()
    {
        var world = Create(Parallel(r => r with { Access = new SegmentAccess { QuietHours = [Window("22:00-06:00")] } }));

        Assert.Equal(["Long"], Plan(world, "vet", "23:00", "van"));
        Assert.Equal(["Short"], Plan(world, "vet", "23:00", "e-van"));
        Assert.Equal(["Short"], Plan(world, "vet", "12:00", "van"));
    }

    [Fact]
    public void OneWayStreetsAreDrivenOneWay()
    {
        var world = Create(Parallel(r => r with { From = "e", To = "s", OneWay = true }));

        Assert.Equal(["Long"], Plan(world, "vet", "12:00"));
    }

    [Fact]
    public void WithNoLegalRouteThereIsNoPlan()
    {
        var small = new SegmentAccess { MaxSize = SizeClass.M };
        var world = Create(Parallel(r => r with { Access = small }, r => r with { Access = small }));

        Assert.False(world.Router.TryPlan(world.Node("s"), world.Node("e"), At("12:00"), At("12:00"), world.Driver("vet", "truck"), new RoutePlan(world.Graph)));
    }

    [Fact]
    public void AnAccidentTheDriverKnowsOfIsAvoidedUntilTheyHearItCleared()
    {
        var world = Create(Fork(), (map, content) => [Incident.Accident(map, content.Balance.Traffic, "crash", map.SegmentIndexOf("main-2"), At("09:00"), At("11:00"))]);
        var vet = world.Driver("vet");

        Assert.Equal(["Lead", "Main"], Plan(world, vet, "10:00"));
        vet.Knowledge.Learn(0, IncidentAwareness.Active);
        Assert.Equal(["Lead", "Detour"], Plan(world, vet, "10:00"));
        Assert.Equal(["Lead", "Detour"], Plan(world, vet, "12:00"));
        vet.Knowledge.Learn(0, IncidentAwareness.Cleared);
        Assert.Equal(["Lead", "Main"], Plan(world, vet, "10:00"));
    }

    [Fact]
    public void RoadworksAreKnownToEveryoneOnceAnnouncedAndOnlyForTheirHours()
    {
        var world = Create(Fork(), (map, content) =>
            [Incident.Announced(map, content.Balance.Traffic, "works", IncidentKind.Roadworks, [map.SegmentIndexOf("main-1"), map.SegmentIndexOf("main-2")], At("09:00"), At("12:00"), At("06:00"))]);
        var vet = world.Driver("vet");
        var plan = new RoutePlan(world.Graph);

        Assert.True(world.Router.TryPlan(world.Node("s"), world.Node("e"), At("10:00"), At("05:00"), vet, plan));
        Assert.Equal(["Lead", "Main"], world.PlannedRoads(plan));
        Assert.Equal(["Lead", "Detour"], Plan(world, vet, "10:00"));
        Assert.Equal(["Lead", "Main"], Plan(world, vet, "13:00"));
    }

    [Fact]
    public void ARookieHearingOfAJamAssumesItUntilTheNextAdvisory()
    {
        var world = Create(Fork());
        var rookie = world.Driver("rookie");
        var main = world.Segment("main-1");
        var free = world.Model.FreeFlowSeconds(main);

        Assert.True(rookie.Knowledge.ReportJam(main, PeakFactor, At("08:00"), At("09:00")));

        Assert.Equal(free * PeakFactor, world.Model.Estimate(main, At("08:30"), At("08:00"), rookie.Knowledge).Typical, 9);
        Assert.Equal(free, world.Model.Estimate(main, At("09:00"), At("08:00"), rookie.Knowledge).Typical, 9);
        Assert.False(world.Driver("vet").Knowledge.ReportJam(main, PeakFactor, At("08:00"), At("09:00")));
    }

    [Fact]
    public void FromANodeToItselfIsAnEmptyRoute()
    {
        var world = Create(Fork());
        var plan = new RoutePlan(world.Graph);

        Assert.True(world.Router.TryPlan(world.Node("j"), world.Node("j"), At("08:00"), At("08:00"), world.Driver("vet"), plan));
        Assert.Equal(0, plan.Count);
    }

    [Fact]
    public void PlanningARouteDoesNotAllocate()
    {
        var world = Create(Fork());
        var vet = world.Driver("vet");
        var plan = new RoutePlan(world.Graph);
        int s = world.Node("s"), e = world.Node("e");
        for (var i = 0; i < 3; i++)
        {
            world.Router.TryPlan(s, e, At("08:00"), At("08:00"), vet, plan);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            world.Router.TryPlan(s, e, At("07:00") + (i * 60), At("07:00"), vet, plan);
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    private static IReadOnlyList<string> Plan(TrafficTestWorld world, string driver, string depart, string vehicle = "van") =>
        Plan(world, world.Driver(driver, vehicle), depart);

    private static IReadOnlyList<string> Plan(TrafficTestWorld world, DriverProfile driver, string depart)
    {
        var plan = new RoutePlan(world.Graph);
        Assert.True(world.Router.TryPlan(world.Node("s"), world.Node("e"), At(depart), At(depart), driver, plan));
        return world.PlannedRoads(plan);
    }

    private static TimeWindow Window(string text) =>
        TimeWindow.TryParse(text, out var window) ? window : throw new ArgumentException(text, nameof(text));
}
