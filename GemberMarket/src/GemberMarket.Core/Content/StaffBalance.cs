namespace GemberMarket.Core.Content;

/// <summary>Driving-time rules, wages and the staff meters (BUILD_BRIEF §6.8).</summary>
public sealed record StaffBalance
{
    /// <summary>Most hours of driving in a day.</summary>
    public required double MaxDrivingHours { get; init; }

    /// <summary>A break is due after this many hours of driving.</summary>
    public required double BreakAfterHours { get; init; }

    /// <summary>A break's length.</summary>
    public required int BreakMinutes { get; init; }

    /// <summary>Hours paid each day, worked or not; longer shifts are overtime.</summary>
    public required double GuaranteedHours { get; init; }

    /// <summary>A driver's wage per hour, in euros.</summary>
    public required decimal WagePerHour { get; init; }

    /// <summary>Overtime hours cost this many times the wage.</summary>
    public required decimal OvertimeFactor { get; init; }

    /// <summary>Trust at the start of a scenario, 0 to 100.</summary>
    public required int StartTrust { get; init; }

    /// <summary>The fatigue meter.</summary>
    public required FatigueBalance Fatigue { get; init; }
}
