using System.Security.Cryptography;
using System.Text;
using GemberMarket.Core.Causes;
using GemberMarket.Core.Content;
using GemberMarket.Core.Events;
using GemberMarket.Core.Fleet;
using GemberMarket.Core.Goods;
using GemberMarket.Core.Map;
using GemberMarket.Core.Review;
using GemberMarket.Core.Routing;
using GemberMarket.Core.Saves;
using GemberMarket.Core.Staff;
using GemberMarket.Core.Stores;
using GemberMarket.Core.Traffic;
using GemberMarket.Core.Visual;

namespace GemberMarket.Core.Game;

/// <summary>
/// One scenario being played (BUILD_BRIEF §5): every rule and all state. Godot and the bots send commands through
/// <see cref="Handle"/> and move the clock with <see cref="Advance"/>; everything that happens goes into
/// <see cref="Events"/>, every failure with a cause in <see cref="Causes"/>. Deterministic: the same content, scenario,
/// seed and timestamped commands give the same log, whatever steps the clock is advanced in.
/// </summary>
public sealed partial class GameSession : IFrameSource
{
    /// <summary>The save format this build writes and reads.</summary>
    public const int SaveFormatVersion = 1;

    private const int BlockSeconds = 15 * 60;
    private const string DepotSiteKind = "depot";

    private readonly PriorityQueue<Happening, (int Time, long Sequence)> queue = new();
    private readonly List<GameEvent> events = [];
    private readonly List<Cause> causes = [];
    private readonly List<LoggedCommand> commands = [];
    private readonly List<DayReview> reviews = [];
    private readonly HashSet<EventKind> autoPause = [EventKind.IncidentReported];
    private readonly LineEntry[] lines;
    private readonly Dictionary<string, int> lineIndex = new(StringComparer.Ordinal);
    private readonly StoreState[] stores;
    private readonly OwnerState[] owners;
    private readonly VehicleState[] vehicles;
    private readonly DriverState[] drivers;
    private readonly List<Batch>[] depot;
    private readonly List<Trip> trips = [];
    private readonly Incident[] incidents;
    private readonly bool[] reported;
    private readonly CurveTrafficModel model;
    private readonly RoadGraph graph;
    private readonly Router router;
    private readonly TrafficRadio radio;
    private readonly DriveSimulator simulator;
    private readonly RoutePlan scratchPlan;
    private readonly int depotNode;
    private readonly string depotName;
    private TrafficKnowledge controlRoom;
    private long nextHappening;
    private long ran;
    private long nextBatch;
    private int tripNumber;
    private bool paused;
    private int dayStartEvent;
    private int[] depotAtDayStart;

    private GameSession(GameContent content, ScenarioFile scenario, ulong seed)
    {
        Content = content;
        Scenario = scenario;
        Seed = seed;
        var map = content.Map;
        var traffic = content.Traffic;

        lines = scenario.Lines.Select(content.Line).ToArray();
        for (var i = 0; i < lines.Length; i++)
        {
            lineIndex[lines[i].Id] = i;
        }

        var ownerList = new List<OwnerState>();
        stores = new StoreState[scenario.Stores.Count];
        for (var s = 0; s < stores.Length; s++)
        {
            var entry = content.Store(scenario.Stores[s]);
            var owner = ownerList.FirstOrDefault(o => o.Entry.Id == entry.Owner);
            if (owner is null)
            {
                var ownerEntry = content.Owner(entry.Owner);
                owner = new OwnerState(ownerEntry, content.Personality(ownerEntry.Personality));
                ownerList.Add(owner);
            }

            var site = map.File.Sites.First(site => site.Id == entry.Id);
            map.TryGetNode(site.Node, out var node);
            var storeLines = lines.Select((line, i) => new StoreLineState(
                i, line, entry.Demand.FirstOrDefault(d => d.Line == line.Id)?.CasesPerDay ?? 0)).ToArray();
            var index = content.Stores.Stores.ToList().FindIndex(x => x.Id == entry.Id);
            stores[s] = new StoreState(
                index, entry, node, site.Name, owner, storeLines, ProfileIntegral(entry.Open.Start.Seconds, entry.Open.End.Seconds));
        }

        owners = ownerList.ToArray();
        vehicles = scenario.Fleet.Select((f, i) => new VehicleState(i, f, traffic.VehicleType(f.Type))).ToArray();
        drivers = scenario.Drivers.Select((id, i) =>
        {
            var entry = traffic.Driver(id);
            return new DriverState(i, entry, Numbers.Staff.StartTrust, DriverProfile.NewKnowledge(map, traffic, entry));
        }).ToArray();
        depot = lines.Select(_ => new List<Batch>()).ToArray();
        depotAtDayStart = new int[lines.Length];

        var depotSite = map.File.Sites.First(s => s.Kind == SiteKind.Depot);
        map.TryGetNode(depotSite.Node, out depotNode);
        depotName = depotSite.Name;

        incidents = scenario.Incidents.Select(MakeIncident).ToArray();
        reported = new bool[incidents.Length];
        model = new CurveTrafficModel(map, traffic, seed, incidents);
        graph = new RoadGraph(map);
        router = new Router(graph, model);
        radio = new TrafficRadio(model, traffic);
        simulator = new DriveSimulator(router, radio, traffic);
        scratchPlan = new RoutePlan(graph);
        controlRoom = new TrafficKnowledge(map.SegmentCount, knowsRushHour: true);
    }

    /// <summary>The content the scenario runs on.</summary>
    public GameContent Content { get; }

    /// <summary>The scenario.</summary>
    public ScenarioFile Scenario { get; }

    /// <summary>The world seed every random draw is keyed by.</summary>
    public ulong Seed { get; }

    /// <summary>Game seconds since the scenario's first midnight.</summary>
    public int Now { get; private set; }

    /// <summary>Today, from 0; <see cref="ScenarioFile.Days"/> days from the scenario's first.</summary>
    public int Day { get; private set; }

    /// <summary>Where the day stands.</summary>
    public DayPhase Phase { get; private set; }

    /// <summary>The chain's running balance in euros.</summary>
    public decimal Balance { get; private set; }

    /// <summary>Everything that has happened, in order.</summary>
    public IReadOnlyList<GameEvent> Events => events;

    /// <summary>Every cause, by id.</summary>
    public IReadOnlyList<Cause> Causes => causes;

    /// <summary>The accepted commands, stamped with the game time: what a save holds.</summary>
    public IReadOnlyList<LoggedCommand> Commands => commands;

    /// <summary>Each ended day's review, in order.</summary>
    public IReadOnlyList<DayReview> Reviews => reviews;

    /// <summary>The event kinds that stop the clock.</summary>
    public IReadOnlyCollection<EventKind> AutoPause => autoPause;

    /// <summary>
    /// False only while the day runs and one of today's trips isn't back at the depot, including a trip still waiting to
    /// leave.
    /// </summary>
    public bool AllTripsBack => Phase != DayPhase.Running || trips.All(t => t.Day != Day || t.Deleted || t.Back);

    private BalanceFile Numbers => Content.Balance;

    /// <summary>Starts a scenario: day 1's plan phase, with the owners' orders for days 1 and 2 placed.</summary>
    /// <param name="content">The loaded content.</param>
    /// <param name="scenarioId">The scenario's id.</param>
    /// <param name="seed">The world seed.</param>
    /// <returns>The session, in its plan phase.</returns>
    public static GameSession Start(GameContent content, string scenarioId, ulong seed)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(scenarioId);
        var session = new GameSession(content, content.Scenario(scenarioId), seed);
        session.Begin();
        return session;
    }

    /// <summary>Plays a save back: starts its scenario and repeats its commands at their times (BUILD_BRIEF §5.6).</summary>
    /// <param name="content">The loaded content.</param>
    /// <param name="save">The save.</param>
    /// <returns>The session at the save's time.</returns>
    public static GameSession Load(GameContent content, SaveGame save)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(save);
        if (save.FormatVersion != SaveFormatVersion)
        {
            throw new InvalidDataException($"The save is format {save.FormatVersion}; this build reads format {SaveFormatVersion}.");
        }

        var session = Start(content, save.Scenario, save.Seed);
        foreach (var logged in save.Commands)
        {
            session.ReplayTo(logged.Step, logged.Time);
            var result = session.Handle(logged.Command);
            if (!result.Accepted)
            {
                throw new InvalidDataException(
                    $"The save's {logged.Command.GetType().Name} at {GameTime.Format(logged.Time)} was refused on replay: {result.Rejections[0].Text}");
            }
        }

        session.ReplayTo(save.Step, save.Time);
        return session;
    }

    /// <summary>The save for where the session is now.</summary>
    /// <returns>The format version, scenario, seed, time and command log.</returns>
    public SaveGame Save() => new()
    {
        FormatVersion = SaveFormatVersion,
        Scenario = Scenario.Id,
        Seed = Seed,
        Time = Now,
        Step = ran,
        Commands = commands.ToArray(),
    };

    /// <summary>A SHA-256 of every event's log line: two sessions with the same hash had the same days.</summary>
    /// <returns>Lowercase hex.</returns>
    public string LogHash()
    {
        var text = new StringBuilder();
        foreach (var gameEvent in events)
        {
            text.Append(gameEvent.ToLogLine()).Append('\n');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    /// <summary>
    /// Runs the clock to a game time while the day is running, handling everything due in (time, order) order. It stops
    /// early, at the moment it happened, when an event of an auto-pause kind is logged, and never passes the day's end
    /// once every trip is back. Outside the running phase the clock is stopped and nothing happens.
    /// </summary>
    /// <param name="to">Game seconds to run to.</param>
    /// <returns>Where the clock stopped and why.</returns>
    public AdvanceResult Advance(int to)
    {
        if (Phase != DayPhase.Running)
        {
            return new AdvanceResult(Now, -1);
        }

        while (true)
        {
            var target = Math.Min(to, AllTripsBack ? DayEndTime : GameTime.At(Day + 1, ClockTime.Midnight) - 1);
            if (!queue.TryPeek(out _, out var when) || when.Time > target)
            {
                Now = Math.Max(Now, target);
                return new AdvanceResult(Now, -1);
            }

            var pausedOn = RunNext();
            if (pausedOn >= 0)
            {
                return new AdvanceResult(Now, pausedOn);
            }
        }
    }

    // Runs the next happening; if it logs an event of an auto-pause kind, logs the pause and returns that event's sequence.
    private long RunNext()
    {
        queue.TryDequeue(out var happening, out var when);
        Now = when.Time;
        var pauseAt = events.Count;
        paused = false;
        Run(happening);
        if (!paused)
        {
            return -1;
        }

        paused = false;
        var pausedOn = events.Skip(pauseAt).First(e => autoPause.Contains(e.Kind));
        Log(new GameEvent { Sequence = 0, Time = Now, Kind = EventKind.AutoPauseTriggered, Text = pausedOn.Kind.ToString() });
        return pausedOn.Sequence;
    }

    private int DayEndTime => GameTime.At(Day, Numbers.Clock.DayEnd);

    private int PlanTime(int day) => GameTime.At(day, Numbers.Clock.PlanTime);

    // A replay's step: runs happenings, past auto-pauses, until as many have run as had when the save logged a command,
    // so a command given at a pause falls between the same two happenings of that second; then the clock as it was.
    private void ReplayTo(long step, int time)
    {
        while (ran < step)
        {
            if (queue.Count == 0)
            {
                throw new InvalidDataException($"The save expects {step} happenings by {GameTime.Format(time)}; only {ran} could run.");
            }

            RunNext();
        }

        Now = Math.Max(Now, time);
    }

    // Runs every happening up to a time without pausing: the rest of a day at EndDay, the night at NextDay.
    private void RunThrough(int to)
    {
        while (queue.TryPeek(out var happening, out var when) && when.Time <= to)
        {
            queue.Dequeue();
            Now = when.Time;
            Run(happening);
        }

        paused = false;
        Now = Math.Max(Now, to);
    }

    private void Schedule(int time, HappeningKind kind, int a = 0, int b = 0) =>
        queue.Enqueue(new Happening(kind, a, b), (time, nextHappening++));

    private void Run(Happening happening)
    {
        ran++;
        switch (happening.Kind)
        {
            case HappeningKind.IncidentStart:
                var started = incidents[happening.A];
                Log(EventKind.IncidentStarted, e => e with { Incident = started.Id, Text = started.Road });
                break;
            case HappeningKind.IncidentEnd:
                var ended = incidents[happening.A];
                Log(EventKind.IncidentEnded, e => e with { Incident = ended.Id, Text = ended.Road });
                break;
            case HappeningKind.RadioAiring:
                Air((RadioStation)happening.A);
                break;
            case HappeningKind.StoreOpen:
                OpenStore(stores[happening.A]);
                break;
            case HappeningKind.SalesBlock:
                Sell(stores[happening.A], happening.B);
                break;
            case HappeningKind.StoreClose:
                CloseStore(stores[happening.A]);
                break;
            case HappeningKind.TripLoad:
                TryLoad(trips[happening.A]);
                break;
            case HappeningKind.TripDepart:
                Depart(trips[happening.A]);
                break;
            case HappeningKind.TripStep:
                StepDrive(trips[happening.A]);
                break;
            case HappeningKind.TripUnload:
                StartUnloading(trips[happening.A]);
                break;
            case HappeningKind.TripStopDone:
                FinishStop(trips[happening.A]);
                break;
            case HappeningKind.DepotArrival:
                ArriveAtDepot(happening.A, happening.B);
                break;
            default:
                throw new InvalidOperationException($"No handler for {happening.Kind}.");
        }
    }

    private GameEvent Log(GameEvent gameEvent)
    {
        var logged = gameEvent with { Sequence = events.Count };
        events.Add(logged);
        if (autoPause.Contains(logged.Kind) && Phase == DayPhase.Running)
        {
            paused = true;
        }

        return logged;
    }

    private GameEvent Log(EventKind kind, Func<GameEvent, GameEvent> fill) =>
        Log(fill(new GameEvent { Sequence = 0, Time = Now, Kind = kind }));

    private Incident MakeIncident(ScenarioIncident entry)
    {
        var map = Content.Map;
        var start = GameTime.At(entry.Day - 1, entry.Start);
        var end = GameTime.At(entry.Day - 1, entry.End);
        var segments = entry.Segments.Select(map.SegmentIndexOf).ToArray();
        return entry.Kind == IncidentKind.Accident
            ? Incident.Accident(map, Numbers.Traffic, entry.Id, segments[0], start, end)
            : Incident.Announced(map, Numbers.Traffic, entry.Id, entry.Kind, segments, start, end, PlanTime(entry.AnnouncedDay - 1));
    }
}
