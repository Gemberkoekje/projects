namespace GemberFit.core.Model;

/// <summary>Where a day's load comes from (the brief's <c>load_source</c>, PLAN.md D28).</summary>
public enum LoadSource
{
    /// <summary>No source: never in a row.</summary>
    None = 0,

    /// <summary>Heart rate, with enough coverage (the brief's <c>hr</c>).</summary>
    HeartRate = 1,

    /// <summary>Heart rate, with the steps of the uncovered waking minutes added (the brief's <c>hr+steps</c>).</summary>
    HeartRateAndSteps = 2,

    /// <summary>No heart rate while awake: steps times the factor.</summary>
    Steps = 3,

    /// <summary>Neither heart rate nor steps: the median load of the days before.</summary>
    Estimate = 4,
}
