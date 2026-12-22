namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// What a stretch of country has besides its map's roads, water and houses, world/country/&lt;id&gt;.json: the map format has
/// no words for it, and the simulation no use. Drawn by tools/maps/country.py. Points are [x, y] on the map; heights are
/// in metres above the roads, which are level everywhere; turns are in degrees.
/// </summary>
internal sealed record CountryRule
{
    /// <summary>What a size of place without country of its own has: none.</summary>
    public static CountryRule None { get; } = new() { Id = "", Land = 0, Water = 0, Pavements = true, Fields = new CountryFieldRule { Turn = 0, Width = 0, Length = 0, Ditch = 0 } };

    /// <summary>The stretch's id.</summary>
    public required string Id { get; init; }

    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>The height of the land; below 0 the roads lie on banks.</summary>
    public required double Land { get; init; }

    /// <summary>The height of the rivers' water.</summary>
    public required double Water { get; init; }

    /// <summary>Whether its city streets have pavements, as in a neighbourhood; its other roads never do.</summary>
    public required bool Pavements { get; init; }

    /// <summary>The fields.</summary>
    public required CountryFieldRule Fields { get; init; }

    /// <summary>Land that lies lower than the rest, such as what a river floods between its dikes.</summary>
    public IReadOnlyList<BasinRule> Basins { get; init; } = [];

    /// <summary>Dikes, and the groynes in a river.</summary>
    public IReadOnlyList<BankRule> Banks { get; init; } = [];

    /// <summary>Lanes to farms and through the woods, where nobody drives. Each starts on a road.</summary>
    public IReadOnlyList<IReadOnlyList<IReadOnlyList<double>>> Tracks { get; init; } = [];

    /// <summary>The woods; where two overlap, the later one's trees stand.</summary>
    public IReadOnlyList<WoodRule> Woods { get; init; } = [];

    /// <summary>Heaths, outlines.</summary>
    public IReadOnlyList<IReadOnlyList<IReadOnlyList<double>>> Heaths { get; init; } = [];

    /// <summary>Pools, outlines.</summary>
    public IReadOnlyList<IReadOnlyList<IReadOnlyList<double>>> Ponds { get; init; } = [];

    /// <summary>Open places in the woods, outlines.</summary>
    public IReadOnlyList<IReadOnlyList<IReadOnlyList<double>>> Clearings { get; init; } = [];

    /// <summary>Rows of trees.</summary>
    public IReadOnlyList<TreeRowRule> Rows { get; init; } = [];

    /// <summary>Orchards in blossom.</summary>
    public IReadOnlyList<OrchardRule> Orchards { get; init; } = [];

    /// <summary>Farms.</summary>
    public IReadOnlyList<FarmRule> Farms { get; init; } = [];

    /// <summary>Windmills.</summary>
    public IReadOnlyList<StandingRule> Mills { get; init; } = [];

    /// <summary>Wind turbines.</summary>
    public IReadOnlyList<StandingRule> Turbines { get; init; } = [];

    /// <summary>Lighthouses.</summary>
    public IReadOnlyList<StandingRule> Lighthouses { get; init; } = [];

    /// <summary>Railways of two tracks.</summary>
    public IReadOnlyList<RailwayRule> Railways { get; init; } = [];

    /// <summary>The trains on them.</summary>
    public IReadOnlyList<TrainRule> Trains { get; init; } = [];

    /// <summary>Ships and boats that sail.</summary>
    public IReadOnlyList<BoatRule> Boats { get; init; } = [];

    /// <summary>Bridges that are more than a brick one over the water.</summary>
    public IReadOnlyList<BigBridgeRule> Bridges { get; init; } = [];
}
