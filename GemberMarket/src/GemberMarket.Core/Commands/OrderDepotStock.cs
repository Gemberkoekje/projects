namespace GemberMarket.Core.Commands;

/// <summary>Orders stock for the depot; it arrives at the start of the day the line's lead time later and is paid then (BUILD_BRIEF §6.6).</summary>
public sealed record OrderDepotStock : GameCommand
{
    /// <summary>The line's id.</summary>
    public required string Line { get; init; }

    /// <summary>How many cases.</summary>
    public required int Cases { get; init; }
}
