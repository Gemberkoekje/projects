using GemberMarket.Core.Game;

namespace GemberMarket.Core.Content;

/// <summary>Game-time numbers.</summary>
public sealed record ClockBalance
{
    /// <summary>The time block in game minutes: trip variation is drawn per segment and block, and demand runs in blocks (S2).</summary>
    public required int BlockMinutes { get; init; }

    /// <summary>The clock stops at this time each day for planning.</summary>
    public required ClockTime PlanTime { get; init; }

    /// <summary>The day ends at this time once every trip is back, after the stores have closed.</summary>
    public required ClockTime DayEnd { get; init; }
}
