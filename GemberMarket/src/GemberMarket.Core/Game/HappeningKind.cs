namespace GemberMarket.Core.Game;

/// <summary>Something scheduled on the session's clock.</summary>
internal enum HappeningKind
{
    None = 0,
    IncidentStart,
    IncidentEnd,
    RadioAiring,
    StoreOpen,
    SalesBlock,
    StoreClose,
    TripLoad,
    TripDepart,
    TripStep,
    TripUnload,
    TripStopDone,
    DepotArrival,
}
