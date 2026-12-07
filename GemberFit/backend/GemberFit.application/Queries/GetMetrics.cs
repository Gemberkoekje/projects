namespace GemberFit.application.Queries;

/// <summary>The model's rows from one day up to and including another (PLAN.md D32).</summary>
public sealed record GetMetrics : IQuery<Result<MetricsPage>>
{
    /// <summary>All days: from the first to the last.</summary>
    public static readonly GetMetrics All = new GetMetrics { From = DateOnly.MinValue, To = DateOnly.MaxValue };

    /// <summary>The first day.</summary>
    public DateOnly From { get; init; } = DateOnly.MinValue;

    /// <summary>The last day.</summary>
    public DateOnly To { get; init; } = DateOnly.MaxValue;
}
