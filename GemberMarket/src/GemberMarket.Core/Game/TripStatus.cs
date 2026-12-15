namespace GemberMarket.Core.Game;

/// <summary>Where a trip stands.</summary>
public enum TripStatus
{
    /// <summary>No status.</summary>
    None = 0,

    /// <summary>Planned; the day hasn't reached its loading.</summary>
    Planned,

    /// <summary>Its loading time has come, but the vehicle or driver is still out.</summary>
    WaitingToLoad,

    /// <summary>Being loaded at the depot.</summary>
    Loading,

    /// <summary>On the road.</summary>
    Driving,

    /// <summary>The driver is on a break.</summary>
    Break,

    /// <summary>At a store, waiting for its slot to open.</summary>
    WaitingForSlot,

    /// <summary>Unloading at a store.</summary>
    Unloading,

    /// <summary>Back at the depot.</summary>
    Back,
}
