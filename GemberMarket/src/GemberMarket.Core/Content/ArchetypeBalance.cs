using GemberMarket.Core.Staff;

namespace GemberMarket.Core.Content;

/// <summary>One driver archetype's road choice: cost = expected time + spreadWeight × (worst case − expected).</summary>
public sealed record ArchetypeBalance
{
    /// <summary>The archetype these numbers are for.</summary>
    public required DriverArchetype Archetype { get; init; }

    /// <summary>λ, the weight on the spread: 0 looks only at expected time.</summary>
    public required double SpreadWeight { get; init; }

    /// <summary>True when the driver's estimates use the congestion curves; false plans on free-flow times (the satnav into rush hour), except on roads the advisory reported jammed.</summary>
    public required bool KnowsRushHour { get; init; }
}
