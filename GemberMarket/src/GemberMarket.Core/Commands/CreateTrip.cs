using GemberMarket.Core.Game;

namespace GemberMarket.Core.Commands;

/// <summary>Creates a trip for a vehicle and driver, leaving the depot at a time (BUILD_BRIEF §5.3). Its id comes back in the <see cref="Events.EventKind.TripCreated"/> event.</summary>
public sealed record CreateTrip : GameCommand
{
    /// <summary>The vehicle's id in the scenario's fleet.</summary>
    public required string Vehicle { get; init; }

    /// <summary>The driver's id.</summary>
    public required string Driver { get; init; }

    /// <summary>When the van leaves the depot, loaded.</summary>
    public required ClockTime Depart { get; init; }
}
