namespace GemberFit.core.Planning;

/// <summary>
/// An exercise as the phone shows and plays it: the library's texts with today's target (PLAN.md
/// D39: the plan carries the texts, so the phone needs no copy of the library).
/// </summary>
public sealed record PlanExercise
{
    /// <summary>No exercise.</summary>
    public static readonly PlanExercise None = new PlanExercise();

    /// <summary>The library id, such as <c>push-wall</c>.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The Dutch name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>The Dutch instruction in short: what the voice reads before the exercise.</summary>
    public string How { get; init; } = string.Empty;

    /// <summary>The starting position (PLAN.md D47, D51).</summary>
    public string Setup { get; init; } = string.Empty;

    /// <summary>The movement in 2 to 4 steps, in order.</summary>
    public IReadOnlyList<string> Steps { get; init; } = [];

    /// <summary>"Let op": 1 or 2 common mistakes to watch for.</summary>
    public IReadOnlyList<string> Watch { get; init; } = [];

    /// <summary>The Dutch label of where it is done.</summary>
    public string Where { get; init; } = string.Empty;

    /// <summary>What the target counts.</summary>
    public Metric Metric { get; init; }

    /// <summary>Repetitions or seconds per set; per side when <see cref="PerSide"/>.</summary>
    public int Target { get; init; }

    /// <summary>True when each side is done in turn.</summary>
    public bool PerSide { get; init; }

    /// <summary>Seconds a repetition takes; 0 for seconds.</summary>
    public int SecondsPerRep { get; init; }

    /// <summary>An exercise of the library with a target.</summary>
    /// <param name="exercise">The exercise.</param>
    /// <param name="target">The target.</param>
    /// <param name="gear">The user's equipment: with a mat, lying down happens on it (D46).</param>
    /// <returns>What the phone needs of it.</returns>
    public static PlanExercise Of(Exercise exercise, int target, Gear gear)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(gear);

        return new PlanExercise
        {
            Id = exercise.Id,
            Name = exercise.Name,
            How = exercise.How,
            Setup = exercise.Setup,
            Steps = exercise.Steps,
            Watch = exercise.Watch,
            Where = exercise.WhereWith(gear),
            Metric = exercise.Metric,
            Target = target,
            PerSide = exercise.PerSide,
            SecondsPerRep = exercise.SecondsPerRep,
        };
    }
}
