namespace GemberMarket.Presentation.World.Rules;

/// <summary>Models placed where they stand still, world/placements.json (W2's screenshots).</summary>
internal sealed record PlacementList
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>The placements, in the order they are built.</summary>
    public required IReadOnlyList<PlacementRule> Placements { get; init; }
}
