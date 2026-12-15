namespace GemberMarket.Core.Commands;

/// <summary>Gives a trip another driver.</summary>
public sealed record AssignDriver : GameCommand
{
    /// <summary>The trip's id.</summary>
    public required string Trip { get; init; }

    /// <summary>The driver's id.</summary>
    public required string Driver { get; init; }
}
