namespace GemberFit.core.Training;

/// <summary>One exercise of a session as it was played (PLAN.md D43, D45).</summary>
public sealed record ExerciseLog
{
    /// <summary>The planned exercise.</summary>
    public string ExerciseId { get; init; } = string.Empty;

    /// <summary>The planned target: what the next target is measured against (D45).</summary>
    public int Target { get; init; }

    /// <summary>The sets played, in order; fewer than planned after a stop.</summary>
    public IReadOnlyList<SetLog> Sets { get; init; } = [];
}
