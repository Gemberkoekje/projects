namespace GemberMarket.Core.Content;

/// <summary>How owners order (BUILD_BRIEF §6.6).</summary>
public sealed record OrdersBalance
{
    /// <summary>An owner orders so a day starts with this many days of their forecast.</summary>
    public required double TargetDays { get; init; }

    /// <summary>One entry per personality.</summary>
    public required IReadOnlyList<PersonalityBalance> Personalities { get; init; }
}
