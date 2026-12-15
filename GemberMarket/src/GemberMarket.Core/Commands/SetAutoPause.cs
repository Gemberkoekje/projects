using GemberMarket.Core.Events;

namespace GemberMarket.Core.Commands;

/// <summary>Chooses the event kinds that stop the clock (BUILD_BRIEF §6.1). Allowed in any phase.</summary>
public sealed record SetAutoPause : GameCommand
{
    /// <summary>The kinds; empty turns auto-pause off.</summary>
    public required IReadOnlyList<EventKind> Kinds { get; init; }
}
