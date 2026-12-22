namespace GemberMarket.Presentation.World.Rules;

/// <summary>A bridge for a road that crosses wide or low-lying water. Lengths in metres.</summary>
internal sealed record BigBridgeRule
{
    /// <summary>The middle of its deck.</summary>
    public required IReadOnlyList<IReadOnlyList<double>> Line { get; init; }

    /// <summary>Half the width of its deck.</summary>
    public required double Half { get; init; }

    /// <summary>How it is built.</summary>
    public required BigBridgeKind Kind { get; init; }

    /// <summary>The distance between two piers.</summary>
    public required double Piers { get; init; }

    /// <summary>Where along the line the arch starts and ends; empty without one.</summary>
    public IReadOnlyList<double> Arch { get; init; } = [];
}
