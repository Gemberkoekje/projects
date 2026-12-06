namespace GemberFit.application.Commands;

/// <summary>Store one upload from the phone: new and changed records, hours of steps, and deletions.</summary>
public sealed record IngestBatch
{
    /// <summary>New and changed Health Connect records.</summary>
    public IReadOnlyList<HealthRecord> Records { get; init; } = [];

    /// <summary>Hours of steps, re-summed by the phone (PLAN.md D13).</summary>
    public IReadOnlyList<StepsHourUpload> StepHours { get; init; } = [];

    /// <summary>Ids of records deleted in Health Connect.</summary>
    public IReadOnlyList<string> Deleted { get; init; } = [];
}
