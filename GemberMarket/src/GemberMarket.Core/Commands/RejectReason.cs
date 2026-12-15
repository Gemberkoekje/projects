namespace GemberMarket.Core.Commands;

/// <summary>Why a command was refused (BUILD_BRIEF §5.1). Each has a template in <c>text/rejections.json</c>.</summary>
public enum RejectReason
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>The command doesn't belong in the current phase of the day.</summary>
    WrongPhase,

    /// <summary>No such trip.</summary>
    UnknownTrip,

    /// <summary>No such vehicle in the scenario.</summary>
    UnknownVehicle,

    /// <summary>No such driver in the scenario.</summary>
    UnknownDriver,

    /// <summary>No such store in the scenario.</summary>
    UnknownStore,

    /// <summary>The line isn't in the scenario.</summary>
    UnknownLine,

    /// <summary>The trip has no stop at that index.</summary>
    BadStopIndex,

    /// <summary>A load or an order below zero.</summary>
    NegativeCases,

    /// <summary>The vehicle can't legally reach a store at the time it would get there.</summary>
    NoRoute,

    /// <summary>The line's temperature class isn't the vehicle's.</summary>
    WrongTemperatureClass,

    /// <summary>The trip's loads need more roll cages than the vehicle holds.</summary>
    ExceedsCapacity,

    /// <summary>Today's loads of a line need more than the depot has.</summary>
    DepotStockTooLow,

    /// <summary>The load is more extra stock than the store may take (Q19).</summary>
    ExceedsExtraStockCap,

    /// <summary>The load can never fit in the store.</summary>
    ExceedsStoreRoom,

    /// <summary>A driver would drive longer than the daily limit.</summary>
    ExceedsDrivingTime,

    /// <summary>An electric trip longer than the vehicle's range.</summary>
    ExceedsRange,

    /// <summary>The vehicle would still be out on another trip.</summary>
    VehicleBusy,

    /// <summary>The driver would still be out on another trip.</summary>
    DriverBusy,

    /// <summary>The trip has no driver.</summary>
    NoDriver,

    /// <summary>A departure before the plan time or after the day's end.</summary>
    DepartureOutsideDay,

    /// <summary>The day can't end while a trip is out.</summary>
    TripsStillOut,

    /// <summary>A trip has no stops.</summary>
    TripHasNoStops,

    /// <summary>A trip would come back after the day's end.</summary>
    ReturnsAfterDayEnd,
}
