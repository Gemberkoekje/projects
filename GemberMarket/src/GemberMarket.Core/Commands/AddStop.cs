namespace GemberMarket.Core.Commands;

/// <summary>Adds a store to a trip's stops; the driver picks the roads.</summary>
public sealed record AddStop : GameCommand
{
    /// <summary>The trip's id.</summary>
    public required string Trip { get; init; }

    /// <summary>The store's id.</summary>
    public required string Store { get; init; }

    /// <summary>Where the stop goes, from 0; the number of stops adds it at the end.</summary>
    public required int Index { get; init; }
}
