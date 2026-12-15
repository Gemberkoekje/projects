using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Routing;

/// <summary>
/// A drive under way, one segment at a time (BUILD_BRIEF §5.2): <see cref="DriveSimulator.Step"/> drives the next segment
/// and fixes its exit time from the traffic model, so <see cref="Time"/> is always the moment the driver reaches
/// <see cref="Node"/>. The game session steps each van at those moments; <see cref="DriveSimulator.Drive"/> steps a whole
/// drive at once.
/// </summary>
public sealed class DriveProgress
{
    private readonly List<DriveLeg> legs = [];
    private readonly List<DriveEvent> events = [];
    private DelaySplit delay;

    internal DriveProgress(DriverProfile driver, RoadGraph graph, int from, int to, int depart, string place, bool listen)
    {
        Driver = driver;
        From = from;
        To = to;
        Depart = depart;
        Place = place;
        Listens = listen;
        Time = depart;
        Node = from;
        Plan = new RoutePlan(graph);
        Who = driver.Driver.Name.Split(' ')[0];
        Version = driver.Knowledge.Version;
    }

    /// <summary>The driver, vehicle and knowledge.</summary>
    public DriverProfile Driver { get; }

    /// <summary>The start node.</summary>
    public int From { get; }

    /// <summary>The destination node.</summary>
    public int To { get; }

    /// <summary>Game seconds on leaving.</summary>
    public int Depart { get; }

    /// <summary>The destination's name, for notes.</summary>
    public string Place { get; }

    /// <summary>Whether the simulator plays the driver's radio between junctions; the game session plays it itself.</summary>
    public bool Listens { get; }

    /// <summary>Where the drive stands.</summary>
    public DriveStatus Status { get; internal set; }

    /// <summary>Game seconds on reaching <see cref="Node"/>: the end of the last segment driven.</summary>
    public int Time { get; internal set; }

    /// <summary>The node the driver is at, or will be at <see cref="Time"/>.</summary>
    public int Node { get; internal set; }

    /// <summary>The first plan's typical and worst-case time, as the planner would show it.</summary>
    public TravelEstimate Planned { get; internal set; }

    /// <summary>The segments driven so far, in order; the last one ends at <see cref="Time"/>.</summary>
    public IReadOnlyList<DriveLeg> Legs => legs;

    /// <summary>What happened so far, in order.</summary>
    public IReadOnlyList<DriveEvent> Events => events;

    /// <summary>The time the legs take on an empty road.</summary>
    public double FreeFlowSeconds { get; private set; }

    /// <summary>The time beyond free flow, by cause, over every leg so far.</summary>
    public DelaySplit Delay => delay;

    /// <summary>The route the driver means to drive from <see cref="Node"/>.</summary>
    internal RoutePlan Plan { get; }

    /// <summary>The next step of <see cref="Plan"/>.</summary>
    internal int Step { get; set; }

    /// <summary>The knowledge version <see cref="Plan"/> was made with.</summary>
    internal int Version { get; set; }

    /// <summary>The driver's first name, for notes.</summary>
    internal string Who { get; }

    /// <summary>Incidents and jams already radioed in on this drive.</summary>
    internal HashSet<string> Seen { get; } = new(StringComparer.Ordinal);

    /// <summary>The whole drive, once it has ended.</summary>
    /// <returns>The result.</returns>
    public DriveResult ToResult() => new()
    {
        Depart = Depart,
        End = Time,
        Arrived = Status == DriveStatus.Arrived,
        Planned = Planned,
        Legs = legs.ToArray(),
        Events = events.ToArray(),
        FreeFlowSeconds = FreeFlowSeconds,
        Delay = delay,
    };

    internal void Add(DriveEvent driveEvent) => events.Add(driveEvent);

    internal void Add(DriveLeg leg)
    {
        legs.Add(leg);
        delay.Add(leg.Delay);
        FreeFlowSeconds += leg.FreeFlowSeconds;
    }
}
