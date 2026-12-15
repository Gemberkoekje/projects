namespace GemberMarket.Core.Commands;

/// <summary>Moves one of a trip's stops to another place in its order.</summary>
public sealed record MoveStop : GameCommand
{
    /// <summary>The trip's id.</summary>
    public required string Trip { get; init; }

    /// <summary>The stop's index now.</summary>
    public required int From { get; init; }

    /// <summary>Its index afterwards.</summary>
    public required int To { get; init; }
}
