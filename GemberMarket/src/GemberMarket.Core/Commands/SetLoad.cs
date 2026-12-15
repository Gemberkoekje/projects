namespace GemberMarket.Core.Commands;

/// <summary>Sets how many cases of a line are dropped at a stop; 0 removes the line from the stop. More than the order is allowed if the store can take it (BUILD_BRIEF §6.6).</summary>
public sealed record SetLoad : GameCommand
{
    /// <summary>The trip's id.</summary>
    public required string Trip { get; init; }

    /// <summary>The stop's index.</summary>
    public required int Stop { get; init; }

    /// <summary>The line's id.</summary>
    public required string Line { get; init; }

    /// <summary>The cases to drop.</summary>
    public required int Cases { get; init; }
}
