using GemberMarket.Core.Stores;

namespace GemberMarket.Core.Content;

/// <summary>The numbers behind an owner personality (BUILD_BRIEF §6.6, §6.9).</summary>
public sealed record PersonalityBalance
{
    /// <summary>The personality.</summary>
    public required OwnerPersonality Personality { get; init; }

    /// <summary>The owner orders as if demand were this much higher.</summary>
    public required double ForecastFactor { get; init; }

    /// <summary>True if the owner orders without looking at the room the goods need.</summary>
    public required bool IgnoresRoom { get; init; }

    /// <summary>Goodwill losses are multiplied by this.</summary>
    public required double GoodwillFactor { get; init; }

    /// <summary>True if the owner blames the chain for waste they ordered themselves.</summary>
    public required bool BlamesOwnWaste { get; init; }
}
