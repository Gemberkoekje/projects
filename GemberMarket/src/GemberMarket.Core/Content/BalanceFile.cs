namespace GemberMarket.Core.Content;

/// <summary>content/balance.json: the numbers rules use (BUILD_BRIEF §6). S1 added the traffic, routing and radio sections; S2 the day simulation's.</summary>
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

    /// <summary>Store demand.</summary>
    public required DemandBalance Demand { get; init; }

    /// <summary>Owners' orders.</summary>
    public required OrdersBalance Orders { get; init; }

    /// <summary>Loading, unloading and charging.</summary>
    public required OperationsBalance Operations { get; init; }

    /// <summary>Driving-time rules, wages and the staff meters.</summary>
    public required StaffBalance Staff { get; init; }

    /// <summary>Running costs.</summary>
    public required MoneyBalance Money { get; init; }

    /// <summary>Owners' goodwill.</summary>
    public required GoodwillBalance Goodwill { get; init; }
}
