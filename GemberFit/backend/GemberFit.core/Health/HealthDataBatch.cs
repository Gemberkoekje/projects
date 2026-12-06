namespace GemberFit.core.Health;

/// <summary>
/// What one upload from the phone changes, stored all at once or not at all: the phone keeps its
/// Health Connect change token until the backend has confirmed the batch.
/// </summary>
public sealed record HealthDataBatch
{
    /// <summary>Records to store; each replaces the record with the same id.</summary>
    public IReadOnlyList<HealthRecord> Records { get; init; } = [];

    /// <summary>Hours of steps to store; each replaces the same hour.</summary>
    public IReadOnlyList<StepsHour> StepHours { get; init; } = [];

    /// <summary>Ids of records deleted in Health Connect. They go after the records are stored.</summary>
    public IReadOnlyList<string> DeletedIds { get; init; } = [];
}
