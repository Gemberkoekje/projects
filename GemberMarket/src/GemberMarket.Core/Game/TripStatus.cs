namespace GemberMarket.Core.Game;

/// <summary>Where a trip stands.</summary>
internal enum TripStatus
{
    None = 0,
    Planned,
    WaitingToLoad,
    Loading,
    Driving,
    Break,
    WaitingForSlot,
    Unloading,
    Back,
}
