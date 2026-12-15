namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// The chain's livery (BUILD_BRIEF §8.1 colours): the store front's sign, and the colours tools/blender reads
/// for the hero assets, so they match.
/// </summary>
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

    /// <summary>The sign's font, e.g. res://fonts/SpaceGrotesk/SpaceGrotesk-Bold.ttf.</summary>
    public required string Font { get; init; }
}
