namespace GemberFit.core.Training;

/// <summary>One stretch of a walk as played (PLAN.md D60).</summary>
public sealed record StretchLog
{
    /// <summary>The pace walked: a brisk stretch after "Verder rustig" is easy.</summary>
    public WalkPace Pace { get; init; }

    /// <summary>The stretch's planned seconds.</summary>
    public int Seconds { get; init; }

    /// <summary>The seconds walked: less than planned when the walk stopped in it.</summary>
    public int Done { get; init; }
}
