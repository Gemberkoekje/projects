using System.Reflection;
using GemberMarket.Core.Events;
using GemberMarket.Core.Game;

namespace GemberMarket.Core.Text;

/// <summary>
/// The keys and tokens of the planning screen's texts in <c>text/ui.json</c> (BUILD_BRIEF §8.1). The screen asks for
/// these constants only; content validation checks every key is there and uses only these tokens.
/// </summary>
public static class UiTextKeys
{
    /// <summary>The top bar's title.</summary>
    public const string Title = "title";

    /// <summary>The balance in the top bar.</summary>
    public const string Balance = "balance";

    /// <summary>The plan phase's name.</summary>
    public const string PhasePlan = "phase.plan";

    /// <summary>The running phase's name.</summary>
    public const string PhaseRunning = "phase.running";

    /// <summary>The running phase while it is quiet (no trip loading, on the road or at a store) and the clock is paused.</summary>
    public const string PhaseQuiet = "phase.quiet";

    /// <summary>The running phase while it is quiet and the clock fast-forwards to the next trip's loading or the day's end.</summary>
    public const string PhaseQuietFast = "phase.quietFast";

    /// <summary>The review phase's name.</summary>
    public const string PhaseReview = "phase.review";

    /// <summary>The ended phase's name.</summary>
    public const string PhaseEnded = "phase.ended";

    /// <summary>Button: start the day.</summary>
    public const string StartDay = "startDay";

    /// <summary>Button: end the day.</summary>
    public const string EndDay = "endDay";

    /// <summary>Button: on to the next day.</summary>
    public const string NextDay = "nextDay";

    /// <summary>Button: pause the clock.</summary>
    public const string Pause = "pause";

    /// <summary>Button: a clock speed.</summary>
    public const string Speed = "speed";

    /// <summary>Message: the clock paused itself on an event.</summary>
    public const string Paused = "paused";

    /// <summary>Message: a command was refused.</summary>
    public const string Refused = "refused";

    /// <summary>Message: the day can't end while trips are out.</summary>
    public const string TripsStillOut = "tripsStillOut";

    /// <summary>Message: the scenario is over.</summary>
    public const string ScenarioEnded = "scenarioEnded";

    /// <summary>Heading: the day's trips.</summary>
    public const string TripsHeading = "trips.heading";

    /// <summary>No trips planned yet.</summary>
    public const string TripsNone = "trips.none";

    /// <summary>Button: a new trip.</summary>
    public const string TripsNew = "trips.new";

    /// <summary>Label: the vehicle of a new trip.</summary>
    public const string TripVehicle = "trip.vehicle";

    /// <summary>Label: a trip's driver.</summary>
    public const string TripDriver = "trip.driver";

    /// <summary>A trip's title.</summary>
    public const string TripTitle = "trip.title";

    /// <summary>A trip's estimated times.</summary>
    public const string TripSummary = "trip.summary";

    /// <summary>A trip the planner can't time yet.</summary>
    public const string TripNoEstimate = "trip.noEstimate";

    /// <summary>Label: a trip's departure.</summary>
    public const string TripDepart = "trip.depart";

    /// <summary>Button: delete a trip.</summary>
    public const string TripDelete = "trip.delete";

    /// <summary>A trip and where it stands, while the day runs.</summary>
    public const string TripRunning = "trip.running";

    /// <summary>Heading: a trip's stops.</summary>
    public const string StopsHeading = "stops.heading";

    /// <summary>A stop's title.</summary>
    public const string StopTitle = "stop.title";

    /// <summary>A stop's estimated times.</summary>
    public const string StopTimes = "stop.times";

    /// <summary>A stop the plan reaches after the store's last slot.</summary>
    public const string StopAfterSlot = "stop.afterSlot";

    /// <summary>A stop without an estimate.</summary>
    public const string StopNoEstimate = "stop.noEstimate";

    /// <summary>A stop the van has reached and not finished yet, while the day runs.</summary>
    public const string StopHere = "stop.here";

    /// <summary>Button: add a stop.</summary>
    public const string StopAdd = "stop.add";

    /// <summary>Button: move a stop earlier.</summary>
    public const string StopUp = "stop.up";

    /// <summary>Button: move a stop later.</summary>
    public const string StopDown = "stop.down";

    /// <summary>Button: remove a stop.</summary>
    public const string StopRemove = "stop.remove";

    /// <summary>Button: load the store's order for today.</summary>
    public const string StopFill = "stop.fill";

    /// <summary>A line's order and stock at a stop's store.</summary>
    public const string LoadInfo = "load.info";

    /// <summary>Heading: the depot.</summary>
    public const string DepotHeading = "depot.heading";

    /// <summary>A line at the depot.</summary>
    public const string DepotLine = "depot.line";

    /// <summary>Button: order stock for the depot.</summary>
    public const string DepotOrder = "depot.order";

    /// <summary>Stock ordered for the depot.</summary>
    public const string DepotOrdered = "depot.ordered";

    /// <summary>Heading: what stops the day from starting.</summary>
    public const string ProblemsHeading = "problems.heading";

    /// <summary>Nothing stops the day from starting.</summary>
    public const string ProblemsNone = "problems.none";

    /// <summary>Heading: what has happened today.</summary>
    public const string LogHeading = "log.heading";

    /// <summary>A van's label on the map.</summary>
    public const string MapVan = "map.van";

    /// <summary>Button and title: the area in play.</summary>
    public const string MapYourArea = "map.yourArea";

    /// <summary>Button: the whole region.</summary>
    public const string MapWholeRegion = "map.wholeRegion";

    /// <summary>Legend: a hatched area is planned.</summary>
    public const string LegendPlanned = "legend.planned";

    /// <summary>Legend: a letter is a plot for a distribution centre.</summary>
    public const string LegendPlot = "legend.plot";

    /// <summary>Legend: a diamond is a narrow stretch of motorway.</summary>
    public const string LegendNarrow = "legend.narrow";

    /// <summary>Under the name of a planned city.</summary>
    public const string PlannedCity = "planned.city";

    /// <summary>Under the name of a planned town.</summary>
    public const string PlannedTown = "planned.town";

    /// <summary>Under the name of a planned village.</summary>
    public const string PlannedVillage = "planned.village";

    /// <summary>Under the name of anything else that is planned, such as the airport.</summary>
    public const string PlannedSite = "planned.site";

    /// <summary>The tokens the screen's templates may use.</summary>
    public static readonly string[] Tokens =
    [
        "scenario", "day", "days", "weekday", "amount", "speed", "text", "trip", "vehicle", "driver", "load", "depart",
        "back", "km", "cages", "capacity", "index", "store", "arrival", "slot", "done", "due", "tomorrow", "stock", "line",
        "planned", "perCage", "cases", "time", "status", "minutes",
    ];

    /// <summary>The events the screen's log shows, each with a template <see cref="LogKey"/>.</summary>
    public static readonly EventKind[] LoggedKinds =
    [
        EventKind.DepotStockArrived, EventKind.IncidentAnnounced, EventKind.DemandEventAnnounced, EventKind.TripLoaded,
        EventKind.TripDeparted, EventKind.BroadcastAired, EventKind.DriverCalledIn, EventKind.Rerouted, EventKind.DriverStuck,
        EventKind.IncidentReported, EventKind.BreakTaken, EventKind.StopArrived, EventKind.WaitedForSlot, EventKind.SlotMissed,
        EventKind.Delivered, EventKind.DeliveryRefused, EventKind.ShortDelivered, EventKind.ShelfEmptied,
        EventKind.StockThrownOut, EventKind.BatchSpoiled, EventKind.TripReturned, EventKind.DayEnded,
    ];

    /// <summary>Every key <c>text/ui.json</c> needs.</summary>
    public static IReadOnlyList<string> All { get; } =
        typeof(UiTextKeys).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => f.GetRawConstantValue())
            .OfType<string>()
            .Concat(LoggedKinds.Select(LogKey))
            .Concat(Enum.GetValues<TripStatus>().Where(s => s != TripStatus.None).Select(StatusKey))
            .Concat(Enum.GetValues<StopState>().Where(s => s != StopState.None).Select(StopStateKey))
            .ToList();

    /// <summary>The key of an event's line in the log.</summary>
    /// <param name="kind">The event's kind.</param>
    /// <returns>Such as <c>log.tripDeparted</c>.</returns>
    public static string LogKey(EventKind kind) => "log." + Camel(kind.ToString());

    /// <summary>The key of a trip status's name.</summary>
    /// <param name="status">The status.</param>
    /// <returns>Such as <c>status.waitingForSlot</c>.</returns>
    public static string StatusKey(TripStatus status) => "status." + Camel(status.ToString());

    /// <summary>The key of a stop's line while the day runs, by what became of it.</summary>
    /// <param name="state">The stop's state.</param>
    /// <returns>Such as <c>stopState.delivered</c>.</returns>
    public static string StopStateKey(StopState state) => "stopState." + Camel(state.ToString());

    private static string Camel(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
