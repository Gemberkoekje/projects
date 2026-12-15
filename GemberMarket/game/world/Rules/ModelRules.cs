namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// One model the world can place (kit/models.json): a scene imported from game/art/ and the scale that brings
/// it to real metres (1 for the hero assets, which are modelled in metres; CC0 placeholders need their own).
/// </summary>
internal sealed record ModelRules
{
    /// <summary>The id placements and the kit use, e.g. "e-van"; vehicles use their vehicle type's id.</summary>
    public required string Id { get; init; }

    /// <summary>The scene, e.g. res://art/models/e-van.glb.</summary>
    public required string Scene { get; init; }

    /// <summary>Scale along the model's own x (left), y (up) and z (front).</summary>
    public IReadOnlyList<double> Scale { get; init; } = [1, 1, 1];

    /// <summary>
    /// Degrees clockwise, seen from above, that turn the model's front to face +Z, the way placements face it:
    /// 0 for the hero assets; 180 for a kit model built facing the other way.
    /// </summary>
    public double Turn { get; init; }
}
