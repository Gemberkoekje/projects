namespace GemberFit.application.ReadModels;

/// <summary>What a recompute stored: how milestone 2 gets checked (PLAN.md D31).</summary>
public sealed record RecomputeReceipt
{
    /// <summary>The number of days, one row each.</summary>
    public int Days { get; init; }

    /// <summary>The first day; meaningless when <see cref="Days"/> is zero.</summary>
    public DateOnly From { get; init; }

    /// <summary>The last day, today; meaningless when <see cref="Days"/> is zero.</summary>
    public DateOnly To { get; init; }

    /// <summary>A fingerprint of every row (<see cref="MetricsFingerprint"/>): equal for equal rows.</summary>
    public string Fingerprint { get; init; } = string.Empty;

    /// <summary>The version of the formulas (<see cref="DailyModel.Version"/>).</summary>
    public int ModelVersion { get; init; }

    /// <summary>The maximum heart rate the load used.</summary>
    public MaxHeartRate MaxHeartRate { get; init; } = new MaxHeartRate();
}
