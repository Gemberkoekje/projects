namespace GemberMarket.Presentation.World.Rules;

/// <summary>A long bank of earth or stone: a dike, or a groyne in a river. Lengths in metres.</summary>
internal sealed record BankRule
{
    /// <summary>The middle of its top.</summary>
    public required IReadOnlyList<IReadOnlyList<double>> Line { get; init; }

    /// <summary>Half the width of its top.</summary>
    public required double Half { get; init; }

    /// <summary>The height of its top.</summary>
    public required double Top { get; init; }

    /// <summary>How many metres its sides go out for every metre down.</summary>
    public required double Slope { get; init; }

    /// <summary>Whether a path runs along the top.</summary>
    public bool Path { get; init; }

    /// <summary>Whether it is of stones and not of grass.</summary>
    public bool Stone { get; init; }
}
