namespace GemberFit.application.Commands;

/// <summary>Work out every day again from all stored data, and replace the stored rows (PLAN.md D31).</summary>
public sealed record RecomputeMetrics
{
    /// <summary>A run asked for over the API.</summary>
    public static readonly RecomputeMetrics OnRequest = new RecomputeMetrics { Reason = "on request" };

    /// <summary>Why the model runs, for the log: on request, after new data, after midnight.</summary>
    public string Reason { get; init; } = string.Empty;
}
