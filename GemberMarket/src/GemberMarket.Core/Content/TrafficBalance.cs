namespace GemberMarket.Core.Content;

/// <summary>Traffic numbers beyond roadTypes.json.</summary>
public sealed record TrafficBalance
{
    /// <summary>The total factor (rush hour × incidents) from which a road shows congestion level 1, 2 and 3 on the map: three rising values, at least 1.</summary>
    public required IReadOnlyList<double> CongestionLevels { get; init; }

    /// <summary>An accident's travel-time factor on its own segment.</summary>
    public required double AccidentFactor { get; init; }

    /// <summary>An accident's factor on the segments leading into it, where its queue backs up.</summary>
    public required double AccidentSpillbackFactor { get; init; }

    /// <summary>How far back along the road an accident's queue reaches, in metres.</summary>
    public required double SpillbackMetres { get; init; }

    /// <summary>Roadworks' factor on their segment.</summary>
    public required double RoadworksFactor { get; init; }

    /// <summary>A local event's factor on its segment.</summary>
    public required double LocalEventFactor { get; init; }

    /// <summary>The percentile of trip variation the planner calls typical (0.5).</summary>
    public required double TypicalPercentile { get; init; }

    /// <summary>The percentile the planner calls worst case (0.9).</summary>
    public required double WorstPercentile { get; init; }
}
