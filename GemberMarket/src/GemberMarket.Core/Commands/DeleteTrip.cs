namespace GemberMarket.Core.Commands;

/// <summary>Deletes a trip from today's plan.</summary>
public sealed record DeleteTrip : GameCommand
{
    /// <summary>The trip's id.</summary>
    public required string Trip { get; init; }
}
