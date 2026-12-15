namespace GemberMarket.Core.Content;

/// <summary>How drivers pick roads (BUILD_BRIEF §6.4).</summary>
public sealed record RoutingBalance
{
    /// <summary>A road the driver doesn't know costs this many times its expected time: drivers use unknown roads only where they must (Q22).</summary>
    public required double UnknownRoadPenalty { get; init; }

    /// <summary>One entry per archetype.</summary>
    public required IReadOnlyList<ArchetypeBalance> Archetypes { get; init; }
}
