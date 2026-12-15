namespace GemberMarket.Core.Events;

/// <summary>What a <see cref="GameEvent"/> records (BUILD_BRIEF §5.4). One fact per event.</summary>
public enum EventKind
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>The scenario started: day 1's plan phase opens.</summary>
    ScenarioStarted,

    /// <summary>A day's plan phase opened.</summary>
    DayStarted,

    /// <summary>An owner ordered a line for a delivery day.</summary>
    OrderPlaced,

    /// <summary>The player created a trip.</summary>
    TripCreated,

    /// <summary>The player changed a trip's stops, loads, departure or driver.</summary>
    TripChanged,

    /// <summary>The player deleted a trip.</summary>
    TripDeleted,

    /// <summary>The player ordered depot stock from the supplier.</summary>
    DepotStockOrdered,

    /// <summary>The player changed which event kinds pause the clock.</summary>
    AutoPauseSet,

    /// <summary>The plan passed its checks and the clock started.</summary>
    PlanCommitted,

    /// <summary>Supplier stock reached the depot.</summary>
    DepotStockArrived,

    /// <summary>Roadworks or a local event became known.</summary>
    IncidentAnnounced,

    /// <summary>A demand event such as a heatwave or a promotion became known.</summary>
    DemandEventAnnounced,

    /// <summary>An incident began on the road.</summary>
    IncidentStarted,

    /// <summary>An incident ended.</summary>
    IncidentEnded,

    /// <summary>A traffic bulletin with news went out.</summary>
    BroadcastAired,

    /// <summary>A driver heard a bulletin with news for them.</summary>
    DriverHeard,

    /// <summary>A driver drove into a queue and radioed it in.</summary>
    DriverCalledIn,

    /// <summary>The control room learnt of an incident, from the radio or a driver: it is on the player's map.</summary>
    IncidentReported,

    /// <summary>A store opened.</summary>
    StoreOpened,

    /// <summary>A store closed.</summary>
    StoreClosed,

    /// <summary>A van was loaded at the depot.</summary>
    TripLoaded,

    /// <summary>A van left the depot or a stop.</summary>
    TripDeparted,

    /// <summary>A driver chose roads, with their note.</summary>
    RouteChosen,

    /// <summary>A driver chose other roads on the way, with their note.</summary>
    Rerouted,

    /// <summary>A driver found no legal route from where they were.</summary>
    DriverStuck,

    /// <summary>Delay on the way to a stop or the depot, by cause.</summary>
    DelayAccrued,

    /// <summary>A driver took the break the driving-time rules require.</summary>
    BreakTaken,

    /// <summary>A van reached a stop.</summary>
    StopArrived,

    /// <summary>A van waited at a stop for the slot to open.</summary>
    WaitedForSlot,

    /// <summary>A van reached a store after its last slot of the day.</summary>
    SlotMissed,

    /// <summary>A store refused goods; they stay on the van and go back to the depot.</summary>
    DeliveryRefused,

    /// <summary>Goods went into a store: for today's order, early for tomorrow's, or extra.</summary>
    Delivered,

    /// <summary>A store threw out unpaid stock to make room for ordered goods.</summary>
    StockThrownOut,

    /// <summary>A store paid for goods.</summary>
    PaymentReceived,

    /// <summary>A shelf ran empty while customers wanted the line.</summary>
    ShelfEmptied,

    /// <summary>An empty shelf was filled again.</summary>
    ShelfRestocked,

    /// <summary>Sales a store lost to an empty shelf.</summary>
    LostSales,

    /// <summary>What a store sold of a line in a day.</summary>
    DaySales,

    /// <summary>A store got less than an owner's order by closing time.</summary>
    ShortDelivered,

    /// <summary>A batch passed its date and was thrown away.</summary>
    BatchSpoiled,

    /// <summary>The chain paid for something.</summary>
    CostIncurred,

    /// <summary>A van came back to the depot.</summary>
    TripReturned,

    /// <summary>An owner's goodwill changed.</summary>
    GoodwillChanged,

    /// <summary>A driver's fatigue changed.</summary>
    FatigueChanged,

    /// <summary>The clock stopped on an auto-pause event kind.</summary>
    AutoPauseTriggered,

    /// <summary>Every trip was back and the stores had closed: the review opened.</summary>
    DayEnded,

    /// <summary>The last day's review was closed.</summary>
    ScenarioEnded,
}
