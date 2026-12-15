using GemberMarket.Core.Map;

namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// The decorative traffic's rules, kit/traffic.json (W3): how the cars, cyclists and pedestrians of the living street
/// move and look. Decoration only: the simulation (or the scripted feed) says how busy each road is and where the
/// vans are; these rules only fill the picture.
/// </summary>
internal sealed record TrafficRules
{
    /// <summary>True for content Claude Code wrote, until the designer replaces it.</summary>
    public bool Placeholder { get; init; }

    /// <summary>The longest simulation step, in game seconds.</summary>
    public required double Step { get; init; }

    /// <summary>Metres of lane per vehicle when a lane is full (density 1): a car and the gap behind it.</summary>
    public required double JamSpacing { get; init; }

    /// <summary>
    /// The most a lane holds, as a share of what cars could hold at its speed keeping their headway: the junctions
    /// can't pass a lane at full flow, and a queue would be slower than the feed's vans, which drive at that speed.
    /// </summary>
    public required double FlowShare { get; init; }

    /// <summary>Free-flow speed in km/h per road type, where a segment has no speed limit of its own.</summary>
    public required IReadOnlyDictionary<RoadType, double> Speeds { get; init; }

    /// <summary>The share of a carriageway's traffic that is cars, per road type; the rest are cyclists.</summary>
    public required IReadOnlyDictionary<RoadType, double> CarShare { get; init; }

    /// <summary>A bike lane's density as a share of its road's.</summary>
    public required double BikeLaneShare { get; init; }

    /// <summary>A car's brake lights come on when it slows harder than this, in m/s², and while it stands.</summary>
    public required double BrakeLight { get; init; }

    /// <summary>How far a bicycle rolls for one turn of its pedals, in metres.</summary>
    public required double CrankTurn { get; init; }

    /// <summary>How cars drive.</summary>
    public required DriverRules Cars { get; init; }

    /// <summary>How cyclists ride.</summary>
    public required DriverRules Bikes { get; init; }

    /// <summary>Who goes first where roads meet, and how traffic makes way for the feed's vans.</summary>
    public required JunctionRules Junctions { get; init; }

    /// <summary>People on the pavements.</summary>
    public required PedestrianRules Pedestrians { get; init; }

    /// <summary>The car models, built in code from these sizes.</summary>
    public required IReadOnlyList<CarModelRules> Models { get; init; }

    /// <summary>Paints and clothes.</summary>
    public required DecorColours Colours { get; init; }
}
