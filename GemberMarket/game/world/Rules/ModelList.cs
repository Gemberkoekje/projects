namespace GemberMarket.Presentation.World.Rules;

/// <summary>The models the world can place, kit/models.json: hero assets built by tools/blender and CC0 placeholders.</summary>
internal sealed record ModelList
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>The models, by id.</summary>
    public required IReadOnlyList<ModelRules> Models { get; init; }
}
