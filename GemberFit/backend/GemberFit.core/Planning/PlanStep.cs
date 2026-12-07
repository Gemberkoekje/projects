namespace GemberFit.core.Planning;

/// <summary>One step of the player, in order (PLAN.md D38).</summary>
public sealed record PlanStep
{
    /// <summary>What the step is.</summary>
    public PlanStepKind Kind { get; init; }

    /// <summary>Its planned length: the clock of a warm-up, cool-down or rest, the estimate of a set.</summary>
    public int Seconds { get; init; }

    /// <summary>The exercise of a warm-up, set or cool-down; empty for rest.</summary>
    public string ExerciseId { get; init; } = string.Empty;

    /// <summary>The round of a set, from 1; 0 otherwise.</summary>
    public int Round { get; init; }

    /// <summary>Which set of its exercise this is, from 1; 0 otherwise.</summary>
    public int Set { get; init; }
}
