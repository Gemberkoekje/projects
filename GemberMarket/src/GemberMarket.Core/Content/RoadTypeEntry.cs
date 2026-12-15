using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>One road type's traffic numbers.</summary>
public sealed record RoadTypeEntry
{
    /// <summary>The road type.</summary>
    public required RoadType Type { get; init; }

    /// <summary>Base speed in km/h: free-flow time is length ÷ this speed, unless a segment sets its own speed limit.</summary>
    public required int Speed { get; init; }

    /// <summary>The id of the type's rush-hour curve.</summary>
    public required string Curve { get; init; }

    /// <summary>How much the trip varies: the variation factor is 1 + spread × the shape's value (so the 90th percentile is 1 + spread when the shape's 0.9 value is 1).</summary>
    public required double Spread { get; init; }
}
