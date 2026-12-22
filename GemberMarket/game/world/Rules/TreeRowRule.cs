namespace GemberMarket.Presentation.World.Rules;

/// <summary>A row of trees. Lengths in metres.</summary>
internal sealed record TreeRowRule
{
    /// <summary>The line they stand on.</summary>
    public required IReadOnlyList<IReadOnlyList<double>> Line { get; init; }

    /// <summary>The distance between two trees.</summary>
    public required double Step { get; init; }

    /// <summary>The chance that one is missing.</summary>
    public double Gaps { get; init; }

    /// <summary>What they are.</summary>
    public required WoodKind Kind { get; init; }
}
