using System.Text.Json;
using GemberMarket.Core.Content;
using GemberMarket.Core.Fleet;
using GemberMarket.Core.Game;
using GemberMarket.Core.Goods;
using GemberMarket.Core.Map;
using GemberMarket.Core.Routing;
using GemberMarket.Core.Staff;
using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Tests;

/// <summary>
/// Small synthetic maps and content for the traffic, routing and radio tests, with round numbers: main roads
/// and city streets have no trip variation, so travel times are exact.
/// </summary>
internal sealed class TrafficTestWorld
{
    public const double PeakFactor = 2.4;

    private TrafficTestWorld(RoadMap map, TrafficContent content, IReadOnlyList<Incident> incidents, ulong seed)
    {
        Map = map;
        Content = content;
        Model = new CurveTrafficModel(map, content, seed, incidents);
        Graph = new RoadGraph(map);
        Router = new Router(Graph, Model);
        Radio = new TrafficRadio(Model, content);
        Simulator = new DriveSimulator(Router, Radio, content);
    }

    public RoadMap Map { get; }

    public TrafficContent Content { get; }

    public CurveTrafficModel Model { get; }

    public RoadGraph Graph { get; }

    public Router Router { get; }

    public TrafficRadio Radio { get; }

    public DriveSimulator Simulator { get; }

    public static TrafficTestWorld Create(RoadMap map, ulong seed = 7) => Create(map, (_, _) => [], seed);

    public static TrafficTestWorld Create(RoadMap map, Func<RoadMap, TrafficContent, IReadOnlyList<Incident>> incidents, ulong seed = 7)
    {
        var content = TestContent();
        return new TrafficTestWorld(map, content, incidents(map, content), seed);
    }

    public static int At(string clock) =>
        ClockTime.TryParse(clock, out var time) ? time.Seconds : throw new ArgumentException($"'{clock}' is not a time.", nameof(clock));

    public int Node(string id) => Map.TryGetNode(id, out var node) ? node : throw new KeyNotFoundException(id);

    public int Segment(string id) => Map.SegmentIndexOf(id);

    public DriverProfile Driver(string id, string vehicle = "van") =>
        DriverProfile.Create(Map, Content, Content.Driver(id), VehicleClass.Of(Content.VehicleType(vehicle)));

    public Incident Accident(string segment, string start, string end) =>
        Incident.Accident(Map, Content.Balance.Traffic, "crash", Segment(segment), At(start), At(end));

    public IReadOnlyList<string> Roads(DriveResult result) =>
        result.Legs.Select(l => Map.Segment(l.Segment).Name).Distinct().ToList();

    public IReadOnlyList<string> PlannedRoads(RoutePlan plan) =>
        Enumerable.Range(0, plan.Count).Select(i => Map.Segment(Graph.Segment(plan.Arc(i))).Name).Distinct().ToList();

    /// <summary>
    /// S -Lead- J, then Main (J-M-E, 1.5 km a piece, the "peak" curve: 2.4× from 07:30 to 09:00) or Detour
    /// (J-D1-D2-E, 5 km of city street at 50 km/h). Free flow: Lead 216 s, Main 216 s, Detour 360 s.
    /// </summary>
    public static RoadMap Fork() => MapLoader.Build(
        new MapFile
        {
            Id = "fork",
            Name = "Fork",
            Nodes =
            [
                Node("s", 0, 0),
                Node("j", 3000, 0),
                Node("m", 4500, 0),
                Node("e", 6000, 0),
                Node("d1", 3000, -1000),
                Node("d2", 6000, -1000),
            ],
            Segments =
            [
                Road("lead", "Lead", "s", "j", RoadType.MainRoad),
                Road("main-1", "Main", "j", "m", RoadType.MainRoad) with { Curve = "peak" },
                Road("main-2", "Main", "m", "e", RoadType.MainRoad) with { Curve = "peak" },
                Road("detour-1", "Detour", "j", "d1", RoadType.CityStreet) with { SpeedLimit = 50 },
                Road("detour-2", "Detour", "d1", "d2", RoadType.CityStreet) with { SpeedLimit = 50 },
                Road("detour-3", "Detour", "d2", "e", RoadType.CityStreet) with { SpeedLimit = 50 },
            ],
        },
        "maps/fork.json");

    /// <summary>Two roads from S to E: Short (1 km straight) and Long (via L, 1.6 km), both city streets.</summary>
    public static RoadMap Parallel(Func<MapSegment, MapSegment> shortRoad) => Parallel(shortRoad, r => r);

    public static RoadMap Parallel(Func<MapSegment, MapSegment> shortRoad, Func<MapSegment, MapSegment> longRoad) => MapLoader.Build(
        new MapFile
        {
            Id = "parallel",
            Name = "Parallel",
            Nodes = [Node("s", 0, 0), Node("e", 1000, 0), Node("l", 500, 600)],
            Segments =
            [
                shortRoad(Road("short", "Short", "s", "e", RoadType.CityStreet)),
                longRoad(Road("long-1", "Long", "s", "l", RoadType.CityStreet)),
                longRoad(Road("long-2", "Long", "l", "e", RoadType.CityStreet)),
            ],
        },
        "maps/parallel.json");

    // The day simulation's sections (S2) come from the repository's balance.json; the traffic sections are the test's own.
    private static readonly Lazy<BalanceFile> RepoBalance = new(() =>
        JsonSerializer.Deserialize<BalanceFile>(File.ReadAllText(Path.Combine(RepoPaths.GameContent, "balance.json")), ContentJson.Options)
        ?? throw new InvalidOperationException("balance.json is empty."));

    public static TrafficContent TestContent() => new()
    {
        RoadTypes = new RoadTypesFile
        {
            Placeholder = true,
            RoadTypes =
            [
                new RoadTypeEntry { Type = RoadType.Motorway, Speed = 100, Curve = "flat", Spread = 0.08 },
                new RoadTypeEntry { Type = RoadType.MainRoad, Speed = 50, Curve = "flat", Spread = 0 },
                new RoadTypeEntry { Type = RoadType.CityStreet, Speed = 30, Curve = "flat", Spread = 0 },
                new RoadTypeEntry { Type = RoadType.OldTown, Speed = 20, Curve = "flat", Spread = 0.25 },
            ],
            Curves =
            [
                new CongestionCurve { Id = "flat", Points = [Point("00:00", 1), Point("24:00", 1)] },
                new CongestionCurve
                {
                    Id = "peak",
                    Points = [Point("00:00", 1), Point("07:00", 1), Point("07:30", PeakFactor), Point("09:00", PeakFactor), Point("09:30", 1), Point("24:00", 1)],
                },
            ],
            Variation = new TripVariationShape
            {
                Quantiles =
                [
                    new VariationQuantile { P = 0, Value = -0.4 },
                    new VariationQuantile { P = 0.5, Value = 0 },
                    new VariationQuantile { P = 0.9, Value = 1 },
                    new VariationQuantile { P = 1, Value = 2 },
                ],
            },
        },
        Balance = RepoBalance.Value with
        {
            Placeholder = true,
            Clock = new ClockBalance { BlockMinutes = 15, PlanTime = new ClockTime(5 * 3600), DayEnd = new ClockTime(22 * 3600), GameSecondsPerRealSecond = 90, Speeds = [1, 2, 4], QuietSpeed = 12 },
            Traffic = new TrafficBalance
            {
                CongestionLevels = [1.25, 1.6, 2.2],
                AccidentFactor = 6,
                AccidentSpillbackFactor = 3,
                SpillbackMetres = 800,
                RoadworksFactor = 1.8,
                LocalEventFactor = 1.6,
                TypicalPercentile = 0.5,
                WorstPercentile = 0.9,
            },
            Routing = new RoutingBalance
            {
                UnknownRoadPenalty = 1.5,
                Archetypes =
                [
                    new ArchetypeBalance { Archetype = DriverArchetype.Cautious, SpreadWeight = 1, KnowsRushHour = true },
                    new ArchetypeBalance { Archetype = DriverArchetype.Daredevil, SpreadWeight = 0, KnowsRushHour = true },
                    new ArchetypeBalance { Archetype = DriverArchetype.Rookie, SpreadWeight = 0, KnowsRushHour = false },
                    new ArchetypeBalance { Archetype = DriverArchetype.Veteran, SpreadWeight = 0.3, KnowsRushHour = true },
                ],
            },
            Radio = new RadioBalance { NewsEveryMinutes = 15, AdvisoryEveryMinutes = 60, AdvisoryJamLevel = 3 },
        },
        Drivers = new DriversFile
        {
            Placeholder = true,
            Drivers =
            [
                new DriverEntry { Id = "vet", Name = "Vera Veteraan", Archetype = DriverArchetype.Veteran, Radio = RadioStation.News, KnownRoads = ["Detour", "Short", "Long"] },
                new DriverEntry { Id = "rookie", Name = "Ruben Rookie", Archetype = DriverArchetype.Rookie, Radio = RadioStation.Music },
                new DriverEntry { Id = "careful", Name = "Carla Voorzichtig", Archetype = DriverArchetype.Cautious, Radio = RadioStation.News, KnownRoads = ["Detour", "Short", "Long"] },
                new DriverEntry { Id = "dare", Name = "Daan Durf", Archetype = DriverArchetype.Daredevil, Radio = RadioStation.Music, KnownRoads = ["Detour", "Short", "Long"] },
            ],
        },
        VehicleTypes = new VehicleTypesFile
        {
            Placeholder = true,
            VehicleTypes =
            [
                new VehicleTypeEntry { Id = "e-van", Name = "E-van", Size = SizeClass.S, Power = PowerType.Electric, Temperature = TemperatureClass.Ambient, Cages = 4, RangeKm = 120, DayRate = 45 },
                new VehicleTypeEntry { Id = "van", Name = "Van", Size = SizeClass.M, Power = PowerType.Diesel, Temperature = TemperatureClass.Ambient, Cages = 8, DayRate = 60 },
                new VehicleTypeEntry { Id = "truck", Name = "Truck", Size = SizeClass.L, Power = PowerType.Diesel, Temperature = TemperatureClass.Ambient, Cages = 20, DayRate = 140 },
            ],
        },
        DriverNotes = new DriverNotesFile
        {
            Placeholder = true,
            Via = "{driver}: via {road}, about {minutes} min",
            Skipping = "{driver}: skipping {road}, there's {reason}",
            Queue = "{driver}: queue on {road}, there's {reason}",
            Stuck = "{driver}: can't get to {place} from here",
            Reasons = new NoteReasons { Jam = "a jam", Accident = "an accident", Roadworks = "roadworks", LocalEvent = "an event" },
        },
        Radio = new RadioTextsFile
        {
            Placeholder = true,
            Bulletin = "Radio {time}: {items}",
            Separator = "; ",
            Quiet = "no traffic news",
            Accident = "accident on {road}",
            Roadworks = "roadworks on {road}",
            LocalEvent = "busy around {road}",
            Cleared = "{road} is clear again",
            Jam = "jam on {road}",
        },
    };

    private static MapNode Node(string id, double x, double y) => new() { Id = id, X = x, Y = y };

    private static MapSegment Road(string id, string name, string from, string to, RoadType type) =>
        new() { Id = id, Name = name, From = from, To = to, RoadType = type };

    private static CurvePoint Point(string at, double factor) => new() { At = new ClockTime(At(at)), Factor = factor };
}
