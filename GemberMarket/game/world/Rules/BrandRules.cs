namespace GemberMarket.Presentation.World.Rules;

/// <summary>The chain's livery for the placeholder store front (BUILD_BRIEF §8.1 colours).</summary>
internal sealed record BrandRules
{
    /// <summary>The name on the sign.</summary>
    public required string Name { get; init; }

    /// <summary>The livery green.</summary>
    public required string Green { get; init; }

    /// <summary>The livery orange.</summary>
    public required string Orange { get; init; }

    /// <summary>The sign's lettering.</summary>
    public required string Sign { get; init; }
}
