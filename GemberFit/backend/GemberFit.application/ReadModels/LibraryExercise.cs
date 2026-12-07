namespace GemberFit.application.ReadModels;

/// <summary>
/// One exercise as Oefeningen shows it (PLAN.md D50, D51): its texts, its rung on the ladder, what it
/// needs, and whether the user can do it and trains it now.
/// </summary>
public sealed record LibraryExercise
{
    /// <summary>The library id, such as <c>push-wall</c>.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The Dutch name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>The Dutch instruction in short.</summary>
    public string How { get; init; } = string.Empty;

    /// <summary>The starting position (D47).</summary>
    public string Setup { get; init; } = string.Empty;

    /// <summary>The movement in 2 to 4 steps, in order.</summary>
    public IReadOnlyList<string> Steps { get; init; } = [];

    /// <summary>"Let op": 1 or 2 common mistakes to watch for.</summary>
    public IReadOnlyList<string> Watch { get; init; } = [];

    /// <summary>The Dutch label of where it is done, on the mat when the user has one (D46).</summary>
    public string Where { get; init; } = string.Empty;

    /// <summary>The ladder it is on.</summary>
    public Pattern Pattern { get; init; }

    /// <summary>Its rung on the ladder: 1 is the easiest.</summary>
    public int Level { get; init; }

    /// <summary>What a set counts: the figure holds still for seconds (D48).</summary>
    public Metric Metric { get; init; }

    /// <summary>Seconds a repetition takes: one loop of the figure (D48); 0 for seconds.</summary>
    public int SecondsPerRep { get; init; }

    /// <summary>True when each side is done in turn.</summary>
    public bool PerSide { get; init; }

    /// <summary>What it needs.</summary>
    public Equipment Equipment { get; init; }

    /// <summary>True when the user has what it needs (D46); otherwise Oefeningen shows it grey.</summary>
    public bool Available { get; init; }

    /// <summary>
    /// True for the rung of its ladder that the planner starts from with the user's equipment: "In je
    /// training" (D50). On a third day in a row the session takes the rung below (D38) without moving this mark.
    /// </summary>
    public bool Current { get; init; }

    /// <summary>An exercise of the library for the user.</summary>
    /// <param name="exercise">The exercise.</param>
    /// <param name="gear">The user's equipment.</param>
    /// <param name="current">True when it is its ladder's current rung.</param>
    /// <returns>What Oefeningen needs of it.</returns>
    public static LibraryExercise Of(Exercise exercise, Gear gear, bool current)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(gear);

        return new LibraryExercise
        {
            Id = exercise.Id,
            Name = exercise.Name,
            How = exercise.How,
            Setup = exercise.Setup,
            Steps = exercise.Steps,
            Watch = exercise.Watch,
            Where = exercise.WhereWith(gear),
            Pattern = exercise.Pattern,
            Level = exercise.Level,
            Metric = exercise.Metric,
            SecondsPerRep = exercise.SecondsPerRep,
            PerSide = exercise.PerSide,
            Equipment = exercise.Equipment,
            Available = gear.Has(exercise.Equipment),
            Current = current,
        };
    }
}
