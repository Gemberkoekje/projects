namespace GemberMarket.Core.Causes;

/// <summary>
/// The typed causes of the MVP (BUILD_BRIEF §5.4). Every failure and every delay carries one; there is no
/// "unknown". S1 produces the traffic causes; S2 adds the rest.
/// </summary>
public enum CauseKind
{
    /// <summary>Not set; never on a recorded cause.</summary>
    None,

    /// <summary>The congestion curve's rush hour on the road at that time (foreseeable).</summary>
    RushHour,

    /// <summary>The trip's random variation, within the road type's spread; below 1 it is time gained.</summary>
    TripVariation,

    /// <summary>An accident (unforeseeable).</summary>
    Accident,

    /// <summary>Roadworks, announced ahead (foreseeable).</summary>
    Roadworks,

    /// <summary>A local event such as a market day (foreseeable).</summary>
    LocalEvent,

    /// <summary>The vehicle left later than planned.</summary>
    LateDeparture,

    /// <summary>The driver's own choice of roads.</summary>
    DriverRouteChoice,

    /// <summary>The driver hadn't heard the news yet: it was on the other station (BUILD_BRIEF §6.4).</summary>
    DriverUninformed,

    /// <summary>A required break under the driving-time rules.</summary>
    DriverBreak,

    /// <summary>A tired driver unloading more slowly.</summary>
    DriverFatigue,

    /// <summary>Loading at the depot.</summary>
    Loading,

    /// <summary>An intervention by the player.</summary>
    PlayerIntervention,

    /// <summary>Not in the plan.</summary>
    NotPlanned,

    /// <summary>The depot ran out of the line.</summary>
    DepotStockout,

    /// <summary>The supplier's truck reached the depot late.</summary>
    SupplierTruckLate,

    /// <summary>The store's backroom had no room.</summary>
    BackroomFull,

    /// <summary>Nobody at the store to receive the goods.</summary>
    NoReceivingStaff,

    /// <summary>The owner ordered more than sold.</summary>
    OwnerOverOrder,

    /// <summary>Goods delivered beyond the order.</summary>
    OverDelivery,

    /// <summary>Goods delivered before their order's day.</summary>
    EarlyDelivery,

    /// <summary>Unpaid stock thrown out to make room for ordered goods.</summary>
    MadeRoom,

    /// <summary>Demand above the usual: a heatwave, a holiday, payday or a promotion.</summary>
    DemandSpike,

    /// <summary>Chilled goods past their date.</summary>
    ShelfLife,
}
