using GemberMarket.Core.Stores;

namespace GemberMarket.Core.Content;

/// <summary>A franchise owner in <c>owners.json</c> (BUILD_BRIEF §6.9).</summary>
public sealed record OwnerEntry
{
    /// <summary>The owner's id.</summary>
    public required string Id { get; init; }

    /// <summary>Their name.</summary>
    public required string Name { get; init; }

    /// <summary>How they order and react.</summary>
    public required OwnerPersonality Personality { get; init; }

    /// <summary>Goodwill at the start of a scenario, 0 to 100.</summary>
    public required int Goodwill { get; init; }

    /// <summary>The chain's credibility with them at the start, 0 to 100.</summary>
    public required int Credibility { get; init; }
}
