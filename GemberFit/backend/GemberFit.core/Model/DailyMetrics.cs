namespace GemberFit.core.Model;

/// <summary>
/// One local day of the model's output (the brief's <c>daily_metrics</c>). Every row is worked out
/// again from the stored data at each run (PLAN.md D31), so it holds no time of its own: two runs
/// over the same data give equal rows.
/// </summary>
public sealed record DailyMetrics
{
    /// <summary>The date as text, <c>yyyy-MM-dd</c>: the document's id.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The local day.</summary>
    public DateOnly Date { get; init; }

    /// <summary>False for today, which is still going on.</summary>
    public bool Complete { get; init; }

    /// <summary>The day's load in TRIMP.</summary>
    public double Load { get; init; }

    /// <summary>Where <see cref="Load"/> comes from.</summary>
    public LoadSource LoadSource { get; init; }

    /// <summary>The buffer: the 42-day average of the load (the brief's fitness).</summary>
    public double Buffer { get; init; }

    /// <summary>Fatigue: the 7-day average of the load.</summary>
    public double Fatigue { get; init; }

    /// <summary>Buffer minus fatigue.</summary>
    public double Form { get; init; }

    /// <summary>Readiness, 0–100.</summary>
    public int Readiness { get; init; }

    /// <summary>Waking hours with heart rate.</summary>
    public double CoverageHours { get; init; }

    /// <summary>All steps of the day.</summary>
    public int Steps { get; init; }

    /// <summary>Waking minutes flagged by the step-lock check, which counted half.</summary>
    public int StepLockMinutes { get; init; }

    /// <summary>Minutes asleep in the night that ended on this day.</summary>
    public int SleepMinutes { get; init; }

    /// <summary>The resting heart rate of the night that ended on this day; 0 when unknown.</summary>
    public double RestingHeartRate { get; init; }

    /// <summary>The resting heart rate the load and readiness used: the baseline of the nights before.</summary>
    public double RestingBaseline { get; init; }

    /// <summary>The maximum heart rate the load used.</summary>
    public int MaxHeartRate { get; init; }

    /// <summary>Where <see cref="MaxHeartRate"/> comes from.</summary>
    public MaxHeartRateSource MaxHeartRateSource { get; init; }

    /// <summary>The version of the formulas that made this row (<see cref="DailyModel.Version"/>).</summary>
    public int ModelVersion { get; init; }

    /// <summary>The id of a day's row.</summary>
    /// <param name="date">The date.</param>
    /// <returns>For example <c>2026-12-05</c>.</returns>
    public static string IdFor(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
