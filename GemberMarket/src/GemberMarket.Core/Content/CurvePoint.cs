using GemberMarket.Core.Game;

namespace GemberMarket.Core.Content;

/// <summary>One point of a congestion curve.</summary>
public sealed record CurvePoint
{
    /// <summary>The time of day, 00:00 to 24:00.</summary>
    public required ClockTime At { get; init; }

    /// <summary>Travel time over free-flow time at that moment, at least 1.</summary>
    public required double Factor { get; init; }
}
