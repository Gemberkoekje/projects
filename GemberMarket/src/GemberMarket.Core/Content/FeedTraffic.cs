using GemberMarket.Core.Game;

namespace GemberMarket.Core.Content;

/// <summary>A segment's traffic in a scripted feed between two times; outside them it is an empty road at free flow.</summary>
public sealed record FeedTraffic
{
    public required string Segment { get; init; }

    public required ClockTime Start { get; init; }

    /// <summary>The first second after the window; after <see cref="Start"/>.</summary>
    public required ClockTime End { get; init; }

    /// <summary>0 (empty) to 1 (bumper to bumper).</summary>
    public required double Density { get; init; }

    /// <summary>Above 0 up to 1, a share of free-flow speed.</summary>
    public double SpeedFactor { get; init; } = 1;

    /// <summary>0 free flow, 1 busy, 2 slow, 3 jammed.</summary>
    public int Congestion { get; init; }
}
