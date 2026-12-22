namespace GemberMarket.Presentation.World.Rules;

/// <summary>Something that stands somewhere: a mill, a turbine, a lighthouse.</summary>
internal sealed record StandingRule
{
    /// <summary>Its middle.</summary>
    public required IReadOnlyList<double> At { get; init; }

    /// <summary>The way it faces, in degrees: 0 is east and 90 south.</summary>
    public required double Turn { get; init; }
}
