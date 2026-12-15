namespace GemberMarket.Presentation.World.Rules;

/// <summary>The views screenshot mode takes, world/shots.json; the first is also the street camera's start.</summary>
internal sealed record ShotList
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>The views, in the order screenshot mode writes them.</summary>
    public required IReadOnlyList<ShotRule> Shots { get; init; }
}
