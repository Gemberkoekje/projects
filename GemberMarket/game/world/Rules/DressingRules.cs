namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// The small things that fill the town as they fill a model village: boats, bicycles, benches, the market, back
/// gardens, painted figures. Spacing in metres, chances per candidate spot, colours.
/// </summary>
internal sealed record DressingRules
{
    /// <summary>Distance between mooring places along the quays.</summary>
    public required double BoatSpacing { get; init; }

    /// <summary>Chance a mooring place has a boat.</summary>
    public required double BoatChance { get; init; }

    /// <summary>Chance a moored boat is a houseboat, where the water is wide enough.</summary>
    public required double HouseBoatChance { get; init; }

    /// <summary>Hull colours.</summary>
    public required IReadOnlyList<string> Boats { get; init; }

    /// <summary>Houseboats' wall colours.</summary>
    public required IReadOnlyList<string> HouseBoats { get; init; }

    /// <summary>Distance between places for a group of parked bicycles along old-town streets.</summary>
    public required double BicycleSpacing { get; init; }

    /// <summary>Chance such a place has bicycles.</summary>
    public required double BicycleChance { get; init; }

    /// <summary>Bicycle colours.</summary>
    public required IReadOnlyList<string> Bicycles { get; init; }

    /// <summary>Distance between benches along the water.</summary>
    public required double BenchSpacing { get; init; }

    /// <summary>Chance a market pitch has a stall.</summary>
    public required double StallChance { get; init; }

    /// <summary>Awning and parasol colours of the market and the cafés.</summary>
    public required IReadOnlyList<string> Awnings { get; init; }

    /// <summary>Distance between places for figures along old-town pavements.</summary>
    public required double FigureSpacing { get; init; }

    /// <summary>Chance such a place has one.</summary>
    public required double FigureChance { get; init; }

    /// <summary>The figures' coats.</summary>
    public required IReadOnlyList<string> Coats { get; init; }

    /// <summary>The lawns of gardens.</summary>
    public required string Lawn { get; init; }

    /// <summary>Paths in parks and along the moat.</summary>
    public required string ParkPath { get; init; }

    /// <summary>How far back gardens reach behind the houses, where there is room.</summary>
    public required double GardenDepth { get; init; }

    /// <summary>Chance a garden has a shed.</summary>
    public required double ShedChance { get; init; }

    /// <summary>Chance a garden has a vegetable plot.</summary>
    public required double VegetableChance { get; init; }

    /// <summary>Hedges and garden bushes.</summary>
    public required IReadOnlyList<string> Hedges { get; init; }

    /// <summary>Flowers in beds and window boxes.</summary>
    public required IReadOnlyList<string> Flowers { get; init; }
}
