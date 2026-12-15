using GemberMarket.Core.Game;

namespace GemberMarket.Core.Commands;

/// <summary>Moves a trip's departure from the depot.</summary>
public sealed record SetDeparture : GameCommand
{
    /// <summary>The trip's id.</summary>
    public required string Trip { get; init; }

    /// <summary>When the van leaves the depot, loaded.</summary>
    public required ClockTime Depart { get; init; }
}
