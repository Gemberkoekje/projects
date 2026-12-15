using GemberMarket.Core.Causes;
using GemberMarket.Core.Content;
using GemberMarket.Core.Fleet;
using GemberMarket.Core.Map;
using GemberMarket.Core.Routing;
using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Tests;

/// <summary>S1's acceptance checks (BUILD_BRIEF §10) on the real region and content.</summary>
public sealed class RegionTrafficTests
{
    private static readonly Lazy<(RoadMap Map, TrafficContent Content)> Real = new(() =>
    {
        var source = new DirectoryContentSource(RepoPaths.GameContent);
        var map = MapLoader.Load(source, "region");
        return (map, TrafficContentLoader.Load(source, map));
    });

    private static RoadMap Map => Real.Value.Map;

    private static TrafficContent Content => Real.Value.Content;

    [Fact]
    public void TheRingRoadIsSlowerAt0800ThanAt1000AndTheDifferenceIsRushHour()
    {
        var model = new CurveTrafficModel(Map, Content, 1, []);
        var veteran = new TrafficKnowledge(Map.SegmentCount, knowsRushHour: true);
        var ring = RoadSegments("Ringweg").ToList();
        foreach (var segment in ring)
        {
            var morning = model.SplitDelay(segment, At("08:00"));
            var later = model.SplitDelay(segment, At("10:00"));

            Assert.True(model.Estimate(segment, At("08:00"), At("08:00"), veteran).Typical > 1.5 * model.Estimate(segment, At("10:00"), At("10:00"), veteran).Typical);
            Assert.True(morning.SecondsOf(CauseKind.RushHour) > 2 * later.SecondsOf(CauseKind.RushHour));
        }

        // Driven, the variation of each segment's 15 minutes comes on top; over the whole road it evens out.
        Assert.True(ring.Sum(s => model.TravelSeconds(s, At("08:00"))) > 1.4 * ring.Sum(s => model.TravelSeconds(s, At("10:00"))));
    }

    [Fact]
    public void ARookieAndAVeteranPickDifferentRoutesAt0800()
    {
        var world = new World([]);

        var kevin = world.Drive("kevin", "noordijk", "08:00");
        var tom = world.Drive("tom", "noordijk", "08:00");

        Assert.Contains("Ringweg", world.Roads(kevin));
        Assert.DoesNotContain("Ringweg", world.Roads(tom));
    }

    [Fact]
    public void AfterAnAccidentAt0807TheVeteranTurnsOffAt0815AndTheRookieDrivesOnIntoTheQueue()
    {
        var world = new World([("noordweg-4", "08:07", "09:37")]);

        var tom = world.Drive("tom", "noordijk", "08:08");
        var kevin = world.Drive("kevin", "noordijk", "08:08");

        var heard = Assert.Single(tom.Events, e => e.Kind == DriveEventKind.HeardBulletin);
        var turned = Assert.Single(tom.Events, e => e.Kind == DriveEventKind.Rerouted);
        Assert.Equal(At("08:15"), heard.Time);
        Assert.InRange(turned.Time, At("08:15"), At("08:20"));
        Assert.DoesNotContain(tom.Events, e => e.Kind == DriveEventKind.SawQueue);
        Assert.Equal(0, tom.Delay.SecondsOf(CauseKind.Accident) + tom.Delay.SecondsOf(CauseKind.DriverUninformed));

        var saw = Assert.Single(kevin.Events, e => e.Kind == DriveEventKind.SawQueue && e.IncidentId.Length > 0);
        Assert.DoesNotContain(kevin.Events, e => e.Kind == DriveEventKind.HeardBulletin);
        Assert.DoesNotContain(kevin.Events, e => e.Kind == DriveEventKind.Rerouted && e.Time < saw.Time);
        Assert.InRange(saw.Time, At("08:15"), At("09:00"));
        Assert.True(kevin.Delay.SecondsOf(CauseKind.DriverUninformed) > 60);
    }

    [Theory]
    [InlineData("noordijk")]
    [InlineData("westerbroek")]
    public void TheTownRouteToAVillageIsFasterButLessReliableAtSomeHourAndTheCautiousAndTheDaredevilSplitThere(string village)
    {
        // BUILD_BRIEF §9.4, route choice: somewhere in the day the town route beats the motorway on typical time
        // and loses on worst case, and a cautious and a daredevil driver choose differently.
        var world = new World([]);
        var cautious = Content.Drivers.Drivers.First(d => d.Archetype == Staff.DriverArchetype.Cautious).Id;
        var daredevil = Content.Drivers.Drivers.First(d => d.Archetype == Staff.DriverArchetype.Daredevil).Id;

        var hours = Enumerable.Range(10, 31).Select(half => half * 1800).Where(depart =>
        {
            var careful = world.Plan(cautious, village, depart);
            var bold = world.Plan(daredevil, village, depart);
            return careful.Motorway && !bold.Motorway && bold.Estimate.Typical < careful.Estimate.Typical && bold.Estimate.Worst > careful.Estimate.Worst;
        }).ToList();

        Assert.NotEmpty(hours);
    }

    [Fact]
    public void EveryStoreIsReachableFromTheDepotAndBackByAVehicleTheContentHas()
    {
        var world = new World([]);
        var depot = Map.File.Sites.Single(s => s.Kind == SiteKind.Depot);
        foreach (var store in Map.File.Sites.Where(s => s.Kind == SiteKind.Store))
        {
            Assert.True(
                Content.VehicleTypes.VehicleTypes.Any(v => world.CanReach(v, depot.Node, store.Node) && world.CanReach(v, store.Node, depot.Node)),
                $"No vehicle type reaches {store.Id}.");
        }
    }

    [Fact]
    public void OnlyTheEVanGetsIntoTheCentreAndOnlyInItsDeliveryHours()
    {
        var world = new World([]);
        var depot = Map.File.Sites.Single(s => s.Kind == SiteKind.Depot).Node;
        var centrum = Map.File.Sites.Single(s => s.Id == "centrum").Node;

        Assert.True(world.CanReach(Content.VehicleType("e-van"), depot, centrum));
        Assert.False(world.CanReach(Content.VehicleType("van"), depot, centrum));
        Assert.False(world.CanReach(Content.VehicleType("e-van"), depot, centrum, "12:00"));
    }

    [Fact]
    public void TheSameSeedDrivesTheSameDay()
    {
        var first = new World([("noordweg-4", "08:07", "09:37")]).Drive("kevin", "noordijk", "08:08");
        var second = new World([("noordweg-4", "08:07", "09:37")]).Drive("kevin", "noordijk", "08:08");

        Assert.Equal(first.Events, second.Events);
        Assert.Equal(first.Legs.Select(l => (l.Segment, l.Enter, l.Exit)), second.Legs.Select(l => (l.Segment, l.Enter, l.Exit)));
    }

    private static int At(string clock) => TrafficTestWorld.At(clock);

    private static IEnumerable<int> RoadSegments(string name) =>
        Enumerable.Range(0, Map.SegmentCount).Where(s => Map.Segment(s).Name == name);

    private sealed class World
    {
        private readonly RoadGraph graph;
        private readonly Router router;
        private readonly DriveSimulator simulator;

        public World(IReadOnlyList<(string Segment, string Start, string End)> accidents)
        {
            var incidents = accidents.Select((a, i) =>
                Incident.Accident(Map, Content.Balance.Traffic, $"accident-{i + 1}", Map.SegmentIndexOf(a.Segment), At(a.Start), At(a.End))).ToList();
            var model = new CurveTrafficModel(Map, Content, 1, incidents);
            graph = new RoadGraph(Map);
            router = new Router(graph, model);
            simulator = new DriveSimulator(router, new TrafficRadio(model, Content), Content);
        }

        public DriveResult Drive(string driver, string site, string depart)
        {
            var from = Node(Map.File.Sites.Single(s => s.Kind == SiteKind.Depot).Node);
            var to = Node(Map.File.Sites.Single(s => s.Id == site).Node);
            var profile = DriverProfile.Create(Map, Content, Content.Driver(driver), VehicleClass.Of(Content.VehicleType("van")));
            return simulator.Drive(profile, from, to, At(depart), site);
        }

        // At 08:00, inside the centre's delivery hours.
        public bool CanReach(VehicleTypeEntry vehicle, string from, string to) => CanReach(vehicle, from, to, "08:00");

        public (bool Motorway, TravelEstimate Estimate) Plan(string driver, string site, int depart)
        {
            var from = Node(Map.File.Sites.Single(s => s.Kind == SiteKind.Depot).Node);
            var to = Node(Map.File.Sites.Single(s => s.Id == site).Node);
            var profile = DriverProfile.Create(Map, Content, Content.Driver(driver), VehicleClass.Of(Content.VehicleType("van")));
            var plan = new RoutePlan(graph);
            Assert.True(router.TryPlan(from, to, depart, depart, profile, plan));
            var motorway = Enumerable.Range(0, plan.Count).Any(i => Map.Segment(graph.Segment(plan.Arc(i))).RoadType == RoadType.Motorway);
            return (motorway, plan.Total);
        }

        public bool CanReach(VehicleTypeEntry vehicle, string from, string to, string depart)
        {
            var driver = DriverProfile.Create(Map, Content, Content.Driver("tom"), VehicleClass.Of(vehicle));
            return router.TryPlan(Node(from), Node(to), At(depart), At(depart), driver, new RoutePlan(graph));
        }

        public IReadOnlyList<string> Roads(DriveResult result) =>
            result.Legs.Select(l => Map.Segment(l.Segment).Name).Distinct().ToList();

        private static int Node(string id) => Map.TryGetNode(id, out var node) ? node : throw new KeyNotFoundException(id);
    }
}
