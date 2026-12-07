namespace GemberFit.application.Commands;

/// <summary>Keep what Instellingen knows about the user (PLAN.md D30, D46).</summary>
public sealed record SaveProfile
{
    /// <summary>The age in years; 0 when not entered.</summary>
    public int Age { get; init; }

    /// <summary>The maximum heart rate the user entered; 0 when it is estimated.</summary>
    public int MaxHeartRateOverride { get; init; }

    /// <summary>Strength sessions per week.</summary>
    public int StrengthPerWeek { get; init; }

    /// <summary>True when the user has a resistance band (D46).</summary>
    public bool HasBand { get; init; }

    /// <summary>True when the user has a door anchor for the band (D46).</summary>
    public bool HasDoorAnchor { get; init; }

    /// <summary>True when the user has a fitness ring that can be pulled apart (D46).</summary>
    public bool HasRing { get; init; }

    /// <summary>True when the user has an exercise mat (D46).</summary>
    public bool HasMat { get; init; }
}
