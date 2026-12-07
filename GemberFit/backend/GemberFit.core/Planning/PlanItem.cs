namespace GemberFit.core.Planning;

/// <summary>One exercise of a session, as listed on Vandaag (PLAN.md D38).</summary>
public sealed record PlanItem
{
    /// <summary>The exercise and its target.</summary>
    public PlanExercise Exercise { get; init; } = PlanExercise.None;

    /// <summary>What "Makkelijker" plays for one set: the rung below, or at the bottom 60% of the target (D38).</summary>
    public PlanExercise Easier { get; init; } = PlanExercise.None;

    /// <summary>The number of sets: one per round it is in.</summary>
    public int Sets { get; init; }
}
