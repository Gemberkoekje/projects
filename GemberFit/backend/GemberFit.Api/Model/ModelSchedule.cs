namespace GemberFit.Api.Model;

/// <summary>When the model runs on its own (PLAN.md D31).</summary>
public sealed record ModelSchedule
{
    /// <summary>How long after the last request a run starts (<c>Model:RecomputeDelaySeconds</c>, 30 s).</summary>
    public TimeSpan Delay { get; init; } = TimeSpan.FromSeconds(30);
}
