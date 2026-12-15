namespace GemberMarket.Core.Commands;

/// <summary>Removes a stop and its loads from a trip.</summary>
public sealed record RemoveStop : GameCommand
{
    /// <summary>The trip's id.</summary>
    public required string Trip { get; init; }

    /// <summary>The stop's index.</summary>
    public required int Index { get; init; }
}
