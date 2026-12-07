namespace GemberFit.core.Planning;

/// <summary>One exercise of the library (PLAN.md D39), as written in <c>exercises.json</c>.</summary>
public sealed record Exercise
{
    /// <summary>The stable id, such as <c>push-wall</c>. Session logs refer to it, so it never changes.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The Dutch name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>The Dutch instruction.</summary>
    public string How { get; init; } = string.Empty;

    /// <summary>The Dutch label of where it is done, such as <c>Op bed</c>.</summary>
    public string Where { get; init; } = string.Empty;

    /// <summary>
    /// The label when it is done on the mat, such as <c>Op de mat</c>: set for an exercise lying down
    /// (<see cref="Position.Bed"/>), which moves to the mat when the user has one (D46). Empty otherwise.
    /// </summary>
    public string WhereOnMat { get; init; } = string.Empty;

    /// <summary>The ladder it is on.</summary>
    public Pattern Pattern { get; init; }

    /// <summary>Its rung on the ladder: 1 is the easiest.</summary>
    public int Level { get; init; }

    /// <summary>True for the rung its ladder starts at (D39: the bottom, until said otherwise).</summary>
    public bool Start { get; init; }

    /// <summary>What the target counts.</summary>
    public Metric Metric { get; init; }

    /// <summary>The bottom of the range: the first target.</summary>
    public int Min { get; init; }

    /// <summary>The top of the range (slice 5 moves up to it).</summary>
    public int Max { get; init; }

    /// <summary>Seconds a repetition takes (D38); 0 for <see cref="Metric.Seconds"/>.</summary>
    public int SecondsPerRep { get; init; }

    /// <summary>True when each side is done in turn, so a set takes twice as long.</summary>
    public bool PerSide { get; init; }

    /// <summary>Where the body is.</summary>
    public Position Position { get; init; }

    /// <summary>What it needs.</summary>
    public Equipment Equipment { get; init; }
}
