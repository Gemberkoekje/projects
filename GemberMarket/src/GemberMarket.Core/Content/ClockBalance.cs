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

    /// <summary>Game seconds that pass in a real second at 1× in the planning view (BUILD_BRIEF §8.1, Q20).</summary>
    public required double GameSecondsPerRealSecond { get; init; }

    /// <summary>The planning view's clock speeds, as multiples of 1×; pause is always there too.</summary>
    public required IReadOnlyList<int> Speeds { get; init; }

    /// <summary>
    /// The planning view's speed, as a multiple of 1×, while the day is quiet: no trip is loading, on the road or at a
    /// store. The clock runs at this speed, or the player's if that is faster, until something happens (S3.1, Q50).
    /// </summary>
    public required int QuietSpeed { get; init; }
}
