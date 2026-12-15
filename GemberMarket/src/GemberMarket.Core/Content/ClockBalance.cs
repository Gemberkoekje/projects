namespace GemberMarket.Core.Content;

/// <summary>Game-time numbers.</summary>
public sealed record ClockBalance
{
    /// <summary>The time block in game minutes: trip variation is drawn per segment and block, and demand runs in blocks (S2).</summary>
    public required int BlockMinutes { get; init; }
}
