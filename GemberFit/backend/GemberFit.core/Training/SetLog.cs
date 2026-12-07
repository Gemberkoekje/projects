namespace GemberFit.core.Training;

/// <summary>One set as it was played (PLAN.md D45): what was asked and what was done.</summary>
public sealed record SetLog
{
    /// <summary>The exercise played: the planned one, or its easier version after "Makkelijker".</summary>
    public string ExerciseId { get; init; } = string.Empty;

    /// <summary>The repetitions or seconds asked for this set.</summary>
    public int Target { get; init; }

    /// <summary>The repetitions or seconds actually done, after − and +, or the seconds held before "Klaar".</summary>
    public int Done { get; init; }
}
