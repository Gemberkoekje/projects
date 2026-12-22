namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// One landmark (world/sizes.json): it takes the place of the kit's houses on part of a map lot. The map has no
/// lot kind for landmarks (Q34), so the world decides where they stand.
/// </summary>
internal sealed record LandmarkRule
{
    /// <summary>The landmark's id.</summary>
    public required string Id { get; init; }

    /// <summary>What it is.</summary>
    public required LandmarkKind Kind { get; init; }

    /// <summary>The map lot it stands on.</summary>
    public required string Lot { get; init; }

    /// <summary>Where along the lot's front its middle is, 0 (left, seen from the street) to 1.</summary>
    public required double At { get; init; }

    /// <summary>How much of the front it takes, in metres; whole houses make way.</summary>
    public required double Width { get; init; }

    /// <summary>Its size against the kit's own; a village church is about half a town's.</summary>
    public double Scale { get; init; } = 1;
}
