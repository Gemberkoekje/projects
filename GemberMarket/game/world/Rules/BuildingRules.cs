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

    /// <summary>What fills the blocks behind the old town's street fronts.</summary>
    public required CourtRules Courts { get; init; }

    /// <summary>One entry per lot kind.</summary>
    public required IReadOnlyList<LotRules> Lots { get; init; }
}
