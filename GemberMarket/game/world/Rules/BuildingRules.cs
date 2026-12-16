namespace GemberMarket.Presentation.World.Rules;

/// <summary>The building kit's rules, kit/buildings.json.</summary>
internal sealed record BuildingRules
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>The bevel on buildings' edges, in metres.</summary>
    public required double Bevel { get; init; }

    /// <summary>The chain's livery, for the store front.</summary>
    public required BrandRules Brand { get; init; }

    /// <summary>One entry per lot kind.</summary>
    public required IReadOnlyList<LotRules> Lots { get; init; }

    /// <summary>
    /// What walls and pitched roofs of a colour are made of (W3b), by the colour as the lot kinds list it: walls are
    /// brick and pitched roofs tiles unless named here (render, slate); flat roofs are always gravel.
    /// </summary>
    public IReadOnlyDictionary<string, Finish> Finishes { get; init; } = new Dictionary<string, Finish>();
}
