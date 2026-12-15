namespace GemberMarket.Core.Game;

/// <summary>The separate streams of counter-based random numbers (BUILD_BRIEF §5.5).</summary>
public enum RandomStream
{
    /// <summary>Not set; never drawn from.</summary>
    None,

    /// <summary>Trip variation, keyed by (segment, time block).</summary>
    TrafficVariation,

    /// <summary>Demand noise, keyed by (store, line, time block).</summary>
    Demand,

    /// <summary>Random incidents, keyed by (day, n).</summary>
    Incident,

    /// <summary>Staff moods and answers, keyed by (driver, day, kind).</summary>
    Staff,

    /// <summary>The council's answers, keyed by request.</summary>
    Council,
}
