namespace GemberMarket.Presentation.World.Rules;

/// <summary>
/// Junctions and the feed's vans (kit/traffic.json). One vehicle at a time takes each conflicting path across a
/// junction; where lanes merge, the approaches take turns (zipper merging); a smaller road gives way to a busier
/// one. The feed's vans never wait for decoration: traffic gives way to them, queues behind them and keeps out of
/// their way. Distances in metres, times in game seconds.
/// </summary>
internal sealed record JunctionRules
{
    /// <summary>A vehicle asks to cross this far before the junction, on top of its braking distance.</summary>
    public required double Look { get; init; }

    /// <summary>A vehicle on a smaller road waits while one on a busier road is this many seconds from the junction.</summary>
    public required double GiveWay { get; init; }

    /// <summary>A feed van claims its path across a junction this many seconds before it gets there.</summary>
    public required double VanReach { get; init; }

    /// <summary>The sideways acceleration drivers allow in a turn, in m/s²: it sets the speed across a junction.</summary>
    public required double Corner { get; init; }

    /// <summary>Traffic this far ahead of a feed van keeps ahead of it.</summary>
    public required double Escort { get; init; }

    /// <summary>Speed in km/h at which traffic squeezes past a van parked at the kerb.</summary>
    public required double Squeeze { get; init; }

    /// <summary>
    /// Metres a vehicle squeezing past a parked van leaves between itself and the van, and between itself and the
    /// carriageway's edge. Where that doesn't fit, it doesn't squeeze: cars keep out of the van's lane while it stands.
    /// </summary>
    public required double SqueezeGap { get; init; }

    /// <summary>A vehicle that hasn't moved for this long is taken off the street (a safety net; it shouldn't happen).</summary>
    public required double Stuck { get; init; }
}
