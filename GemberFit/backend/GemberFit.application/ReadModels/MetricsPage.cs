namespace GemberFit.application.ReadModels;

/// <summary>Some of the model's rows.</summary>
public sealed record MetricsPage
{
    /// <summary>The rows, in date order.</summary>
    public IReadOnlyList<DailyMetrics> Days { get; init; } = [];
}
