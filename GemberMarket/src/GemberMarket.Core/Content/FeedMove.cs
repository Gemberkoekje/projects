using GemberMarket.Core.Visual;

namespace GemberMarket.Core.Content;

/// <summary>
/// One move along one segment at a steady pace. Fractions run from 0 at the segment's start node to 1 at
/// its end node; a move from a higher to a lower fraction drives the segment in reverse. A move that stays
/// put (from equals to) keeps the way the vehicle faced before.
/// </summary>
public sealed record FeedMove
{
    public required string Segment { get; init; }

    public required double From { get; init; }

    public required double To { get; init; }

    /// <summary>How long the move takes, in game seconds; more than 0.</summary>
    public required double Seconds { get; init; }

    public required VehicleMotion Motion { get; init; }

    /// <summary>0 is the kerb-side lane in the direction of travel.</summary>
    public int Lane { get; init; }

    /// <summary>Rear doors open; only while standing still.</summary>
    public bool DoorsOpen { get; init; }
}
