namespace GemberMarket.Presentation.World.Rules;

/// <summary>A wood.</summary>
internal sealed record WoodRule
{
    /// <summary>Its outline.</summary>
    public required IReadOnlyList<IReadOnlyList<double>> Outline { get; init; }

    /// <summary>What grows there.</summary>
    public required WoodKind Kind { get; init; }
}
