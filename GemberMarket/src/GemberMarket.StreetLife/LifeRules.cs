using GemberMarket.Core.Map;

namespace GemberMarket.StreetLife;

/// <summary>How much moves in the streets and how it looks, world/kit/life.json.</summary>
public sealed record LifeRules
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>How full a lane is, 0 empty to 1 bumper to bumper, where the frame buffer has no number for a road.</summary>
    public required IReadOnlyDictionary<RoadType, double> Density { get; init; }

    /// <summary>Metres of lane per car when it is bumper to bumper.</summary>
    public required double JamSpacing { get; init; }

    /// <summary>Cyclists per kilometre of road, both directions together.</summary>
    public required IReadOnlyDictionary<RoadType, double> BicyclesPerKm { get; init; }

    /// <summary>People on foot per kilometre of road, both pavements together.</summary>
    public required IReadOnlyDictionary<RoadType, double> WalkersPerKm { get; init; }

    /// <summary>How fast cars drive on a free road, as a share of its maximum speed: from and to, at most 1.</summary>
    public required IReadOnlyList<double> CarPace { get; init; }

    /// <summary>How fast people cycle, in km/h: from and to.</summary>
    public required IReadOnlyList<double> CyclingSpeed { get; init; }

    /// <summary>How fast people walk, in km/h: from and to.</summary>
    public required IReadOnlyList<double> WalkingSpeed { get; init; }

    /// <summary>The chance that somebody walks with somebody.</summary>
    public required double CoupleChance { get; init; }

    /// <summary>The cars.</summary>
    public required IReadOnlyList<CarRule> Cars { get; init; }

    /// <summary>The colours of coats.</summary>
    public required IReadOnlyList<string> Coats { get; init; }

    /// <summary>The colours of trousers.</summary>
    public required IReadOnlyList<string> Trousers { get; init; }

    /// <summary>The colours of hair.</summary>
    public required IReadOnlyList<string> Hair { get; init; }

    /// <summary>The colours of skin.</summary>
    public required IReadOnlyList<string> Skin { get; init; }

    /// <summary>The colours of bicycles.</summary>
    public required IReadOnlyList<string> Bicycles { get; init; }
}
