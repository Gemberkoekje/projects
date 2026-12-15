using GemberMarket.Core.Game;

namespace GemberMarket.Core.Content;

/// <summary>The fatigue meter, 0 to 100 (BUILD_BRIEF §6.8). Changes are counted at the end of each day.</summary>
public sealed record FatigueBalance
{
    /// <summary>A shift starting before this is an early start.</summary>
    public required ClockTime EarlyStartBefore { get; init; }

    /// <summary>Fatigue added by an early start.</summary>
    public required int EarlyStart { get; init; }

    /// <summary>Added on top when the day before was an early start too.</summary>
    public required int ConsecutiveEarlyStart { get; init; }

    /// <summary>A shift longer than this adds fatigue per hour over.</summary>
    public required double LongShiftAfterHours { get; init; }

    /// <summary>Fatigue added per hour over that.</summary>
    public required int PerHourOver { get; init; }

    /// <summary>Fatigue removed after an ordinary working day.</summary>
    public required int Rest { get; init; }

    /// <summary>Fatigue removed after a day off.</summary>
    public required int DayOff { get; init; }

    /// <summary>Above this a driver unloads slower.</summary>
    public required int SlowAbove { get; init; }

    /// <summary>Unloading takes this many times as long when tired.</summary>
    public required double SlowFactor { get; init; }
}
