using GemberMarket.Core.Map;

namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// People on the pavements (kit/traffic.json): they come out of front doors, walk along the pavements, cross at the
/// corners and go in at another door.
/// </summary>
internal sealed record PedestrianRules
{
    /// <summary>People per metre of pavement, on each side of the street, by road type.</summary>
    public required IReadOnlyDictionary<RoadType, double> PerMetre { get; init; }

    /// <summary>Walking speed in m/s.</summary>
    public required ValueRange Speed { get; init; }

    /// <summary>Metres walked per full stride (left and right foot).</summary>
    public required double Stride { get; init; }

    /// <summary>How far one walks before going in at a door, in metres.</summary>
    public required ValueRange Walk { get; init; }

    /// <summary>How far round a corner one looks for the next pavement, in metres.</summary>
    public required double Reach { get; init; }

    /// <summary>How far they keep from the kerb and from the fronts, in metres.</summary>
    public required double Inset { get; init; }
}
