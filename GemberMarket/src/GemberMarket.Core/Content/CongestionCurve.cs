namespace GemberMarket.Core.Content;

/// <summary>A rush-hour factor over the day, piecewise linear between its points, from 00:00 to 24:00; never below 1.</summary>
public sealed record CongestionCurve
{
    /// <summary>The curve's id, which road types and segments name.</summary>
    public required string Id { get; init; }

    /// <summary>In time order; the first at 00:00, the last at 24:00.</summary>
    public required IReadOnlyList<CurvePoint> Points { get; init; }
}
