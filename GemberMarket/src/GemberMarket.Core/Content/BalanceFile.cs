namespace GemberMarket.Core.Content;

/// <summary>content/balance.json: the numbers rules use (BUILD_BRIEF §6). S1 adds the traffic, routing and radio sections; later milestones add theirs.</summary>
public sealed record BalanceFile
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>The game clock.</summary>
    public required ClockBalance Clock { get; init; }

    /// <summary>The traffic model.</summary>
    public required TrafficBalance Traffic { get; init; }

    /// <summary>Route choice.</summary>
    public required RoutingBalance Routing { get; init; }

    /// <summary>The radio.</summary>
    public required RadioBalance Radio { get; init; }
}
