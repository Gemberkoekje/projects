namespace GemberFit.core.Planning;

/// <summary>What an exercise's target counts.</summary>
public enum Metric
{
    /// <summary>Nothing: never in the library.</summary>
    None = 0,

    /// <summary>Repetitions; per side when the exercise is one-sided.</summary>
    Reps = 1,

    /// <summary>Seconds held or kept going.</summary>
    Seconds = 2,
}
