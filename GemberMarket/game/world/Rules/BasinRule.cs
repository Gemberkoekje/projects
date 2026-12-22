namespace GemberMarket.Presentation.World.Rules;

/// <summary>A piece of land that lies lower than the land round it; a bank has to hide the step at its edge.</summary>
internal sealed record BasinRule
{
    /// <summary>Its outline.</summary>
    public required IReadOnlyList<IReadOnlyList<double>> Outline { get; init; }

    /// <summary>Its height.</summary>
    public required double Level { get; init; }
}
