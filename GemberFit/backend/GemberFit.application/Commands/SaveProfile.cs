namespace GemberFit.application.Commands;

/// <summary>Keep what Instellingen knows about the user (PLAN.md D30).</summary>
public sealed record SaveProfile
{
    /// <summary>The age in years; 0 when not entered.</summary>
    public int Age { get; init; }

    /// <summary>The maximum heart rate the user entered; 0 when it is estimated.</summary>
    public int MaxHeartRateOverride { get; init; }

    /// <summary>Strength sessions per week.</summary>
    public int StrengthPerWeek { get; init; }
}
