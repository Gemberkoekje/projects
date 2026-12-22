namespace GemberMarket.Presentation.World.Rules;

/// <summary>A railway of two tracks with wires over them. Distances along it are in metres from its first point.</summary>
internal sealed record RailwayRule
{
    /// <summary>The middle between the tracks, as [x, y, height of the rails].</summary>
    public required IReadOnlyList<IReadOnlyList<double>> Line { get; init; }

    /// <summary>Where it runs on a bridge over a road, as [from, to].</summary>
    public IReadOnlyList<IReadOnlyList<double>> Over { get; init; } = [];

    /// <summary>Where a road crosses it.</summary>
    public IReadOnlyList<LevelCrossingRule> Level { get; init; } = [];
}
